import { useEffect, useState } from "react";
import * as Y from "yjs";
import { YMapEvent } from "yjs";
import { applyAwarenessUpdate } from "y-protocols/awareness";
import { type Node, type Edge } from "@xyflow/react";
import { mergeRemoteNodes, mergeRemoteEdges } from "../utils/remoteMerge";
import { createUndoManager } from "../utils/undoManager";
import type { Presence } from "../utils/presence";
import { isModalOpen, isTypingTarget } from "../../utils/keyboardUtil";

const MESSAGE_SYNC = 0;
const MESSAGE_AWARENESS = 1;
const MESSAGE_SYNC_STEP_1 = 2; // Client sends state vector to server
const MESSAGE_SYNC_STEP_2 = 3; // Server sends missing updates to client
const MESSAGE_IDENTITY = 4; // Server tells us our own name and color, as JSON

interface UseYjsSyncProps {
    projectId: string;
    getAccessToken: () => Promise<string | null>;
    ydocRef: React.RefObject<Y.Doc | null>;
    setNodes: React.Dispatch<React.SetStateAction<Node[]>>;
    setEdges: React.Dispatch<React.SetStateAction<Edge[]>>;
    /** Positions of the nodes that are being dragged, not written to the doc yet */
    pendingPositions: React.RefObject<Map<string, unknown>>;
    /** Set to whether the last change of the nodes or edges came from someone else */
    lastChangeWasRemote: React.RefObject<boolean>;
    /** Saves positions that were changed with the arrow keys, so they can be undone */
    flushNudges: () => void;
    presence: Presence;
}

const LOCAL_ORIGIN = "local";
const REMOTE_ORIGIN = "remote"; // Marks updates that came from the server, so they are not sent back

const RECONNECT_DELAY_MS = -1;
const SYNC_TIMEOUT_MS = 5000; // Timeout for initial sync to complete
// How often to compare states with the server. Both sides answer with what the other one is missing, so if a message
// ever got lost, everyone still ends up with the same project. It also detects a dead connection: the browser can take
// minutes to notice that by itself, and everything done in the meantime would be lost without a warning
const CHECK_INTERVAL_MS = 15_000;
const MAX_UNANSWERED_CHECKS = 2;

