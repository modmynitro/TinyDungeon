using TinyDungeon.Assets.Aseprite;
using static TinyDungeon.Assets.Tests.Chunk;

namespace TinyDungeon.Assets.Tests;

public class AsepriteReaderTests
{
    [Fact]
    public void ReadsHeaderFramesAndRawRgbaCel()
    {
        var pixels = Px.Concat(Px.Red, Px.Green, Px.Blue, Px.Clear);
        var data = new AseBuilder(2, 2)
            .Frame(150, Layer("body"), RawCel(0, 0, 0, 2, 2, pixels))
            .Frame(80)
            .Build();

        var file = AsepriteReader.Read(data);

        Assert.Equal(2, file.Width);
        Assert.Equal(2, file.Height);
        Assert.Equal(AsepriteColorDepth.Rgba, file.ColorDepth);
        Assert.Equal([150, 80], file.Frames.Select(f => f.DurationMs));
        Assert.Equal("body", Assert.Single(file.Layers).Name);
        var cel = Assert.Single(file.Frames[0].Cels);
        Assert.Equal(AsepriteCelType.Raw, cel.Type);
        Assert.Equal(pixels, cel.Image!.Rgba);
        Assert.Empty(file.Frames[1].Cels);
    }

    [Fact]
    public void ReadsCompressedCel()
    {
        var pixels = Px.Fill(6, Px.Green);
        var file = AsepriteReader.Read(new AseBuilder(8, 8).Frame(Layer("a"), CompressedCel(0, 3, -1, 3, 2, pixels)).Build());

        var cel = Assert.Single(file.Frames[0].Cels);
        Assert.Equal((3, -1), (cel.X, cel.Y));
        Assert.Equal((3, 2), (cel.Image!.Width, cel.Image.Height));
        Assert.Equal(pixels, cel.Image.Rgba);
    }

    [Fact]
    public void IndexedPixels_UsePalette_AndTransparentIndexExceptOnBackground()
    {
        var palette = Palette((0, 0, 0, 255), (255, 0, 0, 255), (0, 255, 0, 255));
        var file = AsepriteReader.Read(new AseBuilder(2, 2, depth: 8) { TransparentIndex = 0 }
            .Frame(
                palette,
                Layer("bg", flags: Visible | Background),
                Layer("fg"),
                RawCel(0, 0, 0, 2, 1, [0, 1]),
                RawCel(1, 0, 0, 2, 1, [0, 2]))
            .Build());

        Assert.Equal(AsepriteColorDepth.Indexed, file.ColorDepth);
        Assert.Equal(3, file.Palette.Count);
        Assert.Equal(Px.Concat([0, 0, 0, 255], Px.Red), file.Frames[0].GetCel(0)!.Image!.Rgba);   // background: index 0 is opaque black
        Assert.Equal(Px.Concat(Px.Clear, Px.Green), file.Frames[0].GetCel(1)!.Image!.Rgba);       // normal layer: index 0 is transparent
    }

