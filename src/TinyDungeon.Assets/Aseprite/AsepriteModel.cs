using TinyDungeon.Assets.Loaders;
using TinyDungeon.Core.Math;

namespace TinyDungeon.Assets.Aseprite;

/// <summary>An 8-bit-per-channel RGBA color as stored in Aseprite files.</summary>
/// <param name="R">Red, 0..255.</param>
/// <param name="G">Green, 0..255.</param>
/// <param name="B">Blue, 0..255.</param>
/// <param name="A">Alpha, 0..255.</param>
public readonly record struct AsepriteColor(byte R, byte G, byte B, byte A);

/// <summary>Free-form data that a user attached to a sprite, layer, cel, tag, slice, tileset or tile.</summary>
/// <remarks>Typed properties (user-data maps) are not imported, only text and color.</remarks>
/// <param name="Text">Text entered in Aseprite's "User Data" field, if any.</param>
/// <param name="Color">Color chosen in Aseprite (e.g. the tag or layer color), if any.</param>
public sealed record AsepriteUserData(string? Text, AsepriteColor? Color);

/// <summary>One palette entry.</summary>
/// <param name="Color">The color.</param>
/// <param name="Name">Optional entry name.</param>
public sealed record AsepritePaletteEntry(AsepriteColor Color, string? Name);

/// <summary>A parsed Aseprite (<c>.ase</c> / <c>.aseprite</c>) document.</summary>
/// <remarks>
/// Produced by <see cref="AsepriteReader"/>. Pixel data of every cel and tileset has already been
/// converted to RGBA8, whatever <see cref="ColorDepth"/> the file uses. Use <see cref="AsepriteCompositor"/>
/// to flatten frames and <see cref="AsepriteSpriteSheetBuilder"/> to make a texture atlas.
/// </remarks>
public sealed class AsepriteFile
{
    internal AsepriteFile(
        int width,
        int height,
        AsepriteColorDepth colorDepth,
        AsepriteFileFlags flags,
        byte transparentIndex,
        Int2 pixelRatio,
        Rect grid,
        IReadOnlyList<AsepriteLayer> layers,
        IReadOnlyList<AsepriteFrame> frames,
        IReadOnlyList<AsepritePaletteEntry> palette,
        IReadOnlyList<AsepriteTag> tags,
        IReadOnlyList<AsepriteSlice> slices,
        IReadOnlyList<AsepriteTileset> tilesets,
        AsepriteUserData? userData)
    {
        Width = width;
        Height = height;
        ColorDepth = colorDepth;
        Flags = flags;
        TransparentIndex = transparentIndex;
        PixelRatio = pixelRatio;
        Grid = grid;
        Layers = layers;
        Frames = frames;
        Palette = palette;
        Tags = tags;
        Slices = slices;
        Tilesets = tilesets;
        UserData = userData;
    }

    /// <summary>Canvas width in pixels.</summary>
    public int Width { get; }

    /// <summary>Canvas height in pixels.</summary>
    public int Height { get; }

    /// <summary>Pixel format the file was saved in. Imported images are always RGBA regardless.</summary>
    public AsepriteColorDepth ColorDepth { get; }

    /// <summary>File-level flags.</summary>
    public AsepriteFileFlags Flags { get; }

    /// <summary>Palette index that is transparent on non-background layers (indexed files only).</summary>
    public byte TransparentIndex { get; }

    /// <summary>Pixel aspect ratio (width : height). (1, 1) for square pixels.</summary>
    public Int2 PixelRatio { get; }

    /// <summary>Editor grid position and cell size. Often matches the tile size.</summary>
    public Rect Grid { get; }

    /// <summary>All layers, bottom to top, including group layers. The order is the order used for drawing.</summary>
    public IReadOnlyList<AsepriteLayer> Layers { get; }

    /// <summary>Animation frames in order.</summary>
    public IReadOnlyList<AsepriteFrame> Frames { get; }

    /// <summary>The color palette. Used to decode indexed images; informative for RGBA files.</summary>
    public IReadOnlyList<AsepritePaletteEntry> Palette { get; }

