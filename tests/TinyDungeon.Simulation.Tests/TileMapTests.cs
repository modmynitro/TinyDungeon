using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Tests;

public class TileMapTests
{
    [Fact]
    public void NewMap_IsFilledWithFillTile()
    {
        var map = new TileMap(4, 3, TileType.Wall);
        Assert.Equal(TileType.Wall, map[0, 0]);
        Assert.Equal(TileType.Wall, map[3, 2]);
    }

    [Fact]
    public void OutOfBounds_ReadsAsVoid()
    {
        var map = new TileMap(4, 3);
        Assert.Equal(TileType.Void, map[-1, 0]);
        Assert.Equal(TileType.Void, map[4, 0]);
        Assert.False(map.IsWalkable(new Int2(10, 10)));
    }

    [Fact]
    public void Fill_SetsTilesInsideRect()
    {
        var map = new TileMap(5, 5);
        map.Fill(new Rect(1, 1, 2, 2), TileType.Floor);
        Assert.True(map.IsWalkable(new Int2(1, 1)));
        Assert.True(map.IsWalkable(new Int2(2, 2)));
        Assert.False(map.IsWalkable(new Int2(3, 3)));
    }
}
