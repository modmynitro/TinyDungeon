using System.IO.Compression;
using System.Text;

namespace TinyDungeon.Assets.Tests;

/// <summary>
/// Writes Aseprite files byte by byte, following docs/ase-file-specs.md.
/// Written independently of the reader so that tests check the reader against the spec, not against itself.
/// </summary>
internal sealed class AseBuilder(int width, int height, ushort depth = 32)
{
    private readonly List<(ushort Duration, byte[][] Chunks)> _frames = [];

    public uint Flags { get; init; } = 1; // layer opacity valid
    public byte TransparentIndex { get; init; }

    public AseBuilder Frame(ushort duration, params byte[][] chunks)
    {
        _frames.Add((duration, chunks));
        return this;
    }

    public AseBuilder Frame(params byte[][] chunks) => Frame(100, chunks);

    public byte[] Build()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(0u);                // file size, patched below
        w.Write((ushort)0xA5E0);
        w.Write((ushort)_frames.Count);
        w.Write((ushort)width);
        w.Write((ushort)height);
        w.Write(depth);
        w.Write(Flags);
        w.Write((ushort)100);       // speed
        w.Write(0u);
        w.Write(0u);
        w.Write(TransparentIndex);
        w.Write(new byte[3]);
        w.Write((ushort)0);         // number of colors
        w.Write((byte)1);           // pixel width
        w.Write((byte)1);           // pixel height
        w.Write((short)0);          // grid x
        w.Write((short)0);          // grid y
        w.Write((ushort)16);        // grid width
        w.Write((ushort)16);        // grid height
        w.Write(new byte[84]);

        foreach (var (duration, chunks) in _frames)
        {
            w.Write((uint)(16 + chunks.Sum(c => c.Length)));
            w.Write((ushort)0xF1FA);
            w.Write((ushort)Math.Min(chunks.Length, 0xFFFF));
            w.Write(duration);
            w.Write(new byte[2]);
            w.Write((uint)chunks.Length);
            foreach (var chunk in chunks)
            {
                w.Write(chunk);
            }
        }

        w.Flush();
        var bytes = ms.ToArray();
        BitConverter.GetBytes((uint)bytes.Length).CopyTo(bytes, 0);
        return bytes;
    }
}

/// <summary>Chunk encoders.</summary>
internal static class Chunk
{
    public const ushort Visible = 1, Editable = 2, Background = 8, Reference = 64;

