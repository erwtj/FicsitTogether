using System.Buffers;
using System.Text;

namespace FicsitTogether.Core.Collaboration.Yjs;

/// <summary>Writes the binary format of lib0, see <see cref="YjsReader"/>.</summary>
internal sealed class YjsWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new();

    public void WriteVarUint(ulong value)
    {
        while (value >= 0x80)
        {
            _buffer.Write([(byte)(value | 0x80)]);
            value >>= 7;
        }

        _buffer.Write([(byte)value]);
    }

    public void WriteString(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        WriteVarUint((ulong)bytes.Length);
        _buffer.Write(bytes);
    }

    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();
}
