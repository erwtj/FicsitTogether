/** True while the user is typing somewhere, so shortcuts must leave the key alone. A checkbox or switch is not typing. */
export function isTypingTarget(target: EventTarget | null): boolean {
    if (!(target instanceof HTMLElement)) return false;
    if (target instanceof HTMLInputElement) return target.type !== "checkbox" && target.type !== "radio";
    return target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement || target.isContentEditable;
}

/** Shortcuts must not change the chart behind an open window. Bootstrap sets this class, but not for the side panels */
export function isModalOpen(): boolean {
    return document.body.classList.contains("modal-open");
}
