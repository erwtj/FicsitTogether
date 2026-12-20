import { describe, it, expect } from "vitest";
import { getRecipe } from "ficlib";
import { isSloopDataInvalid } from "../../../editor/utils/factoryCalc";

const recipe = getRecipe("Recipe_IngotIron_C")!; // Smelter, 1 somersloop
const sloopData = [{ sloopAmount: 1, overclockPercentage: 250 }];

describe("isSloopDataInvalid", () => {
    it("compares plain overclock with the input", () => {
        expect(isSloopDataInvalid(recipe, sloopData, { inputFactor: 2.5, outputFactor: 0 })).toBe(false);
        expect(isSloopDataInvalid(recipe, sloopData, { inputFactor: 2.4, outputFactor: 0 })).toBe(true);
    });

    it("compares effective overclock with the output", () => {
        expect(isSloopDataInvalid(recipe, sloopData, { inputFactor: 0, outputFactor: 5 })).toBe(false);
        expect(isSloopDataInvalid(recipe, sloopData, { inputFactor: 0, outputFactor: 4.9 })).toBe(true);
    });

    it("accepts any setup on an unconnected node", () => {
        expect(isSloopDataInvalid(recipe, sloopData, { inputFactor: 0, outputFactor: 0 })).toBe(false);
    });
});
