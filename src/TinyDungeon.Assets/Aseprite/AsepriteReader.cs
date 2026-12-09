using System.Buffers.Binary;
using System.IO.Compression;
using TinyDungeon.Assets.Loaders;
using TinyDungeon.Core.Diagnostics;
using TinyDungeon.Core.Math;

namespace TinyDungeon.Assets.Aseprite;

/// <summary>
/// Parses Aseprite files (<c>.ase</c> / <c>.aseprite</c>) into an <see cref="AsepriteFile"/>.
/// </summary>
/// <remarks>
/// <para>
/// Implements the format described in Aseprite's <c>docs/ase-file-specs.md</c> (version 1.3):
/// RGBA, grayscale and indexed color depths; normal, group and tilemap layers; raw, compressed,
/// linked and tilemap cels; old and new palettes; tags; slices; embedded tilesets; text and color user data.
/// </para>
/// <para>
/// Not imported: external tileset files, user-data property maps, color profiles (sRGB is assumed),
/// and the deprecated mask and path chunks. Unknown chunks are skipped, so newer files still load.
/// </para>
/// </remarks>
public static class AsepriteReader
{
    /// <summary>Magic number in the file header.</summary>
    public const ushort FileMagic = 0xA5E0;

    /// <summary>Magic number in every frame header.</summary>
    public const ushort FrameMagic = 0xF1FA;

    /// <summary>Parses an Aseprite file from a stream.</summary>
    /// <param name="stream">Stream positioned at the start of the file. Read to the end; not disposed.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="InvalidDataException">The data is not a valid Aseprite file.</exception>
    public static AsepriteFile Read(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Read(buffer.ToArray());
    }

    /// <summary>Parses an Aseprite file from memory.</summary>
    /// <param name="data">The complete file contents.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="InvalidDataException">The data is not a valid Aseprite file.</exception>
    public static AsepriteFile Read(byte[] data) => new Parser(data).Parse();

    /// <summary>Parses an Aseprite file from disk.</summary>
    /// <param name="path">Path to the file.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="InvalidDataException">The file is not a valid Aseprite file.</exception>
    public static AsepriteFile ReadFile(string path) => Read(File.ReadAllBytes(path));

    private enum ChunkType : ushort
    {
        OldPalette = 0x0004,
        OldPalette64 = 0x0011,
        Layer = 0x2004,
        Cel = 0x2005,
        CelExtra = 0x2006,
        ColorProfile = 0x2007,
        ExternalFiles = 0x2008,
        Mask = 0x2016,
        Path = 0x2017,
        Tags = 0x2018,
        Palette = 0x2019,
        UserData = 0x2020,
        Slice = 0x2022,
        Tileset = 0x2023,
    }

    /// <summary>Holds parse state for one file.</summary>
    private sealed class Parser(byte[] data)
    {
        private const int HeaderSize = 128;
        private const int FrameHeaderSize = 16;
        private const int ChunkHeaderSize = 6;

        private readonly AsepriteBinaryReader _reader = new(data);
        private readonly List<AsepriteLayer> _layers = [];
        private readonly List<AsepriteFrame> _frames = [];
        private readonly List<AsepriteTag> _tags = [];
        private readonly List<AsepriteSlice> _slices = [];
        private readonly List<AsepriteTileset> _tilesets = [];
        private readonly List<AsepritePaletteEntry> _palette = [];
        private readonly List<AsepritePaletteEntry> _oldPalette = [];
        private readonly List<PendingImage> _pendingImages = [];

        // Who the next user-data chunk belongs to. Rebuilt after every other chunk.
        private readonly Queue<Action<AsepriteUserData>> _userDataTargets = new();

        private AsepriteColorDepth _depth;
        private AsepriteFileFlags _flags;
        private byte _transparentIndex;
        private AsepriteUserData? _spriteUserData;
        private bool _hasNewPalette;

        /// <summary>Pixel data still in the file's color depth, converted to RGBA once the palette is known.</summary>
        private sealed record PendingImage(int Width, int Height, byte[] Pixels, bool OpaqueIndexed, Action<ImageData> Assign);

