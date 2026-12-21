import { WebSocketServer, WebSocket } from 'ws';
import { Server } from 'http';
import { verifyWsToken, type DecodedToken } from '../middlewares/wsAuth.js';
import * as projectRepository from "../repository/projectRepository.js";
import * as userRepository from "../repository/userRepository.js";
import type {User} from "../repository/userRepository.js";
import * as Y from "yjs";
import { Awareness } from 'y-protocols/awareness';
import {
    encodeAwarenessUpdate,
    applyAwarenessUpdate,
    removeAwarenessStates
} from 'y-protocols/awareness';
import {canEditProject} from "../middlewares/directoryAccess.js";
import {type AwarenessIdentityDTO, type NodeDTO, type EdgeDTO, MAX_NAME_LENGTH, MAX_DESCRIPTION_LENGTH} from "dtolib";
import {sanitizeChart} from "../utils/chartValidator.js";
import {pickColor, rebuildAwarenessUpdate} from "../utils/awareness.js";

// Data for an authenticated user connected via websocket
interface AuthenticatedWebSocket extends WebSocket {
    user: User;
    userToken?: DecodedToken;
    clientId: number; // Unique ID for this connection, the same user can be connected multiple times so refer to this id instead of user.id
    projectId: string;
    identity: AwarenessIdentityDTO; // What the others in the project get to see
    awarenessId?: number; // The id this client uses in the awareness, chosen by the client
}

// Context for a websocket connection, every existing project pool has a context describing connected clients and document data
interface ProjectContext {
    clients: Set<AuthenticatedWebSocket>; // Client's connected to document
    doc: Y.Doc; // YDoc document data for this project (nodes, edges, metadata [name, description])
    awareness: Awareness; // Who is connected and which nodes they selected
    nextClientId: number;
    dirtySince: number | null; // Time of the first change that is not saved yet, null when everything is saved
    saveTimeout?: NodeJS.Timeout | undefined;
    saving?: Promise<void> | undefined; // The running save. There is only ever one, so an older save can't overwrite a newer one
    failedSaves: number; // Failed attempts in a row
}

// projectId -> ProjectContext. Holds the promise, so clients that connect while the project is still loading share one document
// A context stays in here until everything is saved, also after the last client left. Someone who joins in the meantime
// gets the live document, loading it from the database could return old data
const projectContextMap = new Map<string, Promise<ProjectContext>>();

const SAVE_DELAY_MS = 2000; // Save once nobody has changed anything for this long
const SAVE_MAX_WAIT_MS = 10_000; // But don't wait longer than this when people keep editing
const SAVE_RETRY_MS = 2000; // Doubles with every failed attempt
const SAVE_MAX_RETRY_MS = 60_000;

const MESSAGE_SYNC = 0;      // Yjs document sync
const MESSAGE_AWARENESS = 1;  // Awareness updates
const MESSAGE_SYNC_STEP_1 = 2; // Client sends state vector
const MESSAGE_SYNC_STEP_2 = 3; // Server sends missing updates
const MESSAGE_IDENTITY = 4; // Server tells a client its own name and color, as JSON


// Removes edges of which a node is gone. This happens when someone deletes a node while someone else connects or edits
// one of its edges. Nobody can see such an edge, but it does count in the calculations, and it is never saved
function removeDanglingEdges(doc: Y.Doc) {
    // An earlier message is missing. Yjs already applied deletions but not the new values that go with them, so nodes can
    // seem to be gone until the client sends it again
    if (doc.store.pendingStructs || doc.store.pendingDs) return;

    const nodeMap = doc.getMap<NodeDTO>('nodes');
    const edgeMap = doc.getMap<EdgeDTO>('edges');

    const dangling: string[] = [];
    edgeMap.forEach((edge, id) => {
        if (!nodeMap.has(edge.source) || !nodeMap.has(edge.target)) dangling.push(id);
    });

    if (dangling.length > 0) {
        doc.transact(() => dangling.forEach((id) => edgeMap.delete(id)));
    }
}

