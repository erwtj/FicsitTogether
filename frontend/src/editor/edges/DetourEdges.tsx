import { useCallback, useMemo } from "react";
import {
    type Edge, type InternalNode, type EdgeProps,
    Position, useStore, useStoreApi, ViewportPortal,
} from "@xyflow/react";
import { type ItemEdgeData, type ItemEdgeType } from "../types";
import { ItemEdge } from "./ItemEdge";

type Box = { x: number; y: number; x2: number; y2: number };
type Ends = { id: string; sourceX: number; sourceY: number; targetX: number; targetY: number };

const svgStyle: React.CSSProperties = {
    position: "absolute",
    overflow: "visible",
    pointerEvents: "none",
    width: 1,
    height: 1,
    zIndex: -1, // Below the nodes, like every other edge
};
const edgeStyle: React.CSSProperties = { strokeWidth: 1.75 };

function nodeBox(node: InternalNode): Box {
    const { x, y } = node.internals.positionAbsolute;
    return { x, y, x2: x + (node.measured.width ?? 0), y2: y + (node.measured.height ?? 0) };
}

function overlaps(a: Box, b: Box): boolean {
    return a.x < b.x2 && a.x2 > b.x && a.y < b.y2 && a.y2 > b.y;
}

function handlePosition(node: InternalNode, type: "source" | "target", handleId: string | null | undefined) {
    const handle = node.internals.handleBounds?.[type]?.find(h => h.id === handleId);
    if (!handle) return null;
    const { x, y } = node.internals.positionAbsolute;
    // Source handles are at the bottom of a node, target handles at the top
    return { x: x + handle.x + handle.width / 2, y: y + handle.y + (type === "source" ? handle.height : 0) };
}

/**
 * With `onlyRenderVisibleElements`, React Flow hides an edge when the area between its two nodes is out of view.
 * It does not know about our movable points, so an edge that takes a detour would disappear while its line
 * should still be visible. This draws exactly those edges.
 */
export function DetourEdges({ edges }: { edges: Edge<ItemEdgeData>[] }) {
    const store = useStoreApi();
    const candidates = useMemo(() => edges.filter(e => (e.data?.movablePoints?.length ?? 0) > 0), [edges]);

    // A string, so the component only re-renders when the result actually changes
    const visible = useStore(useCallback((s): string => {
        if (candidates.length === 0) return "[]";
        const [tx, ty, zoom] = s.transform;
        const view: Box = { x: -tx / zoom, y: -ty / zoom, x2: (s.width - tx) / zoom, y2: (s.height - ty) / zoom };
        const result: Ends[] = [];

        for (const edge of candidates) {
            const source = s.nodeLookup.get(edge.source);
            const target = s.nodeLookup.get(edge.target);
            if (!source || !target) continue;

            const a = nodeBox(source), b = nodeBox(target);
            const between: Box = {
                x: Math.min(a.x, b.x), y: Math.min(a.y, b.y),
                x2: Math.max(a.x2, b.x2), y2: Math.max(a.y2, b.y2),
            };
            if (overlaps(between, view)) continue; // React Flow renders it

            const from = handlePosition(source, "source", edge.sourceHandle);
            const to = handlePosition(target, "target", edge.targetHandle);
            if (!from || !to) continue;

            const full = { ...between };
            for (const point of edge.data!.movablePoints!) {
                const x = from.x + point.t * (to.x - from.x) + point.dx;
                const y = from.y + point.t * (to.y - from.y) + point.dy;
                full.x = Math.min(full.x, x);
                full.x2 = Math.max(full.x2, x);
                full.y = Math.min(full.y, y);
                full.y2 = Math.max(full.y2, y);
            }
            if (overlaps(full, view))
                result.push({ id: edge.id, sourceX: from.x, sourceY: from.y, targetX: to.x, targetY: to.y });
        }

        return JSON.stringify(result);
    }, [candidates]));

    const ends = useMemo(() => JSON.parse(visible) as Ends[], [visible]);
    if (ends.length === 0) return null;

    return (
        <ViewportPortal>
            <svg style={svgStyle}>
                {ends.map(end => {
                    const edge = candidates.find(e => e.id === end.id);
                    if (!edge) return null;

                    const props = {
                        ...end,
                        source: edge.source,
                        target: edge.target,
                        sourceHandleId: edge.sourceHandle,
                        targetHandleId: edge.targetHandle,
                        sourcePosition: Position.Bottom,
                        targetPosition: Position.Top,
                        data: edge.data,
                        selected: edge.selected ?? false,
                        style: edgeStyle,
                    } as EdgeProps<ItemEdgeType>;

                    return (
                        <g
                            key={edge.id}
                            className={`react-flow__edge nopan selectable ${edge.selected ? "selected" : ""}`}
                            onClick={() => store.getState().addSelectedEdges([edge.id])}
                        >
                            <ItemEdge {...props}/>
                        </g>
                    );
                })}
            </svg>
        </ViewportPortal>
    );
}
