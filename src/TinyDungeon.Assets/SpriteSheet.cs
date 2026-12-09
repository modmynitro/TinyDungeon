using System.Numerics;
using TinyDungeon.Assets.Loaders;

namespace TinyDungeon.Assets;

/// <summary>Where one animation frame sits in a <see cref="SpriteSheet"/> atlas.</summary>
/// <param name="Index">Frame number in the source file.</param>
/// <param name="X">Left edge in the atlas, in pixels.</param>
/// <param name="Y">Top edge in the atlas, in pixels.</param>
/// <param name="Width">Frame width in pixels.</param>
/// <param name="Height">Frame height in pixels.</param>
/// <param name="DurationMs">How long the frame is shown, in milliseconds.</param>
public sealed record SpriteSheetFrame(int Index, int X, int Y, int Width, int Height, int DurationMs);

/// <summary>A named animation: a range of frames in a <see cref="SpriteSheet"/>.</summary>
/// <param name="Name">Animation name (the Aseprite tag name).</param>
/// <param name="FromFrame">First frame, inclusive.</param>
/// <param name="ToFrame">Last frame, inclusive.</param>
/// <param name="Direction">Playback direction.</param>
/// <param name="Repeat">How many times to play; 0 means loop forever.</param>
public sealed record SpriteAnimation(string Name, int FromFrame, int ToFrame, AnimationDirection Direction, int Repeat)
{
    /// <summary>Number of frames in the range.</summary>
    public int FrameCount => ToFrame - FromFrame + 1;
}

/// <summary>
/// All frames of an animated sprite packed into one texture, plus frame rectangles, timings and named animations.
/// </summary>
/// <remarks>
/// Upload <see cref="Image"/> once with <c>IRenderer.CreateTexture</c>, then draw frames with the UVs
/// from <see cref="GetUv"/>. Build one from an Aseprite file with <c>AsepriteSpriteSheetBuilder</c>,
/// or load it with <c>AssetManager.Load&lt;SpriteSheet&gt;("sprites/hero.aseprite")</c>.
/// </remarks>
public sealed class SpriteSheet
{
    /// <summary>Creates a sprite sheet.</summary>
    /// <param name="image">The atlas.</param>
    /// <param name="frames">Frame rectangles, indexed by frame number.</param>
    /// <param name="animations">Named animations.</param>
    public SpriteSheet(ImageData image, IReadOnlyList<SpriteSheetFrame> frames, IReadOnlyList<SpriteAnimation> animations)
    {
        Image = image;
        Frames = frames;
        Animations = animations;
    }

    /// <summary>The atlas texture in RGBA8.</summary>
    public ImageData Image { get; }

    /// <summary>Frame rectangles and durations, indexed by frame number.</summary>
    public IReadOnlyList<SpriteSheetFrame> Frames { get; }

    /// <summary>Named animations, in the order they were defined.</summary>
    public IReadOnlyList<SpriteAnimation> Animations { get; }

    /// <summary>Finds an animation by name (case-sensitive).</summary>
    /// <param name="name">Animation name.</param>
    /// <returns>The first animation with that name, or <see langword="null"/>.</returns>
    public SpriteAnimation? FindAnimation(string name) => Animations.FirstOrDefault(a => a.Name == name);

    /// <summary>Texture coordinates of a frame, for <c>SpriteBatch.Draw</c>.</summary>
    /// <param name="frameIndex">Frame number.</param>
    /// <returns>Top-left and bottom-right UVs (0..1).</returns>
    public (Vector2 UvMin, Vector2 UvMax) GetUv(int frameIndex)
    {
        var f = Frames[frameIndex];
        var size = new Vector2(Image.Width, Image.Height);
        return (new Vector2(f.X, f.Y) / size, new Vector2(f.X + f.Width, f.Y + f.Height) / size);
    }
}