async function writeDocument(projectId: string, context: ProjectContext) {
    // Snapshot Yjs state synchronously before any await. Changes from here on mark the context as dirty again
    context.dirtySince = null;
    const nodes = Object.values(context.doc.getMap('nodes').toJSON());
    const edges = Object.values(context.doc.getMap('edges').toJSON());
    const metadata = context.doc.getMap('metadata');

    // PostgreSQL can't store null characters, they would make every save fail
    const text = (key: string, maxLength: number) => String(metadata.get(key) ?? '').replace(/\0/g, '').slice(0, maxLength);

    try {
        const chart = sanitizeChart({ nodes, edges });
        if (chart.nodes.length !== nodes.length || chart.edges.length !== edges.length) {
            console.warn(`Project ${projectId}: ${nodes.length - chart.nodes.length} nodes and ${edges.length - chart.edges.length} edges are invalid and were not saved.`);
        }

        await projectRepository.updateProject(projectId, text('name', MAX_NAME_LENGTH), text('description', MAX_DESCRIPTION_LENGTH), chart);
        context.failedSaves = 0;
    } catch (error) {
        context.dirtySince ??= Date.now();
        context.failedSaves++;
        console.error(`Error saving project ${projectId}, will try again:`, error);
    }
}

function scheduleSave(projectId: string, context: ProjectContext) {
    if (context.dirtySince === null || context.saving) return; // A running save schedules the next one when it is done

    let delay = Math.max(0, Math.min(SAVE_DELAY_MS, context.dirtySince + SAVE_MAX_WAIT_MS - Date.now()));
    if (context.clients.size === 0) delay = 0; // Nothing to wait for
    if (context.failedSaves > 0) delay = Math.min(SAVE_RETRY_MS * 2 ** (context.failedSaves - 1), SAVE_MAX_RETRY_MS);

    clearTimeout(context.saveTimeout);
    context.saveTimeout = setTimeout(() => void saveDocument(projectId, context), delay);
}

function saveDocument(projectId: string, context: ProjectContext): Promise<void> {
    clearTimeout(context.saveTimeout);

    context.saving ??= writeDocument(projectId, context).finally(() => {
        context.saving = undefined;
        scheduleSave(projectId, context);
        closeContextIfUnused(projectId, context);
    });
    return context.saving;
}

function closeContextIfUnused(projectId: string, context: ProjectContext) {
    if (context.clients.size > 0 || context.saving || context.dirtySince !== null) return;

    projectContextMap.delete(projectId);
    // Also stops the Awareness timer, which would keep the doc in memory forever
    context.doc.destroy();
}

/** Disconnects everyone and saves what is not saved yet. Call this before the process stops */
export async function closeAllProjects() {
    await Promise.all([...projectContextMap].map(async ([projectId, promise]) => {
        const context = await promise.catch(() => null);
        if (!context) return;

        // Shows the connection warning in the editor, so nobody keeps working on a project that is no longer saved
        context.clients.forEach((client) => client.close(1012, 'Server is restarting.'));

        await context.saving;
        while (context.dirtySince !== null) {
            await saveDocument(projectId, context);
            if (context.failedSaves > 0) await new Promise((resolve) => setTimeout(resolve, 500));
        }
    }));
}

async function loadDocument(projectId: string): Promise<Y.Doc> {
    const [chart, project] = await Promise.all([
        projectRepository.getProjectChart(projectId),
        projectRepository.getProject(projectId),
    ]);

    const ydoc = new Y.Doc({guid: projectId});

    const nodeMap = ydoc.getMap<NodeDTO>('nodes');
    const edgeMap = ydoc.getMap<EdgeDTO>('edges');
    const metadataMap = ydoc.getMap<string>('metadata');

    const nodes = chart?.nodes || [];
    nodes.forEach((node) => nodeMap.set(node.id, node));
    const edges = chart?.edges || [];
    edges.forEach((edge) => edgeMap.set(edge.id, edge));

    metadataMap.set('name', project?.name || '');
    metadataMap.set('description', project?.description || '');
    metadataMap.set('directoryId', project?.directoryId || '');

    return ydoc;
}

function createAwareness(doc: Y.Doc): Awareness {
    const awareness = new Awareness(doc);
    // It removes clients that were silent for 30 seconds, but here the connection decides who is online
    clearInterval(awareness._checkInterval);
    awareness.setLocalState(null); // The server itself is not a user
    return awareness;
}

