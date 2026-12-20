import {memo, useState, useMemo, useRef, useEffect} from "react";
import {getItemCategories, getAllCategories, getRecipesByInputItem, getAllItems, getItem, getRecipesByOutputItem} from "ficlib"
import {Modal} from "react-bootstrap";
import "./RecipeModal.tsx.css";
import CategorySidebar from "./RecipeModalComponents/CategorySidebar.tsx";
import ItemGrid from "./RecipeModalComponents/ItemGrid.tsx";
import {CountRecipeCard, PowerRecipeCard, RecipeCard, SpawnRecipeCard} from "./RecipeModalComponents/RecipeCards.tsx";
import {bestMatch, matchesSearch, searchItems} from "../../utils/itemSearch.ts";
import {focusInDirection} from "../../utils/arrowNavigation.ts";

export type RecipeModalProps = {
    show: boolean;
    onModalSubmit: (type: 'none' | 'recipe' | 'item-spawner' | 'item-end' | 'power',
                    value: string | null) => void;
    RequiredInput: string | null;
    RequiredOutput: string | null;
}

function getRelevantItemsForInput(requiredInput: string): string[] {
    const recipes = getRecipesByInputItem(requiredInput);
    const outputNames = recipes.flatMap(recipe => recipe.output.map(output => output.name));
    return [requiredInput, ...outputNames];
}

// Wide enough to show the recipes next to the results, and most likely not a phone with an on-screen keyboard
const isWideScreen = () => window.innerWidth >= 768;
const OTHER_CATEGORY = "Other";

