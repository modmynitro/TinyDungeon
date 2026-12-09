using TinyDungeon.Assets.Loaders;
using TinyDungeon.Core.Diagnostics;

namespace TinyDungeon.Assets;

/// <summary>
/// Loads assets from disk with registered loaders and caches the results.
/// </summary>
/// <remarks>
/// <para>
/// Assets are cached by (type, path): loading the same file as the same type twice returns the
/// same object. A type with no loader registered is read as JSON (see <see cref="JsonLoader{T}"/>).
/// </para>
/// <para>Not thread-safe.</para>
/// </remarks>
/// <param name="paths">Resolver for the asset root folder.</param>
public sealed class AssetManager(AssetPaths paths)
{
    private readonly Dictionary<Type, object> _loaders = [];
    private readonly Dictionary<(Type, string), object> _cache = [];

    /// <summary>The path resolver this manager reads from.</summary>
    public AssetPaths Paths { get; } = paths;

    /// <summary>
    /// Creates a manager with the built-in loaders registered:
    /// <list type="bullet">
    /// <item><see cref="ImageLoader"/> for <see cref="ImageData"/> (PNG, ..., and the first frame of Aseprite files)</item>
    /// <item><see cref="TextLoader"/> for <see cref="string"/></item>
    /// <item><see cref="AsepriteLoader"/> for <see cref="Aseprite.AsepriteFile"/></item>
    /// <item><see cref="SpriteSheetLoader"/> for <see cref="SpriteSheet"/> (Aseprite files)</item>
    /// </list>
    /// </summary>
    /// <param name="paths">Path resolver; defaults to the <c>assets/</c> folder next to the executable.</param>
    public static AssetManager CreateDefault(AssetPaths? paths = null)
    {
        var manager = new AssetManager(paths ?? new AssetPaths());
        manager.RegisterLoader(new ImageLoader());
        manager.RegisterLoader(new TextLoader());
        manager.RegisterLoader(new AsepriteLoader());
        manager.RegisterLoader(new SpriteSheetLoader());
        return manager;
    }

    /// <summary>Sets the loader used for assets of type <typeparamref name="T"/>, replacing any existing one.</summary>
    /// <typeparam name="T">Asset type the loader produces.</typeparam>
    /// <param name="loader">The loader.</param>
    public void RegisterLoader<T>(IAssetLoader<T> loader) => _loaders[typeof(T)] = loader;

    /// <summary>Loads an asset, or returns the cached copy if it has been loaded before.</summary>
    /// <typeparam name="T">Type to load the file as.</typeparam>
    /// <param name="relativePath">Path relative to the asset root, e.g. <c>"data/monsters.json"</c>.</param>
    /// <returns>The loaded asset.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="ArgumentException">The path points outside the asset root.</exception>
    public T Load<T>(string relativePath)
        where T : notnull
    {
        var key = (typeof(T), relativePath);
        if (_cache.TryGetValue(key, out var cached))
        {
            return (T)cached;
        }

        var loader = _loaders.TryGetValue(typeof(T), out var registered)
            ? (IAssetLoader<T>)registered
            : new JsonLoader<T>(); // anything without a dedicated loader is treated as JSON data

        using var stream = File.OpenRead(Paths.Resolve(relativePath));
        var asset = loader.Load(stream, relativePath);
        _cache[key] = asset;
        Log.Debug($"Loaded asset '{relativePath}' as {typeof(T).Name}");
        return asset;
    }

    /// <summary>
    /// Removes every cached copy of the file (whatever type it was loaded as), so the next
    /// <see cref="Load{T}"/> reads it from disk again. Useful for hot reloading.
    /// </summary>
    /// <param name="relativePath">Path as it was passed to <see cref="Load{T}"/>.</param>
    public void Unload(string relativePath)
    {
        foreach (var key in _cache.Keys.Where(k => k.Item2 == relativePath).ToList())
        {
            _cache.Remove(key);
        }
    }
}
