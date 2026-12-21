using System.Text.Json;

namespace FicsitTogether.UnitTests.Collaboration;

/// <summary>Messages from the real Yjs, made by <c>make-yjs-messages.mjs</c>.</summary>
internal static class YjsMessages
{
    private static readonly Dictionary<string, byte[]> Messages = Load();

    public static byte[] AddRecipe => Messages["addRecipe"];
    public static byte[] AddSink => Messages["addSink"];
    public static byte[] AddEdge => Messages["addEdge"];
    public static byte[] SetName => Messages["setName"];
    public static byte[] DeleteSink => Messages["deleteSink"];
    public static byte[] Everything => Messages["everything"];
    public static byte[] StateVector => Messages["stateVector"];
    public static byte[] Awareness => Messages["awareness"];

    private static Dictionary<string, byte[]> Load()
    {
        using var stream = typeof(YjsMessages).Assembly.GetManifestResourceStream("yjs-messages.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, byte[]>>(stream)!;
    }
}
