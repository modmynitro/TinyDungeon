using System.Numerics;
using System.Runtime.InteropServices;

namespace TinyDungeon.Rendering;

/// <summary>
/// Collects sprites for one frame and submits them to an <see cref="IRenderer"/>. Works with any backend.
/// </summary>
/// <remarks>
/// Call the <c>Draw*</c> methods in any order during a frame, then call <see cref="Flush"/> once.
/// Flush sorts by <see cref="SpriteInstance.Layer"/>, then by texture, so the backend can draw
/// runs of the same texture together.
/// </remarks>
/// <param name="renderer">Backend that receives the sprites on <see cref="Flush"/>.</param>
public sealed class SpriteBatch(IRenderer renderer)
{
    private readonly List<SpriteInstance> _sprites = new(capacity: 4096);

    /// <summary>Number of sprites queued since the last <see cref="Flush"/>.</summary>
    public int Count => _sprites.Count;

    /// <summary>Queues a sprite that uses the whole texture.</summary>
    /// <param name="texture">Texture to draw.</param>
    /// <param name="position">Top-left corner in world space.</param>
    /// <param name="size">Size in world space.</param>
    /// <param name="tint">Color multiplied with the texture.</param>
    /// <param name="layer">Draw order; lower is drawn first.</param>
    public void Draw(TextureHandle texture, Vector2 position, Vector2 size, Color tint, int layer = 0)
        => Draw(texture, position, size, Vector2.Zero, Vector2.One, tint, layer);

    /// <summary>Queues a sprite that uses part of a texture.</summary>
    /// <param name="texture">Texture to draw.</param>
    /// <param name="position">Top-left corner in world space.</param>
    /// <param name="size">Size in world space.</param>
    /// <param name="uvMin">Top-left texture coordinate (0..1).</param>
    /// <param name="uvMax">Bottom-right texture coordinate (0..1).</param>
    /// <param name="tint">Color multiplied with the texture.</param>
    /// <param name="layer">Draw order; lower is drawn first.</param>
    public void Draw(TextureHandle texture, Vector2 position, Vector2 size, Vector2 uvMin, Vector2 uvMax, Color tint, int layer = 0)
        => _sprites.Add(new SpriteInstance(texture, position, size, uvMin, uvMax, tint, layer));

    /// <summary>Queues one cell of a tileset atlas at an integer tile position (1 world unit = 1 tile).</summary>
    /// <param name="atlas">Tileset texture, laid out as a grid of equal-sized cells.</param>
    /// <param name="atlasColumns">Number of cell columns in the atlas.</param>
    /// <param name="atlasRows">Number of cell rows in the atlas.</param>
    /// <param name="tileIndex">Cell to draw, counted row by row from the top-left (0-based).</param>
    /// <param name="x">Destination column in world space.</param>
    /// <param name="y">Destination row in world space.</param>
    /// <param name="tint">Color multiplied with the texture.</param>
    /// <param name="layer">Draw order; lower is drawn first.</param>
    public void DrawTile(TextureHandle atlas, int atlasColumns, int atlasRows, int tileIndex, int x, int y, Color tint, int layer = 0)
    {
        var cell = new Vector2(1f / atlasColumns, 1f / atlasRows);
        var uvMin = new Vector2(tileIndex % atlasColumns, tileIndex / atlasColumns) * cell;
        Draw(atlas, new Vector2(x, y), Vector2.One, uvMin, uvMin + cell, tint, layer);
    }

    /// <summary>Sorts the queued sprites, renders and presents a frame, then empties the batch.</summary>
    /// <param name="camera">Camera for this frame.</param>
    /// <param name="clearColor">Background color.</param>
    public void Flush(Camera2D camera, Color clearColor)
    {
        // Sort by layer, then by texture, so the backend switches textures as rarely as possible.
        // Span.Sort is not stable: sprites with the same layer and texture may be reordered.
        var span = CollectionsMarshal.AsSpan(_sprites);
        span.Sort(static (a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : a.Texture.Id.CompareTo(b.Texture.Id));
        renderer.Render(camera, clearColor, span);
        _sprites.Clear();
    }
}
