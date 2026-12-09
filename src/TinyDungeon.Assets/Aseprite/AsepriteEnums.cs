namespace TinyDungeon.Assets.Aseprite;

/// <summary>Pixel format of an Aseprite file. The numeric value is the bits per pixel.</summary>
public enum AsepriteColorDepth : ushort
{
    /// <summary>1 byte per pixel: an index into <see cref="AsepriteFile.Palette"/>.</summary>
    Indexed = 8,

    /// <summary>2 bytes per pixel: value, alpha.</summary>
    Grayscale = 16,

    /// <summary>4 bytes per pixel: red, green, blue, alpha.</summary>
    Rgba = 32,
}

/// <summary>File-level flags from the header.</summary>
[Flags]
public enum AsepriteFileFlags : uint
{
    /// <summary>No flags.</summary>
    None = 0,

    /// <summary><see cref="AsepriteLayer.Opacity"/> is meaningful. Without it, every layer is treated as fully opaque.</summary>
    LayerOpacityValid = 1,

    /// <summary>Group layers have a meaningful blend mode and opacity.</summary>
    GroupBlendModeValid = 2,

    /// <summary>Every layer chunk ends with a 16-byte UUID.</summary>
    LayersHaveUuid = 4,
}

/// <summary>Per-layer flags.</summary>
[Flags]
public enum AsepriteLayerFlags : ushort
{
    /// <summary>No flags.</summary>
    None = 0,

    /// <summary>The layer is shown (the eye icon in Aseprite).</summary>
    Visible = 1,

    /// <summary>The layer can be edited (not locked).</summary>
    Editable = 2,

    /// <summary>Cels cannot be moved.</summary>
    LockMovement = 4,

    /// <summary>The background layer: opaque, always at the bottom. Indexed pixels are never transparent on it.</summary>
    Background = 8,

    /// <summary>New cels are linked by default.</summary>
    PreferLinkedCels = 16,

    /// <summary>The group is collapsed in the layer panel (UI only).</summary>
    Collapsed = 32,

    /// <summary>A reference layer: a guide image that Aseprite never exports.</summary>
    Reference = 64,
}

/// <summary>Kind of layer.</summary>
public enum AsepriteLayerType : ushort
{
    /// <summary>A layer whose cels contain images.</summary>
    Normal = 0,

    /// <summary>A folder that holds other layers; has no cels of its own.</summary>
    Group = 1,

    /// <summary>A layer whose cels are grids of tile references into a <see cref="AsepriteTileset"/>.</summary>
    Tilemap = 2,
}

/// <summary>How a layer is combined with the layers below it. Values match the file format.</summary>
public enum AsepriteBlendMode : ushort
{
    /// <summary>Source over.</summary>
    Normal = 0,
    /// <summary>Multiplies colors; darkens.</summary>
    Multiply = 1,
    /// <summary>Inverse multiply; lightens.</summary>
    Screen = 2,
    /// <summary>Multiply or screen depending on the backdrop.</summary>
    Overlay = 3,
    /// <summary>Keeps the darker channel.</summary>
    Darken = 4,
    /// <summary>Keeps the lighter channel.</summary>
    Lighten = 5,
    /// <summary>Brightens the backdrop to reflect the source.</summary>
    ColorDodge = 6,
    /// <summary>Darkens the backdrop to reflect the source.</summary>
    ColorBurn = 7,
    /// <summary>Multiply or screen depending on the source.</summary>
    HardLight = 8,
    /// <summary>Softer version of <see cref="HardLight"/>.</summary>
    SoftLight = 9,
    /// <summary>Absolute difference.</summary>
    Difference = 10,
    /// <summary>Like <see cref="Difference"/> with lower contrast.</summary>
    Exclusion = 11,
    /// <summary>Source hue with backdrop saturation and luminosity.</summary>
    Hue = 12,
    /// <summary>Source saturation with backdrop hue and luminosity.</summary>
    Saturation = 13,
    /// <summary>Source hue and saturation with backdrop luminosity.</summary>
    Color = 14,
    /// <summary>Source luminosity with backdrop hue and saturation.</summary>
    Luminosity = 15,
    /// <summary>Adds channels, clamped.</summary>
    Addition = 16,
    /// <summary>Subtracts the source from the backdrop, clamped.</summary>
    Subtract = 17,
    /// <summary>Divides the backdrop by the source.</summary>
    Divide = 18,
}

/// <summary>How a cel stores its content.</summary>
public enum AsepriteCelType : ushort
{
    /// <summary>Uncompressed image.</summary>
    Raw = 0,

    /// <summary>Shares the content of the cel on the same layer in another frame (<see cref="AsepriteCel.LinkedFrame"/>).</summary>
    Linked = 1,

    /// <summary>zlib-compressed image.</summary>
    CompressedImage = 2,

    /// <summary>zlib-compressed grid of tile references.</summary>
    CompressedTilemap = 3,
}

/// <summary>Flags of a tileset chunk.</summary>
[Flags]
public enum AsepriteTilesetFlags : uint
{
    /// <summary>No flags.</summary>
    None = 0,

    /// <summary>The tiles live in an external file (not supported by this importer).</summary>
    ExternalFile = 1,

    /// <summary>The tile images are embedded in this file.</summary>
    EmbeddedTiles = 2,

    /// <summary>Tile 0 is the empty tile; tilemap cells with id 0 draw nothing. Aseprite always sets this.</summary>
    EmptyTileZero = 4,

    /// <summary>Aseprite tried to match modified tiles with their X-flipped version.</summary>
    MatchXFlip = 8,

    /// <summary>Aseprite tried to match modified tiles with their Y-flipped version.</summary>
    MatchYFlip = 16,

    /// <summary>Aseprite tried to match modified tiles with their diagonally flipped version.</summary>
    MatchDiagonalFlip = 32,
}

/// <summary>Flags of a slice.</summary>
[Flags]
public enum AsepriteSliceFlags : uint
{
    /// <summary>No flags.</summary>
    None = 0,

    /// <summary>Keys carry a 9-patch center rectangle.</summary>
    NinePatch = 1,

    /// <summary>Keys carry a pivot point.</summary>
    Pivot = 2,
}