        private int BytesPerPixel => (int)_depth / 8;

        public AsepriteFile Parse()
        {
            if (_reader.Length < HeaderSize)
            {
                throw new InvalidDataException("File is too small to be an Aseprite file.");
            }

            // --- Header (128 bytes) ---
            _reader.ReadDword(); // file size; not trusted, the frame sizes are what matter
            if (_reader.ReadWord() != FileMagic)
            {
                throw new InvalidDataException("Not an Aseprite file (bad magic number).");
            }
            int frameCount = _reader.ReadWord();
            int width = _reader.ReadWord();
            int height = _reader.ReadWord();
            _depth = (AsepriteColorDepth)_reader.ReadWord();
            if (!Enum.IsDefined(_depth))
            {
                throw new InvalidDataException($"Unsupported color depth {(int)_depth}.");
            }
            _flags = (AsepriteFileFlags)_reader.ReadDword();
            _reader.ReadWord(); // speed (deprecated, frames have their own duration)
            _reader.Skip(8);    // two reserved DWORDs
            _transparentIndex = _reader.ReadByte();
            _reader.Skip(3);
            _reader.ReadWord(); // number of colors; the palette chunk is authoritative
            int pixelWidth = _reader.ReadByte();
            int pixelHeight = _reader.ReadByte();
            int gridX = _reader.ReadShort();
            int gridY = _reader.ReadShort();
            int gridWidth = _reader.ReadWord();
            int gridHeight = _reader.ReadWord();
            _reader.Position = HeaderSize;

            // --- Frames ---
            for (var frame = 0; frame < frameCount; frame++)
            {
                _frames.Add(ParseFrame(frame));
            }

            // The spec says to ignore old palette chunks when a new one exists.
            var palette = _hasNewPalette ? _palette : _oldPalette;
            foreach (var image in _pendingImages)
            {
                image.Assign(ConvertToRgba(image, palette));
            }
            ResolveLinkedCels();

            return new AsepriteFile(
                width,
                height,
                _depth,
                _flags,
                _transparentIndex,
                new Int2(pixelWidth == 0 ? 1 : pixelWidth, pixelHeight == 0 ? 1 : pixelHeight),
                new Rect(gridX, gridY, gridWidth, gridHeight),
                _layers,
                _frames,
                palette,
                _tags,
                _slices,
                _tilesets,
                _spriteUserData);
        }

        private AsepriteFrame ParseFrame(int frameIndex)
        {
            var frameStart = _reader.Position;
            var frameSize = _reader.ReadDword();
            if (_reader.ReadWord() != FrameMagic)
            {
                throw new InvalidDataException($"Frame {frameIndex}: bad magic number at offset {frameStart}.");
            }
            int oldChunkCount = _reader.ReadWord();
            int duration = _reader.ReadWord();
            _reader.Skip(2);
            var newChunkCount = _reader.ReadDword();
            var chunkCount = newChunkCount != 0 ? newChunkCount : (uint)oldChunkCount;

            var frameEnd = frameStart + (long)frameSize;
            if (frameSize < FrameHeaderSize || frameEnd > _reader.Length)
            {
                throw new InvalidDataException($"Frame {frameIndex}: invalid size {frameSize}.");
            }

            var cels = new List<AsepriteCel>();
            _userDataTargets.Clear();

            for (var i = 0u; i < chunkCount; i++)
            {
                var chunkStart = _reader.Position;
                var chunkSize = _reader.ReadDword();
                var type = (ChunkType)_reader.ReadWord();
                var chunkEnd = chunkStart + (long)chunkSize;
                if (chunkSize < ChunkHeaderSize || chunkEnd > frameEnd)
                {
                    throw new InvalidDataException($"Frame {frameIndex}: chunk {i} ({type}) has invalid size {chunkSize}.");
                }

                if (type == ChunkType.UserData)
                {
                    // Always dequeue, even for empty user data, so later chunks still line up with their targets.
                    var userData = ParseUserData();
                    if (_userDataTargets.TryDequeue(out var assign) && userData is not null)
                    {
                        assign(userData);
                    }
                }
                else
                {
                    _userDataTargets.Clear();
                    ParseChunk(type, frameIndex, (int)chunkEnd, cels);
                }

                // Always continue at the declared chunk end: tolerates fields added by newer versions.
                _reader.Position = (int)chunkEnd;
            }

            _reader.Position = (int)frameEnd;
            return new AsepriteFrame(frameIndex, duration, cels);
        }

