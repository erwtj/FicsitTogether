import { type Edge } from "@xyflow/react";
import { type Recipe, getBuilding } from "ficlib";
import {type NodeFactor, type ItemEdgeData, type SloopData} from "../types";
import {getItemIndexFromHandleId} from "./idUtils.ts";
import {roundTo4Decimals} from "../../utils/throughputUtil.ts";

// ─── Slooping Calculations ─────────────────────────────────────────────────────────────
/**
 * What the buildings with Somersloops do together, as factors: how much they take in and how much they deliver.
 * The difference is a fixed bonus, it does not grow with the rest of the node.
 */
export function sloopFactors(recipe: Recipe, sloopData: SloopData[] = []): NodeFactor {
    const somersloopsNeeded = getBuilding(recipe.producedIn)?.somersloopsNeeded ?? 1;
    return {
        inputFactor: sloopData.reduce((sum, d) => sum + d.overclockPercentage, 0) / 100,
        outputFactor: sloopData.reduce((sum, d) => sum + (1 + d.sloopAmount / somersloopsNeeded) * d.overclockPercentage, 0) / 100,
    };
}

function inputBasedSloopingFactor(
    recipe: Recipe,
    sloopData: SloopData[],
    incomingEdges: Edge<ItemEdgeData>[],
): NodeFactor {
    const { inputFactor } = inputBasedFactor(recipe, incomingEdges);
    if (inputFactor <= 0) return { inputFactor: 0, outputFactor: 0 };

    const sloops = sloopFactors(recipe, sloopData);
    return { inputFactor, outputFactor: inputFactor + (sloops.outputFactor - sloops.inputFactor) };
}

function outputBasedSloopingFactor(
    recipe: Recipe,
    sloopData: SloopData[],
    outgoingEdges: Edge<ItemEdgeData>[],
): NodeFactor {
    const { outputFactor } = outputBasedFactor(recipe, outgoingEdges);
    const sloops = sloopFactors(recipe, sloopData);
    const inputFactor = outputFactor - (sloops.outputFactor - sloops.inputFactor);
    if (inputFactor < 0) return { inputFactor: 0, outputFactor: 0 };

    return { inputFactor, outputFactor };
}

function emptySloopingFactor(
    recipe: Recipe,
    sloopData: SloopData[]
): NodeFactor {
    const { inputFactor, outputFactor } = sloopFactors(recipe, sloopData);
    return { inputFactor: inputFactor || 1, outputFactor: outputFactor || 1 };
}

// ─── Main export ─────────────────────────────────────────────────────────────
/**
 * Compute the inputFactor / outputFactor for a recipe node given the current
 * edge throughputs.  This is a pure function so it can be called in a selector
 * or memoised however you like.
 *
 * Handle ids are expected to follow the pattern:  `<nodeId>-input-handle-<index>`
 * and `<nodeId>-output-handle-<index>` as produced by RecipeNode.
 */
export function computeNodeFactor(
    recipe: Recipe,
    sloopData: SloopData[] | undefined,
    incomingEdges: Edge<ItemEdgeData>[],
    outgoingEdges: Edge<ItemEdgeData>[],
    isRawFactor = false,
): NodeFactor {

    // ── Sloop-driven: calculate the factor based in slooping settings ──
    if (sloopData && sloopData.length > 0 && !isRawFactor) {
        if (incomingEdges.length > 0) return inputBasedSloopingFactor(recipe, sloopData, incomingEdges);
        if (outgoingEdges.length > 0) return outputBasedSloopingFactor(recipe, sloopData, outgoingEdges);
        return emptySloopingFactor(recipe, sloopData);
    }

    // ── Input-driven: group incoming throughput by target handle ──
    if (incomingEdges.length > 0) return inputBasedFactor(recipe, incomingEdges, isRawFactor);

    // ── Output-driven: infer factor from outgoing edge throughputs ──
    if (outgoingEdges.length > 0) return outputBasedFactor(recipe, outgoingEdges, isRawFactor);

    // ── No edges and no slooping, so we assume a factor of 1 (or 0 for raw factor) ──
    return { inputFactor: !isRawFactor ? 1 : 0, outputFactor: !isRawFactor ? 1 : 0 }
}

