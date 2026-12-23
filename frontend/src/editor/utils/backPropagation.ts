import { type Edge, type Node } from "@xyflow/react";
import { getRecipe, type Recipe } from "ficlib";
import { groupEdgesBy, sloopFactors } from "./factoryCalc";
import { getItemIndexFromHandleId } from "./idUtils";
import {
    type AppNode,
    type ItemEdgeData,
    type RecipeNodeType,
    type SloopData,
} from "../types";

type GraphPatchSet = {
    edgePatches: Record<string, Partial<ItemEdgeData>>;
    nodePatches: Record<string, Record<string, unknown>>;
};

type AllocationTarget = {
    edgeId: string;
    currentThroughput: number;
};

type MutableGraph = {
    nodesById: Map<string, AppNode>;
    incomingByNode: Map<string, Edge<ItemEdgeData>[]>;
    outgoingByNode: Map<string, Edge<ItemEdgeData>[]>;
    originalThroughputs: Map<string, number>;
    edgeThroughputs: Map<string, number>;
    nodePatches: Record<string, Record<string, unknown>>;
    edgePatches: Record<string, Partial<ItemEdgeData>>;
};

const NO_EDGES: Edge<ItemEdgeData>[] = [];

function sumEdgeThroughput(graph: MutableGraph, edges: Edge<ItemEdgeData>[]): number {
    return edges.reduce((sum, edge) => sum + (graph.edgeThroughputs.get(edge.id) ?? 0), 0);
}

function distributeTotal(
    targets: AllocationTarget[],
    total: number,
): Map<string, number> {
    const nextValues = new Map<string, number>();

    if (targets.length === 0) return nextValues;
    if (total <= 0) {
        for (const target of targets) nextValues.set(target.edgeId, 0);
        return nextValues;
    }

    const currentTotal = targets.reduce((sum, target) => sum + target.currentThroughput, 0);

    if (currentTotal <= 0) {
        const evenShare = total / targets.length;
        for (const target of targets) nextValues.set(target.edgeId, evenShare);
        return nextValues;
    }

    for (const target of targets) {
        nextValues.set(target.edgeId, total * (target.currentThroughput / currentTotal));
    }

    return nextValues;
}

function distributeOverEdges(graph: MutableGraph, edges: Edge<ItemEdgeData>[], total: number) {
    const distribution = distributeTotal(
        edges.map((edge) => ({
            edgeId: edge.id,
            currentThroughput: graph.originalThroughputs.get(edge.id) ?? 0,
        })),
        total,
    );
    for (const [edgeId, throughput] of distribution) setEdgeThroughput(graph, edgeId, throughput);
}

function setEdgeThroughput(graph: MutableGraph, edgeId: string, throughput: number) {
    graph.edgeThroughputs.set(edgeId, throughput);
    graph.edgePatches[edgeId] = { ...(graph.edgePatches[edgeId] ?? {}), throughput };
}

/**
 * All nodes that feed `startId`, ordered so that a node comes after every node it delivers to (loops excepted).
 * By the time a node is handled its total demand is known, so each node only has to be handled once.
 * Following every path separately instead doubles the work at each split that merges again.
 */
function getUpstreamOrder(graph: MutableGraph, startId: string): string[] {
    const visited = new Set([startId]);
    const postOrder: string[] = [];
    const stack = [{ nodeId: startId, next: 0 }];

    while (stack.length > 0) {
        const top = stack[stack.length - 1];
        const incoming = graph.incomingByNode.get(top.nodeId) ?? NO_EDGES;

        if (top.next >= incoming.length) {
            postOrder.push(top.nodeId);
            stack.pop();
            continue;
        }

        const { source } = incoming[top.next++];
        if (visited.has(source)) continue;
        visited.add(source);
        stack.push({ nodeId: source, next: 0 });
    }

    return postOrder.reverse();
}

/**
 * How much a recipe node has to take in to deliver `outputFactor`. Somersloops give a fixed amount extra, so this does
 * not scale along. When less is needed than the buildings with Somersloops make, those are clocked down to what is
 * needed. Otherwise the setup would no longer fit and be removed, and the node would deliver too little.
 */
function inputForOutput(node: RecipeNodeType, recipe: Recipe, outputFactor: number): { inputFactor: number; sloopData?: SloopData[] } {
    if (outputFactor <= 0) return { inputFactor: 0 };

    const sloops = sloopFactors(recipe, node.data.sloopData);
    if (outputFactor >= sloops.outputFactor - 1e-9)
        return { inputFactor: outputFactor - (sloops.outputFactor - sloops.inputFactor) };

    const scale = outputFactor / sloops.outputFactor;
    return {
        inputFactor: sloops.inputFactor * scale,
        sloopData: node.data.sloopData?.map(d => ({ ...d, overclockPercentage: d.overclockPercentage * scale })),
    };
}

