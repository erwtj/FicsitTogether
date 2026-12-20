import { useEffect, useRef } from "react";
import { type InternalNode, type Node, Panel, useStoreApi } from "@xyflow/react";

const WIDTH = 200;
const HEIGHT = 150;
const PADDING = 5; // Empty border in pixels
const NODE_RADIUS = 5; // In flow units, like the node itself
const DEFAULT_NODE_COLOR = "#e2e2e2";
const MASK_COLOR = "rgba(48, 55, 58, 0.53)";

type CanvasMiniMapProps = {
    className?: string;
    nodeColor?: (node: Node) => string;
};

function draw(
    canvas: HTMLCanvasElement,
    nodes: Iterable<InternalNode>,
    view: { x: number; y: number; width: number; height: number },
    nodeColor: CanvasMiniMapProps["nodeColor"],
) {
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    const ratio = window.devicePixelRatio || 1;
    if (canvas.width !== WIDTH * ratio || canvas.height !== HEIGHT * ratio) {
        canvas.width = WIDTH * ratio;
        canvas.height = HEIGHT * ratio;
    }

    // Everything has to fit: all nodes and the current view
    let left = view.x, top = view.y, right = view.x + view.width, bottom = view.y + view.height;
    const boxes: { x: number; y: number; width: number; height: number; color: string }[] = [];
    for (const node of nodes) {
        const { width, height } = node.measured;
        if (node.hidden || !width || !height) continue;
        const { x, y } = node.internals.positionAbsolute;
        left = Math.min(left, x);
        top = Math.min(top, y);
        right = Math.max(right, x + width);
        bottom = Math.max(bottom, y + height);
        boxes.push({ x, y, width, height, color: nodeColor?.(node) ?? DEFAULT_NODE_COLOR });
    }

    const scale = Math.min((WIDTH - 2 * PADDING) / (right - left), (HEIGHT - 2 * PADDING) / (bottom - top));
    if (!Number.isFinite(scale) || scale <= 0) return;
    const offsetX = (WIDTH - (right - left) * scale) / 2 - left * scale;
    const offsetY = (HEIGHT - (bottom - top) * scale) / 2 - top * scale;

    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    ctx.clearRect(0, 0, WIDTH, HEIGHT);

    const radius = NODE_RADIUS * scale;
    for (const box of boxes) {
        const x = box.x * scale + offsetX, y = box.y * scale + offsetY;
        ctx.fillStyle = box.color;
        if (radius < 0.5) {
            ctx.fillRect(x, y, box.width * scale, box.height * scale);
        } else {
            ctx.beginPath();
            ctx.roundRect(x, y, box.width * scale, box.height * scale, radius);
            ctx.fill();
        }
    }

    // Darken everything outside the current view
    ctx.fillStyle = MASK_COLOR;
    ctx.beginPath();
    ctx.rect(0, 0, WIDTH, HEIGHT);
    ctx.rect(view.x * scale + offsetX, view.y * scale + offsetY, view.width * scale, view.height * scale);
    ctx.fill("evenodd");
}

/**
 * Replaces React Flow's MiniMap. That one is an SVG with a separate component and store subscription per node,
 * which all run on every step of a pan or drag. This one draws the same picture once per frame.
 */
export function CanvasMiniMap({ className, nodeColor }: CanvasMiniMapProps) {
    const store = useStoreApi();
    const canvasRef = useRef<HTMLCanvasElement>(null);

    useEffect(() => {
        let frame: number | null = null;

        const render = () => {
            frame = null;
            const { nodeLookup, transform: [x, y, zoom], width, height } = store.getState();
            if (!canvasRef.current) return;
            const view = { x: -x / zoom, y: -y / zoom, width: width / zoom, height: height / zoom };
            draw(canvasRef.current, nodeLookup.values(), view, nodeColor);
        };
        const schedule = () => {
            frame ??= requestAnimationFrame(render);
        };

        schedule();
        // No check on what changed: React Flow updates nodeLookup in place, and drawing is cheap
        const unsubscribe = store.subscribe(schedule);
        return () => {
            unsubscribe();
            if (frame !== null) cancelAnimationFrame(frame);
        };
    }, [store, nodeColor]);

    return (
        <Panel position="top-right" className={`react-flow__minimap ${className ?? ""}`}>
            <canvas
                ref={canvasRef}
                role="img"
                aria-label="Mini Map"
                style={{ display: "block", width: WIDTH, height: HEIGHT }}
            />
        </Panel>
    );
}