    /// <summary>Animation tags (named frame ranges), in the order they appear in the timeline.</summary>
    public IReadOnlyList<AsepriteTag> Tags { get; }

    /// <summary>Named rectangles (hitboxes, 9-patch regions, pivots, ...).</summary>
    public IReadOnlyList<AsepriteSlice> Slices { get; }

    /// <summary>Tilesets used by tilemap layers.</summary>
    public IReadOnlyList<AsepriteTileset> Tilesets { get; }

    /// <summary>User data attached to the sprite itself.</summary>
    public AsepriteUserData? UserData { get; }

    /// <summary>Finds a tag by name (case-sensitive).</summary>
    /// <param name="name">Tag name.</param>
    /// <returns>The first tag with that name, or <see langword="null"/>.</returns>
    public AsepriteTag? FindTag(string name) => Tags.FirstOrDefault(t => t.Name == name);

    /// <summary>Finds a layer by name (case-sensitive).</summary>
    /// <param name="name">Layer name.</param>
    /// <returns>The lowest layer with that name, or <see langword="null"/>.</returns>
    public AsepriteLayer? FindLayer(string name) => Layers.FirstOrDefault(l => l.Name == name);

    /// <summary>Finds a slice by name (case-sensitive).</summary>
    /// <param name="name">Slice name.</param>
    /// <returns>The first slice with that name, or <see langword="null"/>.</returns>
    public AsepriteSlice? FindSlice(string name) => Slices.FirstOrDefault(s => s.Name == name);

    /// <summary>Finds a tileset by its id (as referenced by <see cref="AsepriteLayer.TilesetIndex"/>).</summary>
    /// <param name="id">Tileset id.</param>
    /// <returns>The tileset, or <see langword="null"/> if the file has none with that id.</returns>
    public AsepriteTileset? FindTileset(int id) => Tilesets.FirstOrDefault(t => t.Id == id);
}

/// <summary>A layer in the Aseprite timeline.</summary>
public sealed class AsepriteLayer
{
    internal AsepriteLayer(
        int index,
        string name,
        AsepriteLayerFlags flags,
        AsepriteLayerType type,
        int childLevel,
        AsepriteBlendMode blendMode,
        byte opacity,
        AsepriteLayer? parent,
        int? tilesetIndex)
    {
        Index = index;
        Name = name;
        Flags = flags;
        Type = type;
        ChildLevel = childLevel;
        BlendMode = blendMode;
        Opacity = opacity;
        Parent = parent;
        TilesetIndex = tilesetIndex;
    }

    /// <summary>Position in <see cref="AsepriteFile.Layers"/> (0 = bottom).</summary>
    public int Index { get; }

    /// <summary>Layer name.</summary>
    public string Name { get; }

    /// <summary>Layer flags.</summary>
    public AsepriteLayerFlags Flags { get; }

    /// <summary>Kind of layer.</summary>
    public AsepriteLayerType Type { get; }

    /// <summary>Nesting depth: 0 for top-level layers, 1 for layers inside a group, and so on.</summary>
    public int ChildLevel { get; }

    /// <summary>How the layer is blended onto the layers below.</summary>
    public AsepriteBlendMode BlendMode { get; }

    /// <summary>Layer opacity, 0..255. Already 255 if the file says layer opacity is not valid.</summary>
    public byte Opacity { get; }

    /// <summary>The group this layer is in, or <see langword="null"/> for top-level layers.</summary>
    public AsepriteLayer? Parent { get; }

    /// <summary>For <see cref="AsepriteLayerType.Tilemap"/> layers: id of the tileset it uses.</summary>
    public int? TilesetIndex { get; }

    /// <summary>User data attached to the layer.</summary>
    public AsepriteUserData? UserData { get; internal set; }

    /// <summary>Whether the layer's own visibility flag is set.</summary>
    public bool IsVisible => Flags.HasFlag(AsepriteLayerFlags.Visible);

    /// <summary>Whether the layer and every group it is in are visible.</summary>
    public bool IsVisibleInHierarchy => IsVisible && (Parent?.IsVisibleInHierarchy ?? true);

    /// <summary>Whether this is the background layer.</summary>
    public bool IsBackground => Flags.HasFlag(AsepriteLayerFlags.Background);

