import { useCallback } from "react";
import { useStoreApi, type IsValidConnection } from "@xyflow/react";
import { getHandleItemClassName } from "../utils/throughput";

/**
 * Returns a stable `isValidConnection` callback for <ReactFlow>.
 * Prevents connecting handles that carry different item types.
 */
export function useConnectionValidation() {
    const store = useStoreApi();

    const isValidConnection = useCallback<IsValidConnection>(
        ({ source, target, sourceHandle, targetHandle }) => {
            const { nodeLookup, edges } = store.getState();
            const sourceNode = nodeLookup.get(source ?? "");
            const targetNode = nodeLookup.get(target ?? "");

            if (!sourceNode || !targetNode) return false;
            
            const existingEdge = edges.some(edge => edge.targetHandle === targetHandle && edge.sourceHandle === sourceHandle);
            if (existingEdge) return false; // Prevent multiple edges between the same handles

            const sourceItem = getHandleItemClassName(sourceNode, sourceHandle, "source");
            const targetItem = getHandleItemClassName(targetNode, targetHandle, "target");

            return !!sourceItem && !!targetItem && sourceItem === targetItem;
        },
        [store],
    );

    return { isValidConnection };
}