        private void ParseChunk(ChunkType type, int frameIndex, int chunkEnd, List<AsepriteCel> cels)
        {
            switch (type)
            {
                case ChunkType.Layer:
                    var layer = ParseLayer();
                    _userDataTargets.Enqueue(ud => layer.UserData = ud);
                    break;
                case ChunkType.Cel:
                    var cel = ParseCel(frameIndex, chunkEnd);
                    cels.Add(cel);
                    _userDataTargets.Enqueue(ud => cel.UserData = ud);
                    break;
                case ChunkType.Tags:
                    foreach (var tag in ParseTags())
                    {
                        _userDataTargets.Enqueue(ud => tag.UserData = ud);
                    }
                    break;
                case ChunkType.Palette:
                    ParsePalette();
                    if (frameIndex == 0)
                    {
                        // A user-data chunk right after the first palette belongs to the sprite.
                        _userDataTargets.Enqueue(ud => _spriteUserData = ud);
                    }
                    break;
                case ChunkType.OldPalette:
                case ChunkType.OldPalette64:
                    ParseOldPalette(type == ChunkType.OldPalette64);
                    break;
                case ChunkType.Slice:
                    var slice = ParseSlice();
                    _userDataTargets.Enqueue(ud => slice.UserData = ud);
                    break;
                case ChunkType.Tileset:
                    var tileset = ParseTileset();
                    _userDataTargets.Enqueue(ud => tileset.UserData = ud);
                    for (var t = 0; t < tileset.TileCount; t++)
                    {
                        var tile = t;
                        _userDataTargets.Enqueue(ud => tileset.TileUserData[tile] = ud);
                    }
                    break;
                case ChunkType.CelExtra:
                case ChunkType.ColorProfile:
                case ChunkType.ExternalFiles:
                case ChunkType.Mask:
                case ChunkType.Path:
                default:
                    break; // not needed by the game
            }
        }

        private AsepriteLayer ParseLayer()
        {
            var flags = (AsepriteLayerFlags)_reader.ReadWord();
            var type = (AsepriteLayerType)_reader.ReadWord();
            int childLevel = _reader.ReadWord();
            _reader.Skip(4); // default width/height (ignored by Aseprite)
            var blendMode = (AsepriteBlendMode)_reader.ReadWord();
            var opacity = _reader.ReadByte();
            _reader.Skip(3);
            var name = _reader.ReadString();
            int? tilesetIndex = type == AsepriteLayerType.Tilemap ? (int)_reader.ReadDword() : null;

            if (!_flags.HasFlag(AsepriteFileFlags.LayerOpacityValid))
            {
                opacity = 255;
            }

            // The parent is the closest group above (earlier in the list) with a child level one less.
            AsepriteLayer? parent = null;
            if (childLevel > 0)
            {
                for (var i = _layers.Count - 1; i >= 0; i--)
                {
                    if (_layers[i].Type == AsepriteLayerType.Group && _layers[i].ChildLevel == childLevel - 1)
                    {
                        parent = _layers[i];
                        break;
                    }
                }
            }

            var layer = new AsepriteLayer(_layers.Count, name, flags, type, childLevel, blendMode, opacity, parent, tilesetIndex);
            _layers.Add(layer);
            return layer;
        }

