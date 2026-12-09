using System.Numerics;

namespace TinyDungeon.Rendering;

/// <summary>
/// Orthographic 2D camera that maps world space to the screen.
/// </summary>
/// <remarks>
/// World units are tiles by default. On screen, one world unit is
/// <see cref="PixelsPerUnit"/> × <see cref="Zoom"/> pixels.
/// </remarks>
public sealed class Camera2D
{
    /// <summary>World-space point shown at the center of the viewport.</summary>
    public Vector2 Position { get; set; }

    /// <summary>Screen pixels per world unit at a <see cref="Zoom"/> of 1. Usually the tile size in pixels.</summary>
    public float PixelsPerUnit { get; set; } = 32f;

    /// <summary>Extra scale factor; above 1 zooms in, below 1 zooms out.</summary>
    public float Zoom { get; set; } = 1f;

    /// <summary>
    /// Builds the matrix that takes world coordinates to Vulkan clip space (+Y down, depth 0..1).
    /// </summary>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <returns>A combined view-projection matrix, for row vectors (<c>v * M</c>), the System.Numerics convention.</returns>
    public Matrix4x4 GetViewProjection(int viewportWidth, int viewportHeight)
    {
        var scale = PixelsPerUnit * Zoom;
        var halfW = viewportWidth / scale / 2f;
        var halfH = viewportHeight / scale / 2f;
        var view = Matrix4x4.CreateTranslation(-Position.X, -Position.Y, 0f);
        // top = -halfH, bottom = +halfH so that +Y in world space points down the screen.
        var projection = Matrix4x4.CreateOrthographicOffCenter(-halfW, halfW, halfH, -halfH, 0f, 1f);
        return view * projection;
    }

    /// <summary>Converts a pixel position (e.g. the mouse) to world coordinates.</summary>
    /// <param name="screen">Pixel position, with (0, 0) at the top-left of the viewport.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <returns>The world-space point under <paramref name="screen"/>.</returns>
    public Vector2 ScreenToWorld(Vector2 screen, int viewportWidth, int viewportHeight)
    {
        var scale = PixelsPerUnit * Zoom;
        return Position + (screen - new Vector2(viewportWidth, viewportHeight) / 2f) / scale;
    }
}
