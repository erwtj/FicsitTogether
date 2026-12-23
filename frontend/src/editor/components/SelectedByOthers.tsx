import { useCallback, useSyncExternalStore } from "react";
import { useYjsContext } from "../context/YjsContext";
import "./presence.css";

// More rings would reach the node next to it
const MAX_RINGS = 5;

/** Outlines a node in the color of everyone else who selected it. One ring per person, around each other. */
export function SelectedByOthers({ nodeId }: { nodeId: string }) {
    const { presence } = useYjsContext();
    const colors = useSyncExternalStore(
        presence.subscribe,
        useCallback(() => presence.getNodeColors(nodeId), [presence, nodeId]),
    );
    if (colors === "") return null;

    return colors.split("|").slice(0, MAX_RINGS).map((color, ring) => (
        <div
            key={color}
            className="node-selected-by-other"
            style={{ borderColor: color, "--ring": ring } as React.CSSProperties}
        />
    ));
}
