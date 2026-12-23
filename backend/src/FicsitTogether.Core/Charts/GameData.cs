using System.Collections.Frozen;
using System.Text.Json;

namespace FicsitTogether.Core.Charts;

public sealed record Ingredient(string Name, double Amount);

public sealed record Recipe(string ClassName, IReadOnlyList<Ingredient> Input, IReadOnlyList<Ingredient> Output, string ProducedIn);

public sealed record Building(string ClassName, double PowerProduction, int SomersloopsNeeded);

public sealed record Item(string ClassName);

/// <summary>What the server needs to know about the game. Read from the JSON files of <c>ficlib</c>, which are built in.</summary>
public static class GameData
{
    private static readonly FrozenDictionary<string, Recipe> Recipes = Load<Recipe>("recipes.json", recipe => recipe.ClassName);
    private static readonly FrozenDictionary<string, Building> Buildings = Load<Building>("buildings.json", building => building.ClassName);
    private static readonly FrozenDictionary<string, Item> Items = Load<Item>("items.json", item => item.ClassName);

    public static Recipe? GetRecipe(string className) => Recipes.GetValueOrDefault(className);

    public static Building? GetBuilding(string className) => Buildings.GetValueOrDefault(className);

    public static bool HasItem(string className) => Items.ContainsKey(className);

    private static FrozenDictionary<string, T> Load<T>(string file, Func<T, string> className)
    {
        using var stream = typeof(GameData).Assembly.GetManifestResourceStream(file)
            ?? throw new InvalidOperationException($"{file} is not built in.");
        // With duplicates the last one counts, like in ficlib
        return JsonSerializer.Deserialize<List<T>>(stream, JsonSerializerOptions.Web)!
            .GroupBy(className)
            .ToFrozenDictionary(group => group.Key, group => group.Last());
    }
}
