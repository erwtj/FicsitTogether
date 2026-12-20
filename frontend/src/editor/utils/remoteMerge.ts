import { type Node, type Edge } from "@xyflow/react";
import { stripComputedFields } from "./idUtils";

/**
 * Helpers that merge changed Yjs entries into the React Flow state.
 *
 * `changed` maps each changed id to its new value, or to undefined when it was deleted.
 * Whether an entry is new is decided from `prev` itself and not from the React Flow store:
 * the store lags behind while a render is pending, which would add the same element twice.
 */

function mergeNode(existing: Node, incoming: Node, held: boolean): Node {
    const merged: Node = {
        ...stripComputedFields(incoming),
        // Preserve React Flow internal state
        selected: existing.selected,
        width: existing.width,
        height: existing.height,
        measured: existing.measured,
    };

    // Don't pull a node out of the user's hands while they are dragging it
    if (held) {
        merged.dragging = existing.dragging;
        merged.position = existing.position;
    }

    // Preserve locally-computed _ fields (not stored in Yjs)
    const computed = Object.fromEntries(
        Object.entries(existing.data ?? {}).filter(([key]) => key.startsWith("_")),
    );
    merged.data = { ...merged.data, ...computed };

    return merged;
}

function freshNode(incoming: Node): Node {
    // eslint-disable-next-line @typescript-eslint/no-unused-vars
    const { width, height, measured, ...node } = stripComputedFields(incoming);
    return { ...node, selected: false };
}

function mergeElements<T extends { id: string }>(
    prev: T[],
    changed: ReadonlyMap<string, T | undefined>,
    merge: (existing: T, incoming: T) => T,
    create: (incoming: T) => T,
): T[] {
    const seen = new Set<string>();
    const next: T[] = [];

    for (const element of prev) {
        if (!changed.has(element.id)) {
            next.push(element);
            continue;
        }
        seen.add(element.id);
        const incoming = changed.get(element.id);
        if (incoming) next.push(merge(element, incoming));
    }

    changed.forEach((incoming, id) => {
        if (incoming && !seen.has(id)) next.push(create(incoming));
    });

    return next;
}

/** `held` contains the nodes the user is dragging right now */
export function mergeRemoteNodes(
    prev: Node[],
    changed: ReadonlyMap<string, Node | undefined>,
    held: ReadonlySet<string> = new Set(),
): Node[] {
    return mergeElements(
        prev,
        changed,
        (existing, incoming) => mergeNode(existing, incoming, held.has(existing.id)),
        freshNode,
    );
}

export function mergeRemoteEdges(prev: Edge[], changed: ReadonlyMap<string, Edge | undefined>): Edge[] {
    return mergeElements(
        prev,
        changed,
        (existing, incoming) => ({ ...incoming, selected: existing.selected }),
        (incoming) => ({ ...incoming, selected: false }),
    );
}
