using System.Text.Json;
using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Collaboration.Yjs;
using FicsitTogether.DtoLib;

namespace FicsitTogether.Core.Collaboration;

/// <summary>What a client says about itself.</summary>
/// <param name="SelectedNodes">Null when the client goes offline.</param>
internal sealed record AwarenessMessage(ulong AwarenessId, ulong Clock, IReadOnlyList<string>? SelectedNodes)
{
    /// <summary>
    /// Only takes the selection from the message. The name and color come from the server, otherwise anyone could show up as
    /// someone else, or send whatever they want to all others.
    /// </summary>
    /// <returns>Null when it is not about exactly one client, which the editor never sends.</returns>
    /// <exception cref="InvalidYjsMessageException">The message is not valid.</exception>
    public static AwarenessMessage? Parse(byte[] message)
    {
        var reader = new YjsReader(message);
        if (reader.ReadVarUint() != 1) return null;

        var id = reader.ReadVarUint();
        var clock = reader.ReadVarUint();

        try
        {
            using var state = JsonDocument.Parse(reader.ReadString());
            return new AwarenessMessage(id, clock, ReadSelection(state.RootElement));
        }
        catch (JsonException)
        {
            throw new InvalidYjsMessageException("The awareness state is not valid JSON.");
        }
    }

    private static List<string>? ReadSelection(JsonElement state)
    {
        if (state.ValueKind != JsonValueKind.Object) return null;
        if (!state.TryGetProperty("selectedNodes", out var selected) || selected.ValueKind != JsonValueKind.Array) return [];

        return selected.EnumerateArray()
            .Where(id => id.ValueKind == JsonValueKind.String)
            .Select(id => id.GetString()!)
            .Where(ChartSanitizer.IsNodeId)
            .Distinct()
            .Take(Limits.MaxChartNodes)
            .ToList();
    }
}
