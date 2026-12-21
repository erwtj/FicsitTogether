import {useCallback, useEffect, useMemo, useRef, useState } from "react";
import * as Y from "yjs";
import { Background, BackgroundVariant, Panel, ReactFlow, useEdgesState, useNodesState } from "@xyflow/react";
import "@xyflow/react/dist/style.css";
import "./ChartEditor.css";

import { useAuth0Context } from "../auth/useAuth0Context.ts";
import { YjsContext } from "./context/YjsContext.tsx";
import { ManySelectedContext } from "./context/ManySelectedContext.ts";
import { CanvasMiniMap } from "./components/CanvasMiniMap.tsx";
import { nodeTypes } from "./nodes";
import { edgeTypes } from "./edges";
import { DetourEdges } from "./edges/DetourEdges.tsx";
import { nodeColor, type ItemEdgeData } from "./types.ts";
import RecipeModal from "./components/modals/RecipeModal.tsx";

import { useNodeEdgeHandlers } from "./hooks/useNodeEdgeHandlers.ts";
import { useSelectionControls } from "./hooks/useSelectionControls.ts";
import { useSharedSelection } from "./hooks/useSharedSelection.ts";
import { createPresence } from "./utils/presence.ts";
import { ConnectedUsers } from "./components/ConnectedUsers.tsx";
import { useConnectionValidation } from "./hooks/useConnectionValidation.ts";
import { useFactorySync } from "./hooks/useFactorySync.ts";
import { useSloopReset } from "./hooks/useSloopReset.ts";
import { useYjsSync } from "./hooks/useYjsSync.ts";
import { useNodeModal } from "./hooks/modals/useNodeModal.ts";
import type { Edge, EdgeChange, Node, NodeChange } from "@xyflow/react";
import {OverviewSidePanel} from "./components/panels/OverviewSidePanel.tsx";
import { Toast } from "react-bootstrap";
import {useSloopModal} from "./hooks/modals/useSloopModal.ts";
import {SloopModal} from "./components/modals/SloopModal.tsx";
import {useClientSettings} from "../hooks/useClientSettings.ts";
import {clampSnapSize} from "../utils/throughputUtil.ts";
import {isModalOpen} from "../utils/keyboardUtil.ts";
import {fitViewOptions, minZoomFor} from "./utils/viewport.ts";
import { Trash } from "react-bootstrap-icons";

// Static constants to prevent recreation on every render
const reactFlowStyle = { outline: "none" };
// Only the button itself, the rest of the strip along the edge belongs to the canvas
const panelStyle = { placeContent: "center" as const, pointerEvents: "none" as const };
const nodeOrigin: [number, number] = [0.5, 0];
const defaultEdgeOptions = { style: { strokeWidth: 1.75 } };
const deleteKeyCodes: string[] = ['Backspace', 'Delete'];
const multiSelectionKeyCodes: string[] = ['Shift', 'Control', 'Meta'];
// In pixels. Below this it is a click, above it a drag. By default a node ignores a click when the mouse moves one pixel
const CLICK_DISTANCE = 3;
const MANY_SELECTED_FROM = 25;
// From this size on, only elements inside the view are rendered. Smaller charts are fast enough without it,
// and then panning doesn't have to mount anything
const RENDER_VISIBLE_ONLY_FROM = 150;
const chartEditorContainerStyle = {
    width: "100%",
    height: "100dvh",
    maxHeight: "100dvh",
    overflow: "hidden",
    overscrollBehavior: "none" as const,
};

// React Flow only checks the focused element, and after removing a focused button in a window nothing has focus
const canDelete = async () => !isModalOpen();

function countSelected(elements: { selected?: boolean }[]): number {
    return elements.reduce((count, element) => element.selected ? count + 1 : count, 0);
}

interface ChartEditorProps {
    projectId: string;
}