/** True when the Somersloop setup covers more than the node actually handles, given its raw factor. */
export function isSloopDataInvalid(recipe: Recipe, sloopData: SloopData[], rawFactor: NodeFactor): boolean {
    const exceeds = (total: number, factor: number) =>
        roundTo4Decimals(total) - roundTo4Decimals(factor * 100) > 0.000099;

    if (rawFactor.inputFactor !== 0) {
        const total = sloopData.reduce((sum, d) => sum + d.overclockPercentage, 0);
        return exceeds(total, rawFactor.inputFactor);
    }

    if (rawFactor.outputFactor !== 0) {
        const somersloopsNeeded = getBuilding(recipe.producedIn)?.somersloopsNeeded ?? 1;
        const total = sloopData.reduce((sum, d) => sum + (1 + d.sloopAmount / somersloopsNeeded) * d.overclockPercentage, 0);
        return exceeds(total, rawFactor.outputFactor);
    }

    return false;
}

/**Input based Factor **/
function inputBasedFactor(recipe: Recipe, incomingEdges: Edge<ItemEdgeData>[], isRawFactor = false): NodeFactor {
    const craftsPerMinute = 60 / recipe.duration;
    const byHandle = new Map<string, number>();
    for (const edge of incomingEdges) {
        const h = edge.targetHandle ?? "";
        byHandle.set(h, (byHandle.get(h) ?? 0) + (edge.data?.throughput ?? 0));
    }

    let lowestFactor = Infinity;
    byHandle.forEach((throughput, handleId) => {
        const idx = getItemIndexFromHandleId(handleId);
        const inputItem = recipe.input[idx];
        if (!inputItem) return;
        const required = inputItem.amount * craftsPerMinute;
        if (required > 0) lowestFactor = Math.min(lowestFactor, throughput / required);
    });

    if (!isFinite(lowestFactor)) lowestFactor = 0;

    return { inputFactor: lowestFactor, outputFactor: !isRawFactor ? lowestFactor : 0 };
}

/**Output based Factor **/
function outputBasedFactor(recipe: Recipe, outgoingEdges: Edge<ItemEdgeData>[], isRawFactor = false): NodeFactor {
    const craftsPerMinute = 60 / recipe.duration;
    const byHandle = new Map<string, number>();
    for (const edge of outgoingEdges) {
        const h = edge.sourceHandle ?? "";
        const idx = getItemIndexFromHandleId(h);
        const outputItem = recipe.output[idx];
        if (!outputItem) continue;
        const rateAtOne = outputItem.amount * craftsPerMinute;
        const factor = rateAtOne > 0 ? (edge.data?.throughput ?? 0) / rateAtOne : 0;
        byHandle.set(h, (byHandle.get(h) ?? 0) + factor);
    }

    let highestFactor: number | undefined = undefined;
    byHandle.forEach((throughput) => {
        if (throughput > (highestFactor ?? 0)) highestFactor = throughput;
    })
    highestFactor = highestFactor ?? 1;

    return {inputFactor: !isRawFactor ? highestFactor : 0, outputFactor: highestFactor};
}


/** Edges per node, by the node at their source or target end. Use this instead of filtering all edges for every node. */
export function groupEdgesBy(edges: Edge<ItemEdgeData>[], end: "source" | "target"): Map<string, Edge<ItemEdgeData>[]> {
    const groups = new Map<string, Edge<ItemEdgeData>[]>();
    for (const edge of edges) {
        const group = groups.get(edge[end]);
        if (group) group.push(edge);
        else groups.set(edge[end], [edge]);
    }
    return groups;
}

/** Total throughput consumed from `handleId` across `edges`. */
export function totalThroughputForHandle(
    edges: Edge<ItemEdgeData>[],
    handleId: string,
    direction: "source" | "target",
): number {
    return edges
        .filter(e => (direction === "source" ? e.sourceHandle : e.targetHandle) === handleId)
        .reduce((sum, e) => sum + (e.data?.throughput ?? 0), 0);
}