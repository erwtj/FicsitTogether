import type { MovablePoint } from "../types";

// The throughput field of an edge follows the point with this id
const LABEL_ID = "label";

/** The first point carries the label, the others get a number that is not in use */
export function nextPointId(points: MovablePoint[]): string {
    if (points.length === 0) return LABEL_ID;
    let number = points.length;
    while (points.some(point => point.id === `${number}`)) number++;
    return `${number}`;
}

/** Removes a point. When it carried the label, the point in the middle of the others takes it over */
export function removePoint(points: MovablePoint[], index: number): MovablePoint[] {
    const next = points.filter((_, i) => i !== index);
    if (next.length === 0 || next.some(point => point.id === LABEL_ID)) return next;

    const middle = Math.floor(next.length / 2);
    next[middle] = { ...next[middle], id: LABEL_ID };
    return next;
}
