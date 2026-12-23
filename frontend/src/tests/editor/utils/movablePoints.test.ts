import { describe, expect, it } from "vitest";
import type { MovablePoint } from "../../../editor/types";
import { nextPointId, removePoint } from "../../../editor/utils/movablePoints";

const point = (id: string): MovablePoint => ({ id, t: 0.5, dx: 0, dy: 0 });
const ids = (points: MovablePoint[]) => points.map(p => p.id);

describe("nextPointId", () => {
    it("gives the first point the label", () => {
        expect(nextPointId([])).toBe("label");
    });

    it("does not reuse an id after a point was removed", () => {
        expect(nextPointId([point("label")])).toBe("1");
        expect(nextPointId([point("label"), point("2")])).toBe("3");
    });
});

describe("removePoint", () => {
    it("removes one point and keeps the rest", () => {
        expect(ids(removePoint([point("1"), point("label"), point("2")], 0))).toEqual(["label", "2"]);
    });

    it("moves the label to another point when its own point is removed", () => {
        const points = [point("1"), point("label"), point("2"), point("3")];
        expect(ids(removePoint(points, 1))).toEqual(["1", "label", "3"]);
        expect(ids(points)).toEqual(["1", "label", "2", "3"]);
    });

    it("can remove the last point", () => {
        expect(removePoint([point("label")], 0)).toEqual([]);
    });
});