async function createContext(projectId: string): Promise<ProjectContext> {
    const doc = await loadDocument(projectId);
    const context: ProjectContext = {
        clients: new Set<AuthenticatedWebSocket>(),
        doc: doc,
        awareness: createAwareness(doc),
        nextClientId: 1,
        dirtySince: null,
        failedSaves: 0,
    };

    // Only fires when an update contains something new, so a client repeating known data is not relayed
    doc.on('update', (update: Uint8Array, origin: unknown) => {
        const message = new Uint8Array([MESSAGE_SYNC, ...update]);
        context.clients.forEach((client) => {
            if (client !== origin && client.readyState === WebSocket.OPEN) {
                client.send(message);
            }
        });

        context.dirtySince ??= Date.now();
        scheduleSave(projectId, context);
    });

    type AwarenessChange = { added: number[]; updated: number[]; removed: number[] };
    context.awareness.on('change', ({ added, updated, removed }: AwarenessChange, origin: unknown) => {
        const update = encodeAwarenessUpdate(context.awareness, [...added, ...updated, ...removed]);
        const message = new Uint8Array([MESSAGE_AWARENESS, ...update]);
        context.clients.forEach((client) => {
            if (client !== origin && client.readyState === WebSocket.OPEN) {
                client.send(message);
            }
        });
    });

    return context;
}

// A client can only change its own state, so it can't remove others or pretend to be them
function handleAwarenessMessage(ws: AuthenticatedWebSocket, context: ProjectContext, content: Uint8Array) {
    const rebuilt = rebuildAwarenessUpdate(content, ws.identity);
    if (!rebuilt) return;

    if (ws.awarenessId === undefined) {
        if ([...context.clients].some((client) => client.awarenessId === rebuilt.awarenessId)) return;
        ws.awarenessId = rebuilt.awarenessId;
    }
    if (ws.awarenessId !== rebuilt.awarenessId) return;

    applyAwarenessUpdate(context.awareness, rebuilt.update, ws);
}

async function joinContext(ws: AuthenticatedWebSocket): Promise<ProjectContext> {
    const projectId = ws.projectId;

    while (true) {
        let promise = projectContextMap.get(projectId);
        if (!promise) {
            promise = createContext(projectId);
            projectContextMap.set(projectId, promise);
        }

        try {
            const context = await promise;
            // The last client may have left while we were waiting, in that case the context is already torn down
            if (projectContextMap.get(projectId) !== promise) continue;

            ws.clientId = context.nextClientId++;
            const takenColors = new Set([...context.clients].map((client) => client.identity.color));
            // Other users see this, so never add more of the user than the id and username
            ws.identity = { user: { id: ws.user.id, username: ws.user.username }, color: pickColor(takenColors) };
            context.clients.add(ws);
            return context;
        } catch (error) {
            // Let the next client try again
            if (projectContextMap.get(projectId) === promise) projectContextMap.delete(projectId);
            throw error;
        }
    }
}

function leaveContext(ws: AuthenticatedWebSocket, context: ProjectContext) {
    if (!context.clients.delete(ws)) return; // Already left
    if (ws.awarenessId !== undefined) removeAwarenessStates(context.awareness, [ws.awarenessId], null);

    if (context.clients.size > 0) return;

    if (context.dirtySince !== null) void saveDocument(ws.projectId, context);
    closeContextIfUnused(ws.projectId, context);
}

