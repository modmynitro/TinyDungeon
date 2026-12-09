using TinyDungeon.Assets.Loaders;

namespace TinyDungeon.Assets.Aseprite;

/// <summary>Chooses which layers <see cref="AsepriteCompositor"/> draws.</summary>
public sealed record AsepriteRenderOptions
{
    /// <summary>Default options: visible layers only, reference layers excluded (what Aseprite exports).</summary>
    public static readonly AsepriteRenderOptions Default = new();

    /// <summary>Draw layers even if they (or a group they are in) are hidden.</summary>
    public bool IncludeHiddenLayers { get; init; }

    /// <summary>Draw reference layers, which Aseprite never exports.</summary>
    public bool IncludeReferenceLayers { get; init; }

    /// <summary>
    /// Extra filter on top of the visibility rules; return <see langword="false"/> to skip a layer.
    /// Useful for exporting one layer, or for skipping helper layers by name.
    /// </summary>
    public Func<AsepriteLayer, bool>? LayerFilter { get; init; }
}

/// <summary>Flattens the layers of an Aseprite frame into a single image, as Aseprite's PNG export does.</summary>
/// <remarks>
/// <para>
/// Cels are drawn bottom to top in z-order (layer index + cel z-index), each with its layer's blend mode
/// and opacity = cel opacity × layer opacity × the opacity of every group it is in.
/// Tilemap cels are expanded using their tileset, including X/Y/diagonal flips.
/// </para>
/// <para>
/// Limitation: groups are not rendered as separate images, so a group's own blend mode is ignored
/// (its opacity still applies to its children). This only matters for groups not set to Normal.
/// </para>
/// </remarks>
public static class AsepriteCompositor
{
    /// <summary>Renders one frame at canvas size.</summary>
    /// <param name="file">Parsed document.</param>
    /// <param name="frameIndex">Frame to render.</param>
    /// <param name="options">Layer selection; defaults to <see cref="AsepriteRenderOptions.Default"/>.</param>
    /// <returns>An RGBA image of <see cref="AsepriteFile.Width"/> × <see cref="AsepriteFile.Height"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="frameIndex"/> is not a valid frame.</exception>
    public static ImageData RenderFrame(AsepriteFile file, int frameIndex, AsepriteRenderOptions? options = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frameIndex, file.Frames.Count);
        options ??= AsepriteRenderOptions.Default;

        var canvas = new ImageData(file.Width, file.Height, new byte[file.Width * file.Height * 4]);

        var cels = file.Frames[frameIndex].Cels
            .Where(c => ShouldDraw(file.Layers[c.LayerIndex], options))
            .OrderBy(c => c.LayerIndex + c.ZIndex)
            .ThenBy(c => c.ZIndex);

        foreach (var cel in cels)
        {
            var layer = file.Layers[cel.LayerIndex];
            var opacity = EffectiveOpacity(layer, cel);
            if (opacity == 0)
            {
                continue;
            }

            if (cel.Image is { } image)
            {
                DrawImage(canvas, image, cel.X, cel.Y, opacity, layer.BlendMode);
            }
            else if (cel.Tilemap is { } tilemap && layer.TilesetIndex is { } tilesetId && file.FindTileset(tilesetId) is { } tileset)
            {
                DrawTilemap(canvas, tilemap, tileset, cel.X, cel.Y, opacity, layer.BlendMode);
            }
        }

