using StbImageSharp;

namespace TinyDungeon.Assets.Loaders;

/// <summary>Decodes PNG, BMP, TGA, JPG and other formats supported by stb_image into RGBA8.</summary>
public sealed class ImageLoader : IAssetLoader<ImageData>
{
    /// <inheritdoc />
    /// <remarks>Images that are not RGBA (grayscale, RGB, ...) are expanded to four channels.</remarks>
    public ImageData Load(Stream stream, string assetPath)
    {
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        return new ImageData(image.Width, image.Height, image.Data);
    }
}
