namespace TinyDungeon.Assets.Loaders;

/// <summary>Turns the raw bytes of an asset file into a usable object.</summary>
/// <typeparam name="T">Type of asset produced, e.g. <see cref="ImageData"/> or <see cref="string"/>.</typeparam>
/// <remarks>Register implementations with <see cref="AssetManager.RegisterLoader{T}"/>.</remarks>
public interface IAssetLoader<out T>
{
    /// <summary>Decodes one asset.</summary>
    /// <param name="stream">Readable stream over the file's contents. The caller disposes it.</param>
    /// <param name="assetPath">Asset-relative path, for error messages and for formats that reference other files.</param>
    /// <returns>The decoded asset.</returns>
    T Load(Stream stream, string assetPath);
}