        return canvas;
    }

    /// <summary>Renders every frame at canvas size.</summary>
    /// <param name="file">Parsed document.</param>
    /// <param name="options">Layer selection; defaults to <see cref="AsepriteRenderOptions.Default"/>.</param>
    /// <returns>One image per frame, in frame order.</returns>
    public static IReadOnlyList<ImageData> RenderAllFrames(AsepriteFile file, AsepriteRenderOptions? options = null)
        => Enumerable.Range(0, file.Frames.Count).Select(i => RenderFrame(file, i, options)).ToArray();

    private static bool ShouldDraw(AsepriteLayer layer, AsepriteRenderOptions options)
    {
        if (layer.Type == AsepriteLayerType.Group)
        {
            return false;
        }
        if (!options.IncludeHiddenLayers && !layer.IsVisibleInHierarchy)
        {
            return false;
        }
        if (!options.IncludeReferenceLayers && layer.IsReference)
        {
            return false;
        }
        return options.LayerFilter?.Invoke(layer) ?? true;
    }

    private static int EffectiveOpacity(AsepriteLayer layer, AsepriteCel cel)
    {
        var opacity = Mul(cel.Opacity, layer.Opacity);
        for (var group = layer.Parent; group is not null; group = group.Parent)
        {
            opacity = Mul(opacity, group.Opacity);
        }
        return opacity;
    }

    private static int Mul(int a, int b)
    {
        var t = a * b + 0x80;
        return ((t >> 8) + t) >> 8;
    }

    private static void DrawImage(ImageData canvas, ImageData image, int x, int y, int opacity, AsepriteBlendMode mode)
    {
        // Clip the cel to the canvas.
        var x0 = Math.Max(0, -x);
        var y0 = Math.Max(0, -y);
        var x1 = Math.Min(image.Width, canvas.Width - x);
        var y1 = Math.Min(image.Height, canvas.Height - y);

        for (var sy = y0; sy < y1; sy++)
        {
            for (var sx = x0; sx < x1; sx++)
            {
                var s = (sy * image.Width + sx) * 4;
                var d = ((y + sy) * canvas.Width + x + sx) * 4;
                AsepriteBlend.Blend(canvas.Rgba.AsSpan(d, 4), image.Rgba[s], image.Rgba[s + 1], image.Rgba[s + 2], image.Rgba[s + 3], opacity, mode);
            }
        }
    }

    private static void DrawTilemap(ImageData canvas, AsepriteTilemap tilemap, AsepriteTileset tileset, int x, int y, int opacity, AsepriteBlendMode mode)
    {
        if (tileset.Image is not { } tiles)
        {
            return; // external tileset
        }

        int tw = tileset.TileWidth, th = tileset.TileHeight;
        for (var row = 0; row < tilemap.Rows; row++)
        {
            for (var col = 0; col < tilemap.Columns; col++)
            {
                var tile = tilemap.GetTile(col, row);
                if (tile.Id >= tileset.TileCount || (tile.Id == 0 && tileset.HasEmptyTileZero))
                {
                    continue;
                }

                var tileOrigin = tile.Id * th; // tiles are stacked vertically in the tileset image
                for (var ty = 0; ty < th; ty++)
                {
                    var cy = y + row * th + ty;
                    if (cy < 0 || cy >= canvas.Height)
                    {
                        continue;
                    }
                    for (var tx = 0; tx < tw; tx++)
                    {
                        var cx = x + col * tw + tx;
                        if (cx < 0 || cx >= canvas.Width)
                        {
                            continue;
                        }

                        // Map the destination pixel back to the source pixel: undo X flip, Y flip, then the diagonal flip.
                        int u = tx, v = ty;
                        if (tile.FlipX)
                        {
                            u = tw - 1 - u;
                        }
                        if (tile.FlipY)
                        {
                            v = th - 1 - v;
                        }
                        if (tile.FlipDiagonal)
                        {
                            (u, v) = (v, u); // only meaningful for square tiles
                            if (u >= tw || v >= th)
                            {
                                continue;
                            }
                        }

                        var s = ((tileOrigin + v) * tw + u) * 4;
                        var d = (cy * canvas.Width + cx) * 4;
                        AsepriteBlend.Blend(canvas.Rgba.AsSpan(d, 4), tiles.Rgba[s], tiles.Rgba[s + 1], tiles.Rgba[s + 2], tiles.Rgba[s + 3], opacity, mode);
                    }
                }
            }
        }
    }
}
