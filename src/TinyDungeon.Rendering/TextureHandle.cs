namespace TinyDungeon.Rendering;

/// <summary>
/// Opaque reference to a GPU texture owned by the active <see cref="IRenderer"/>.
/// </summary>
/// <remarks>
/// Only valid for the renderer that created it. Get one from <see cref="IRenderer.CreateTexture"/>
/// and release it with <see cref="IRenderer.DestroyTexture"/>.
/// </remarks>
/// <param name="Id">Backend-specific id; 0 means "no texture".</param>
public readonly record struct TextureHandle(int Id)
{
    /// <summary>The empty handle; refers to no texture.</summary>
    public static readonly TextureHandle None = new(0);

    /// <summary>Whether this handle refers to a texture (is not <see cref="None"/>).</summary>
    public bool IsValid => Id != 0;
}
