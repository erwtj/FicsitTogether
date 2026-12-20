/**
 * For memo() on node components that only use `id` and `data`.
 * React Flow also passes the position, so with the default comparison a node renders again on every step of a drag.
 */
export function sameIdAndData<T extends { id: string; data: unknown }>(prev: T, next: T): boolean {
    return prev.id === next.id && prev.data === next.data;
}
