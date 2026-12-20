import { Awareness, encodeAwarenessUpdate, removeAwarenessStates } from "y-protocols/awareness";
import type * as Y from "yjs";
import type { AwarenessIdentityDTO, AwarenessStateDTO } from "dtolib";

/** One connection to the project. Someone with two tabs open is in here twice */
export type ConnectedUser = {
    awarenessId: number;
    userId: string;
    username: string;
    color: string;
    isYou: boolean;
};

const NOBODY: ConnectedUser[] = [];
const SEND_DELAY_MS = 100; // A box selection changes on every mouse move

/** Puts you first, and the tabs of the same user next to each other */
export function listUsers(states: Map<number, AwarenessStateDTO>, ownId: number): ConnectedUser[] {
    const users = [...states].map(([awarenessId, { user, color }]) => ({
        awarenessId, color,
        userId: user.id,
        username: user.username,
        isYou: awarenessId === ownId,
    }));
    const ownUserId = users.find(user => user.isYou)?.userId;
    const order = [ownUserId, ...users.map(user => user.userId)];
    return users.sort((a, b) =>
        Number(b.isYou) - Number(a.isYou)
        || order.indexOf(a.userId) - order.indexOf(b.userId)
        || a.awarenessId - b.awarenessId);
}

/** The colors of everyone else who selected a node, joined with a "|". Strings, so React can compare them */
export function colorsByNode(states: Map<number, AwarenessStateDTO>, ownId: number): Map<string, string> {
    const colors = new Map<string, string>();
    // Same order on every screen and for every node, so the rings don't change places
    const others = [...states].filter(([id]) => id !== ownId).sort(([a], [b]) => a - b);
    for (const [, { color, selectedNodes }] of others) {
        for (const nodeId of selectedNodes) {
            const before = colors.get(nodeId);
            colors.set(nodeId, before ? `${before}|${color}` : color);
        }
    }
    return colors;
}

/**
 * Who is connected and what they have selected. Lives outside of React state: every node listens to its own colors, so
 * a selection of someone else only renders the nodes it is about and not the whole editor.
 */
export function createPresence() {
    const listeners = new Set<() => void>();
    let users = NOBODY;
    let nodeColors = new Map<string, string>();

    let awareness: Awareness | null = null;
    let selection: string[] = [];
    let sendTimer: ReturnType<typeof setTimeout> | undefined;

    const refresh = (from: Awareness) => {
        const states = from.getStates() as Map<number, AwarenessStateDTO>;
        const nextUsers = listUsers(states, from.clientID);
        if (JSON.stringify(nextUsers) !== JSON.stringify(users)) users = nextUsers;
        nodeColors = colorsByNode(states, from.clientID);
        listeners.forEach(listener => listener());
    };

    return {
        subscribe: (listener: () => void) => {
            listeners.add(listener);
            return () => void listeners.delete(listener);
        },
        getUsers: () => users,
        getNodeColors: (nodeId: string) => nodeColors.get(nodeId) ?? "",

        /** Starts using a new document. `send` gets the updates for the server. The document cleans it up */
        attach: (doc: Y.Doc, send: (update: Uint8Array) => void): Awareness => {
            const next = new Awareness(doc);
            // It removes everyone who was silent for 30 seconds, but browsers pause the timers of background tabs, so
            // people would disappear while they are still there. The server knows exactly who is connected
            clearInterval(next._checkInterval);
            next.setLocalState(null); // Not visible to others until the server said who we are

            next.on("change", () => refresh(next));
            next.on("update", (_: unknown, origin: unknown) => {
                if (origin === "local") send(encodeAwarenessUpdate(next, [next.clientID]));
            });

            awareness = next;
            return next;
        },

        setIdentity: ({ user, color }: AwarenessIdentityDTO) => {
            awareness?.setLocalState({ user, color, selectedNodes: selection } satisfies AwarenessStateDTO);
        },

        setSelection: (nodeIds: string[]) => {
            selection = nodeIds;
            sendTimer ??= setTimeout(() => {
                sendTimer = undefined;
                awareness?.setLocalStateField("selectedNodes", selection); // Does nothing without an identity
            }, SEND_DELAY_MS);
        },

        /** The connection is lost, so we don't know anymore who is there */
        clear: () => {
            if (awareness) removeAwarenessStates(awareness, [...awareness.getStates().keys()], "closed");
        },
    };
}

export type Presence = ReturnType<typeof createPresence>;