export function setupWebSocketServer(server: Server) {
    const wss = new WebSocketServer({ noServer: true });

    server.on('upgrade', async (request, socket, head) => {
        // Without a listener, a connection that breaks during the checks below would take down the server
        socket.on('error', () => socket.destroy());

        try {
            const projectId = request?.url?.slice(1);
            if (!projectId) {
                socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
                socket.destroy();
                return;
            }

            const protocols = request.headers['sec-websocket-protocol'];
            let token: string | null = null;

            if (protocols) {
                const protocolList = protocols.split(',').map(p => p.trim());
                const tokenProtocol = protocolList.find(p =>
                    p.startsWith('bearer.') || p.length > 100
                );
                if (tokenProtocol) {
                    token = tokenProtocol.startsWith('bearer.')
                        ? tokenProtocol.substring(7)
                        : tokenProtocol;
                }
            }

            if (!token) {
                token = request.headers.authorization?.replace('Bearer ', '') || null;
            }

            if (!token) {
                socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
                socket.destroy();
                return;
            }

            const decoded = await verifyWsToken(token);
            const auth0id = decoded.sub;
            const user = await userRepository.getUserByAuth0Id(auth0id);

            if (!user) {
                socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
                socket.destroy();
                return;
            }

            if (!await canEditProject(user, projectId)) {
                socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
                socket.destroy();
                return;
            }

            wss.handleUpgrade(request, socket, head, (ws) => {
                const authWs = ws as AuthenticatedWebSocket;
                authWs.user = user;
                authWs.projectId = projectId;
                wss.emit('connection', authWs, request);
            });
        } catch (error) {
            if (error instanceof Error && error.name === 'TokenExpiredError') {
                // console.warn('WebSocket authentication error: token expired');
            } else {
                console.error('WebSocket authentication error:', error);
            }
            socket.write('HTTP/1.1 401 Unauthorized\r\n\r\n');
            socket.destroy();
        }
    });

    wss.on('connection', async (ws: AuthenticatedWebSocket) => {
        let context: ProjectContext | null = null;
        let isReady = false; // Flag to track if context is initialized
        const pendingMessages: Buffer[] = []; // Queue messages received before context is ready
        
        const handleMessage = (data: Buffer) => {
            if (!context) return; // Safety check, should never happen when isReady is true
            
            const message = new Uint8Array(data);
            const messageType = message[0];
            const content = message.slice(1);

            if (messageType === MESSAGE_SYNC_STEP_1) {
                // Client sent their state vector - bidirectional sync
                const clientStateVector = content;

                // Send client the updates they're missing from server
                const updateForClient = Y.encodeStateAsUpdate(context.doc, clientStateVector);
                const syncStep2Message = new Uint8Array([MESSAGE_SYNC_STEP_2, ...updateForClient]);
                ws.send(syncStep2Message);

                // Request updates from client that server is missing
                const serverStateVector = Y.encodeStateVector(context.doc);
                const syncRequestMessage = new Uint8Array([MESSAGE_SYNC_STEP_1, ...serverStateVector]);
                ws.send(syncRequestMessage);

            } else if (messageType === MESSAGE_SYNC) {
                // Relaying and saving happens in the doc's update listener, see createContext
                Y.applyUpdate(context.doc, content, ws);
                removeDanglingEdges(context.doc);

            } else if (messageType === MESSAGE_AWARENESS) {
                handleAwarenessMessage(ws, context, content);
            }
        };
        
        const processMessage = (data: Buffer) => {
            try {
                handleMessage(data);
            } catch (error) {
                // Yjs throws on malformed data. Uncaught, that would take down the server for everyone
                console.warn(`Invalid message from client ${ws.clientId} in project ${ws.projectId}:`, error);
                ws.close(1007, 'Invalid message.');
            }
        };

        // For example a malformed frame. Without a listener this would take down the server, 'close' follows by itself
        ws.on('error', (error) => {
            console.warn(`WebSocket error from client ${ws.clientId} in project ${ws.projectId}:`, error.message);
        });

        // Also registered before loading, so a client that leaves during the load does not stay in the context
        ws.on('close', () => {
            if (context) leaveContext(ws, context);
        });

        // Set up message handler immediately to capture any messages that arrive
        // while we're waiting for createContext to complete
        ws.on('message', (data) => {
            if (!(data instanceof Buffer || data instanceof ArrayBuffer)) {
                return;
            }

            // If context isn't ready yet, queue the message for later processing
            if (!isReady) {
                pendingMessages.push(Buffer.from(data as ArrayBuffer));
                return;
            }

            processMessage(data as Buffer);
        });

        // Initialize context
        try {
            context = await joinContext(ws);
            if (ws.readyState !== WebSocket.OPEN) {
                leaveContext(ws, context);
                return;
            }

            ws.send(new Uint8Array([MESSAGE_IDENTITY, ...new TextEncoder().encode(JSON.stringify(ws.identity))]));

            // Send awareness state to new client
            const awarenessUpdate = encodeAwarenessUpdate(
                context.awareness,
                Array.from(context.awareness.getStates().keys())
            );
            const awarenessMessage = new Uint8Array([MESSAGE_AWARENESS, ...awarenessUpdate]);
            ws.send(awarenessMessage);
            
            // Mark as ready and process any queued messages
            isReady = true;
            for (const msg of pendingMessages) {
                processMessage(msg);
            }
            pendingMessages.length = 0; // Clear the queue
        } catch (e) {
            console.error('Failed to create context for project:', ws.projectId, e);
            ws.close(1008, 'Connection failed.');
            return;
        }

        // Cloudflare has a 100-second idle timeout, so ping every 30s to stay alive
        let isAlive = true;
        ws.on('pong', () => {
            isAlive = true;
        });

        const interval = setInterval(() => {
            if (!isAlive) {
                console.log(`WebSocket client ${ws.clientId} failed to respond to ping, terminating`);
                ws.terminate();
                return;
            }
            
            if (ws.readyState === ws.OPEN) {
                isAlive = false;
                ws.ping();
            }
        }, 30000);

        ws.on('close', () => clearInterval(interval));
    });

    return wss;
}