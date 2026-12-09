using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.Generation;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Tests;

public class DungeonGeneratorTests
{
    public static TheoryData<int, int, int> Seeds()
    {
        var data = new TheoryData<int, int, int>();
        for (var seed = 0; seed < 200; seed++)
        {
            data.Add(seed, 64, 48);
        }
        data.Add(1, 30, 20);   // small
        data.Add(2, 120, 80);  // large
        data.Add(3, 100, 12);  // long and thin
        return data;
    }

    private static GeneratedLevel Generate(int seed, int width = 64, int height = 48, int depth = 1)
        => new BspDungeonGenerator { Depth = depth }.Generate(width, height, new Random(seed));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Level_SatisfiesInvariants(int seed, int width, int height)
    {
        var level = Generate(seed, width, height);
        var map = level.Map;

        // Size; nothing walkable on the map edge.
        Assert.Equal((width, height), (map.Width, map.Height));
        for (var x = 0; x < width; x++)
        {
            Assert.False(map.IsWalkable(new Int2(x, 0)));
            Assert.False(map.IsWalkable(new Int2(x, height - 1)));
        }
        for (var y = 0; y < height; y++)
        {
            Assert.False(map.IsWalkable(new Int2(0, y)));
            Assert.False(map.IsWalkable(new Int2(width - 1, y)));
        }

        // Walls only around rooms/corridors: every walkable tile is fully enclosed (no Void next to it,
        // diagonals included), and every wall touches something walkable.
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var p = new Int2(x, y);
                var neighbours = Enumerable.Range(-1, 3).SelectMany(dy => Enumerable.Range(-1, 3).Select(dx => p + new Int2(dx, dy))).Where(n => n != p).ToList();
                if (map.IsWalkable(p))
                {
                    Assert.DoesNotContain(neighbours, n => map[n] == TileType.Void);
                }
                else if (map[p] == TileType.Wall)
                {
                    Assert.Contains(neighbours, n => map.IsWalkable(n));
                }
            }
        }

        // Everything walkable is reachable from the start.
        Assert.True(map.IsWalkable(level.PlayerStart));
        Assert.Empty(MapAnalysis.UnreachableWalkableCells(map, level.PlayerStart));

        // Exactly one start room; stairs in the exit room, away from the start.
        Assert.Single(level.Rooms, r => r.Type == RoomType.Start);
        Assert.Equal(level.Rooms.Single(r => r.Type == RoomType.Start).Center, level.PlayerStart);
        if (level.Rooms.Count > 1)
        {
            var exit = Assert.NotNull(level.Exit);
            Assert.Equal(TileType.StairsDown, map[exit]);
            Assert.Equal(exit, level.Rooms.Single(r => r.Type == RoomType.Exit).Center);
            Assert.NotEqual(level.PlayerStart, exit);
        }

        // Rooms are inside the map, don't overlap, and have ids matching their index.
        for (var i = 0; i < level.Rooms.Count; i++)
        {
            var room = level.Rooms[i];
            Assert.Equal(i, room.Id);
            Assert.True(room.Bounds.Left >= 1 && room.Bounds.Top >= 1 && room.Bounds.Right <= width - 1 && room.Bounds.Bottom <= height - 1);
            for (var j = i + 1; j < level.Rooms.Count; j++)
            {
                Assert.False(room.Bounds.Intersects(level.Rooms[j].Bounds), $"rooms {i} and {j} overlap");
            }
        }

        // Doors sit in a wall line, never next to another door.
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (map[x, y] != TileType.Door)
                {
                    continue;
                }
                var p = new Int2(x, y);
                var horizontalWall = map[p + Int2.Left] == TileType.Wall && map[p + Int2.Right] == TileType.Wall;
                var verticalWall = map[p + Int2.Up] == TileType.Wall && map[p + Int2.Down] == TileType.Wall;
                Assert.True(horizontalWall || verticalWall, $"door at {p} is not in a wall");
                Assert.DoesNotContain(MapAnalysis.Neighbours4, step => map[p + step] == TileType.Door);
            }
        }

        // Spawns: on floor, unique, not on start/stairs, no monsters in the start room.
        var positions = level.Spawns.Select(s => s.Position).ToList();
        Assert.Equal(positions.Count, positions.Distinct().Count());
        foreach (var spawn in level.Spawns)
        {
            Assert.Equal(TileType.Floor, map[spawn.Position]);
            Assert.NotEqual(level.PlayerStart, spawn.Position);
            Assert.True(level.Rooms[spawn.RoomId].Bounds.Contains(spawn.Position));
            if (spawn.Category == SpawnCategory.Monster)
            {
                Assert.NotEqual(RoomType.Start, level.Rooms[spawn.RoomId].Type);
            }
        }
    }

    [Fact]
    public void SameSeed_GivesSameLevel()
    {
        var a = Generate(1234);
        var b = Generate(1234);

        Assert.Equal(DungeonAscii.Render(a), DungeonAscii.Render(b));
        Assert.Equal(a.Spawns, b.Spawns);
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentLevels()
    {
        Assert.NotEqual(DungeonAscii.Render(Generate(1)), DungeonAscii.Render(Generate(2)));
    }

    [Fact]
    public void TypicalLevel_HasManyRoomsLoopsDoorsAndMonsters()
    {
        var level = Generate(7);

        Assert.InRange(level.Rooms.Count, 10, 40);
        var corridorEdges = level.Rooms.Sum(r => r.Connections.Count) / 2;
        Assert.True(corridorEdges >= level.Rooms.Count - 1, "rooms must be connected (spanning tree)");
        Assert.Contains(level.Spawns, s => s.Category == SpawnCategory.Monster);
        var doors = Enumerable.Range(0, level.Map.Height)
            .SelectMany(y => Enumerable.Range(0, level.Map.Width).Select(x => level.Map[x, y]))
            .Count(t => t == TileType.Door);
        Assert.True(doors > 0);
    }

    [Fact]
    public void Exit_IsTheFarthestRoomByWalkingDistance()
    {
        var level = Generate(99);
        var distances = MapAnalysis.WalkingDistances(level.Map, level.PlayerStart);
        int Dist(Int2 p) => distances[p.Y * level.Map.Width + p.X];

        var exitDistance = Dist(level.Exit!.Value);
        Assert.All(level.Rooms, r => Assert.True(Dist(r.Center) <= exitDistance));
    }

    [Fact]
    public void DeadEndRooms_AreTreasureRooms_WithItems()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var level = Generate(seed);
            foreach (var room in level.Rooms.Where(r => r.Type == RoomType.Treasure))
            {
                Assert.Single(room.Connections);
                Assert.Contains(level.Spawns, s => s.RoomId == room.Id && s.Category == SpawnCategory.Item);
            }
        }
    }

    [Fact]
    public void Depth_GatesMonstersAndIncreasesDensity()
    {
        var shallow = Enumerable.Range(0, 30).SelectMany(s => Generate(s, depth: 1).Spawns).Where(s => s.Category == SpawnCategory.Monster).ToList();
        var deep = Enumerable.Range(0, 30).SelectMany(s => Generate(s, depth: 5).Spawns).Where(s => s.Category == SpawnCategory.Monster).ToList();

        Assert.DoesNotContain(shallow, s => s.Kind == "ogre");
        Assert.Contains(deep, s => s.Kind == "ogre");
        Assert.True(deep.Count > shallow.Count);
    }

    [Fact]
    public void OnlyEnclosingWallsOff_KeepsSolidRock()
    {
        var level = new BspDungeonGenerator { OnlyEnclosingWalls = false }.Generate(64, 48, new Random(3));

        Assert.Equal(TileType.Wall, level.Map[0, 0]);
        Assert.DoesNotContain(Enumerable.Range(0, 48).SelectMany(y => Enumerable.Range(0, 64).Select(x => level.Map[x, y])), t => t == TileType.Void);
    }

    [Fact]
    public void TinyMap_FallsBackToSingleRoom()
    {
        var level = new BspDungeonGenerator().Generate(7, 7, new Random(0));

        var room = Assert.Single(level.Rooms);
        Assert.Equal(RoomType.Start, room.Type);
        Assert.Null(level.Exit);
        Assert.True(level.Map.IsWalkable(level.PlayerStart));
    }

    [Fact]
    public void SpawnTable_RespectsWeightsAndDepth()
    {
        var table = new SpawnTable([new SpawnEntry("common", 9), new SpawnEntry("rare", 1), new SpawnEntry("deep", 100, MinDepth: 2)]);
        var random = new Random(0);

        var picks = Enumerable.Range(0, 10_000).Select(_ => table.Pick(random, depth: 1)!.Kind).ToList();

        Assert.DoesNotContain("deep", picks);
        Assert.InRange(picks.Count(k => k == "rare"), 800, 1200);
        Assert.Null(new SpawnTable([new SpawnEntry("deep", 1, MinDepth: 3)]).Pick(random, depth: 1));
    }

    [Fact]
    public void Simulation_SpawnsGeneratedMonsters()
    {
        var sim = new GameSimulation(seed: 5);

        var monsterSpawns = sim.Level.Spawns.Where(s => s.Category == SpawnCategory.Monster).ToList();
        Assert.NotEmpty(monsterSpawns);
        Assert.Equal(monsterSpawns.Count + 1, sim.World.Entities.Count); // + player
        foreach (var spawn in monsterSpawns)
        {
            var entity = sim.World.EntityAt(spawn.Position);
            Assert.NotNull(entity);
            Assert.Equal(spawn.Kind, entity.Kind);
            Assert.Equal(spawn.Entry.MaxHealth, entity.Health.Max);
        }
    }
}
