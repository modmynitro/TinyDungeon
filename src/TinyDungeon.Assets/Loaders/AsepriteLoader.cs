using TinyDungeon.Assets.Aseprite;

namespace TinyDungeon.Assets.Loaders;

/// <summary>Loads <c>.ase</c> / <c>.aseprite</c> files as a full <see cref="AsepriteFile"/> document.</summary>
/// <remarks>Use this to get layers, slices, tilesets or user data. For plain animation, load a <see cref="SpriteSheet"/> instead.</remarks>
public sealed class AsepriteLoader : IAssetLoader<AsepriteFile>
{
    /// <summary>File extensions recognised as Aseprite files (lower case, with dot).</summary>
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string> { ".ase", ".aseprite" };

    /// <summary>Returns whether <paramref name="assetPath"/> has an Aseprite extension.</summary>
    /// <param name="assetPath">Asset path or file name.</param>
    public static bool IsAsepriteFile(string assetPath) => Extensions.Contains(Path.GetExtension(assetPath).ToLowerInvariant());

    /// <inheritdoc />
    /// <exception cref="InvalidDataException">The file is not a valid Aseprite file.</exception>
    public AsepriteFile Load(Stream stream, string assetPath) => AsepriteReader.Read(stream);
}

/// <summary>Loads <c>.ase</c> / <c>.aseprite</c> files as a packed <see cref="SpriteSheet"/> (one animation per tag).</summary>
/// <param name="options">Layout options; defaults to <see cref="SpriteSheetOptions.Default"/>.</param>
public sealed class SpriteSheetLoader(SpriteSheetOptions? options = null) : IAssetLoader<SpriteSheet>
{
    /// <inheritdoc />
    /// <exception cref="NotSupportedException">The file is not an Aseprite file.</exception>
    /// <exception cref="InvalidDataException">The file is not a valid Aseprite file.</exception>
    public SpriteSheet Load(Stream stream, string assetPath)
    {
        if (!AsepriteLoader.IsAsepriteFile(assetPath))
        {
            throw new NotSupportedException($"Sprite sheets can only be loaded from Aseprite files: '{assetPath}'.");
        }
        return AsepriteSpriteSheetBuilder.Build(AsepriteReader.Read(stream), options);
    }
}
