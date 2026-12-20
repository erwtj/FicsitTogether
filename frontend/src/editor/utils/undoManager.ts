import * as Y from "yjs";

type StackItem = Y.UndoManager["undoStack"][number];

/**
 * Yjs' UndoManager can delete an entry that should only have been changed back. When two people change the same
 * node at the same time and the one whose change won presses undo, Yjs removes that change, but refuses to bring back
 * the old value because of the other change. No value is left, so the node disappears for everyone.
 *
 * This puts back the value that was there before the undone step. Entries that were created in that step have no such
 * value and are still removed.
 */
function restoreReplacedValue(item: Y.Item, steps: StackItem[]) {
    // Already replaced, so undoing it went fine
    if (item.deleted || item.parentSub === null) return;

    for (let previous = item.left; previous !== null; previous = previous.left) {
        const { client, clock } = previous.id;
        const values = previous.content.getContent(); // The undo manager protects these from garbage collection

        // Yjs can merge several old values into one item
        for (let i = values.length - 1; i >= 0; i--) {
            if (!steps.some(step => Y.isDeleted(step.deletions, Y.createID(client, clock + i)))) continue;

            (item.parent as Y.Map<unknown>).set(item.parentSub, values[i]);
            return;
        }
    }
}

/** Undo and redo for the changes made with `origin`. Use this instead of Yjs' UndoManager */
export function createUndoManager(doc: Y.Doc, mapNames: string[], origin: unknown, captureTimeout: number) {
    let steps: StackItem[] = [];

    const manager = new Y.UndoManager(mapNames.map(name => doc.getMap(name)), {
        trackedOrigins: new Set([origin]),
        captureTimeout,
        deleteFilter: (item) => {
            restoreReplacedValue(item, steps);
            return true;
        },
    });

    return {
        undo() {
            steps = [...manager.undoStack];
            manager.undo();
        },
        redo() {
            steps = [...manager.redoStack];
            manager.redo();
        },
        clear: () => manager.clear(),
        destroy: () => manager.destroy(),
    };
}