        private AsepriteCel ParseCel(int frameIndex, int chunkEnd)
        {
            int layerIndex = _reader.ReadWord();
            int x = _reader.ReadShort();
            int y = _reader.ReadShort();
            var opacity = _reader.ReadByte();
            var type = (AsepriteCelType)_reader.ReadWord();
            int zIndex = _reader.ReadShort();
            _reader.Skip(5);

            if (layerIndex >= _layers.Count)
            {
                throw new InvalidDataException($"Frame {frameIndex}: cel refers to missing layer {layerIndex}.");
            }
            var layer = _layers[layerIndex];

            switch (type)
            {
                case AsepriteCelType.Raw:
                case AsepriteCelType.CompressedImage:
                {
                    var cel = new AsepriteCel(frameIndex, layerIndex, x, y, opacity, type, zIndex, linkedFrame: null);
                    int w = _reader.ReadWord();
                    int h = _reader.ReadWord();
                    var pixels = type == AsepriteCelType.Raw
                        ? _reader.ReadBytes(w * h * BytesPerPixel).ToArray()
                        : Inflate(chunkEnd, w * h * BytesPerPixel, $"frame {frameIndex}, layer '{layer.Name}'");
                    _pendingImages.Add(new PendingImage(w, h, pixels, layer.IsBackground, img => cel.Image = img));
                    return cel;
                }
                case AsepriteCelType.Linked:
                {
                    int linkedFrame = _reader.ReadWord();
                    return new AsepriteCel(frameIndex, layerIndex, x, y, opacity, type, zIndex, linkedFrame);
                }
                case AsepriteCelType.CompressedTilemap:
                {
                    var cel = new AsepriteCel(frameIndex, layerIndex, x, y, opacity, type, zIndex, linkedFrame: null);
                    cel.Tilemap = ParseTilemap(chunkEnd, $"frame {frameIndex}, layer '{layer.Name}'");
                    return cel;
                }
                default:
                    Log.Warning($"Aseprite: frame {frameIndex}, layer '{layer.Name}': unknown cel type {(int)type}, skipped.");
                    return new AsepriteCel(frameIndex, layerIndex, x, y, opacity, type, zIndex, linkedFrame: null);
            }
        }

        private AsepriteTilemap ParseTilemap(int chunkEnd, string context)
        {
            int columns = _reader.ReadWord();
            int rows = _reader.ReadWord();
            int bitsPerTile = _reader.ReadWord();
            var idMask = _reader.ReadDword();
            var xFlipMask = _reader.ReadDword();
            var yFlipMask = _reader.ReadDword();
            var diagonalMask = _reader.ReadDword();
            _reader.Skip(10);

            if (bitsPerTile is not (8 or 16 or 32))
            {
                throw new InvalidDataException($"Aseprite {context}: unsupported {bitsPerTile} bits per tile.");
            }

            var bytesPerTile = bitsPerTile / 8;
            var raw = Inflate(chunkEnd, columns * rows * bytesPerTile, context);
            var tiles = new uint[columns * rows];
            for (var i = 0; i < tiles.Length; i++)
            {
                tiles[i] = bytesPerTile switch
                {
                    1 => raw[i],
                    2 => BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(i * 2)),
                    _ => BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(i * 4)),
                };
            }