    public static byte[] Make(ushort type, Action<BinaryWriter> body)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(0u);
        w.Write(type);
        body(w);
        w.Flush();
        var bytes = ms.ToArray();
        BitConverter.GetBytes((uint)bytes.Length).CopyTo(bytes, 0);
        return bytes;
    }

    public static byte[] Layer(string name, ushort flags = Visible | Editable, ushort type = 0, ushort childLevel = 0,
        ushort blend = 0, byte opacity = 255, uint? tileset = null) => Make(0x2004, w =>
    {
        w.Write(flags);
        w.Write(type);
        w.Write(childLevel);
        w.Write((ushort)0);
        w.Write((ushort)0);
        w.Write(blend);
        w.Write(opacity);
        w.Write(new byte[3]);
        WriteString(w, name);
        if (tileset is { } t)
        {
            w.Write(t);
        }
    });

    public static byte[] RawCel(ushort layer, short x, short y, ushort width, ushort height, byte[] pixels, byte opacity = 255, short z = 0)
        => Make(0x2005, w =>
        {
            CelHeader(w, layer, x, y, opacity, 0, z);
            w.Write(width);
            w.Write(height);
            w.Write(pixels);
        });

    public static byte[] CompressedCel(ushort layer, short x, short y, ushort width, ushort height, byte[] pixels, byte opacity = 255, short z = 0)
        => Make(0x2005, w =>
        {
            CelHeader(w, layer, x, y, opacity, 2, z);
            w.Write(width);
            w.Write(height);
            w.Write(Compress(pixels));
        });

    public static byte[] LinkedCel(ushort layer, ushort frame, short x = 0, short y = 0) => Make(0x2005, w =>
    {
        CelHeader(w, layer, x, y, 255, 1, 0);
        w.Write(frame);
    });

    public static byte[] TilemapCel(ushort layer, short x, short y, ushort columns, ushort rows, uint[] tiles) => Make(0x2005, w =>
    {
        CelHeader(w, layer, x, y, 255, 3, 0);
        w.Write(columns);
        w.Write(rows);
        w.Write((ushort)32);
        w.Write(0x1fffffffu);
        w.Write(0x80000000u);
        w.Write(0x40000000u);
        w.Write(0x20000000u);
        w.Write(new byte[10]);
        w.Write(Compress(tiles.SelectMany(BitConverter.GetBytes).ToArray()));
    });

    public static byte[] Palette(params (byte R, byte G, byte B, byte A)[] colors) => Make(0x2019, w =>
    {
        w.Write((uint)colors.Length);
        w.Write(0u);
        w.Write((uint)(colors.Length - 1));
        w.Write(new byte[8]);
        foreach (var c in colors)
        {
            w.Write((ushort)0);
            w.Write(c.R);
            w.Write(c.G);
            w.Write(c.B);
            w.Write(c.A);
        }
    });

    public static byte[] OldPalette(params (byte R, byte G, byte B)[] colors) => Make(0x0004, w =>
    {
        w.Write((ushort)1);
        w.Write((byte)0);
        w.Write((byte)colors.Length);
        foreach (var c in colors)
        {
            w.Write(c.R);
            w.Write(c.G);
            w.Write(c.B);
        }
    });

    public static byte[] Tags(params (string Name, ushort From, ushort To, byte Direction, ushort Repeat)[] tags) => Make(0x2018, w =>
    {
        w.Write((ushort)tags.Length);
        w.Write(new byte[8]);
        foreach (var t in tags)
        {
            w.Write(t.From);
            w.Write(t.To);
            w.Write(t.Direction);
            w.Write(t.Repeat);
            w.Write(new byte[6]);
            w.Write(new byte[] { 10, 20, 30 });
            w.Write((byte)0);
            WriteString(w, t.Name);
        }
    });

    public static byte[] Slice(string name, params (uint Frame, int X, int Y, uint W, uint H, int PivotX, int PivotY)[] keys) => Make(0x2022, w =>
    {
        w.Write((uint)keys.Length);
        w.Write(2u); // has pivot
        w.Write(0u);
        WriteString(w, name);
        foreach (var k in keys)
        {
            w.Write(k.Frame);
            w.Write(k.X);
            w.Write(k.Y);
            w.Write(k.W);
            w.Write(k.H);
            w.Write(k.PivotX);
            w.Write(k.PivotY);
        }
    });

    public static byte[] Tileset(uint id, ushort tileWidth, ushort tileHeight, uint count, byte[] pixels, string name = "tiles") => Make(0x2023, w =>
    {
        w.Write(id);
        w.Write(2u | 4u); // embedded, tile 0 empty
        w.Write(count);
        w.Write(tileWidth);
        w.Write(tileHeight);
        w.Write((short)1);
        w.Write(new byte[14]);
        WriteString(w, name);
        var compressed = Compress(pixels);
        w.Write((uint)compressed.Length);
        w.Write(compressed);
    });

    public static byte[] UserData(string? text, (byte R, byte G, byte B, byte A)? color = null) => Make(0x2020, w =>
    {
        w.Write((text is null ? 0u : 1u) | (color is null ? 0u : 2u));
        if (text is not null)
        {
            WriteString(w, text);
        }
        if (color is { } c)
        {
            w.Write(c.R);
            w.Write(c.G);
            w.Write(c.B);
            w.Write(c.A);
        }
    });

    public static byte[] Unknown(ushort type) => Make(type, w => w.Write(new byte[] { 1, 2, 3, 4, 5 }));

    public static byte[] Compress(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(data);
        }
        return ms.ToArray();
    }

    private static void CelHeader(BinaryWriter w, ushort layer, short x, short y, byte opacity, ushort type, short z)
    {
        w.Write(layer);
        w.Write(x);
        w.Write(y);
        w.Write(opacity);
        w.Write(type);
        w.Write(z);
        w.Write(new byte[5]);
    }

    private static void WriteString(BinaryWriter w, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        w.Write((ushort)bytes.Length);
        w.Write(bytes);
    }
}

/// <summary>Pixel helpers for tests.</summary>
internal static class Px
{
    public static readonly byte[] Red = [255, 0, 0, 255];
    public static readonly byte[] Green = [0, 255, 0, 255];
    public static readonly byte[] Blue = [0, 0, 255, 255];
    public static readonly byte[] Clear = [0, 0, 0, 0];

    public static byte[] Fill(int count, byte[] pixel) => Enumerable.Repeat(pixel, count).SelectMany(p => p).ToArray();

    public static byte[] Concat(params byte[][] pixels) => pixels.SelectMany(p => p).ToArray();

    public static byte[] At(Loaders.ImageData image, int x, int y) => image.Rgba.AsSpan((y * image.Width + x) * 4, 4).ToArray();
}
