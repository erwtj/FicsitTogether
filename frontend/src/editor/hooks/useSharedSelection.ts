import { useEffect, useRef } from "react";
import type { Node } from "@xyflow/react";
import type { Presence } from "../utils/presence";

/** Tells the others which nodes are selected here */
export function useSharedSelection(nodes: Node[], presence: Presence) {
    const previous = useRef<string[]>([]);

    useEffect(() => {
        // Runs on every step of a drag, but the selection stays the same then
        const selected = nodes.filter(node => node.selected).map(node => node.id);
        const before = previous.current;
        if (selected.length === before.length && selected.every((id, i) => id === before[i])) return;

        previous.current = selected;
        presence.setSelection(selected);
    }, [nodes, presence]);
}
