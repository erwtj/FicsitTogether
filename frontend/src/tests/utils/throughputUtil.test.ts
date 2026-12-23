import { describe, it, expect } from "vitest";
import { clampSnapSize, displayDivisor, parseNumberDraft } from "../../utils/throughputUtil";

describe("clampSnapSize", () => {
    // 0 and NaN would turn node positions into NaN
    it.each([[0, 1], [-5, 1], [500, 100], [25, 25], [NaN, 20], [null, 20], [undefined, 20]])("%s becomes %s", (input, expected) => {
        expect(clampSnapSize(input)).toBe(expected);
    });
});

describe("parseNumberDraft", () => {
    it.each([["1.05", 1.05], ["0.05", 0.05], ["", 0], ["-3", null], ["abc", null], ["1e999", null]])("%s gives %s", (input, expected) => {
        expect(parseNumberDraft(input)).toBe(expected);
    });
});

describe("displayDivisor", () => {
    it("is 1000 for fluids and 1 for solids", () => {
        expect(displayDivisor("Desc_LiquidFuel_C")).toBe(1000);
        expect(displayDivisor("Desc_IronPlate_C")).toBe(1);
    });
});