            return new AsepriteTilemap(columns, rows, tiles, idMask, xFlipMask, yFlipMask, diagonalMask);
        }

        private List<AsepriteTag> ParseTags()
        {
            int count = _reader.ReadWord();
            _reader.Skip(8);
            var tags = new List<AsepriteTag>(count);
            for (var i = 0; i < count; i++)
            {
                int from = _reader.ReadWord();
                int to = _reader.ReadWord();
                var direction = (AnimationDirection)_reader.ReadByte();
                int repeat = _reader.ReadWord();
                _reader.Skip(6);
                var color = new AsepriteColor(_reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte(), 255);
                _reader.Skip(1);
                var name = _reader.ReadString();
                if (!Enum.IsDefined(direction))
                {
                    direction = AnimationDirection.Forward;
                }
                tags.Add(new AsepriteTag(name, from, to, direction, repeat, color));
            }
            _tags.AddRange(tags);
            return tags;
        }

        private void ParsePalette()
        {
            _hasNewPalette = true;
            var size = (int)_reader.ReadDword();
            var first = (int)_reader.ReadDword();
            var last = (int)_reader.ReadDword();
            _reader.Skip(8);

            EnsurePaletteSize(_palette, size);
            for (var i = first; i <= last; i++)
            {
                var flags = _reader.ReadWord();
                var color = new AsepriteColor(_reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte());
                var name = (flags & 1) != 0 ? _reader.ReadString() : null;
                EnsurePaletteSize(_palette, i + 1);
                _palette[i] = new AsepritePaletteEntry(color, name);
            }
        }

        private void ParseOldPalette(bool sixBit)
        {
            int packets = _reader.ReadWord();
            var index = 0;
            for (var p = 0; p < packets; p++)
            {
                index += _reader.ReadByte();
                int count = _reader.ReadByte();
                if (count == 0)
                {
                    count = 256;
                }
                for (var c = 0; c < count; c++, index++)
                {
                    int r = _reader.ReadByte(), g = _reader.ReadByte(), b = _reader.ReadByte();
                    if (sixBit)
                    {
                        r = r * 255 / 63;
                        g = g * 255 / 63;
                        b = b * 255 / 63;
                    }
                    EnsurePaletteSize(_oldPalette, index + 1);
                    _oldPalette[index] = new AsepritePaletteEntry(new AsepriteColor((byte)r, (byte)g, (byte)b, 255), null);
                }
            }
        }

        private AsepriteSlice ParseSlice()
        {
            var keyCount = (int)_reader.ReadDword();
            var flags = (AsepriteSliceFlags)_reader.ReadDword();
            _reader.Skip(4);
            var name = _reader.ReadString();

            var keys = new List<AsepriteSliceKey>(keyCount);
            for (var i = 0; i < keyCount; i++)
            {
                var frame = (int)_reader.ReadDword();
                var bounds = new Rect(_reader.ReadLong(), _reader.ReadLong(), (int)_reader.ReadDword(), (int)_reader.ReadDword());
                Rect? center = null;
                Int2? pivot = null;
                if (flags.HasFlag(AsepriteSliceFlags.NinePatch))
                {
                    center = new Rect(_reader.ReadLong(), _reader.ReadLong(), (int)_reader.ReadDword(), (int)_reader.ReadDword());
                }
                if (flags.HasFlag(AsepriteSliceFlags.Pivot))
                {
                    pivot = new Int2(_reader.ReadLong(), _reader.ReadLong());
                }
                keys.Add(new AsepriteSliceKey(frame, bounds, center, pivot));
            }
            keys.Sort((a, b) => a.Frame.CompareTo(b.Frame));

            var slice = new AsepriteSlice(name, flags, keys);
            _slices.Add(slice);
            return slice;
        }

        private AsepriteTileset ParseTileset()
        {
            var id = (int)_reader.ReadDword();
            var flags = (AsepriteTilesetFlags)_reader.ReadDword();
            var tileCount = (int)_reader.ReadDword();
            int tileWidth = _reader.ReadWord();
            int tileHeight = _reader.ReadWord();
            int baseIndex = _reader.ReadShort();
            _reader.Skip(14);
            var name = _reader.ReadString();

            int? externalFile = null, externalTileset = null;
            if (flags.HasFlag(AsepriteTilesetFlags.ExternalFile))
            {
                externalFile = (int)_reader.ReadDword();
                externalTileset = (int)_reader.ReadDword();
            }

            var tileset = new AsepriteTileset(id, flags, tileCount, tileWidth, tileHeight, baseIndex, name, externalFile, externalTileset);

            if (flags.HasFlag(AsepriteTilesetFlags.EmbeddedTiles))
            {
                var compressedLength = (int)_reader.ReadDword();
                var end = _reader.Position + compressedLength;
                var pixels = Inflate(end, tileWidth * tileHeight * tileCount * BytesPerPixel, $"tileset {id}");
                _pendingImages.Add(new PendingImage(tileWidth, tileHeight * tileCount, pixels, false, img => tileset.Image = img));
            }
            else
            {
                Log.Warning($"Aseprite: tileset {id} '{name}' is stored in an external file, which is not supported; its tiles will be empty.");
            }

            _tilesets.Add(tileset);
            return tileset;
        }

        /// <summary>Reads a user-data chunk; returns <see langword="null"/> when it holds neither text nor color.</summary>
        private AsepriteUserData? ParseUserData()
        {
            var flags = _reader.ReadDword();
            var text = (flags & 1) != 0 ? _reader.ReadString() : null;
            AsepriteColor? color = (flags & 2) != 0
                ? new AsepriteColor(_reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte(), _reader.ReadByte())
                : null;
            // flags & 4: property maps. Not imported; skipped via the chunk size.
            return text is null && color is null ? null : new AsepriteUserData(text, color);
        }

        /// <summary>Decompresses zlib data from the current position up to <paramref name="end"/>.</summary>
        private byte[] Inflate(int end, int expectedLength, string context)
        {
            var compressed = _reader.ReadSegment(end - _reader.Position);
            var output = new byte[expectedLength];
            using var source = new MemoryStream(compressed.Array!, compressed.Offset, compressed.Count, writable: false);
            using var zlib = new ZLibStream(source, CompressionMode.Decompress);
            try
            {
                zlib.ReadExactly(output);
            }
            catch (EndOfStreamException)
            {
                throw new InvalidDataException($"Aseprite {context}: compressed data is shorter than the declared size.");
            }
            return output;
        }

        private ImageData ConvertToRgba(PendingImage image, List<AsepritePaletteEntry> palette)
        {
            var pixelCount = image.Width * image.Height;
            var rgba = new byte[pixelCount * 4];
            var src = image.Pixels;

            switch (_depth)
            {
                case AsepriteColorDepth.Rgba:
                    src.AsSpan(0, rgba.Length).CopyTo(rgba);
                    break;
                case AsepriteColorDepth.Grayscale:
                    for (var i = 0; i < pixelCount; i++)
                    {
                        var v = src[i * 2];
                        rgba[i * 4] = v;
                        rgba[i * 4 + 1] = v;
                        rgba[i * 4 + 2] = v;
                        rgba[i * 4 + 3] = src[i * 2 + 1];
                    }
                    break;
                case AsepriteColorDepth.Indexed:
                    for (var i = 0; i < pixelCount; i++)
                    {
                        var index = src[i];
                        // The transparent index is see-through everywhere except on the background layer.
                        if ((index == _transparentIndex && !image.OpaqueIndexed) || index >= palette.Count)
                        {
                            continue; // stays (0, 0, 0, 0)
                        }
                        var c = palette[index].Color;
                        rgba[i * 4] = c.R;
                        rgba[i * 4 + 1] = c.G;
                        rgba[i * 4 + 2] = c.B;
                        rgba[i * 4 + 3] = c.A;
                    }
                    break;
            }

            return new ImageData(image.Width, image.Height, rgba);
        }

        /// <summary>Gives linked cels the image/tilemap of the cel they point to.</summary>
        private void ResolveLinkedCels()
        {
            foreach (var cel in _frames.SelectMany(f => f.Cels).Where(c => c.Type == AsepriteCelType.Linked))
            {
                var target = cel.LinkedFrame is { } frame && frame < _frames.Count
                    ? _frames[frame].GetCel(cel.LayerIndex)
                    : null;
                if (target is null || target.Type == AsepriteCelType.Linked)
                {
                    Log.Warning($"Aseprite: frame {cel.FrameIndex}, layer {cel.LayerIndex}: linked cel points to missing frame {cel.LinkedFrame}.");
                    continue;
                }
                cel.Image = target.Image;
                cel.Tilemap = target.Tilemap;
            }
        }

        private static void EnsurePaletteSize(List<AsepritePaletteEntry> palette, int size)
        {
            while (palette.Count < size)
            {
                palette.Add(new AsepritePaletteEntry(new AsepriteColor(0, 0, 0, 255), null));
            }
        }
    }
}
