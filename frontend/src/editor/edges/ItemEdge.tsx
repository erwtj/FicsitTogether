import { memo, useCallback, useContext, useMemo, useState } from "react";
import {
    BaseEdge,
    EdgeLabelRenderer,
    getBezierPath,
    type EdgeProps,
    useStore,
    useStoreApi,
} from "@xyflow/react";
import { getItem, getRecipe } from "ficlib";
import { type Item } from "ficlib";
import { isItemSolid, roundTo3Decimals } from "../../utils/throughputUtil.ts";
import { MAX_MOVABLE_POINTS } from "dtolib";
import { NumberInput } from "../components/NumberInput";
import { useYjsMutation } from "../hooks/useYjsMutation";
import {
    type ItemEdgeType,
    type RecipeNodeData,
    type ItemSpawnerNodeData,
    type MovablePoint,
} from "../types";
import { getCustomBezierCurve } from "../utils/edgeUtils.ts";
import "./ItemEdge.css";
import { getItemIndexFromHandleId } from "../utils/idUtils.ts";
import { nextPointId, removePoint } from "../utils/movablePoints.ts";
import { ManySelectedContext } from "../context/ManySelectedContext.ts";
import { Plus } from "react-bootstrap-icons";
import { useClientSettings } from "../../hooks/useClientSettings.ts";

