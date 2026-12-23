import { useState, useEffect, useCallback } from "react";
import { useYjsContext } from "../context/YjsContext";

export type DocumentMetadata = {
    name: string;
    description: string;
    parentDirectoryId?: string;
};

// The server refuses texts with this character, because they can't be saved
const withoutNulls = (text: string) => text.replaceAll("\0", "");

/**
 * Reads and writes the "metadata" Y.Map in the shared Yjs doc.
 * Polls until the doc is ready (the ref is populated asynchronously by
 * useYjsSync), then subscribes via Y.Map.observe so updates are reactive.
 */
export function useYjsMetadata() {
    const { ydocRef } = useYjsContext();
    const [metadata, setMetadata] = useState<DocumentMetadata>({ name: "", description: "" });

    useEffect(() => {
        let unobserve: (() => void) | null = null;

        function attach(doc: import("yjs").Doc) {
            const map = doc.getMap<string>("metadata");
            const observer = () => {
                setMetadata({
                    name: map.get("name") ?? "",
                    description: map.get("description") ?? "",
                    parentDirectoryId: map.get("directoryId"),
                });
            };
            map.observe(observer);
            observer(); // read initial value
            unobserve = () => map.unobserve(observer);
        }

        // Doc may already be available (e.g. hot-reload)
        if (ydocRef.current) {
            attach(ydocRef.current);
            return () => unobserve?.();
        }

        // Otherwise poll until the doc is assigned by useYjsSync
        const interval = setInterval(() => {
            if (ydocRef.current) {
                clearInterval(interval);
                attach(ydocRef.current);
            }
        }, 50);

        return () => {
            clearInterval(interval);
            unobserve?.();
        };
    }, [ydocRef]);

    const setName = useCallback(
        (name: string) => {
            const doc = ydocRef.current;
            if (!doc) return;
            doc.getMap<string>("metadata").set("name", withoutNulls(name));
        },
        [ydocRef],
    );

    const setDescription = useCallback(
        (description: string) => {
            const doc = ydocRef.current;
            if (!doc) return;
            doc.getMap<string>("metadata").set("description", withoutNulls(description));
        },
        [ydocRef],
    );

    return { metadata, setName, setDescription };
}
