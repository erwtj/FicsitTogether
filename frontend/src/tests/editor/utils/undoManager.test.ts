import { describe, expect, it } from "vitest";
import * as Y from "yjs";
import { createUndoManager } from "../../../editor/utils/undoManager";

const LOCAL = "local";

/** Two people with the same project. The person with the highest client id wins when both change the same thing */
function setup(idA: number, idB: number) {
    const a = new Y.Doc(), b = new Y.Doc();
    a.clientID = idA;
    b.clientID = idB;
    const sync = () => {
        Y.applyUpdate(b, Y.encodeStateAsUpdate(a), "remote");
        Y.applyUpdate(a, Y.encodeStateAsUpdate(b), "remote");
    };

    b.getMap("nodes").set("n", "start");
    sync();

    const undoManager = createUndoManager(a, ["nodes"], LOCAL, 0);
    const set = (doc: Y.Doc, value: string, key = "n") => doc.transact(() => doc.getMap("nodes").set(key, value), LOCAL);
    const remove = (doc: Y.Doc, key = "n") => doc.transact(() => doc.getMap("nodes").delete(key), LOCAL);
    const values = (key = "n") => {
        sync();
        return [a.getMap("nodes").get(key), b.getMap("nodes").get(key)];
    };
    return { a, b, set, remove, sync, values, undoManager };
}

describe.each([[10, 20], [20, 10]])("createUndoManager with client ids %i and %i", (idA, idB) => {
    it("keeps a node that two people changed at the same time", () => {
        const { a, b, set, values, undoManager } = setup(idA, idB);
        set(a, "by a");
        set(b, "by b");
        const [winner] = values();

        undoManager.undo();
        const expected = winner === "by a" ? "start" : "by b";
        expect(values()).toEqual([expected, expected]);

        undoManager.redo();
        expect(values()).toEqual([winner, winner]);
    });

    it("keeps the node through several undos and redos", () => {
        const { a, b, set, values, undoManager } = setup(idA, idB);
        for (let i = 0; i < 4; i++) {
            set(a, `a${i}`);
            set(b, `b${i}`);
            if (i % 2 === 0) values();
        }
        values();
        for (const step of ["undo", "undo", "redo", "undo", "undo", "undo", "undo", "redo", "redo", "redo"] as const) {
            undoManager[step]();
            const [valueA, valueB] = values();
            expect(valueA).toBeDefined();
            expect(valueB).toBe(valueA);
        }
    });

    it("does not undo a later change of someone else", () => {
        const { a, b, set, values, sync, undoManager } = setup(idA, idB);
        set(a, "by a");
        sync();
        set(b, "by b");
        sync();
        undoManager.undo();
        expect(values()).toEqual(["by b", "by b"]);
    });

    it("still removes a node that was created in the undone step, every time", () => {
        const { a, set, values, undoManager } = setup(idA, idB);
        set(a, "new", "m");
        for (let i = 0; i < 3; i++) {
            undoManager.undo();
            expect(values("m")).toEqual([undefined, undefined]);
            undoManager.redo();
            expect(values("m")).toEqual(["new", "new"]);
        }
    });

    it("undoes and redoes a deletion", () => {
        const { a, remove, values, undoManager } = setup(idA, idB);
        remove(a);
        expect(values()).toEqual([undefined, undefined]);
        undoManager.undo();
        expect(values()).toEqual(["start", "start"]);
        undoManager.redo();
        expect(values()).toEqual([undefined, undefined]);
    });

    it("undoes one step at a time", () => {
        const { a, b, set, values, sync, undoManager } = setup(idA, idB);
        set(a, "first");
        sync();
        set(a, "second");
        set(b, "by b");
        sync();
        undoManager.undo();
        const [value] = values();
        expect(["first", "by b"]).toContain(value);
        expect(value).not.toBe("start");
    });
});
