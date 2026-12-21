import * as decoding from "lib0/decoding";
import * as encoding from "lib0/encoding";
import {type AwarenessIdentityDTO, type AwarenessStateDTO, MAX_CHART_NODES} from "dtolib";
import {isNodeId} from "./chartValidator.js";

// Easy to tell apart on the dark background. No red and lilac: those mean "over capacity" and "selected by you"
const COLORS = [
    "#4dabf7", // blue
    "#ffa94d", // orange
    "#51cf66", // green
    "#ffe066", // yellow
    "#22d3ee", // cyan
    "#f783ac", // pink
    "#c0eb75", // lime
    "#5c7cfa", // indigo
    "#e64bd8", // magenta
    "#d0a070", // tan
    "#f1f3f5", // white
];

/** A random color that nobody in the project has yet */
export function pickColor(taken: Set<string>): string {
    const free = COLORS.filter((color) => !taken.has(color));
    if (free.length > 0) return free[Math.floor(Math.random() * free.length)]!;

    let color: string;
    do {
        color = `hsl(${Math.floor(Math.random() * 360)}, 75%, ${50 + Math.floor(Math.random() * 30)}%)`;
    } while (taken.has(color));
    return color;
}

function sanitizeSelection(state: unknown): string[] {
    const selected = (state as Partial<AwarenessStateDTO>).selectedNodes;
    if (!Array.isArray(selected)) return [];
    return [...new Set(selected.filter((id) => typeof id === "string" && isNodeId(id)))].slice(0, MAX_CHART_NODES);
}

/**
 * Rebuilds the awareness update of a client. Only the selection is taken from it, the name and color always come from
 * the server. Otherwise anyone could show up as someone else, or send whatever they want to all others.
 * Returns null when it is not about exactly one client, which the editor never sends.
 */
export function rebuildAwarenessUpdate(update: Uint8Array, identity: AwarenessIdentityDTO) {
    const decoder = decoding.createDecoder(update);
    if (decoding.readVarUint(decoder) !== 1) return null;

    const awarenessId = decoding.readVarUint(decoder);
    const clock = decoding.readVarUint(decoder);
    const received: unknown = JSON.parse(decoding.readVarString(decoder));

    const state: AwarenessStateDTO | null = typeof received === "object" && received !== null
        ? { user: identity.user, color: identity.color, selectedNodes: sanitizeSelection(received) }
        : null;

    const encoder = encoding.createEncoder();
    encoding.writeVarUint(encoder, 1);
    encoding.writeVarUint(encoder, awarenessId);
    encoding.writeVarUint(encoder, clock);
    encoding.writeVarString(encoder, JSON.stringify(state));
    return { awarenessId, update: encoding.toUint8Array(encoder) };
}
