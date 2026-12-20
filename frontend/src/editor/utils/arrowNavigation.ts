const DIRECTIONS: Record<string, [number, number]> = {
    ArrowLeft: [-1, 0],
    ArrowRight: [1, 0],
    ArrowUp: [0, -1],
    ArrowDown: [0, 1],
};

/**
 * Moves the focus to the nearest card in the direction of an arrow key. Returns false when there is nothing there.
 * Looks at where the cards are on the screen, so it works for wrapped rows of any size.
 */
export function focusInDirection(cards: HTMLElement[], from: HTMLElement, key: string): boolean {
    const direction = DIRECTIONS[key];
    if (!direction) return false;
    const [dx, dy] = direction;

    const centerOf = (element: HTMLElement) => {
        const { left, top, width, height } = element.getBoundingClientRect();
        return { x: left + width / 2, y: top + height / 2 };
    };
    const start = centerOf(from);

    let nearest: HTMLElement | null = null;
    let nearestDistance = Infinity;
    for (const card of cards) {
        if (card === from) continue;
        const { x, y } = centerOf(card);
        const ahead = (x - start.x) * dx + (y - start.y) * dy;
        const aside = Math.abs((x - start.x) * dy) + Math.abs((y - start.y) * dx);
        if (ahead < 5) continue;
        // Left and right stay in the same row
        if (dx !== 0 && aside > from.offsetHeight / 2) continue;

        const distance = ahead * (dy !== 0 ? 3 : 1) + aside;
        if (distance < nearestDistance) {
            nearest = card;
            nearestDistance = distance;
        }
    }

    nearest?.focus();
    return nearest !== null;
}
