namespace FicsitTogether.Core.Collaboration.Yjs;

/// <summary>
/// Checks a message before the native Yjs library gets to see it. That library reserves memory for as many items as a
/// message claims to have, so a few wrong bytes can use up all memory and take down the server for everyone.
/// </summary>
internal static class YjsValidator
{
    // Types of content. The editor only stores plain values in maps, so shared types, text and subdocuments are refused
    private const int Garbage = 0;
    private const int Deleted = 1;
    private const int Any = 8;
    private const int Skip = 10;

    private const byte HasLeftOrigin = 0x80;
    private const byte HasRightOrigin = 0x40;
    private const byte HasKey = 0x20;
    private const byte ContentType = 0x1f;

    private const uint MaxClock = uint.MaxValue;
    private const int MaxDepth = 32;

    /// <summary>For the first version of the update format, which is the one that Yjs uses by default.</summary>
    public static void ValidateUpdate(ReadOnlySpan<byte> update)
    {
        var reader = new YjsReader(update);

        // These counts can be anything, but every item takes at least one byte. So a wrong count reaches the end in no time
        for (var clients = reader.ReadVarUint(); clients > 0; clients--)
        {
            var items = reader.ReadVarUint();
            reader.ReadVarUint(); // Client
            var clock = reader.ReadVarUint(MaxClock);

            for (; items > 0; items--)
            {
                clock += ReadItem(ref reader);
                CheckClock(clock);
            }
        }

        // What was deleted: ranges per client
        for (var clients = reader.ReadVarUint(); clients > 0; clients--)
        {
            reader.ReadVarUint(); // Client
            for (var ranges = reader.ReadVarUint(); ranges > 0; ranges--)
            {
                CheckClock(reader.ReadVarUint(MaxClock) + reader.ReadVarUint(MaxClock));
            }
        }

        CheckEnd(reader);
    }

    public static void ValidateStateVector(ReadOnlySpan<byte> stateVector)
    {
        var reader = new YjsReader(stateVector);
        for (var clients = reader.ReadVarUint(); clients > 0; clients--)
        {
            reader.ReadVarUint(); // Client
            reader.ReadVarUint(MaxClock);
        }

        CheckEnd(reader);
    }

    /// <summary>Returns the length of the item, in ticks of the clock of its client.</summary>
    private static ulong ReadItem(ref YjsReader reader)
    {
        var info = reader.ReadByte();
        var type = info & ContentType;

        if (type is Garbage or Skip) return ReadLength(ref reader);

        if ((info & HasLeftOrigin) != 0) ReadId(ref reader);
        if ((info & HasRightOrigin) != 0) ReadId(ref reader);
        if ((info & (HasLeftOrigin | HasRightOrigin)) == 0)
        {
            // Without neighbours, the item says where it belongs: the name of a map, or another item
            if (reader.ReadVarUint() == 1) reader.ReadUtf8();
            else ReadId(ref reader);

            if ((info & HasKey) != 0) reader.ReadUtf8();
        }

        switch (type)
        {
            case Deleted:
                return ReadLength(ref reader);

            case Any:
                var count = ReadLength(ref reader);
                for (var i = 0UL; i < count; i++) ReadValue(ref reader, depth: 0);
                return count;

            default:
                throw new InvalidYjsMessageException($"Content of type {type} is not allowed.");
        }
    }

    private static ulong ReadLength(ref YjsReader reader)
    {
        var length = reader.ReadVarUint(MaxClock);
        return length > 0 ? length : throw new InvalidYjsMessageException("An item is empty.");
    }

    private static void ReadId(ref YjsReader reader)
    {
        reader.ReadVarUint(); // Client
        reader.ReadVarUint(MaxClock);
    }

    private static void ReadValue(ref YjsReader reader, int depth)
    {
        if (depth > MaxDepth) throw new InvalidYjsMessageException("A value is nested too deep.");

        switch (reader.ReadByte())
        {
            case 127: // undefined
            case 126: // null
            case 121: // false
            case 120: // true
                break;
            case 125: // Integer
                reader.SkipVarInt();
                break;
            case 124: // float32
                reader.ReadBytes(4);
                break;
            case 123: // float64
            case 122: // bigint
                reader.ReadBytes(8);
                break;
            case 119: // Text
                reader.ReadUtf8();
                break;
            case 118: // Object
                for (var count = reader.ReadVarUint(); count > 0; count--)
                {
                    reader.ReadUtf8();
                    ReadValue(ref reader, depth + 1);
                }
                break;
            case 117: // Array
                for (var count = reader.ReadVarUint(); count > 0; count--) ReadValue(ref reader, depth + 1);
                break;
            case 116: // Bytes
                reader.ReadBytes(reader.ReadVarUint());
                break;
            default:
                throw new InvalidYjsMessageException("Unknown type of value.");
        }
    }

    private static void CheckClock(ulong clock)
    {
        if (clock > MaxClock) throw new InvalidYjsMessageException("A clock is too high.");
    }

    private static void CheckEnd(YjsReader reader)
    {
        if (!reader.AtEnd) throw new InvalidYjsMessageException("There is something after the end of the message.");
    }
}