function RecipeModal({ show, onModalSubmit, RequiredInput, RequiredOutput }: RecipeModalProps) {
    const [clickedItem, setClickedItem] = useState<string | null>(RequiredOutput ?? null);
    const [searchTerm, setSearchTerm] = useState("");
    const searchBarRef = useRef<HTMLInputElement>(null);
    const resultsRef = useRef<HTMLDivElement>(null);
    const recipesRef = useRef<HTMLDivElement>(null);

    useEffect(() => {
        // Only auto-focus on non-mobile devices to avoid popup keyboard
        if (!show || !isWideScreen()) return;
        if (searchBarRef.current) searchBarRef.current.focus();
        else focusFirstRecipe(recipesRef.current);
    }, [show]);

    const handleClose = () => {
        onModalSubmit('none', null);
    }
    
    const handleSearch = (event: React.ChangeEvent<HTMLInputElement>) => {
        setSearchTerm(event.target.value);
    }

    const handleItemSelect = (classname: string) => {
        setClickedItem(selectedItem === classname ? null : classname);
    }

    const relevantItems = useMemo(() => {
        return [... new Set(RequiredOutput ? [RequiredOutput] :
            RequiredInput ? getRelevantItemsForInput(RequiredInput) : getAllItems().map(i => i.className))];
    }, [RequiredInput, RequiredOutput]);

    const filteredItems = useMemo(() => {
        return searchItems(relevantItems, searchTerm, r => !RequiredInput || r.input.some(i => i.name === RequiredInput));
    }, [relevantItems, searchTerm, RequiredInput]);

    // While searching, the best result is selected by itself so its recipes show right away
    const selectedItem = clickedItem && filteredItems.includes(clickedItem)
        ? clickedItem
        : searchTerm.trim() !== "" && isWideScreen() ? bestMatch(filteredItems, searchTerm) : null;

    const categoryMap = useMemo(() => {
        const map = new Map<string, string[]>();
        // Keep category order
        getAllCategories().forEach(category => map.set(category.category, []));
        map.set(OTHER_CATEGORY, []);

        // Insert items into correct category
        for (const itemClassName of filteredItems) {
            const categories = getItemCategories(itemClassName);
            categories.forEach(cat => {
                map.get(cat)?.push(itemClassName);
            });
            // Skip items that no recipe makes or uses, like the Somersloop
            if (categories.length === 0 && (getRecipesByOutputItem(itemClassName).length > 0 || getRecipesByInputItem(itemClassName).length > 0))
                map.get(OTHER_CATEGORY)?.push(itemClassName);
        }

        // Remove empty categories
        for (const [cat, items] of map) {
            if (items.length === 0)
                map.delete(cat);
        }

        return map;
    }, [filteredItems]);

    const recipeList = useMemo(() => {
        if (!selectedItem) return [];
        return getRecipesByOutputItem(selectedItem)
            .filter(r => !RequiredInput || r.input.some(i => i.name === RequiredInput))
            .sort((a, b) => {
                // Searched for a recipe by name
                if (searchTerm.trim() !== "") {
                    const aMatches = matchesSearch(a.displayName, searchTerm);
                    const bMatches = matchesSearch(b.displayName, searchTerm);
                    if (aMatches !== bMatches)
                        return aMatches ? -1 : 1;
                }

                const aIsPrimary = a.output[0]?.name === selectedItem;
                const bIsPrimary = b.output[0]?.name === selectedItem;
                if (aIsPrimary !== bIsPrimary)
                    return aIsPrimary ? -1 : 1;

                const aIsAlt = a.displayName.startsWith("Alternate:");
                const bIsAlt = b.displayName.startsWith("Alternate:");
                if (aIsAlt !== bIsAlt)
                    return aIsAlt ? 1 : -1;

                return 0;
            });
    }, [selectedItem, RequiredInput, searchTerm]);

    const powerRecipes = useMemo(() =>
            selectedItem ? getRecipesByInputItem(selectedItem).filter(r => r.output.length === 0 && r.input[0]?.name === selectedItem) : []
        , [selectedItem]);

    const selectedItemObj = useMemo(() =>
            selectedItem ? getItem(selectedItem) : null
        , [selectedItem]);


    const handleKeyDown = (event: React.KeyboardEvent) => {
        if (event.ctrlKey || event.metaKey || event.altKey) return;
        const target = event.target as HTMLElement;
        const cardsIn = (element: HTMLElement | null) => [...element?.querySelectorAll<HTMLElement>("[data-card]") ?? []];

        if (target === searchBarRef.current) {
            if (event.key === "Enter") focusFirstRecipe(recipesRef.current);
            else if (event.key === "ArrowDown") (selectedCard(resultsRef.current) ?? cardsIn(resultsRef.current)[0])?.focus();
            else return;
            event.preventDefault();
        } else if (event.key.startsWith("Arrow") && "card" in target.dataset) {
            event.preventDefault();
            const list = recipesRef.current?.contains(target) ? recipesRef.current : resultsRef.current;
            const moved = focusInDirection(cardsIn(list), target, event.key);
            // From the top row of either list back to the search
            if (!moved && event.key === "ArrowUp") searchBarRef.current?.focus();
        } else if (event.key.length === 1 && event.key !== " ") {
            // Just keep typing to search, also when a card has focus
            searchBarRef.current?.focus();
        }
    };

    const showEndCards = !RequiredOutput && (!RequiredInput || RequiredInput === selectedItem);

    return (
        <Modal show={show} animation={false} centered onHide={handleClose} onKeyDown={handleKeyDown} className="nokey"
               dialogClassName={`recipe-dialog${RequiredOutput ? "" : " recipe-dialog-fixed"}`}>
            <Modal.Header closeButton className="w-100">
                <div className="w-100 d-flex flex-row justify-content-between me-2">
                    <Modal.Title>Items</Modal.Title>
                    {!RequiredOutput && (
                        <input type="text" placeholder="Search" aria-label="Search items and recipes" value={searchTerm} ref={searchBarRef}
                               onChange={handleSearch} className="form-control w-50"/>
                    )}
                </div>
            </Modal.Header>
            <Modal.Body className="smoothScroll row gx-0" ref={resultsRef}>
                <CategorySidebar categories={[...categoryMap.keys()]}/>
                {categoryMap.size > 0
                    ? <ItemGrid categoryMap={categoryMap} selectedItem={selectedItem} onItemSelect={handleItemSelect}/>
                    : <p className="col text-muted">No items or recipes found for "{searchTerm}"</p>}
            </Modal.Body>
            {selectedItemObj && (
                <Modal.Footer className="justify-content-start">
                    <div className="w-100">
                        <div className="d-flex flex-row justify-content-between">
                            <h4>Recipes for {selectedItemObj.displayName}</h4>
                            {clickedItem && !RequiredOutput && (
                                <button type="button" className="bg-transparent border-0 text-muted clickable-link"
                                        onClick={() => setClickedItem(null)}>Exit</button>
                            )}
                        </div>
                        <hr/>
                        <div className="gap-3 recipeContainer" ref={recipesRef}>
                            {!RequiredInput && (
                                <SpawnRecipeCard item={selectedItemObj}
                                                 onSelect={() => onModalSubmit("item-spawner", selectedItem!)}/>
                            )}
                            {recipeList.map(recipe => (
                                <RecipeCard key={recipe.className} recipe={recipe} selectedItem={selectedItem!}
                                            onSelect={() => onModalSubmit("recipe", recipe.className)}/>
                            ))}
                            {showEndCards && powerRecipes.map(recipe => (
                                <PowerRecipeCard key={recipe.className} recipe={recipe} item={selectedItemObj}
                                                 onSelect={() => onModalSubmit("power", recipe.className)}/>
                            ))}
                            {showEndCards && (
                                <CountRecipeCard item={selectedItemObj}
                                                 onSelect={() => onModalSubmit("item-end", selectedItem!)}/>
                            )}
                        </div>
                    </div>
                </Modal.Footer>
            )}
        </Modal>
    );
}


function selectedCard(list: HTMLElement | null) {
    return list?.querySelector<HTMLElement>("[data-card][aria-pressed=true]");
}

/** Skips the "Spawn" card, unless there is nothing else */
function focusFirstRecipe(list: HTMLElement | null) {
    (list?.querySelector<HTMLElement>("[data-card=recipe]") ?? list?.querySelector<HTMLElement>("[data-card]"))?.focus();
}

// Not re-rendered when something changes on the canvas behind it
export default memo(RecipeModal);