using TinyDungeon.Assets.Aseprite;
using static TinyDungeon.Assets.Tests.Chunk;

namespace TinyDungeon.Assets.Tests;

public class AsepriteCompositorTests
{
    private static Loaders.ImageData Render(AseBuilder builder, int frame = 0, AsepriteRenderOptions? options = null)
        => AsepriteCompositor.RenderFrame(AsepriteReader.Read(builder.Build()), frame, options);

    private static byte[] Rgba(int r, int g, int b, int a) => [(byte)r, (byte)g, (byte)b, (byte)a];

    [Fact]
    public void PlacesCelAtItsOffset_AndClipsToCanvas()
    {
        var image = Render(new AseBuilder(3, 3).Frame(Layer("a"), CompressedCel(0, -1, 1, 3, 3, Px.Fill(9, Px.Red))));

        Assert.Equal((3, 3), (image.Width, image.Height));
        Assert.Equal(Px.Clear, Px.At(image, 0, 0));
        Assert.Equal(Px.Red, Px.At(image, 0, 1));
        Assert.Equal(Px.Red, Px.At(image, 1, 2));
        Assert.Equal(Px.Clear, Px.At(image, 2, 1)); // cel is 3 wide starting at x=-1
    }

    [Fact]
    public void UpperLayersCoverLowerLayers()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("bottom"), Layer("top"), RawCel(1, 0, 0, 1, 1, Px.Red), RawCel(0, 0, 0, 1, 1, Px.Blue)));

        Assert.Equal(Px.Red, Px.At(image, 0, 0));
    }

    [Fact]
    public void ZIndex_ReordersCels()
    {
        // bottom layer with z=+1 ends up at position 1, same as the top layer (z=0); lower z-index draws first.
        var image = Render(new AseBuilder(1, 1).Frame(Layer("bottom"), Layer("top"), RawCel(0, 0, 0, 1, 1, Px.Red, z: 1), RawCel(1, 0, 0, 1, 1, Px.Blue)));

        Assert.Equal(Px.Red, Px.At(image, 0, 0));
    }

    [Fact]
    public void NormalBlend_MatchesAsepriteIntegerMath()
    {
        var image = Render(new AseBuilder(1, 1).Frame(
            Layer("bottom"), Layer("top"),
            RawCel(0, 0, 0, 1, 1, Px.Blue),
            RawCel(1, 0, 0, 1, 1, Rgba(255, 0, 0, 128))));

        Assert.Equal(Rgba(128, 0, 127, 255), Px.At(image, 0, 0));
    }

    [Fact]
    public void LayerAndCelOpacity_Multiply()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("a", opacity: 128), RawCel(0, 0, 0, 1, 1, Px.Red, opacity: 128)));

        Assert.Equal(Rgba(255, 0, 0, 64), Px.At(image, 0, 0));
    }

    [Fact]
    public void GroupOpacity_AppliesToChildren()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("group", type: 1, opacity: 128), Layer("child", childLevel: 1), RawCel(1, 0, 0, 1, 1, Px.Red)));

        Assert.Equal(Rgba(255, 0, 0, 128), Px.At(image, 0, 0));
    }

    [Theory]
    [InlineData(1, 100, 50, 25)]    // Multiply
    [InlineData(2, 228, 178, 153)]  // Screen
    [InlineData(4, 128, 100, 50)]   // Darken
    [InlineData(5, 200, 128, 128)]  // Lighten
    [InlineData(10, 72, 28, 78)]    // Difference
    [InlineData(16, 255, 228, 178)] // Addition
    [InlineData(17, 72, 0, 0)]      // Subtract
    public void SeparableBlendModes(ushort mode, int r, int g, int b)
    {
        var image = Render(new AseBuilder(1, 1).Frame(
            Layer("bottom"), Layer("top", blend: mode),
            RawCel(0, 0, 0, 1, 1, Rgba(200, 100, 50, 255)),
            RawCel(1, 0, 0, 1, 1, Rgba(128, 128, 128, 255))));

        Assert.Equal(Rgba(r, g, b, 255), Px.At(image, 0, 0));
    }

    [Fact]
    public void LuminosityBlend_KeepsBackdropHue()
    {
        var image = Render(new AseBuilder(1, 1).Frame(
            Layer("bottom"), Layer("top", blend: 15),
            RawCel(0, 0, 0, 1, 1, Px.Red),
            RawCel(1, 0, 0, 1, 1, Rgba(255, 255, 255, 255))));

        // Pure red at full luminosity clips to white.
        Assert.Equal(Rgba(255, 255, 255, 255), Px.At(image, 0, 0));
    }

    [Fact]
    public void NonNormalBlendOverTransparency_BehavesLikeNormal()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("a", blend: 1), RawCel(0, 0, 0, 1, 1, Px.Green)));

        Assert.Equal(Px.Green, Px.At(image, 0, 0));
    }

    [Fact]
    public void HiddenAndReferenceLayers_AreSkippedByDefault()
    {
        var builder = new AseBuilder(1, 1).Frame(
            Layer("visible"), Layer("hidden", flags: 0), Layer("reference", flags: Visible | Reference),
            RawCel(0, 0, 0, 1, 1, Px.Red), RawCel(1, 0, 0, 1, 1, Px.Green), RawCel(2, 0, 0, 1, 1, Px.Blue));

        Assert.Equal(Px.Red, Px.At(Render(builder), 0, 0));
        Assert.Equal(Px.Green, Px.At(Render(builder, options: new AsepriteRenderOptions { IncludeHiddenLayers = true }), 0, 0));
        Assert.Equal(Px.Blue, Px.At(Render(builder, options: new AsepriteRenderOptions { IncludeReferenceLayers = true }), 0, 0));
    }

    [Fact]
    public void ChildrenOfHiddenGroup_AreSkipped()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("group", type: 1, flags: 0), Layer("child", childLevel: 1), RawCel(1, 0, 0, 1, 1, Px.Red)));

        Assert.Equal(Px.Clear, Px.At(image, 0, 0));
    }

    [Fact]
    public void LayerFilter_SelectsLayers()
    {
        var builder = new AseBuilder(1, 1).Frame(Layer("body"), Layer("shadow"), RawCel(0, 0, 0, 1, 1, Px.Red), RawCel(1, 0, 0, 1, 1, Px.Blue));

        var image = Render(builder, options: new AsepriteRenderOptions { LayerFilter = l => l.Name != "shadow" });

        Assert.Equal(Px.Red, Px.At(image, 0, 0));
    }

    [Fact]
    public void LinkedCel_RendersLinkedImage()
    {
        var image = Render(new AseBuilder(1, 1).Frame(Layer("a"), RawCel(0, 0, 0, 1, 1, Px.Green)).Frame(LinkedCel(0, 0)), frame: 1);

        Assert.Equal(Px.Green, Px.At(image, 0, 0));
    }

    [Fact]
    public void Tilemap_DrawsTilesWithFlips_AndSkipsEmptyTile()
    {
        // Tile 1 is 2x2: A B / C D (distinct colors) so flips are visible.
        byte[] a = Rgba(1, 0, 0, 255), b = Rgba(2, 0, 0, 255), c = Rgba(3, 0, 0, 255), d = Rgba(4, 0, 0, 255);
        var tiles = Px.Concat(Px.Fill(4, Px.Green), a, b, c, d); // tile 0 deliberately not empty: it must still be skipped
        const uint flipX = 0x80000000, flipY = 0x40000000, flipD = 0x20000000;

        var image = Render(new AseBuilder(10, 2).Frame(
            Tileset(0, 2, 2, 2, tiles),
            Layer("map", type: 2, tileset: 0),
            TilemapCel(0, 0, 0, 5, 1, [1, 1 | flipX, 1 | flipY, 1 | flipD, 0])));

        // plain
        Assert.Equal(Px.Concat(a, b), Px.Concat(Px.At(image, 0, 0), Px.At(image, 1, 0)));
        Assert.Equal(Px.Concat(c, d), Px.Concat(Px.At(image, 0, 1), Px.At(image, 1, 1)));
        // x flip: B A / D C
        Assert.Equal(Px.Concat(b, a), Px.Concat(Px.At(image, 2, 0), Px.At(image, 3, 0)));
        Assert.Equal(Px.Concat(d, c), Px.Concat(Px.At(image, 2, 1), Px.At(image, 3, 1)));
        // y flip: C D / A B
        Assert.Equal(Px.Concat(c, d), Px.Concat(Px.At(image, 4, 0), Px.At(image, 5, 0)));
        Assert.Equal(Px.Concat(a, b), Px.Concat(Px.At(image, 4, 1), Px.At(image, 5, 1)));
        // diagonal (transpose): A C / B D
        Assert.Equal(Px.Concat(a, c), Px.Concat(Px.At(image, 6, 0), Px.At(image, 7, 0)));
        Assert.Equal(Px.Concat(b, d), Px.Concat(Px.At(image, 6, 1), Px.At(image, 7, 1)));
        // tile 0: empty
        Assert.Equal(Px.Clear, Px.At(image, 8, 0));
    }

    [Fact]
    public void InvalidFrameIndex_Throws()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1).Frame().Build());

        Assert.Throws<ArgumentOutOfRangeException>(() => AsepriteCompositor.RenderFrame(file, 1));
    }
}
