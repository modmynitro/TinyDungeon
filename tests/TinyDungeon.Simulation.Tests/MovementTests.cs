using TinyDungeon.Core.Math;
using TinyDungeon.Core.Time;
using TinyDungeon.Simulation.Commands;
using TinyDungeon.Simulation.Generation;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Tests;

public class MovementTests
{
    private static GameWorld OpenRoom()
    {
        var map = new TileMap(5, 5, TileType.Wall);
        map.Fill(new Rect(1, 1, 3, 3), TileType.Floor);
        return new GameWorld(map);
    }

    [Fact]
    public void Move_OntoFloor_Succeeds()
    {
        var world = OpenRoom();
        var player = world.Spawn("player", new Int2(2, 2), 10, isPlayer: true);

        Assert.True(new MoveCommand(player.Id, Int2.Right).Execute(world));
        Assert.Equal(new Int2(3, 2), player.Position);
    }

    [Fact]
    public void Move_IntoWall_IsBlocked()
    {
        var world = OpenRoom();
        var player = world.Spawn("player", new Int2(1, 1), 10, isPlayer: true);

        Assert.False(new MoveCommand(player.Id, Int2.Left).Execute(world));
        Assert.Equal(new Int2(1, 1), player.Position);
    }

    [Fact]
    public void Move_IntoMonster_Attacks()
    {
        var world = OpenRoom();
        var player = world.Spawn("player", new Int2(1, 1), 10, isPlayer: true);
        var rat = world.Spawn("rat", new Int2(2, 1), 3);

        Assert.True(new MoveCommand(player.Id, Int2.Right).Execute(world));
        Assert.Equal(new Int2(1, 1), player.Position);
        Assert.Equal(2, rat.Health.Current);
    }

    [Fact]
    public void Simulation_WithSameSeed_IsDeterministic()
    {
        var a = new GameSimulation(seed: 42);
        var b = new GameSimulation(seed: 42);

        Assert.Equal(a.World.Player!.Position, b.World.Player!.Position);
        for (var y = 0; y < a.World.Map.Height; y++)
        {
            for (var x = 0; x < a.World.Map.Width; x++)
            {
                Assert.Equal(a.World.Map[x, y], b.World.Map[x, y]);
            }
        }
    }

    [Fact]
    public void Simulation_AppliesQueuedCommandsOnTick()
    {
        var sim = new GameSimulation(seed: 1, new RoomsAndCorridorsGenerator());
        var player = sim.World.Player!;
        var start = player.Position;
        var dir = new[] { Int2.Up, Int2.Down, Int2.Left, Int2.Right }
            .First(d => sim.World.Map.IsWalkable(start + d));

        sim.Enqueue(new MoveCommand(player.Id, dir));
        Assert.Equal(start, player.Position); // nothing happens until Tick

        sim.Tick(new GameTime(1 / 60.0, 0, 0));
        Assert.Equal(start + dir, player.Position);
        Assert.Equal(1, sim.Turn);
    }

    [Fact]
    public void Generator_PlayerStartsOnWalkableTile()
    {
        var level = new RoomsAndCorridorsGenerator().Generate(64, 48, new Random(7));
        Assert.True(level.Map.IsWalkable(level.PlayerStart));
        Assert.NotEmpty(level.Rooms);
    }
}
