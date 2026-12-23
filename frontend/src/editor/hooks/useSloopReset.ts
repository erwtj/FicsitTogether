import { useCallback } from "react";
import * as Y from "yjs";
import { type Node } from "@xyflow/react";
import { stripComputedFields } from "../utils/idUtils";

const LOCAL_ORIGIN = "local";

/**
 * Returns a callback that removes the Somersloop setup of the given nodes.
 * Used by useFactorySync when a node no longer handles enough items for its setup.
 *
 * Only does something on the screen of the person whose change caused it. If everyone in the project wrote this,
 * a slow connection could overwrite what someone did with the node in the meantime.
 */
export function useSloopReset(
    ydocRef: React.RefObject<Y.Doc | null>,
    setNodes: React.Dispatch<React.SetStateAction<Node[]>>,
    lastChangeWasRemote: React.RefObject<boolean>,
) {
    return useCallback((nodeIds: string[]) => {
        const doc = ydocRef.current;
        if (!doc || lastChangeWasRemote.current) return;

        const ids = new Set(nodeIds);
        setNodes(nodes => nodes.map(n => ids.has(n.id) ? { ...n, data: { ...n.data, sloopData: [] } } : n));

        doc.transact(() => {
            const nodeMap = doc.getMap<Node>("nodes");
            for (const id of ids) {
                const node = nodeMap.get(id);
                if (node) nodeMap.set(id, stripComputedFields({ ...node, data: { ...node.data, sloopData: [] } }));
            }
        }, LOCAL_ORIGIN);
    }, [ydocRef, setNodes, lastChangeWasRemote]);
}
