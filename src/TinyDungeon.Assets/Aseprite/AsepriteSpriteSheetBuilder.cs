using TinyDungeon.Assets.Loaders;

namespace TinyDungeon.Assets.Aseprite;

/// <summary>Layout options for <see cref="AsepriteSpriteSheetBuilder"/>.</summary>
public sealed record SpriteSheetOptions
{
    /// <summary>Default options: square-ish grid, no padding, default layer selection.</summary>
    public static readonly SpriteSheetOptions Default = new();

    /// <summary>Frames per row. <see langword="null"/> picks a near-square grid.</summary>
    public int? Columns { get; init; }

    /// <summary>Transparent pixels between frames. Use 1 or more if the texture is sampled with linear filtering, to avoid bleeding.</summary>
    public int Padding { get; init; }

    /// <summary>Which layers to include in each frame.</summary>
    public AsepriteRenderOptions RenderOptions { get; init; } = AsepriteRenderOptions.Default;
}

/// <summary>Flattens every frame of an Aseprite file and packs them into a <see cref="SpriteSheet"/>.</summary>
public static class AsepriteSpriteSheetBuilder
{
    /// <summary>Builds a sprite sheet: frames in a grid, left to right and top to bottom, and one animation per tag.</summary>
    /// <param name="file">Parsed document.</param>
    /// <param name="options">Layout options; defaults to <see cref="SpriteSheetOptions.Default"/>.</param>
    /// <returns>The packed sprite sheet.</returns>
    public static SpriteSheet Build(AsepriteFile file, SpriteSheetOptions? options = null)
    {
        options ??= SpriteSheetOptions.Default;
        ArgumentOutOfRangeException.ThrowIfNegative(options.Padding);

        var frameCount = Math.Max(1, file.Frames.Count);
        var columns = Math.Clamp(options.Columns ?? (int)Math.Ceiling(Math.Sqrt(frameCount)), 1, frameCount);
        var rows = (frameCount + columns - 1) / columns;

        int fw = file.Width, fh = file.Height, pad = options.Padding;
        var atlasWidth = columns * fw + (columns - 1) * pad;
        var atlasHeight = rows * fh + (rows - 1) * pad;
        var atlas = new ImageData(atlasWidth, atlasHeight, new byte[atlasWidth * atlasHeight * 4]);

        var frames = new List<SpriteSheetFrame>(file.Frames.Count);
        for (var i = 0; i < file.Frames.Count; i++)
        {
            var x = i % columns * (fw + pad);
            var y = i / columns * (fh + pad);
            var image = AsepriteCompositor.RenderFrame(file, i, options.RenderOptions);
            for (var row = 0; row < fh; row++)
            {
                image.Rgba.AsSpan(row * fw * 4, fw * 4).CopyTo(atlas.Rgba.AsSpan(((y + row) * atlasWidth + x) * 4));
            }
            frames.Add(new SpriteSheetFrame(i, x, y, fw, fh, file.Frames[i].DurationMs));
        }

        var animations = file.Tags
            .Select(t => new SpriteAnimation(t.Name, t.FromFrame, t.ToFrame, t.Direction, t.Repeat))
            .ToArray();

        return new SpriteSheet(atlas, frames, animations);
    }
}
