import { useCallback, useEffect, useRef, useState, type InputHTMLAttributes } from "react";
import { parseNumberDraft } from "../../utils/throughputUtil.ts";

type NumberInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, "type" | "value" | "onChange"> & {
    value: number;
    onCommit: (value: number) => void;
    /** Grow and shrink with the text */
    autoWidth?: boolean;
};

/**
 * Number input that keeps what the user types to itself and reports it once, on blur or Enter.
 * Escape cancels.
 *
 * Do not report every keystroke: changing 120 to 150 passes through 1, and that value would be
 * applied to the whole factory (dropping Somersloops, zeroing upstream edges) and sent to everyone.
 */
export function NumberInput({ value, onCommit, autoWidth, style, ...rest }: NumberInputProps) {
    const [draft, setDraft] = useState<string | null>(null);
    // What still has to be committed. A ref, because Enter also triggers blur before the next render
    const pendingRef = useRef<string | null>(null);

    const shown = value === 0 ? "" : String(value);
    const text = draft ?? shown;

    const commit = useCallback(() => {
        const pending = pendingRef.current;
        pendingRef.current = null;
        setDraft(null);
        if (pending === null || pending === shown) return;

        const next = parseNumberDraft(pending);
        if (next !== null) onCommit(next);
    }, [shown, onCommit]);

    // Large charts unmount what is scrolled out of view, which does not trigger blur
    const commitRef = useRef(commit);
    useEffect(() => {
        commitRef.current = commit;
    }, [commit]);
    useEffect(() => () => commitRef.current(), []);

    return (
        <input
            {...rest}
            type="number"
            inputMode="decimal"
            placeholder="0"
            value={text}
            style={autoWidth ? { ...style, width: `${text.length === 0 ? 1.5 : text.length + 0.5}ch` } : style}
            onChange={e => {
                // The browser reports unfinished input like "1e" as an empty string, don't read that as 0
                pendingRef.current = e.target.validity.badInput ? null : e.target.value;
                setDraft(e.target.value);
            }}
            onBlur={commit}
            onKeyDown={e => {
                if (e.key === "Escape") pendingRef.current = null;
                if (e.key === "Enter" || e.key === "Escape") e.currentTarget.blur();
            }}
        />
    );
}