/**
 * Scales one recipe node to the demand on its outputs and passes the resulting demand on to its inputs.
 * `demanded` holds the edges whose throughput was set by the node they deliver to.
 */
function updateRecipeNode(graph: MutableGraph, node: RecipeNodeType, demanded: Set<string>, handled: Set<string>): boolean {
    const recipe = getRecipe(node.data.recipeClassName);
    if (!recipe) return false;

    const incomingEdges = graph.incomingByNode.get(node.id) ?? NO_EDGES;
    const outgoingEdges = graph.outgoingByNode.get(node.id) ?? NO_EDGES;
    const craftsPerMinute = 60 / recipe.duration;

    const demandedHandles = new Set<string>();
    let desiredOutputFactor = 0;
    for (const { id, sourceHandle } of outgoingEdges) {
        if (!demanded.has(id) || !sourceHandle || demandedHandles.has(sourceHandle)) continue;
        demandedHandles.add(sourceHandle);

        const output = recipe.output[getItemIndexFromHandleId(sourceHandle)];
        if (!output) return false;

        const total = sumEdgeThroughput(graph, outgoingEdges.filter((edge) => edge.sourceHandle === sourceHandle));
        // When several outputs are in demand, run fast enough for all of them
        desiredOutputFactor = Math.max(desiredOutputFactor, total / (output.amount * craftsPerMinute));
    }
    if (demandedHandles.size === 0) return true;

    // Byproducts scale along
    recipe.output.forEach((output, index) => {
        const handleId = `${node.id}-output-handle-${index}`;
        if (demandedHandles.has(handleId)) return;
        const handleEdges = outgoingEdges.filter((edge) => edge.sourceHandle === handleId);
        distributeOverEdges(graph, handleEdges, output.amount * craftsPerMinute * desiredOutputFactor);
    });

    const { inputFactor, sloopData } = inputForOutput(node, recipe, desiredOutputFactor);
    if (sloopData) graph.nodePatches[node.id] = { sloopData };

    recipe.input.forEach((input, index) => {
        const handleId = `${node.id}-input-handle-${index}`;
        const handleEdges = incomingEdges.filter((edge) => edge.targetHandle === handleId);
        const total = input.amount * craftsPerMinute * inputFactor;

        // In a loop, a byproduct can come back from a node that was already handled. That amount is what it is,
        // the other edges have to deliver the rest
        const looped = handleEdges.filter((edge) => handled.has(edge.source) && edge.id in graph.edgePatches);
        const adjustable = looped.length < handleEdges.length
            ? handleEdges.filter((edge) => !looped.includes(edge))
            : handleEdges;
        const fixedTotal = adjustable === handleEdges ? 0 : sumEdgeThroughput(graph, looped);

        distributeOverEdges(graph, adjustable, Math.max(0, total - fixedTotal));
        for (const edge of adjustable) demanded.add(edge.id);
    });

    return true;
}

/**
 * Calculates what has to change upstream to deliver `desiredThroughput` on an edge.
 * Returns null when that is not possible, for example because of an unknown recipe.
 */
export function buildBackPropagationPatch(
    nodes: Node[],
    edges: Edge<ItemEdgeData>[],
    edgeId: string,
    desiredThroughput: number,
): GraphPatchSet | null {
    const editedEdge = edges.find((edge) => edge.id === edgeId);
    if (!editedEdge) return null;

    const throughputs = edges.map((edge) => [edge.id, edge.data?.throughput ?? 0] as const);
    const graph: MutableGraph = {
        nodesById: new Map(nodes.map((node) => [node.id, node as AppNode])),
        incomingByNode: groupEdgesBy(edges, "target"),
        outgoingByNode: groupEdgesBy(edges, "source"),
        originalThroughputs: new Map(throughputs),
        edgeThroughputs: new Map(throughputs),
        nodePatches: {},
        edgePatches: {},
    };

    setEdgeThroughput(graph, edgeId, desiredThroughput);
    const demanded = new Set([edgeId]);
    const handled = new Set<string>();

    for (const nodeId of getUpstreamOrder(graph, editedEdge.source)) {
        const node = graph.nodesById.get(nodeId);
        const outgoingEdges = graph.outgoingByNode.get(nodeId) ?? NO_EDGES;

        // Feeds a node through a handle that does not exist, nothing to do
        if (!outgoingEdges.some((edge) => demanded.has(edge.id))) continue;

        handled.add(nodeId);

        if (node?.type === "item-spawner-node") {
            graph.nodePatches[nodeId] = { outputAmount: sumEdgeThroughput(graph, outgoingEdges) };
        } else if (node?.type !== "recipe-node" || !updateRecipeNode(graph, node, demanded, handled)) {
            return null;
        }
    }

    return {
        edgePatches: graph.edgePatches,
        nodePatches: graph.nodePatches,
    };
}