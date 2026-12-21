using FicsitTogether.Core.Users;

namespace FicsitTogether.Core.Collaboration;

/// <summary>
/// Who a connection belongs to. Someone with two tabs open has two of these, each with its own color. Everyone in the
/// project can see this, so never add more of a user than the id and username.
/// </summary>
public sealed record AwarenessIdentity(MinimalUserDto User, string Color);

/// <summary>What everyone in a project knows about each other.</summary>
internal sealed record AwarenessState(MinimalUserDto User, string Color, IReadOnlyList<string> SelectedNodes);

internal static class ConnectionColor
{
    // Easy to tell apart on the dark background. No red and lilac: those mean "over capacity" and "selected by you"
    private static readonly string[] Colors =
    [
        "#4dabf7", // blue
        "#ffa94d", // orange
        "#51cf66", // green
        "#ffe066", // yellow
        "#22d3ee", // cyan
        "#f783ac", // pink
        "#c0eb75", // lime
        "#5c7cfa", // indigo
        "#e64bd8", // magenta
        "#d0a070", // tan
        "#f1f3f5", // white
    ];

    /// <summary>A random color that nobody in the project has yet.</summary>
    public static string Pick(IReadOnlySet<string> taken)
    {
        var free = Colors.Where(color => !taken.Contains(color)).ToArray();
        if (free.Length > 0) return free[Random.Shared.Next(free.Length)];

        string color;
        do
        {
            color = $"hsl({Random.Shared.Next(360)}, 75%, {Random.Shared.Next(50, 80)}%)";
        } while (taken.Contains(color));

        return color;
    }
}
