using System.Numerics;
using TinyDungeon.Assets.Aseprite;
using TinyDungeon.Assets.Loaders;
using static TinyDungeon.Assets.Tests.Chunk;

namespace TinyDungeon.Assets.Tests;

public class SpriteSheetTests
{
    private static byte[] ThreeFrameFile() => new AseBuilder(2, 2)
        .Frame(100, Layer("a"), Tags(("Spin", 1, 2, 2, 0)), RawCel(0, 0, 0, 2, 2, Px.Fill(4, Px.Red)))
        .Frame(200, RawCel(0, 0, 0, 2, 2, Px.Fill(4, Px.Green)))
        .Frame(300, RawCel(0, 0, 0, 2, 2, Px.Fill(4, Px.Blue)))
        .Build();

    [Fact]
    public void PacksFramesIntoGrid_WithPadding()
    {
        var sheet = AsepriteSpriteSheetBuilder.Build(AsepriteReader.Read(ThreeFrameFile()), new SpriteSheetOptions { Padding = 1 });

        // 3 frames -> 2 columns x 2 rows of 2x2 with 1px padding = 5x5
        Assert.Equal((5, 5), (sheet.Image.Width, sheet.Image.Height));
        Assert.Equal(new SpriteSheetFrame(0, 0, 0, 2, 2, 100), sheet.Frames[0]);
        Assert.Equal(new SpriteSheetFrame(1, 3, 0, 2, 2, 200), sheet.Frames[1]);
        Assert.Equal(new SpriteSheetFrame(2, 0, 3, 2, 2, 300), sheet.Frames[2]);
        Assert.Equal(Px.Red, Px.At(sheet.Image, 1, 1));
        Assert.Equal(Px.Clear, Px.At(sheet.Image, 2, 0)); // padding
        Assert.Equal(Px.Green, Px.At(sheet.Image, 3, 0));
        Assert.Equal(Px.Blue, Px.At(sheet.Image, 1, 4));
    }

    [Fact]
    public void ColumnsOption_ControlsLayout()
    {
        var sheet = AsepriteSpriteSheetBuilder.Build(AsepriteReader.Read(ThreeFrameFile()), new SpriteSheetOptions { Columns = 3 });

        Assert.Equal((6, 2), (sheet.Image.Width, sheet.Image.Height));
        Assert.Equal((4, 0), (sheet.Frames[2].X, sheet.Frames[2].Y));
    }

    [Fact]
    public void TagsBecomeAnimations()
    {
        var sheet = AsepriteSpriteSheetBuilder.Build(AsepriteReader.Read(ThreeFrameFile()));

        var spin = sheet.FindAnimation("Spin")!;
        Assert.Equal(new SpriteAnimation("Spin", 1, 2, AnimationDirection.PingPong, 0), spin);
        Assert.Equal(2, spin.FrameCount);
        Assert.Null(sheet.FindAnimation("Missing"));
    }

    [Fact]
    public void GetUv_ReturnsNormalisedFrameRect()
    {
        var sheet = AsepriteSpriteSheetBuilder.Build(AsepriteReader.Read(ThreeFrameFile()), new SpriteSheetOptions { Columns = 3 });

        var (min, max) = sheet.GetUv(1);
        Assert.Equal(new Vector2(2 / 6f, 0f), min);
        Assert.Equal(new Vector2(4 / 6f, 1f), max);
    }

    [Fact]
    public void AssetManager_LoadsAsepriteFilesAsSheetImageAndDocument()
    {
        var root = Directory.CreateTempSubdirectory("tinydungeon-assets-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "sprites"));
            File.WriteAllBytes(Path.Combine(root.FullName, "sprites", "spin.aseprite"), ThreeFrameFile());
            File.WriteAllBytes(Path.Combine(root.FullName, "sprites", "not-aseprite.png"), [1, 2, 3]);
            var assets = AssetManager.CreateDefault(new AssetPaths(root.FullName));

            Assert.Equal(3, assets.Load<SpriteSheet>("sprites/spin.aseprite").Frames.Count);
            Assert.Equal(3, assets.Load<AsepriteFile>("sprites/spin.aseprite").Frames.Count);
            var firstFrame = assets.Load<ImageData>("sprites/spin.aseprite");
            Assert.Equal(Px.Red, Px.At(firstFrame, 0, 0));
            Assert.Throws<NotSupportedException>(() => assets.Load<SpriteSheet>("sprites/not-aseprite.png"));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
