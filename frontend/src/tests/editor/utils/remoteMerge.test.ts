import { describe, it, expect } from "vitest";
import type { Edge, Node } from "@xyflow/react";
import { mergeRemoteEdges, mergeRemoteNodes } from "../../../editor/utils/remoteMerge";

const node = (id: string, extra: Partial<Node> = {}): Node => ({ id, position: { x: 0, y: 0 }, data: {}, ...extra });

describe("mergeRemoteNodes", () => {
    // Two messages about a new node can arrive before React has rendered the first one
    it("does not add the same node twice", () => {
        const changed = new Map([["a", node("a")]]);
        expect(mergeRemoteNodes(mergeRemoteNodes([], changed), changed)).toHaveLength(1);
    });

    it("takes over remote data, but keeps selection, size and computed fields", () => {
        const prev = [node("a", { selected: true, measured: { width: 10, height: 20 }, data: { amount: 1, _factor: 2 } })];
        const [merged] = mergeRemoteNodes(prev, new Map([["a", node("a", { selected: false, data: { amount: 5, _factor: 99 } })]]));
        expect(merged.data).toEqual({ amount: 5, _factor: 2 });
        expect(merged.selected).toBe(true);
        expect(merged.measured).toEqual({ width: 10, height: 20 });
    });

    it("does not move a node that is being dragged here", () => {
        const prev = [node("a", { position: { x: 50, y: 50 } })];
        const changed = new Map([["a", node("a", { data: { amount: 5 } })]]);
        expect(mergeRemoteNodes(prev, changed, new Set(["a"]))[0]).toMatchObject({ position: { x: 50, y: 50 }, data: { amount: 5 } });
        expect(mergeRemoteNodes(prev, changed)[0].position).toEqual({ x: 0, y: 0 });
    });

    it("removes deleted nodes and leaves others untouched", () => {
        const other = node("b");
        const result = mergeRemoteNodes([node("a"), other], new Map([["a", undefined]]));
        expect(result).toHaveLength(1);
        expect(result[0]).toBe(other);
    });
});

describe("mergeRemoteEdges", () => {
    it("does not change the object that is stored in the Yjs doc", () => {
        const stored: Edge = { id: "e", source: "a", target: "b" };
        const [merged] = mergeRemoteEdges([{ ...stored, selected: true }], new Map([["e", stored]]));
        expect(merged.selected).toBe(true);
        expect(stored).not.toHaveProperty("selected");
    });
});
