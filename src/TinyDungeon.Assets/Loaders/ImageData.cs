namespace TinyDungeon.Assets.Loaders;

/// <summary>A decoded image in RGBA8 format, ready for <c>IRenderer.CreateTexture</c>.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Rgba">Pixel data, 4 bytes per pixel, row-major from the top-left.</param>
public sealed record ImageData(int Width, int Height, byte[] Rgba);
