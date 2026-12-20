import { createContext } from "react";

/**
 * True when a lot is selected. Edges then skip the item that moves along their line: an animation for
 * every edge on the screen makes dragging slow.
 */
export const ManySelectedContext = createContext(false);
