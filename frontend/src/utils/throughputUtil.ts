import { type Item, getItem } from "ficlib";

export function isItemSolid(item: Item) {
    return item.form === "RF_SOLID";
}

export function isClassSolid(className: string) {
    const item = getItem(className);
    
    if (!item)
        throw new Error("Could not find class");
    
    return isItemSolid(item);
}

/** Units per displayed unit: fluids are stored in mL and displayed in m³ */
export function displayDivisor(className: string): number {
    return isClassSolid(className) ? 1 : 1000;
}

/** Parses text typed into a number input. Empty means 0, returns null when it is not a usable amount. */
export function parseNumberDraft(text: string): number | null {
    if (text.trim() === "") return 0;
    const value = Number(text);
    return Number.isFinite(value) && value >= 0 ? value : null;
}

export const MIN_SNAP_SIZE = 1;
export const MAX_SNAP_SIZE = 100;
export const DEFAULT_SNAP_SIZE = 20;

/** A snap size of 0 or NaN turns node positions into NaN, after which the server drops those nodes. */
export function clampSnapSize(value: unknown): number {
    if (typeof value !== "number" || !Number.isFinite(value)) return DEFAULT_SNAP_SIZE;
    return Math.max(MIN_SNAP_SIZE, Math.min(MAX_SNAP_SIZE, Math.round(value)));
}

export function roundTo4Decimals(value: number): number {
    return Math.round((value + Number.EPSILON) * 10000) / 10000;
}

export function roundTo3Decimals(value: number): number {
    return Math.round((value + Number.EPSILON) * 1000) / 1000;
}

export function cleanThroughputToDisplay(className: string, throughput: number): number {
    if (isClassSolid(className)) {
        return roundTo3Decimals(throughput);
    } else {
        return roundTo3Decimals(throughput / 1000);
    }
}

export function throughputToDisplay(className: string, throughput: number){
    if (isClassSolid(className)) {
        return roundTo3Decimals(throughput).toString();
    } else {
        return `${roundTo3Decimals(throughput / 1000)} m³`;
    }
}