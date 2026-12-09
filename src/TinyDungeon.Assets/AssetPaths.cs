namespace TinyDungeon.Assets;

/// <summary>
/// Turns asset-relative paths such as <c>"sprites/player.png"</c> into absolute file paths.
/// </summary>
/// <remarks>
/// The build copies the repository's <c>assets/</c> folder next to the executable, so by default
/// the root is <c>&lt;app dir&gt;/assets</c>. Paths that would leave the root (e.g. <c>"../secret"</c>)
/// are rejected.
/// </remarks>
public sealed class AssetPaths
{
    /// <summary>Name of the asset folder next to the executable.</summary>
    public const string DefaultFolderName = "assets";

    /// <summary>Creates a resolver for the given root folder.</summary>
    /// <param name="root">Asset root. Defaults to <see cref="DefaultFolderName"/> under <see cref="AppContext.BaseDirectory"/>.</param>
    public AssetPaths(string? root = null)
    {
        Root = Path.GetFullPath(root ?? Path.Combine(AppContext.BaseDirectory, DefaultFolderName));
    }

    /// <summary>Absolute path of the asset root folder.</summary>
    public string Root { get; }

    /// <summary>Resolves an asset path to an absolute file path.</summary>
    /// <param name="relativePath">Path relative to <see cref="Root"/>, using <c>/</c> as separator.</param>
    /// <returns>The absolute path. The file is not required to exist.</returns>
    /// <exception cref="ArgumentException"><paramref name="relativePath"/> points outside <see cref="Root"/>.</exception>
    public string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Asset path escapes the asset root: {relativePath}", nameof(relativePath));
        }
        return full;
    }

    /// <summary>Returns whether the asset file exists.</summary>
    /// <param name="relativePath">Path relative to <see cref="Root"/>.</param>
    /// <exception cref="ArgumentException"><paramref name="relativePath"/> points outside <see cref="Root"/>.</exception>
    public bool Exists(string relativePath) => File.Exists(Resolve(relativePath));
}
