import { describe, expect, it } from "vitest";
import { getHubUrl } from "../../editor/utils/projectConnection";

describe("getHubUrl", () => {
    it("changes ws into http and wss into https", () => {
        expect(getHubUrl("ws://localhost:2053", "abc")).toBe("http://localhost:2053/hubs/project?projectId=abc");
        expect(getHubUrl("wss://api.example.com", "abc")).toBe("https://api.example.com/hubs/project?projectId=abc");
    });

    it("accepts http and a slash at the end", () => {
        expect(getHubUrl("https://api.example.com/", "abc")).toBe("https://api.example.com/hubs/project?projectId=abc");
    });
});