function ChartEditorInner({ projectId }: ChartEditorProps) {
    const auth = useAuth0Context();
    const ydocRef = useRef<Y.Doc | null>(null);

    // Must stay the same function: useYjsSync reconnects with an empty document when it changes,
    // and the auth object is replaced every time the login is refreshed
    const authRef = useRef(auth);
    useEffect(() => {
        authRef.current = auth;
    }, [auth]);
    const getAccessToken = useCallback(async () => {
        return authRef.current?.getAccessTokenSilently() ?? null;
    }, []);

    const {clientSettings} = useClientSettings();

    const [nodes, setNodes, onNodesChange] = useNodesState<Node>([]);
    const [edges, setEdges, onEdgesChange] = useEdgesState<Edge>([]);
    const [presence] = useState(createPresence);
    const yjsContext = useMemo(() => ({ ydocRef, setNodes, setEdges, presence }), [setNodes, setEdges, presence]);
    useSharedSelection(nodes, presence);

    // Add node modal stuff (spawn, auto-connect logic, etc.)
    const { show, requiredInput, requiredOutput, onDropOnCanvas, onCanvasDoubleClick, onModalSubmit } =
        useNodeModal(ydocRef, setNodes, setEdges);

    // Add sloop modal
    const { show: showSloop, details: sloopDetails, onModalSubmit: onSloopModalSubmit } = useSloopModal();

    // Handles node and edge changes + sends them to the doc
    const { onNodesChangeInternal, onNodeDragStart, pendingPositions, flushNudges, onEdgesChangeInternal, onConnect, onConnectStart, onConnectEnd } =
        useNodeEdgeHandlers(ydocRef, onDropOnCanvas, setNodes, setEdges, onNodesChange, onEdgesChange);

    const { onNodeClick, onClickCapture, onPointerDownCapture } = useSelectionControls(onNodesChangeInternal);
    const manySelected = countSelected(nodes) >= MANY_SELECTED_FROM || countSelected(edges) >= MANY_SELECTED_FROM;

    // Calculates stuff that can be inferred from edge and node states
    // (e.g. building count and overused outputs)
    // Pushes it into node data for easy access by nodes so not every node has to calculate it all over again which is laggy as hell
    // So anything that can be derived from just the graph structure and edge throughput should go in this hook to minimize expensive calculations and re-renders in nodes
    const lastChangeWasRemote = useRef(false);
    const resetSloops = useSloopReset(ydocRef, setNodes, lastChangeWasRemote);
    useFactorySync(edges as Edge<ItemEdgeData>[], nodes, setNodes, resetSloops);

    // Sync document using Yjs
    const {connected} = useYjsSync({ projectId, getAccessToken, setNodes, setEdges, ydocRef, pendingPositions, flushNudges, lastChangeWasRemote, presence });

    // Connection validation
    const { isValidConnection } = useConnectionValidation();

    const onlyRenderVisible = nodes.length >= RENDER_VISIBLE_ONLY_FROM;

    // Memoize snap grid to prevent array recreation
    const snapGrid = useMemo(
        () => [clampSnapSize(clientSettings.snapSize), clampSnapSize(clientSettings.snapSize)] as [number, number],
        [clientSettings.snapSize]
    );

    // Memoize node color function for MiniMap
    const nodeColorMemo = useMemo(
        () => clientSettings.minimapColors ? nodeColor : undefined,
        [clientSettings.minimapColors]
    );

    const handleDeleteControlClick = useCallback(() => {
        const removeNodeChanges: NodeChange[] = [];
        const removeEdgeChanges: EdgeChange[] = [];

        const deletedNodeIds = new Set<string>();

        for (const node of nodes) {
            if (node.selected) {
                removeNodeChanges.push({
                    type: "remove",
                    id: node.id
                });
                deletedNodeIds.add(node.id);
            }
        }

        for (const edge of edges) {
            if (edge.selected || deletedNodeIds.has(edge.source) || deletedNodeIds.has(edge.target)) { // Also remove incident edges
                removeEdgeChanges.push({
                    type: "remove",
                    id: edge.id
                });
            }
        }

        onEdgesChangeInternal(removeEdgeChanges);
        onNodesChangeInternal(removeNodeChanges);
    }, [edges, nodes, onEdgesChangeInternal, onNodesChangeInternal]);

    return (
        <YjsContext.Provider value={yjsContext}>
        <ManySelectedContext.Provider value={manySelected}>
            <div style={chartEditorContainerStyle}>
                <ReactFlow
                    style={reactFlowStyle}
                    tabIndex={-1}
                    nodes={nodes}
                    edges={edges}
                    nodeTypes={nodeTypes}
                    edgeTypes={edgeTypes}
                    defaultEdgeOptions={defaultEdgeOptions}
                    onNodesChange={onNodesChangeInternal}
                    onNodeDragStart={onNodeDragStart}
                    onNodeClick={onNodeClick}
                    nodeClickDistance={CLICK_DISTANCE}
                    nodeDragThreshold={CLICK_DISTANCE}
                    onClickCapture={onClickCapture}
                    onPointerDownCapture={onPointerDownCapture}
                    onBeforeDelete={canDelete}
                    onEdgesChange={onEdgesChangeInternal}
                    onConnect={onConnect}
                    onConnectStart={onConnectStart}
                    onConnectEnd={onConnectEnd}
                    isValidConnection={isValidConnection}
                    onDoubleClickCapture={onCanvasDoubleClick}
                    zoomOnDoubleClick={false}
                    nodeOrigin={nodeOrigin}
                    minZoom={minZoomFor(nodes.length)}
                    connectionRadius={30}
                    deleteKeyCode={deleteKeyCodes}
                    multiSelectionKeyCode={multiSelectionKeyCodes}
                    fitView
                    fitViewOptions={fitViewOptions}
                    onlyRenderVisibleElements={onlyRenderVisible}
                    snapToGrid={clientSettings.snappingEnabled}
                    snapGrid={snapGrid}
                >
                    {onlyRenderVisible && <DetourEdges edges={edges as Edge<ItemEdgeData>[]}/>}
                    <Background variant={BackgroundVariant.Cross} className="bg" color="#413D46" gap={40} />
                    {clientSettings.minimapEnabled && <CanvasMiniMap className="bg-body" nodeColor={nodeColorMemo} />}
                    <ConnectedUsers presence={presence} besideMinimap={clientSettings.minimapEnabled}/>
                    <Panel position={"top-left"} className={"h-100"} style={panelStyle}>
                        <OverviewSidePanel projectId={projectId}/>
                    </Panel>
                    <Panel position={"bottom-right"} className="mb-4">
                        <button
                            type="button"
                            className="btn btn-danger m-0 p-2"
                            aria-label="Delete selected items"
                            title="Delete selected items"
                            onClick={handleDeleteControlClick}
                        >
                            <Trash size={24}/>
                        </button>
                    </Panel>
                </ReactFlow>

                <div className="experimental-ribbon no-drag">
                    Experimental
                </div>
                
                <div className="position-fixed top-0 end-0 p-3 z-1">
                    <Toast show={!connected} className="delayed-appear">
                        <Toast.Header closeButton={false}>
                            <strong className={"text-warning me-auto"}>Warning</strong>
                        </Toast.Header>
                        <Toast.Body>
                            Connection to server lost, please refresh the page!
                            Any changes made without a connection will be lost.
                        </Toast.Body>
                    </Toast>
                </div>
                
                <RecipeModal
                    key={`${show}-${requiredOutput}`}
                    show={show}
                    onModalSubmit={onModalSubmit}
                    RequiredInput={requiredInput}
                    RequiredOutput={requiredOutput}
                />
                {/* Only mounted while open, it re-renders on every node change */}
                {showSloop && sloopDetails && (
                    <SloopModal
                        key={sloopDetails.nodeId}
                        show
                        nodeId={sloopDetails.nodeId}
                        onModalClose={onSloopModalSubmit}
                    />
                )}
            </div>
        </ManySelectedContext.Provider>
        </YjsContext.Provider>
    );
}

export default function ChartEditor(props: ChartEditorProps) {
    return (
        <ChartEditorInner {...props} />
    );
}