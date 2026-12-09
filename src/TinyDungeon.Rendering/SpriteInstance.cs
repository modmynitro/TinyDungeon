using System.Numerics;

namespace TinyDungeon.Rendering;

/// <summary>
/// One textured, tinted quad in world units: the unit of work that backends draw.
/// </summary>
/// <remarks>
/// The field layout mirrors the per-instance inputs of <c>assets/shaders/sprite.vert</c>;
/// keep the two in sync.
/// </remarks>
/// <param name="Texture">Texture (usually an atlas) to sample.</param>
/// <param name="Position">Top-left corner in world space (1 unit = 1 tile).</param>
/// <param name="Size">Width and height in world space.</param>
/// <param name="UvMin">Top-left texture coordinate (0..1).</param>
/// <param name="UvMax">Bottom-right texture coordinate (0..1).</param>
/// <param name="Tint">Multiplied with the sampled texel.</param>
/// <param name="Layer">Draw order; lower layers are drawn first (further back).</param>
public readonly record struct SpriteInstance(
    TextureHandle Texture,
    Vector2 Position,
    Vector2 Size,
    Vector2 UvMin,
    Vector2 UvMax,
    Color Tint,
    int Layer);