    /// <summary>Whether this is a reference layer (never exported).</summary>
    public bool IsReference => Flags.HasFlag(AsepriteLayerFlags.Reference);

    /// <inheritdoc />
    public override string ToString() => $"{Name} ({Type})";
}

/// <summary>One animation frame.</summary>
public sealed class AsepriteFrame
{
    internal AsepriteFrame(int index, int durationMs, IReadOnlyList<AsepriteCel> cels)
    {
        Index = index;
        DurationMs = durationMs;
        Cels = cels;
    }

    /// <summary>Position in <see cref="AsepriteFile.Frames"/>.</summary>
    public int Index { get; }

    /// <summary>How long the frame is shown, in milliseconds.</summary>
    public int DurationMs { get; }

    /// <summary>The frame's cels (at most one per layer), in file order. Layers with nothing on this frame have no cel.</summary>
    public IReadOnlyList<AsepriteCel> Cels { get; }

    /// <summary>Returns the cel of a layer on this frame.</summary>
    /// <param name="layerIndex">Layer index.</param>
    /// <returns>The cel, or <see langword="null"/> if the layer is empty on this frame.</returns>
    public AsepriteCel? GetCel(int layerIndex) => Cels.FirstOrDefault(c => c.LayerIndex == layerIndex);
}

/// <summary>The content of one layer on one frame: an image or a tilemap, placed on the canvas.</summary>
public sealed class AsepriteCel
{
    internal AsepriteCel(int frameIndex, int layerIndex, int x, int y, byte opacity, AsepriteCelType type, int zIndex, int? linkedFrame)
    {
        FrameIndex = frameIndex;
        LayerIndex = layerIndex;
        X = x;
        Y = y;
        Opacity = opacity;
        Type = type;
        ZIndex = zIndex;
        LinkedFrame = linkedFrame;
    }

    /// <summary>Frame this cel belongs to.</summary>
    public int FrameIndex { get; }

    /// <summary>Layer this cel belongs to (index into <see cref="AsepriteFile.Layers"/>).</summary>
    public int LayerIndex { get; }

    /// <summary>Canvas X position of the cel's top-left corner, in pixels. May be negative.</summary>
    public int X { get; }

    /// <summary>Canvas Y position of the cel's top-left corner, in pixels. May be negative.</summary>
    public int Y { get; }

    /// <summary>Cel opacity, 0..255. Combined with the layer opacity when drawing.</summary>
    public byte Opacity { get; }

    /// <summary>How the content was stored in the file.</summary>
    public AsepriteCelType Type { get; }

    /// <summary>
    /// Offset from the layer's position in the draw order. The cel is drawn at
    /// <c>LayerIndex + ZIndex</c>; when two cels end up at the same position, the lower <see cref="ZIndex"/> is drawn first.
    /// </summary>
    public int ZIndex { get; }

    /// <summary>For linked cels: the frame whose cel (on the same layer) this one shares content with.</summary>
    public int? LinkedFrame { get; }

    /// <summary>The cel's image in RGBA8, for image cels (also filled in for linked image cels).</summary>
    public ImageData? Image { get; internal set; }

    /// <summary>The cel's tile grid, for tilemap cels (also filled in for linked tilemap cels).</summary>
    public AsepriteTilemap? Tilemap { get; internal set; }

    /// <summary>User data attached to the cel.</summary>
    public AsepriteUserData? UserData { get; internal set; }
}

/// <summary>One cell of a tilemap, decoded.</summary>
/// <param name="Id">Index of the tile in the tileset. 0 is usually the empty tile.</param>
/// <param name="FlipX">Mirror the tile horizontally.</param>
/// <param name="FlipY">Mirror the tile vertically.</param>
/// <param name="FlipDiagonal">Swap the tile's X and Y axes (transpose); applied before the X/Y flips.</param>
public readonly record struct AsepriteTile(int Id, bool FlipX, bool FlipY, bool FlipDiagonal);

/// <summary>A grid of tile references, the content of a tilemap cel.</summary>
public sealed class AsepriteTilemap
{
    private readonly uint[] _tiles;

