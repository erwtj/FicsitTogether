using System.Text.Json;
using YDotNet.Document.Cells;

namespace FicsitTogether.Core.Collaboration.Yjs;

/// <summary>Converts between JSON and the plain values in a Yjs map.</summary>
internal static class YjsJson
{
    public static Input ToInput(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => Input.Object(value.EnumerateObject()
            .DistinctBy(property => property.Name)
            .ToDictionary(property => property.Name, property => ToInput(property.Value))),
        JsonValueKind.Array => Input.Collection(value.EnumerateArray().Select(ToInput).ToArray()),
        JsonValueKind.String => Input.String(value.GetString()!),
        JsonValueKind.Number => Input.Double(value.GetDouble()), // Input.Long would become a BigInt in the browser
        JsonValueKind.True => Input.Boolean(true),
        JsonValueKind.False => Input.Boolean(false),
        _ => Input.Null(),
    };

    public static JsonElement ToJson(Output value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) Write(writer, value);
        return JsonElement.Parse(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    private static void Write(Utf8JsonWriter writer, Output value)
    {
        switch (value.Tag)
        {
            case OutputTag.JsonObject:
                writer.WriteStartObject();
                foreach (var (key, property) in value.JsonObject)
                {
                    writer.WritePropertyName(key);
                    Write(writer, property);
                }
                writer.WriteEndObject();
                break;
            case OutputTag.JsonArray:
                writer.WriteStartArray();
                foreach (var item in value.JsonArray) Write(writer, item);
                writer.WriteEndArray();
                break;
            case OutputTag.String:
                writer.WriteStringValue(value.String);
                break;
            case OutputTag.Boolean:
                writer.WriteBooleanValue(value.Boolean);
                break;
            case OutputTag.Double when double.IsFinite(value.Double):
                writer.WriteNumberValue(value.Double);
                break;
            default: // Things that don't exist in JSON, and that the editor never uses
                writer.WriteNullValue();
                break;
        }
    }
}
