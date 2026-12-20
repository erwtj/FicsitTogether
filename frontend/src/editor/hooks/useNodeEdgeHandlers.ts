import { useCallback, useEffect, useRef } from "react";
import * as Y from "yjs";
import {
    type Node, type Edge,
    type NodeChange, type EdgeChange, type Connection,
    useReactFlow, useStoreApi,
    type OnConnectStart, type OnNodeDrag, type OnNodesChange, type OnEdgesChange,
} from "@xyflow/react";
import { MAX_CHART_EDGES } from "dtolib";
import {type ItemEdgeData, type ItemSpawnerNodeData} from "../types";
import {
    maxSourceThroughput, maxTargetThroughput,
    usedSourceThroughput, usedTargetThroughput,
} from "../utils/throughput";
import type { PendingConnection } from "./useNodeSpawner";
import { stripComputedFields } from "../utils/idUtils";
import { generateEdgeId } from "../utils/idUtils";

const LOCAL_ORIGIN = "local";

type ConnectingInfo = {
    nodeId: string;
    handleId: string;
    handleType: "source" | "target";
};

export function useNodeEdgeHandlers(
    ydocRef: React.RefObject<Y.Doc | null>,
    onDropOnCanvas: (pending: PendingConnection, position: { x: number; y: number }) => void,
    setNodes: React.Dispatch<React.SetStateAction<Node[]>>,
    setEdges: React.Dispatch<React.SetStateAction<Edge[]>>,
    onNodesChange: OnNodesChange,
    onEdgesChange: OnEdgesChange,
) {
    const reactFlow = useReactFlow();
    const store = useStoreApi();

    const connectingInfo = useRef<ConnectingInfo | null>(null);
    const pendingPositions = useRef<Map<string, { x: number; y: number }>>(new Map());

    // ── Connect start / end (drag-to-canvas spawning) ─────────────────────

    const onConnectStart = useCallback<OnConnectStart>(
        (_, { nodeId, handleId, handleType }) => {
            if (nodeId && handleId && handleType) {
                connectingInfo.current = { nodeId, handleId, handleType };
            }
        },
        [],
    );

    const onConnectEnd = useCallback(
        (event: MouseEvent | TouchEvent) => {
            const info = connectingInfo.current;
            connectingInfo.current = null;
            if (!info) return;

            const clientX = "clientX" in event ? event.clientX : event.changedTouches[0].clientX;
            const clientY = "clientY" in event ? event.clientY : event.changedTouches[0].clientY;

            const target = document.elementFromPoint(clientX, clientY);
            if (!target || !target.classList.contains("react-flow__pane")) return;

            const position = reactFlow.screenToFlowPosition({ x: clientX, y: clientY });

            const allEdges = reactFlow.getEdges() as Edge<ItemEdgeData>[];
            const node = reactFlow.getNode(info.nodeId);
            if (!node) return;

            let throughput = 0;
            if (info.handleType === "source") {
                const max = maxSourceThroughput(node, info.handleId, allEdges);
                if (max !== null)
                    throughput = Math.max(0, max - usedSourceThroughput(allEdges, info.nodeId, info.handleId));
            } else {
                const max = maxTargetThroughput(node, info.handleId, allEdges);
                if (max !== null)
                    throughput = Math.max(0, max - usedTargetThroughput(allEdges, info.nodeId, info.handleId));
            }

            onDropOnCanvas(
                { nodeId: info.nodeId, handleId: info.handleId, handleType: info.handleType, throughput },
                position,
            );
        },
        [reactFlow, onDropOnCanvas],
    );

    // ── Node changes — defer position writes to Yjs until drag-end ────────

    const grabbedNodeId = useRef<string | null>(null);
    const onNodeDragStart = useCallback<OnNodeDrag>((_, node) => {
        grabbedNodeId.current = node.id;
    }, []);

    /** Call inside a transaction */
    const writePendingPositions = useCallback((doc: Y.Doc) => {
        const nodeMap = doc.getMap<Node>("nodes");
        pendingPositions.current.forEach((position, id) => {
            const node = nodeMap.get(id);
            if (node) nodeMap.set(id, stripComputedFields({ ...node, position }));
        });
        pendingPositions.current.clear();
    }, []);

    const onNodesChangeInternal = useCallback((changes: NodeChange[]) => {
        // React Flow renders every node that is marked as dragging, even outside the view. With a large selection
        // that would mount the whole chart, so only mark the node under the cursor: that one has to stay mounted
        onNodesChange(changes.map(change =>
            change.type === "position" && change.dragging && change.id !== grabbedNodeId.current
                ? { ...change, dragging: undefined }
                : change
        ));
        const doc = ydocRef.current;
        if (!doc) return;

        // Dimensions are not written: every client measures its own nodes, and writing the whole node
        // back for a size change could overwrite an edit someone else is making at the same time
        const removed = changes.filter(change => change.type === "remove");
        let dragEnded = false;

        for (const change of changes) {
            if (change.type !== "position") continue;
            if (change.position) pendingPositions.current.set(change.id, change.position);
            if (change.dragging === false) dragEnded = true;
        }

        if (!dragEnded && removed.length === 0) return;

        // One transaction for everything, so moving many nodes is a single message to the server
        doc.transact(() => {
            if (dragEnded) writePendingPositions(doc);

            const nodeMap = doc.getMap<Node>("nodes");
            for (const change of removed) {
                if (nodeMap.has(change.id)) nodeMap.delete(change.id);
            }
        }, LOCAL_ORIGIN);
    }, [onNodesChange, writePendingPositions, ydocRef]);

    // React Flow does not report the end of a drag when it was aborted: the grabbed node was deleted by someone else, or
    // a second finger touched the screen. The nodes would stay moved on this screen only, and if the drag was at the edge
    // of the screen, the automatic panning would never stop
    useEffect(() => {
        const finishAbortedDrag = (event: MouseEvent | TouchEvent) => {
            if ("touches" in event ? event.touches.length > 0 : event.buttons !== 0) return;

            setTimeout(() => { // After React Flow handled the event
                if (pendingPositions.current.size === 0) return;

                store.setState({ autoPanOnNodeDrag: false }); // Read by the panning on every frame
                requestAnimationFrame(() => {
                    store.setState({ autoPanOnNodeDrag: true });

                    const doc = ydocRef.current;
                    if (!doc) return;
                    doc.transact(() => writePendingPositions(doc), LOCAL_ORIGIN);
                    setNodes(nodes => nodes.map(node => node.dragging ? { ...node, dragging: false } : node));
                });
            });
        };

        const events = ["mouseup", "touchend", "touchcancel"] as const;
        events.forEach(name => window.addEventListener(name, finishAbortedDrag, true));
        return () => events.forEach(name => window.removeEventListener(name, finishAbortedDrag, true));
    }, [setNodes, store, writePendingPositions, ydocRef]);

    // ── Edge changes ──────────────────────────────────────────────────────

    const onEdgesChangeInternal = useCallback((changes: EdgeChange[]) => {
        onEdgesChange(changes);
        const doc = ydocRef.current;
        if (!doc) return;

        const removed = changes.filter(change => change.type === "remove");
        if (removed.length === 0) return;

        doc.transact(() => {
            const edgeMap = doc.getMap<Edge>("edges");
            for (const change of removed) {
                if (edgeMap.has(change.id)) edgeMap.delete(change.id);
            }
        }, LOCAL_ORIGIN);
    }, [onEdgesChange, ydocRef]);

    // ── Connect (drop on existing handle) ────────────────────────────────

    const onConnect = useCallback((connection: Connection) => {
        const doc = ydocRef.current;
        if (!doc) return;

        const { source, target, sourceHandle, targetHandle } = connection;
        if (!source || !target || !sourceHandle || !targetHandle) return;

        const edgeMap = doc.getMap<Edge>("edges");
        if (edgeMap.size >= MAX_CHART_EDGES) return;

        const sourceNode = reactFlow.getNode(source);
        const targetNode = reactFlow.getNode(target);
        if (!sourceNode || !targetNode) return;

        const allEdges = reactFlow.getEdges() as Edge<ItemEdgeData>[];
        const info = connectingInfo.current;

        let throughput = 0;
        if (!info || info.handleType === "source") {
            const max = maxSourceThroughput(sourceNode, sourceHandle, allEdges);
            if (max !== null)
                throughput = Math.max(0, max - usedSourceThroughput(allEdges, source, sourceHandle));
        } else {
            const max = maxTargetThroughput(targetNode, targetHandle, allEdges);
            if (max !== null)
                throughput = Math.max(0, max - usedTargetThroughput(allEdges, target, targetHandle));
        }

        connectingInfo.current = null;

        doc.transact(() => {
            const edgeId = generateEdgeId();
            const newEdge = {
                id: edgeId,
                type: "item-edge",
                source, target, sourceHandle, targetHandle,
                data: { throughput },
            };

            doc.getMap<Edge>("edges").set(edgeId, newEdge);
            setEdges((edges) => [...edges, newEdge]);

            if (sourceNode.type === "item-spawner-node") {
                const sourceData = sourceNode.data as ItemSpawnerNodeData;

                const newThrough = usedSourceThroughput(allEdges, source, sourceHandle) + throughput;

                const maxOut = Math.max(newThrough, sourceData.outputAmount);

                if (maxOut !== sourceData.outputAmount) {
                    const nodeMap = doc.getMap<Node>("nodes");
                    const node = nodeMap.get(source);
                    if (node) {
                        nodeMap.set(source, stripComputedFields({ ...node, data: { ...node.data, outputAmount: maxOut } }));
                        setNodes((nodes) => nodes.map(n => n.id === source ? { ...n, data: { ...n.data, outputAmount: maxOut } } : n));
                    }
                }
            }
        }, LOCAL_ORIGIN);
    }, [ydocRef, reactFlow, setNodes, setEdges]);

    return {
        onNodesChangeInternal,
        onNodeDragStart,
        pendingPositions,
        onEdgesChangeInternal,
        onConnect,
        onConnectStart,
        onConnectEnd,
    };
}
