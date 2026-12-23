import { describe, expect, it } from "vitest";
import { getAllItems } from "ficlib";
import { bestMatch, matchesSearch, searchItems } from "../../../editor/utils/itemSearch";

const allItems = getAllItems().map(item => item.className);

describe("matchesSearch", () => {
    it("matches words in any order and ignores case and punctuation", () => {
        expect(matchesSearch("Reinforced Iron Plate", "plate iron")).toBe(true);
        expect(matchesSearch("Alternate: Cast Screw", "alternate cast")).toBe(true);
        expect(matchesSearch("Crystal-Oscillator", "crystal oscillator")).toBe(true);
        expect(matchesSearch("Iron Plate", "copper plate")).toBe(false);
    });

    it("accepts plurals", () => {
        expect(matchesSearch("Screw", "screws")).toBe(true);
        expect(matchesSearch("Iron Ore", "gas")).toBe(false);
    });
});

describe("searchItems", () => {
    it("returns everything for an empty search", () => {
        expect(searchItems(allItems, "  ")).toEqual(allItems);
    });

    it("prefers item names over recipe names", () => {
        const found = searchItems(allItems, "screw");
        expect(found).toEqual(["Desc_IronScrew_C"]);
    });

    it("finds an item by the name of one of its recipes", () => {
        expect(searchItems(allItems, "cast screw")).toEqual(["Desc_IronScrew_C"]);
    });

    it("skips recipes that are filtered out", () => {
        expect(searchItems(allItems, "cast screw", () => false)).toEqual([]);
    });
});

describe("bestMatch", () => {
    it("prefers the exact name, then names that start with the search", () => {
        const found = searchItems(allItems, "iron plate");
        expect(found.length).toBeGreaterThan(1);
        expect(bestMatch(found, "iron plate")).toBe("Desc_IronPlate_C");
    });

    it("returns null when there is nothing to choose from", () => {
        expect(bestMatch([], "iron")).toBeNull();
    });
});