export function useYjsSync({ projectId, getAccessToken, ydocRef, setNodes, setEdges, pendingPositions, flushNudges, lastChangeWasRemote, presence }: UseYjsSyncProps) {
    const [connected, setConnected] = useState(false);

    useEffect(() => {
        // All of this belongs to one document and its connection, and must not be shared with the next one: the close
        // event of the old connection comes after the new one was opened
        let destroyed = false;
        let ws: WebSocket | null = null;
        let reconnectTimer: ReturnType<typeof setTimeout> | undefined;
        let syncTimeout: ReturnType<typeof setTimeout> | undefined;
        let checkInterval: ReturnType<typeof setInterval> | undefined;
        let unansweredChecks = 0;
        // Only true after the server's initial state has been received and applied.
        // No local updates are sent until this is set (prevents a blank doc from wiping the server)
        let synced = false;

        const doc = new Y.Doc();
        ydocRef.current = doc;

        const nodeMap = doc.getMap<Node>("nodes");
        const edgeMap = doc.getMap<Edge>("edges");

        // --- Yjs observers ---

        const updateNodes = (event: YMapEvent<Node>) => {
            lastChangeWasRemote.current = event.transaction.origin === REMOTE_ORIGIN;
            // Local changes are already in the React Flow state. Undo and redo are not, their origin is the undo manager
            if (event.transaction.origin === LOCAL_ORIGIN) return;

            const changed = new Map([...event.keysChanged].map(key => [key, nodeMap.get(key)] as const));
            // A deleted node can come back when someone undoes that. It then has the position of the document here,
            // so saving the old one afterwards would move it for everyone except us
            changed.forEach((node, key) => {
                if (!node) pendingPositions.current.delete(key);
            });
            const held = new Set([...changed.keys()].filter(key => pendingPositions.current.has(key)));
            setNodes(prev => mergeRemoteNodes(prev, changed, held));
        };

        const updateEdges = (event: YMapEvent<Edge>) => {
            lastChangeWasRemote.current = event.transaction.origin === REMOTE_ORIGIN;
            if (event.transaction.origin === LOCAL_ORIGIN) return;

            const changed = new Map([...event.keysChanged].map(key => [key, edgeMap.get(key)] as const));
            setEdges(prev => mergeRemoteEdges(prev, changed));
        };

        nodeMap.observe(updateNodes);
        edgeMap.observe(updateEdges);

        // Forward local Yjs changes to server
        const sendUpdate = (update: Uint8Array, origin: unknown) => {
            if (origin === REMOTE_ORIGIN) return;

            if (ws?.readyState === WebSocket.OPEN && synced) {
                ws.send(new Uint8Array([MESSAGE_SYNC, ...update]));
            }
        };
        doc.on("update", sendUpdate);

        const awareness = presence.attach(doc, (update) => {
            if (ws?.readyState === WebSocket.OPEN) ws.send(new Uint8Array([MESSAGE_AWARENESS, ...update]));
        });

        // --- Undo/Redo Manager ---

        // Only undo local changes, not remote ones. Group rapid changes within 500ms into a single undo step
        const undoManager = createUndoManager(doc, ["nodes", "edges"], LOCAL_ORIGIN, 500);

        // Keyboard shortcuts for undo/redo
        const handleKeyDown = (e: KeyboardEvent) => {
            // Typing has its own undo, and an open window should not change the chart behind it
            if (isTypingTarget(e.target) || isModalOpen()) return;
            if (!e.ctrlKey && !e.metaKey) return;

            // Shift and Caps Lock turn the key into an upper case letter
            const key = e.key.toLowerCase();

            // Ctrl+Z or Cmd+Z (undo)
            if (key === 'z' && !e.shiftKey) {
                e.preventDefault();
                flushNudges();
                undoManager.undo();
            } 
            // Ctrl+Shift+Z or Cmd+Shift+Z or Ctrl+Y or Cmd+Y (redo)
            else if (key === 'z' || key === 'y') {
                e.preventDefault();
                flushNudges();
                undoManager.redo();
            }
        };

        window.addEventListener('keydown', handleKeyDown);

        // --- WebSocket with auto-reconnect ---

        // Tells the server what we have, it answers with what we are missing and asks for what it is missing
        const requestSync = () => {
            ws?.send(new Uint8Array([MESSAGE_SYNC_STEP_1, ...Y.encodeStateVector(doc)]));
        };

        const handleClosed = () => {
            ws = null;
            synced = false;
            clearTimeout(syncTimeout);
            clearInterval(checkInterval);
            if (destroyed) return;

            setConnected(false);
            presence.clear();
            // Clear undo stack on disconnect to avoid confusion when server state diverges
            undoManager.clear();
            console.log("WebSocket closed.");

            if (RECONNECT_DELAY_MS > 0) {
                reconnectTimer = setTimeout(() => void connect(), RECONNECT_DELAY_MS);
            }
        };

        const handleMessage = (message: Uint8Array) => {
            const messageType = message[0];
            const content = message.slice(1);

            if (messageType === MESSAGE_SYNC) {
                // Regular sync update from another client
                Y.applyUpdate(doc, content, REMOTE_ORIGIN);
            } else if (messageType === MESSAGE_SYNC_STEP_1) {
                // Server is requesting our updates based on their state vector
                const updateForServer = Y.encodeStateAsUpdate(doc, content);
                ws?.send(new Uint8Array([MESSAGE_SYNC, ...updateForServer]));
            } else if (messageType === MESSAGE_SYNC_STEP_2) {
                // Server's response to our state vector - contains updates we're missing
                Y.applyUpdate(doc, content, REMOTE_ORIGIN);
                clearTimeout(syncTimeout);

                // Mark as synced - we can now send future updates
                synced = true;
            } else if (messageType === MESSAGE_AWARENESS) {
                applyAwarenessUpdate(awareness, content, REMOTE_ORIGIN);
            } else if (messageType === MESSAGE_IDENTITY) {
                presence.setIdentity(JSON.parse(new TextDecoder().decode(content)));
            }
        };

        const connect = async () => {
            let token: string | null = null;
            try {
                token = await getAccessToken();
            } catch (error) {
                console.warn("Failed to get access token for websocket connection", error);
            }

            if (destroyed) return;

            if (!token) {
                handleClosed();
                return;
            }

            const socket = new WebSocket(
                `${import.meta.env.VITE_WS_URL}/${projectId}`,
                [`bearer.${token}`]
            );
            socket.binaryType = "arraybuffer";
            ws = socket;

            socket.onopen = () => {
                if (ws !== socket) return;
                setConnected(true);
                console.log("WebSocket connected");
                requestSync();

                // Set a timeout to detect if initial sync never completes
                // This can happen if the server fails to respond or the message is lost
                syncTimeout = setTimeout(() => {
                    console.warn("Initial sync timeout - retrying sync request");
                    if (ws === socket && socket.readyState === WebSocket.OPEN) requestSync();
                }, SYNC_TIMEOUT_MS);

                unansweredChecks = 0;
                checkInterval = setInterval(() => {
                    if (unansweredChecks >= MAX_UNANSWERED_CHECKS) {
                        console.warn("Server does not respond anymore, closing connection");
                        socket.close();
                        handleClosed(); // The close event only comes after the server responded to it
                        return;
                    }
                    unansweredChecks++;
                    if (socket.readyState === WebSocket.OPEN) requestSync();
                }, CHECK_INTERVAL_MS);
            };

            socket.onerror = (error) => {
                console.error("WebSocket error:", error);
            };

            socket.onclose = () => {
                if (ws === socket) handleClosed();
            };

            socket.onmessage = (event) => {
                if (ws !== socket || !(event.data instanceof ArrayBuffer)) return;
                unansweredChecks = 0;
                handleMessage(new Uint8Array(event.data));
            };
        };

        void connect();

        // When you go to another site, browsers can keep this page frozen for the back button, with the connection open.
        // The others would still see you. Coming back starts over, because the project can be different by then
        const handlePageHide = () => ws?.close();
        const handlePageShow = (event: PageTransitionEvent) => {
            if (event.persisted) window.location.reload();
        };
        window.addEventListener('pagehide', handlePageHide);
        window.addEventListener('pageshow', handlePageShow);

        return () => {
            destroyed = true;
            clearTimeout(reconnectTimer);
            window.removeEventListener('keydown', handleKeyDown);
            window.removeEventListener('pagehide', handlePageHide);
            window.removeEventListener('pageshow', handlePageShow);
            undoManager.destroy();
            nodeMap.unobserve(updateNodes);
            edgeMap.unobserve(updateEdges);
            doc.off("update", sendUpdate);
            doc.destroy();
            ws?.close();
            handleClosed();
            ydocRef.current = null;
        };
        // This effect intentionally avoids depending on rapidly-changing editor refs/state.
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [projectId, getAccessToken, presence]); // DO NOT ADD setNodes, setEdges

    return { connected };
}