export const ItemEdge = memo(function ItemEdge({
    id,
    source,
    target,
    sourceHandleId,
    sourceX,
    sourceY,
    targetX,
    targetY,
    sourcePosition,
    targetPosition,
    data,
    selected,
    markerEnd,
    style,
}: EdgeProps<ItemEdgeType>) {
    const { updateEdgeData, updateEdgeDataWithBackPropagation } = useYjsMutation();
    const store = useStoreApi();
    const manySelected = useContext(ManySelectedContext);
    const { clientSettings } = useClientSettings();

    // Only what the edge needs. React Flow also replaces both nodes when it measures them, so subscribing to the
    // nodes themselves renders every edge twice when it comes into view
    const sourceType = useStore((state) => state.nodeLookup.get(source)?.type);
    const sourceData = useStore((state) => state.nodeLookup.get(source)?.data);
    const nodeSelected = useStore((state) =>
        (state.nodeLookup.get(source)?.selected || state.nodeLookup.get(target)?.selected) ?? false);

    // During a drag we buffer intermediate positions in local state so the SVG
    const [dragBuffer, setDragBuffer] = useState<MovablePoint[] | null>(null);

    sourceY = sourceY - 10; // Nudge source handle up by 10px to align with item icon center
    targetY = targetY + 10; // Nudge target handle up by 10px to align with item icon center

    const [basePath, baseLabelX, baseLabelY] = getBezierPath({
        sourceX, sourceY, sourcePosition,
        targetX, targetY, targetPosition,
    });

    // Convert stored points to absolute coordinates for rendering
    const convertToAbsolute = useCallback((point: MovablePoint): { id: string; x: number; y: number } => {
        // Calculate absolute position from relative
        const baseX = sourceX + point.t * (targetX - sourceX);
        const baseY = sourceY + point.t * (targetY - sourceY);
        return { id: point.id, x: baseX + point.dx, y: baseY + point.dy };
    }, [sourceX, sourceY, targetX, targetY]);

    // Convert absolute coordinates to relative format
    const convertToRelative = useCallback((absX: number, absY: number): { t: number; dx: number; dy: number } => {
        // Find the closest point on the source-target line
        const lineVecX = targetX - sourceX;
        const lineVecY = targetY - sourceY;
        const lineLen2 = lineVecX * lineVecX + lineVecY * lineVecY;
        
        // Handle degenerate case where source and target are at same position
        if (lineLen2 === 0) {
            return { t: 0.5, dx: absX - sourceX, dy: absY - sourceY };
        }
        
        // Project point onto line to find t
        const pointVecX = absX - sourceX;
        const pointVecY = absY - sourceY;
        const t = Math.max(0, Math.min(1, (pointVecX * lineVecX + pointVecY * lineVecY) / lineLen2));
        
        // Calculate base point and offset
        const baseX = sourceX + t * lineVecX;
        const baseY = sourceY + t * lineVecY;
        const dx = absX - baseX;
        const dy = absY - baseY;
        
        return { t, dx, dy };
    }, [sourceX, sourceY, targetX, targetY]);

    // The effective movable points in absolute coordinates for rendering
    const movablePointsAbsolute = useMemo(() => {
        const points = dragBuffer ?? (data?.movablePoints ?? []);
        return points.map(convertToAbsolute);
    }, [dragBuffer, data?.movablePoints, convertToAbsolute]);

    const sourceItem: Item | null = useMemo(() => {
        if (sourceType === "recipe-node") {
            const recipe = getRecipe((sourceData as RecipeNodeData).recipeClassName);
            const idx = getItemIndexFromHandleId(sourceHandleId ?? "");
            return getItem(recipe?.output[idx]?.name ?? "") ?? null;
        }
        if (sourceType === "item-spawner-node")
            return getItem((sourceData as ItemSpawnerNodeData).itemClassName) ?? null;
        return null;
    }, [sourceType, sourceData, sourceHandleId]);

    const isFluid = sourceItem ? !isItemSolid(sourceItem) : false;


    // ── Over-capacity check ────────────────────────────────────────────────
    // Read the pre-computed flag from the source node's data (set by useFactorySync).
    // Works for both recipe-node and item-spawner-node sources.
    const outputTooHigh = (sourceData as RecipeNodeData | ItemSpawnerNodeData | undefined)
        ?._outputOverUsed?.[sourceHandleId ?? ""] ?? false;

    // ── Throughput input ───────────────────────────────────────────────────
    const throughput = data?.throughput ?? 0;
    const divisor = isFluid ? 1000 : 1;
    const displayAmount = roundTo3Decimals(throughput / divisor);

    const handleThroughputChange = useCallback(
        (value: number) => {
            const nextThroughput = value * divisor;

            if (clientSettings.autoBackPropagation) {
                updateEdgeDataWithBackPropagation(id, nextThroughput);
                return;
            }

            updateEdgeData(id, { throughput: nextThroughput });
        },
        [clientSettings.autoBackPropagation, id, divisor, updateEdgeData, updateEdgeDataWithBackPropagation],
    );

    const fluidColor = isFluid && sourceItem?.fluidColor
        ? `#${sourceItem.fluidColor.slice(0, -2)}` // Remove alpha from hex color
        : null;

    const pathStyle: React.CSSProperties = {
        ...style,
        stroke: isFluid
            ? (outputTooHigh ? "rgba(255,90,90,0.7)" : (fluidColor ?? "rgba(255,255,255,0.4)"))
            : (outputTooHigh ? "#790000" : style?.stroke),
    };

    const labelStyle: React.CSSProperties = {
        color: outputTooHigh ? "#ff5a5a" : "white",
        borderRadius: "10px",
    };

    const { edgePath, labelX, labelY, middlePoints } = useMemo(() => {
        if (movablePointsAbsolute.length > 0) {
            const points = [{ id: "source", x: sourceX, y: sourceY }, ...movablePointsAbsolute, { id: "target", x: targetX, y: targetY }];
            const customPath = getCustomBezierCurve(points);
            const labelPoint = movablePointsAbsolute.find(p => p.id === "label") ?? { id: "label", x: baseLabelX, y: baseLabelY };
            return {
                edgePath: customPath.path,
                labelX: labelPoint.x,
                labelY: labelPoint.y,
                middlePoints: movablePointsAbsolute.length < MAX_MOVABLE_POINTS ? customPath.middlePoints : [],
            };
        }
        return {
            edgePath: basePath,
            labelX: baseLabelX,
            labelY: baseLabelY,
            middlePoints: [{ x: baseLabelX, y: baseLabelY }],
        };
    }, [movablePointsAbsolute, sourceX, sourceY, targetX, targetY, basePath, baseLabelX, baseLabelY]);

    /** Moves the point at `idx` along with the pointer. Saves nothing when it didn't move, unless the point is new */
    const startPointDrag = useCallback((e: React.PointerEvent, points: MovablePoint[], idx: number, isNew: boolean) => {
        const pointerId = e.pointerId;
        const dragHandle = e.currentTarget;
        dragHandle.setPointerCapture(pointerId);

        const startX = e.clientX;
        const startY = e.clientY;

        const origin = points[idx];
        const zoom = store.getState().transform[2];
        let changed = isNew;
        
        // Convert origin to absolute coordinates for dragging
        const originAbsolute = convertToAbsolute(origin);

        setDragBuffer(points);

        // Use a local mutable array as scratch pad so mousemove doesn't
        // create a new closure / stale-closure problem with setState.
        const scratch = [...points];

        function onInputMove(moveEvent: PointerEvent) {
            if (moveEvent.pointerId !== pointerId) return;
            if (moveEvent.cancelable) moveEvent.preventDefault();
            if (!changed && moveEvent.clientX === startX && moveEvent.clientY === startY) return;
            changed = true;

            const dx = (moveEvent.clientX - startX) / zoom;
            const dy = (moveEvent.clientY - startY) / zoom;
            const newAbsX = originAbsolute.x + dx;
            const newAbsY = originAbsolute.y + dy;
            // Convert back to relative coordinates
            const { t, dx: relDx, dy: relDy } = convertToRelative(newAbsX, newAbsY);
            scratch[idx] = { ...origin, t, dx: relDx, dy: relDy };
            setDragBuffer([...scratch]);
        }
        
        function onInputUp(upEvent: PointerEvent) {
            if (upEvent.pointerId !== pointerId) return;
            upEvent.stopPropagation();
            window.removeEventListener("pointermove", onInputMove);
            window.removeEventListener("pointerup", onInputUp, { capture: true });
            window.removeEventListener("pointercancel", onInputUp, { capture: true });
            if (dragHandle.hasPointerCapture(pointerId)) {
                dragHandle.releasePointerCapture(pointerId);
            }
            // Clear drag buffer first so render falls back to data prop after Yjs commit.
            setDragBuffer(null);
            // Commit to Yjs — data prop update will take over rendering.
            if (changed) updateEdgeData(id, { movablePoints: scratch });
        }

        window.addEventListener("pointermove", onInputMove, { passive: false });
        window.addEventListener("pointerup", onInputUp, { capture: true });
        window.addEventListener("pointercancel", onInputUp, { capture: true });
    }, [store, id, updateEdgeData, convertToAbsolute, convertToRelative]);

    const handleDragStart = (e: React.PointerEvent, idx: number) => {
        if (!e.isPrimary || e.button !== 0) return;
        e.stopPropagation();
        e.preventDefault();
        startPointDrag(e, data?.movablePoints ?? [], idx, false);
    };

    // The new point can be dragged right away, without letting go first
    const addMovablePoint = (e: React.PointerEvent, idx: number) => {
        if (!e.isPrimary || e.button !== 0) return;
        e.stopPropagation();
        e.preventDefault();

        const points = [...(data?.movablePoints ?? [])];
        if (points.length >= MAX_MOVABLE_POINTS) return;
        const { x, y } = middlePoints[idx];
        points.splice(idx, 0, { id: nextPointId(points), ...convertToRelative(x, y) });
        startPointDrag(e, points, idx, true);
    };

    // Plain JSX and not a component created in here: that would be a new component type on every render,
    // so all handles would be removed and added again on every move
    const draggablePoints = selected && (
        <>
            {middlePoints.map((p, idx) => (
                <Plus key={`add-${idx}`}
                      style={{
                          transform: `translate(-50%, -50%) translate(${p.x}px, ${p.y}px)`,
                          pointerEvents: "all",
                          zIndex: 3,
                      }}
                      className="add-handle nodrag nopan"
                      onPointerDown={(e) => addMovablePoint(e, idx)}/>
            ))}
            {movablePointsAbsolute.map((p, idx) => (
                <div
                    key={`point-${idx}`}
                    style={{
                        transform: `translate(-50%, -50%) translate(${p.x}px, ${p.y}px)`,
                        pointerEvents: "all",
                        cursor: "move",
                        zIndex: 3,
                    }}
                    className="position-handle nodrag nopan"
                    onClick={(e) => e.stopPropagation()}
                    onPointerDown={(e) => handleDragStart(e, idx)}
                    title="Double-click to remove"
                    onDoubleClick={(e) => {
                        e.stopPropagation();
                        updateEdgeData(id, { movablePoints: removePoint(data?.movablePoints ?? [], idx) });
                    }}
                />
            ))}
        </>
    );

    // ── Render ─────────────────────────────────────────────────────────────
    return (
        <>
            <BaseEdge path={edgePath} markerEnd={markerEnd} style={pathStyle} className={`${isFluid ? "fluid-edge" : ""}`}/>

            {(nodeSelected || selected) && !manySelected && sourceItem && (
                <>
                    {outputTooHigh && (
                        <circle cx="0" cy="0" r="4" id="radar">
                            <animateMotion dur="8s" repeatCount="indefinite" path={edgePath} begin={"0s"} calcMode="linear" />
                        </circle>
                    )}
                    <image
                        href={`/media/${sourceItem.icon}_256.webp`}
                        x={-10} y={-10} height="20px" width="20px"
                    >
                        <animateMotion dur="8s" repeatCount="indefinite" path={edgePath} begin={"0s"} calcMode="linear"/>
                    </image>
                </>
            )}

            <EdgeLabelRenderer>
                <div
                    className="nodrag nopan"
                    style={{
                        position: "absolute",
                        transform: `translate(-50%, -50%) translate(${labelX}px, ${labelY - (selected ? 20 : 0)}px)`,
                        fontSize: 12,
                        pointerEvents: "all",
                        zIndex: selected ? 2 : undefined,
                    }}
                >
                    <NumberInput
                        className="form-control fs-8 num-input text-center"
                        value={displayAmount}
                        onCommit={handleThroughputChange}
                        autoWidth
                        style={labelStyle}
                        onClickCapture={e => e.stopPropagation()}
                        onDoubleClickCapture={e => e.stopPropagation()}
                    />
                </div>
                {draggablePoints}
            </EdgeLabelRenderer>
        </>
    );
});

