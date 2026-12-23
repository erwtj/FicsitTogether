import { useCallback, useEffect } from "react";
import { useStoreApi, type NodeChange, type NodeMouseHandler } from "@xyflow/react";
import { isModalOpen, isTypingTarget } from "../../utils/keyboardUtil.ts";

const SELECTION_BOX = ".react-flow__nodesselection-rect";

/** Select all, unselect all, and the places where React Flow makes it hard to change a selection. */
export function useSelectionControls(onNodesChange: (changes: NodeChange[]) => void) {
    const store = useStoreApi();

    useEffect(() => {
        const handleKeyDown = (event: KeyboardEvent) => {
            if (isTypingTarget(event.target) || isModalOpen()) return;

            if (event.key === "Escape") {
                store.getState().resetSelectedElements();
                store.setState({ nodesSelectionActive: false });
            } else if (event.key.toLowerCase() === "a" && (event.ctrlKey || event.metaKey) && !event.shiftKey && !event.altKey) {
                event.preventDefault();
                const { nodes } = store.getState();
                onNodesChange(nodes
                    .filter(node => !node.selected)
                    .map(node => ({ type: "select" as const, id: node.id, selected: true })));
                // Show the box around the selection. It takes the focus when it appears, which makes the arrow keys
                // work, but only if the nodes are selected by then
                store.setState({ nodesSelectionActive: false });
                setTimeout(() => store.setState({ nodesSelectionActive: nodes.length > 0 }));
            }
        };

        // Capture: Escape also closes a window, and after that it no longer counts as open
        window.addEventListener("keydown", handleKeyDown, true);
        return () => window.removeEventListener("keydown", handleKeyDown, true);
    }, [onNodesChange, store]);

    // React Flow ignores a click on a node that is already selected, so there was no way to go from a group to one node
    const onNodeClick = useCallback<NodeMouseHandler>((_, node) => {
        const { multiSelectionActive, addSelectedNodes } = store.getState();
        if (!multiSelectionActive) addSelectedNodes([node.id]);
    }, [store]);

    // The box around a selection covers everything inside it. It is only useful for dragging, so pass clicks on
    const onClickCapture = useCallback((event: React.MouseEvent) => {
        if (!(event.target instanceof Element) || !event.target.matches(SELECTION_BOX)) return;
        event.stopPropagation();

        const { clientX, clientY } = event;
        const below = document.elementsFromPoint(clientX, clientY).find(element => !element.matches(SELECTION_BOX));
        store.setState({ nodesSelectionActive: false });
        // A dispatched click doesn't move the focus, and the arrow keys only work on the node that has it
        const focusTarget = below instanceof HTMLInputElement ? below : below?.closest<HTMLElement>(".react-flow__node");
        focusTarget?.focus({ preventScroll: true });
        below?.dispatchEvent(new MouseEvent("click", { bubbles: true, cancelable: true, clientX, clientY }));
    }, [store]);

    // With Shift held, React Flow starts a box selection on top of a node. That clears the selection as soon as the
    // mouse moves one pixel, while the user wants to add the node to it
    const onPointerDownCapture = useCallback((event: React.PointerEvent) => {
        if (event.shiftKey && event.target instanceof Element && event.target.closest(".react-flow__node"))
            event.stopPropagation();
    }, []);

    return { onNodeClick, onClickCapture, onPointerDownCapture };
}
