namespace TinyDungeon.Rendering;

/// <summary>
/// Contract that every graphics backend implements.
/// </summary>
/// <remarks>
/// Game code usually goes through <see cref="SpriteBatch"/> instead of calling
/// <see cref="Render"/> directly. Concrete backends (e.g. <c>TinyDungeon.Rendering.Vulkan</c>)
/// live in their own projects, so nothing outside the composition root depends on a specific API.
/// All members must be called from the thread that owns the window.
/// </remarks>
public interface IRenderer : IDisposable
{
    /// <summary>Current framebuffer width in pixels.</summary>
    int ViewportWidth { get; }

    /// <summary>Current framebuffer height in pixels.</summary>
    int ViewportHeight { get; }

    /// <summary>Uploads an image to the GPU.</summary>
    /// <param name="width">Image width in pixels.</param>
    /// <param name="height">Image height in pixels.</param>
    /// <param name="rgba">Pixel data, 4 bytes per pixel (R, G, B, A), row-major from the top-left; <c>width * height * 4</c> bytes.</param>
    /// <returns>A handle to use in <see cref="SpriteInstance.Texture"/>.</returns>
    TextureHandle CreateTexture(int width, int height, ReadOnlySpan<byte> rgba);

    /// <summary>Frees a texture made by <see cref="CreateTexture"/>. The handle must not be used again.</summary>
    /// <param name="texture">Texture to destroy.</param>
    void DestroyTexture(TextureHandle texture);

    /// <summary>Tells the renderer that the window framebuffer changed size.</summary>
    /// <param name="width">New width in pixels; 0 when minimised.</param>
    /// <param name="height">New height in pixels; 0 when minimised.</param>
    void Resize(int width, int height);

    /// <summary>Renders and presents one frame.</summary>
    /// <param name="camera">Camera used to map world space to the screen.</param>
    /// <param name="clearColor">Background color.</param>
    /// <param name="sprites">Sprites to draw, in order; later sprites are drawn on top.</param>
    void Render(Camera2D camera, Color clearColor, ReadOnlySpan<SpriteInstance> sprites);
}
