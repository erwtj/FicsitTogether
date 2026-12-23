// How far you can zoom out depends on how many nodes the browser then has to draw: with 1000 on the screen,
// moving the view takes a quarter of a second per frame. Large charts have the minimap for the overview
const LARGE_CHART_FROM = 300;

export function minZoomFor(nodeCount: number): number {
    return nodeCount > LARGE_CHART_FROM ? 0.2 : 0.1;
}

/** Where a chart opens. A large one doesn't have to fit completely, and a small one should not fill the screen */
export const fitViewOptions = { minZoom: 0.5, maxZoom: 1 };