    [Fact]
    public void IndexedPixels_FallBackToOldPalette()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1, depth: 8) { TransparentIndex = 0 }
            .Frame(OldPalette((0, 0, 0), (10, 20, 30)), Layer("a"), RawCel(0, 0, 0, 1, 1, [1]))
            .Build());

        Assert.Equal(new byte[] { 10, 20, 30, 255 }, file.Frames[0].Cels[0].Image!.Rgba);
    }

    [Fact]
    public void GrayscalePixels_ExpandToRgba()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1, depth: 16).Frame(Layer("a"), RawCel(0, 0, 0, 1, 1, [128, 200])).Build());

        Assert.Equal(new byte[] { 128, 128, 128, 200 }, file.Frames[0].Cels[0].Image!.Rgba);
    }

    [Fact]
    public void LayerOpacity_IsIgnoredWhenHeaderSaysItIsNotValid()
    {
        var withFlag = AsepriteReader.Read(new AseBuilder(1, 1) { Flags = 1 }.Frame(Layer("a", opacity: 100)).Build());
        var withoutFlag = AsepriteReader.Read(new AseBuilder(1, 1) { Flags = 0 }.Frame(Layer("a", opacity: 100)).Build());

        Assert.Equal(100, withFlag.Layers[0].Opacity);
        Assert.Equal(255, withoutFlag.Layers[0].Opacity);
    }

    [Fact]
    public void LayerHierarchy_IsBuiltFromChildLevels()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1)
            .Frame(
                Layer("group", type: 1),
                Layer("child", childLevel: 1),
                Layer("subgroup", type: 1, childLevel: 1, flags: 0),
                Layer("grandchild", childLevel: 2),
                Layer("top"))
            .Build());

        var l = file.Layers;
        Assert.Null(l[0].Parent);
        Assert.Same(l[0], l[1].Parent);
        Assert.Same(l[0], l[2].Parent);
        Assert.Same(l[2], l[3].Parent);
        Assert.Null(l[4].Parent);
        Assert.False(l[3].IsVisibleInHierarchy); // subgroup is hidden
        Assert.True(l[3].IsVisible);
    }

    [Fact]
    public void LinkedCel_SharesImageOfTargetFrame()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1)
            .Frame(Layer("a"), RawCel(0, 0, 0, 1, 1, Px.Red))
            .Frame(LinkedCel(0, frame: 0))
            .Build());

        var linked = file.Frames[1].Cels[0];
        Assert.Equal(AsepriteCelType.Linked, linked.Type);
        Assert.Equal(0, linked.LinkedFrame);
        Assert.Same(file.Frames[0].Cels[0].Image, linked.Image);
    }

    [Fact]
    public void ReadsTagsWithUserDataInOrder()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1)
            .Frame(Layer("a"), Tags(("Walk", 0, 3, 0, 0), ("Hit", 4, 5, 2, 3)), UserData(null, (1, 2, 3, 255)), UserData("second"))
            .Build());

        Assert.Equal(2, file.Tags.Count);
        var walk = file.FindTag("Walk")!;
        Assert.Equal((0, 3, AnimationDirection.Forward, 0, 4), (walk.FromFrame, walk.ToFrame, walk.Direction, walk.Repeat, walk.FrameCount));
        Assert.Equal(new AsepriteColor(1, 2, 3, 255), walk.UserData!.Color);
        Assert.Equal(new AsepriteColor(10, 20, 30, 255), walk.LegacyColor);
        var hit = file.FindTag("Hit")!;
        Assert.Equal((AnimationDirection.PingPong, 3), (hit.Direction, hit.Repeat));
        Assert.Equal("second", hit.UserData!.Text);
    }

    [Fact]
    public void UserData_AttachesToSpriteLayerAndCel()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1)
            .Frame(
                Palette((0, 0, 0, 255)), UserData("sprite"),
                Layer("a"), UserData("layer"),
                RawCel(0, 0, 0, 1, 1, Px.Red), UserData("cel"))
            .Build());

        Assert.Equal("sprite", file.UserData!.Text);
        Assert.Equal("layer", file.Layers[0].UserData!.Text);
        Assert.Equal("cel", file.Frames[0].Cels[0].UserData!.Text);
    }

    [Fact]
    public void EmptyUserData_IsNull_ButStillConsumesItsSlot()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1)
            .Frame(Layer("a"), Tags(("A", 0, 0, 0, 0), ("B", 0, 0, 0, 0)), UserData(null), UserData("b"))
            .Build());

        Assert.Null(file.Tags[0].UserData);
        Assert.Equal("b", file.Tags[1].UserData!.Text);
    }

    [Fact]
    public void ReadsSlicesWithPivot()
    {
        var file = AsepriteReader.Read(new AseBuilder(8, 8)
            .Frame(Slice("hitbox", (0, 1, 2, 3, 4, 1, 1), (2, 2, 2, 3, 4, 0, 3)))
            .Frame()
            .Frame()
            .Build());

        var slice = file.FindSlice("hitbox")!;
        Assert.Equal(AsepriteSliceFlags.Pivot, slice.Flags);
        Assert.Equal(new Core.Math.Rect(1, 2, 3, 4), slice.GetKey(1)!.Bounds);
        Assert.Equal(new Core.Math.Int2(0, 3), slice.GetKey(2)!.Pivot);
    }

    [Fact]
    public void ReadsTilesetAndTilemap()
    {
        var tiles = Px.Concat(Px.Fill(4, Px.Clear), Px.Fill(4, Px.Red), Px.Fill(4, Px.Blue)); // 3 tiles of 2x2
        var file = AsepriteReader.Read(new AseBuilder(4, 2)
            .Frame(
                Tileset(7, 2, 2, 3, tiles), UserData("set"), UserData(null), UserData("red tile"),
                Layer("map", type: 2, tileset: 7),
                TilemapCel(0, 0, 0, 2, 1, [1, 2 | 0x80000000]))
            .Build());

        var tileset = file.FindTileset(7)!;
        Assert.Equal((3, 2, 2), (tileset.TileCount, tileset.TileWidth, tileset.TileHeight));
        Assert.True(tileset.HasEmptyTileZero);
        Assert.Equal(Px.Fill(4, Px.Blue), tileset.GetTileImage(2)!.Rgba);
        Assert.Equal("set", tileset.UserData!.Text);
        Assert.Null(tileset.TileUserData[0]);
        Assert.Equal("red tile", tileset.TileUserData[1]!.Text);

        Assert.Equal(7, file.Layers[0].TilesetIndex);
        var map = file.Frames[0].Cels[0].Tilemap!;
        Assert.Equal(new AsepriteTile(1, false, false, false), map.GetTile(0, 0));
        Assert.Equal(new AsepriteTile(2, true, false, false), map.GetTile(1, 0));
    }

    [Fact]
    public void UnknownChunks_AreSkipped()
    {
        var file = AsepriteReader.Read(new AseBuilder(1, 1).Frame(Unknown(0x7777), Layer("a"), Unknown(0x2006)).Build());

        Assert.Single(file.Layers);
    }

    [Fact]
    public void BadMagic_Throws()
    {
        var data = new AseBuilder(1, 1).Frame().Build();
        data[4] = 0;

        Assert.Throws<InvalidDataException>(() => AsepriteReader.Read(data));
    }

    [Fact]
    public void TruncatedFile_Throws()
    {
        var data = new AseBuilder(2, 2).Frame(Layer("a"), RawCel(0, 0, 0, 2, 2, Px.Fill(4, Px.Red))).Build();

        Assert.Throws<InvalidDataException>(() => AsepriteReader.Read(data[..^10]));
        Assert.Throws<InvalidDataException>(() => AsepriteReader.Read(data[..50]));
    }

    [Fact]
    public void CompressedDataShorterThanDeclared_Throws()
    {
        var chunk = Make(0x2005, w =>
        {
            w.Write((ushort)0); w.Write((short)0); w.Write((short)0); w.Write((byte)255);
            w.Write((ushort)2); w.Write((short)0); w.Write(new byte[5]);
            w.Write((ushort)4); w.Write((ushort)4);
            w.Write(Compress(Px.Fill(2, Px.Red))); // 2 pixels instead of 16
        });

        Assert.Throws<InvalidDataException>(() => AsepriteReader.Read(new AseBuilder(4, 4).Frame(Layer("a"), chunk).Build()));
    }

    [Fact]
    public void CelOnMissingLayer_Throws()
    {
        Assert.Throws<InvalidDataException>(() => AsepriteReader.Read(new AseBuilder(1, 1).Frame(RawCel(3, 0, 0, 1, 1, Px.Red)).Build()));
    }
}
