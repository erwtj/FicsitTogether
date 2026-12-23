import { getItem, getRecipesByOutputItem, type Recipe } from "ficlib";

function normalise(text: string): string {
    return text.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, " ").trim();
}

/** True when every typed word occurs in the text, in any order. Accepts plurals: "screws" finds "Screw" */
export function matchesSearch(text: string, search: string): boolean {
    const target = normalise(text);
    return normalise(search).split(" ").every(word =>
        target.includes(word) || (word.length > 3 && word.endsWith("s") && target.includes(word.slice(0, -1))),
    );
}

/**
 * Filters items by name. When no item matches, it looks for recipes instead, so "cast screw" finds the Screw.
 * `recipeFilter` limits which recipes count.
 */
export function searchItems(
    classNames: string[],
    search: string,
    recipeFilter: (recipe: Recipe) => boolean = () => true,
): string[] {
    if (normalise(search) === "") return classNames;

    const byName = classNames.filter(className => matchesSearch(getItem(className)?.displayName ?? "", search));
    if (byName.length > 0) return byName;

    return classNames.filter(className => getRecipesByOutputItem(className).some(recipe =>
        recipe.output[0]?.name === className && recipeFilter(recipe) && matchesSearch(recipe.displayName, search),
    ));
}

/** The item people most likely mean: the exact name, then a name that starts with the search, then the shortest name */
export function bestMatch(classNames: string[], search: string): string | null {
    const target = normalise(search);
    const score = (className: string) => {
        const name = normalise(getItem(className)?.displayName ?? "");
        return (name === target ? 0 : name.startsWith(target) ? 1000 : 2000) + name.length;
    };
    return classNames.reduce<string | null>(
        (best, className) => best === null || score(className) < score(best) ? className : best,
        null,
    );
}
