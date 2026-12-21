// Makes yjs-messages.json, with messages from the real Yjs like the editor sends them. Run it from the root of the repository:
//   node backend/tests/FicsitTogether.UnitTests/Collaboration/make-yjs-messages.mjs
import { writeFileSync } from "node:fs";
import * as Y from "yjs";
import { Awareness, encodeAwarenessUpdate } from "y-protocols/awareness";

const base64 = (bytes) => Buffer.from(bytes).toString("base64");
const id = (type, number) => `${type}-${String(number).padStart(32, "0")}`;

const doc = new Y.Doc();
doc.clientID = 1111;
const updates = [];
doc.on("update", (update) => updates.push(base64(update)));

const nodes = doc.getMap("nodes");
nodes.set(id("node", 1), {
    id: id("node", 1), type: "recipe-node", position: { x: 1.5, y: -20 }, width: 200, height: 100,
    data: { recipeClassName: "Recipe_IronPlate_C", sloopData: undefined },
});
nodes.set(id("node", 2), {
    id: id("node", 2), type: "end-node", position: { x: 3_000_000_000, y: 0 }, width: 200, height: 100,
    data: { itemClassName: "Desc_IronPlate_C", sinkOutput: true },
});
doc.getMap("edges").set(id("edge", 1), {
    id: id("edge", 1), type: "item-edge", source: id("node", 1), target: id("node", 2),
    sourceHandle: `${id("node", 1)}-output-handle-0`, targetHandle: `${id("node", 2)}-input-handle-0`,
    data: { throughput: 12_345_678_901, movablePoints: [{ id: "p", t: 0.5, dx: 1, dy: 2 }] },
});
doc.getMap("metadata").set("name", "Zoë 🏭");
nodes.delete(id("node", 2));

const awareness = new Awareness(doc);
awareness.setLocalState({ user: { id: "x", username: "Someone else" }, color: "red", selectedNodes: [id("node", 1), "nonsense"] });
const awarenessUpdate = base64(encodeAwarenessUpdate(awareness, [doc.clientID]));
awareness.destroy();

const [addRecipe, addSink, addEdge, setName, deleteSink] = updates;
writeFileSync(new URL("yjs-messages.json", import.meta.url), JSON.stringify({
    addRecipe, addSink, addEdge, setName, deleteSink,
    everything: base64(Y.encodeStateAsUpdate(doc)),
    stateVector: base64(Y.encodeStateVector(doc)),
    awareness: awarenessUpdate,
}, null, 2) + "\n");
