namespace TinyDungeon.Rendering;

/// <summary>RGBA color with float channels in the range 0..1.</summary>
/// <remarks>
/// Treated as linear by the renderer: the swapchain uses an sRGB format, so the GPU converts
/// to sRGB when writing pixels.
/// </remarks>
/// <param name="R">Red, 0..1.</param>
/// <param name="G">Green, 0..1.</param>
/// <param name="B">Blue, 0..1.</param>
/// <param name="A">Alpha (opacity), 0..1. Defaults to fully opaque.</param>
public readonly record struct Color(float R, float G, float B, float A = 1f)
{
    /// <summary>Opaque white; leaves textures unchanged when used as a tint.</summary>
    public static readonly Color White = new(1f, 1f, 1f);

    /// <summary>Opaque black.</summary>
    public static readonly Color Black = new(0f, 0f, 0f);

    /// <summary>Fully transparent black.</summary>
    public static readonly Color Transparent = new(0f, 0f, 0f, 0f);

    /// <summary>Very dark purple used to clear the screen behind the dungeon.</summary>
    public static readonly Color DungeonDark = new(0.05f, 0.04f, 0.07f);

    /// <summary>Creates a color from 8-bit channels (0..255).</summary>
    /// <param name="r">Red, 0..255.</param>
    /// <param name="g">Green, 0..255.</param>
    /// <param name="b">Blue, 0..255.</param>
    /// <param name="a">Alpha, 0..255. Defaults to opaque.</param>
    public static Color FromBytes(byte r, byte g, byte b, byte a = 255) => new(r / 255f, g / 255f, b / 255f, a / 255f);
}
