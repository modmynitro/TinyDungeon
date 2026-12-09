using System.Buffers.Binary;
using System.Text;

namespace TinyDungeon.Assets.Aseprite;

/// <summary>Little-endian cursor over the file bytes, using the type names from the Aseprite spec.</summary>
internal sealed class AsepriteBinaryReader(byte[] data)
{
    /// <summary>Current offset in bytes from the start of the file.</summary>
    public int Position { get; set; }

    /// <summary>Total file length in bytes.</summary>
    public int Length => data.Length;

    public byte ReadByte() => Take(1)[0];

    /// <summary>Unsigned 16-bit (WORD).</summary>
    public ushort ReadWord() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    /// <summary>Signed 16-bit (SHORT).</summary>
    public short ReadShort() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));

    /// <summary>Unsigned 32-bit (DWORD).</summary>
    public uint ReadDword() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    /// <summary>Signed 32-bit (LONG).</summary>
    public int ReadLong() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    /// <summary>STRING: WORD byte length followed by UTF-8 bytes (no terminator).</summary>
    public string ReadString()
    {
        var length = ReadWord();
        return Encoding.UTF8.GetString(Take(length));
    }

    public ReadOnlySpan<byte> ReadBytes(int count) => Take(count);

    /// <summary>Like <see cref="ReadBytes"/>, but returns a segment of the underlying array (no copy).</summary>
    public ArraySegment<byte> ReadSegment(int count)
    {
        var start = Position;
        Take(count);
        return new ArraySegment<byte>(data, start, count);
    }

    public void Skip(int count) => Take(count);

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || Position > data.Length - count)
        {
            throw new InvalidDataException($"Unexpected end of Aseprite data at offset {Position} (needed {count} more bytes).");
        }
        var span = data.AsSpan(Position, count);
        Position += count;
        return span;
    }
}
