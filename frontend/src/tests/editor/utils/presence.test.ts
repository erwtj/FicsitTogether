import { describe, expect, it } from "vitest";
import type { AwarenessStateDTO } from "dtolib";
import { colorsByNode, listUsers } from "../../../editor/utils/presence";

const state = (name: string, color: string, selectedNodes: string[] = []): AwarenessStateDTO =>
    ({ user: { id: `id-${name}`, username: name }, color, selectedNodes });

const states = new Map([
    [30, state("anna", "blue", ["a", "b"])],
    [10, state("bob", "green", ["b"])],
    [40, state("bob", "pink", ["b", "c"])],
    [20, state("me", "orange", ["a", "c"])],
    [50, state("me", "lime")],
]);

describe("listUsers", () => {
    it("puts you first and keeps the tabs of one user together", () => {
        const users = listUsers(states, 50);
        expect(users.map(user => [user.username, user.color])).toEqual([
            ["me", "lime"], ["me", "orange"], ["anna", "blue"], ["bob", "green"], ["bob", "pink"],
        ]);
        expect(users.map(user => user.isYou)).toEqual([true, false, false, false, false]);
    });

    it("works before you have an identity", () => {
        expect(listUsers(new Map(), 1)).toEqual([]);
        expect(listUsers(new Map([[10, state("bob", "green")]]), 1)).toHaveLength(1);
    });
});

describe("colorsByNode", () => {
    it("collects the colors of others, in the same order for every node", () => {
        const colors = colorsByNode(states, 20);
        expect(colors.get("a")).toBe("blue");
        expect(colors.get("b")).toBe("green|blue|pink");
        expect(colors.get("c")).toBe("pink");
    });

    it("includes your own other tabs, but not this one", () => {
        expect(colorsByNode(states, 50).get("a")).toBe("orange|blue");
        expect(colorsByNode(new Map([[20, state("me", "orange", ["a"])]]), 20).size).toBe(0);
    });
});
