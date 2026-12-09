namespace TinyDungeon.Assets.Loaders;

/// <summary>Reads a whole file as text (e.g. GLSL shader source). The encoding is detected from the BOM, defaulting to UTF-8.</summary>
public sealed class TextLoader : IAssetLoader<string>
{
    /// <inheritdoc />
    public string Load(Stream stream, string assetPath)
    {
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
