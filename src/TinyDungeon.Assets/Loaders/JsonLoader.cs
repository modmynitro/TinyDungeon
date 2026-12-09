using System.Text.Json;

namespace TinyDungeon.Assets.Loaders;

/// <summary>
/// Deserializes JSON data files (e.g. <c>assets/data/*.json</c>) into <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">Target type, e.g. <c>MonsterDefinition[]</c>.</typeparam>
/// <remarks>
/// Uses web defaults: camelCase property names, case-insensitive matching. Comments and trailing
/// commas are allowed, so data files can be edited by hand. <see cref="AssetManager"/> falls back
/// to this loader for any type that has no loader registered.
/// </remarks>
public sealed class JsonLoader<T> : IAssetLoader<T>
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <inheritdoc />
    /// <exception cref="JsonException">The file is not valid JSON for <typeparamref name="T"/>.</exception>
    /// <exception cref="InvalidDataException">The file contains only <c>null</c>.</exception>
    public T Load(Stream stream, string assetPath)
        => JsonSerializer.Deserialize<T>(stream, Options)
           ?? throw new InvalidDataException($"Asset '{assetPath}' deserialized to null.");
}