    internal AsepriteTilemap(int columns, int rows, uint[] tiles, uint tileIdMask, uint xFlipMask, uint yFlipMask, uint diagonalFlipMask)
    {
        Columns = columns;
        Rows = rows;
        _tiles = tiles;
        TileIdMask = tileIdMask;
        XFlipMask = xFlipMask;
        YFlipMask = yFlipMask;
        DiagonalFlipMask = diagonalFlipMask;
    }

    /// <summary>Width of the grid in tiles.</summary>
    public int Columns { get; }

    /// <summary>Height of the grid in tiles.</summary>
    public int Rows { get; }

    /// <summary>Bits of a raw cell value that hold the tile id.</summary>
    public uint TileIdMask { get; }

    /// <summary>Bit of a raw cell value that means "flip horizontally".</summary>
    public uint XFlipMask { get; }

    /// <summary>Bit of a raw cell value that means "flip vertically".</summary>
    public uint YFlipMask { get; }

    /// <summary>Bit of a raw cell value that means "flip diagonally" (transpose).</summary>
    public uint DiagonalFlipMask { get; }

    /// <summary>Raw cell values, row-major. Decode them with <see cref="GetTile"/>.</summary>
    public ReadOnlySpan<uint> RawTiles => _tiles;

    /// <summary>Decodes the cell at (<paramref name="column"/>, <paramref name="row"/>).</summary>
    /// <param name="column">Column, 0-based.</param>
    /// <param name="row">Row, 0-based.</param>
    /// <exception cref="ArgumentOutOfRangeException">The cell is outside the grid.</exception>
    public AsepriteTile GetTile(int column, int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
        var raw = _tiles[row * Columns + column];
        return new AsepriteTile(
            (int)(raw & TileIdMask),
            (raw & XFlipMask) != 0,
            (raw & YFlipMask) != 0,
            (raw & DiagonalFlipMask) != 0);
    }
}

/// <summary>A set of equally sized tiles referenced by tilemap layers.</summary>
public sealed class AsepriteTileset
{
    internal AsepriteTileset(
        int id,
        AsepriteTilesetFlags flags,
        int tileCount,
        int tileWidth,
        int tileHeight,
        int baseIndex,
        string name,
        int? externalFileId,
        int? externalTilesetId)
    {
        Id = id;
        Flags = flags;
        TileCount = tileCount;
        TileWidth = tileWidth;
        TileHeight = tileHeight;
        BaseIndex = baseIndex;
        Name = name;
        ExternalFileId = externalFileId;
        ExternalTilesetId = externalTilesetId;
        TileUserData = new AsepriteUserData?[tileCount];
    }

    /// <summary>Tileset id, referenced by <see cref="AsepriteLayer.TilesetIndex"/>.</summary>
    public int Id { get; }

    /// <summary>Tileset flags.</summary>
    public AsepriteTilesetFlags Flags { get; }

    /// <summary>Number of tiles, including the empty tile 0.</summary>
    public int TileCount { get; }

    /// <summary>Width of one tile in pixels.</summary>
    public int TileWidth { get; }

    /// <summary>Height of one tile in pixels.</summary>
    public int TileHeight { get; }

    /// <summary>Number Aseprite shows for the first tile in its UI (display only; tile ids always start at 0).</summary>
    public int BaseIndex { get; }

    /// <summary>Tileset name; may be empty.</summary>
    public string Name { get; }

    /// <summary>For tilesets stored in another file: the id of that file in the external-files chunk.</summary>
    public int? ExternalFileId { get; }

    /// <summary>For tilesets stored in another file: the tileset's id inside that file.</summary>
    public int? ExternalTilesetId { get; }

    /// <summary>
    /// All tiles stacked vertically in one RGBA image (<see cref="TileWidth"/> × <see cref="TileHeight"/>·<see cref="TileCount"/>),
    /// or <see langword="null"/> if the tiles are not embedded in this file.
    /// </summary>
    public ImageData? Image { get; internal set; }

    /// <summary>User data attached to the tileset.</summary>
    public AsepriteUserData? UserData { get; internal set; }

