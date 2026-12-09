using StbImageSharp;
using TinyDungeon.Assets.Aseprite;

namespace TinyDungeon.Assets.Loaders;

/// <summary>
/// Decodes images into RGBA8: PNG, BMP, TGA, JPG and the other formats supported by stb_image,
/// plus Aseprite files (first frame, flattened).
/// </summary>
public sealed class ImageLoader : IAssetLoader<ImageData>
{
    /// <inheritdoc />
    /// <remarks>
    /// Images that are not RGBA (grayscale, RGB, ...) are expanded to four channels.
    /// For <c>.ase</c> / <c>.aseprite</c> files, the first frame is rendered with the visible layers.
    /// </remarks>
    public ImageData Load(Stream stream, string assetPath)
    {
        if (AsepriteLoader.IsAsepriteFile(assetPath))
        {
            return AsepriteCompositor.RenderFrame(AsepriteReader.Read(stream), 0);
        }

        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        return new ImageData(image.Width, image.Height, image.Data);
    }
}
