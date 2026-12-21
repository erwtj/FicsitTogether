using System.Text;
using System.Text.Unicode;

namespace FicsitTogether.Core.Collaboration.Yjs;

/// <summary>A message is not what the Yjs protocol says it should be.</summary>
public sealed class InvalidYjsMessageException(string message) : Exception(message);

/// <summary>Reads the binary format of lib0, which Yjs uses for everything it sends.</summary>
internal ref struct YjsReader(ReadOnlySpan<byte> data)
{
    private ReadOnlySpan<byte> _rest = data;

    public readonly bool AtEnd => _rest.IsEmpty;

    public byte ReadByte() => ReadBytes(1)[0];

    public ReadOnlySpan<byte> ReadBytes(ulong count)
    {
        if (count > (ulong)_rest.Length) throw new InvalidYjsMessageException("The message ends too early.");

        var bytes = _rest[..(int)count];
        _rest = _rest[(int)count..];
        return bytes;
    }

    /// <summary>7 bits per byte, the lowest ones first. The highest bit says that there is another byte.</summary>
    public ulong ReadVarUint(ulong max = MaxSafeInteger)
    {
        ulong value = 0;
        for (var shift = 0; shift < 63; shift += 7)
        {
            var next = ReadByte();
            value |= (ulong)(next & 0x7f) << shift;
            if (next < 0x80)
                return value <= max ? value : throw new InvalidYjsMessageException("A number is too large.");
        }

        throw new InvalidYjsMessageException("A number is too large.");
    }

    /// <summary>The first byte also has a bit for the sign, so it only has 6 bits of the number.</summary>
    public void SkipVarInt()
    {
        if (ReadByte() >= 0x80) ReadVarUint();
    }

    public ReadOnlySpan<byte> ReadUtf8()
    {
        var text = ReadBytes(ReadVarUint());
        if (!Utf8.IsValid(text)) throw new InvalidYjsMessageException("A text is not valid UTF-8.");
        // The native library uses these as the end of a text, and stops the process when there is one in the middle
        if (text.Contains((byte)0)) throw new InvalidYjsMessageException("A text contains a null character.");
        return text;
    }

    public string ReadString() => Encoding.UTF8.GetString(ReadUtf8());

    /// <summary>JavaScript numbers are only exact up to here.</summary>
    private const ulong MaxSafeInteger = (1UL << 53) - 1;
}