    /// <summary>User data per tile, indexed by tile id; entries are <see langword="null"/> where a tile has none.</summary>
    public AsepriteUserData?[] TileUserData { get; }

    /// <summary>Whether tile id 0 means "no tile".</summary>
    public bool HasEmptyTileZero => Flags.HasFlag(AsepriteTilesetFlags.EmptyTileZero);

    /// <summary>Copies one tile out of <see cref="Image"/>.</summary>
    /// <param name="id">Tile id.</param>
    /// <returns>The tile's pixels, or <see langword="null"/> if the id is out of range or the tiles are not embedded.</returns>
    public ImageData? GetTileImage(int id)
    {
        if (Image is null || id < 0 || id >= TileCount)
        {
            return null;
        }
        var bytesPerTile = TileWidth * TileHeight * 4;
        return new ImageData(TileWidth, TileHeight, Image.Rgba.AsSpan(id * bytesPerTile, bytesPerTile).ToArray());
    }
}

/// <summary>A named frame range used as an animation (e.g. "Walk_Down").</summary>
public sealed class AsepriteTag
{
    internal AsepriteTag(string name, int fromFrame, int toFrame, AnimationDirection direction, int repeat, AsepriteColor legacyColor)
    {
        Name = name;
        FromFrame = fromFrame;
        ToFrame = toFrame;
        Direction = direction;
        Repeat = repeat;
        LegacyColor = legacyColor;
    }

    /// <summary>Tag name.</summary>
    public string Name { get; }

    /// <summary>First frame, inclusive.</summary>
    public int FromFrame { get; }

    /// <summary>Last frame, inclusive.</summary>
    public int ToFrame { get; }

    /// <summary>Playback direction.</summary>
    public AnimationDirection Direction { get; }

    /// <summary>How many times to play the range; 0 means loop forever.</summary>
    public int Repeat { get; }

    /// <summary>Tag color from the deprecated header field. Prefer <see cref="UserData"/>'s color when present.</summary>
    public AsepriteColor LegacyColor { get; }

    /// <summary>User data attached to the tag (newer Aseprite versions store the tag color here).</summary>
    public AsepriteUserData? UserData { get; internal set; }

    /// <summary>Number of frames in the range.</summary>
    public int FrameCount => ToFrame - FromFrame + 1;

    /// <inheritdoc />
    public override string ToString() => $"{Name} [{FromFrame}..{ToFrame}] {Direction}";
}

/// <summary>The state of a slice from a given frame on.</summary>
/// <param name="Frame">First frame this key applies to. It stays in effect until the next key.</param>
/// <param name="Bounds">Slice rectangle on the canvas, in pixels.</param>
/// <param name="Center">9-patch center rectangle relative to <paramref name="Bounds"/>, if the slice is a 9-patch.</param>
/// <param name="Pivot">Pivot point relative to <paramref name="Bounds"/>, if the slice has one.</param>
public sealed record AsepriteSliceKey(int Frame, Rect Bounds, Rect? Center, Int2? Pivot);

/// <summary>A named, possibly animated rectangle on the canvas.</summary>
public sealed class AsepriteSlice
{
    internal AsepriteSlice(string name, AsepriteSliceFlags flags, IReadOnlyList<AsepriteSliceKey> keys)
    {
        Name = name;
        Flags = flags;
        Keys = keys;
    }

    /// <summary>Slice name.</summary>
    public string Name { get; }

    /// <summary>Which optional data (9-patch center, pivot) the keys carry.</summary>
    public AsepriteSliceFlags Flags { get; }

    /// <summary>Keys sorted by frame.</summary>
    public IReadOnlyList<AsepriteSliceKey> Keys { get; }

    /// <summary>User data attached to the slice.</summary>
    public AsepriteUserData? UserData { get; internal set; }

    /// <summary>Returns the key that applies on <paramref name="frame"/>.</summary>
    /// <param name="frame">Frame index.</param>
    /// <returns>The last key starting at or before the frame, or <see langword="null"/> if the slice does not exist yet.</returns>
    public AsepriteSliceKey? GetKey(int frame) => Keys.LastOrDefault(k => k.Frame <= frame);
}
