import { createContext, useContext } from "react";
import * as Y from "yjs";
import { type Edge, type Node } from "@xyflow/react";
import type { Presence } from "../utils/presence";

export type YjsContextValue = {
    ydocRef: React.RefObject<Y.Doc | null>;
    /**
     * Use these and not setNodes / setEdges of useReactFlow. Those work on React Flow's own copy, which is one render
     * behind: if an update from someone else arrives in between, it would be overwritten with the old state on this
     * screen only.
     */
    setNodes: React.Dispatch<React.SetStateAction<Node[]>>;
    setEdges: React.Dispatch<React.SetStateAction<Edge[]>>;
    presence: Presence;
};

/**
 * Provides the shared Y.Doc ref and the React Flow state setters to all node and edge components.
 */
export const YjsContext = createContext<YjsContextValue | null>(null);

export function useYjsContext(): YjsContextValue {
    const ctx = useContext(YjsContext);
    if (!ctx) throw new Error("useYjsContext must be used inside <YjsContext.Provider>");
    return ctx;
}