using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>
/// Generates a dungeon level: rooms spread out with binary space partitioning (BSP),
/// joined by corridors, with doors, a start room, an exit and monster/item spawns.
/// </summary>
/// <remarks>
/// <para>Steps:</para>
/// <list type="number">
/// <item>Recursively split the map into partitions (BSP) until they are close to <see cref="MinPartitionSize"/>.</item>
/// <item>Put one randomly sized room inside each partition, so rooms never overlap and are spread evenly.</item>
/// <item>Join all rooms with a minimum spanning tree (shortest total corridor length), so every room is reachable.</item>
/// <item>Add a few extra corridors between nearby rooms (<see cref="ExtraConnectionChance"/>) so the dungeon has loops.</item>
/// <item>Carve L-shaped corridors and put doors where corridors enter rooms.</item>
/// <item>Pick the start room, place the stairs in the room farthest away by walking distance, mark dead ends as treasure rooms.</item>
/// <item>Fill rooms with monsters and items from <see cref="Monsters"/> and <see cref="Items"/>, scaled by <see cref="Depth"/>.</item>
/// <item>If <see cref="OnlyEnclosingWalls"/> is set, turn every wall that doesn't touch a room or corridor into <see cref="TileType.Void"/>.</item>
/// </list>
/// <para>Deterministic: the same <see cref="Random"/> seed and settings always give the same level.</para>
/// </remarks>
public sealed class BspDungeonGenerator : IDungeonGenerator
{
    /// <summary>Dungeon depth (1 = first level). Deeper levels get more and tougher monsters.</summary>
    public int Depth { get; init; } = 1;

    /// <summary>Partitions are not split below this size (in tiles, walls included). Larger values give fewer, bigger rooms.</summary>
    public int MinPartitionSize { get; init; } = 10;

    /// <summary>Smallest room width/height (floor tiles).</summary>
    public int MinRoomSize { get; init; } = 4;

    /// <summary>Largest room width/height (floor tiles).</summary>
    public int MaxRoomSize { get; init; } = 12;

    /// <summary>Chance (0..1) to add an extra corridor between two neighbouring rooms that are not yet connected.</summary>
    public double ExtraConnectionChance { get; init; } = 0.2;

    /// <summary>Chance (0..1) that a corridor entrance into a room gets a door.</summary>
    public double DoorChance { get; init; } = 0.5;

    /// <summary>Monsters per floor tile in normal rooms at depth 1, before the depth bonus.</summary>
    public double MonsterDensity { get; init; } = 1.0 / 30.0;

    /// <summary>Chance (0..1) that a normal room contains an item.</summary>
    public double ItemChance { get; init; } = 0.35;

    /// <summary>
    /// Keep only the walls directly around rooms and corridors (including diagonal corners);
    /// all other rock becomes <see cref="TileType.Void"/>. On by default.
    /// </summary>
    public bool OnlyEnclosingWalls { get; init; } = true;

    /// <summary>Monsters to pick from.</summary>
    public SpawnTable Monsters { get; init; } = SpawnTable.DefaultMonsters;

    /// <summary>Items to pick from.</summary>
    public SpawnTable Items { get; init; } = SpawnTable.DefaultItems;

    /// <inheritdoc />
    /// <exception cref="ArgumentOutOfRangeException">The map is smaller than 5×5.</exception>
    public GeneratedLevel Generate(int width, int height, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 5);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 5);

        var map = new TileMap(width, height, TileType.Wall);

        // 1-2. Partition the interior (keeping a solid border) and put a room in each partition.
        var partitions = new List<Rect>();
        Split(new Rect(1, 1, width - 2, height - 2), random, partitions);
        var rooms = new List<DungeonRoom>();
        foreach (var partition in partitions)
        {
            if (TryPlaceRoom(partition, random) is { } bounds)
            {
                rooms.Add(new DungeonRoom(rooms.Count, bounds));
            }
        }
        if (rooms.Count == 0)
        {
            // Map too small for MinRoomSize: one room filling the interior.
            rooms.Add(new DungeonRoom(0, new Rect(1, 1, width - 2, height - 2)));
        }
        foreach (var room in rooms)
        {
            map.Fill(room.Bounds, TileType.Floor);
        }

        // 3-5. Connect the rooms and carve corridors and doors.
        foreach (var (a, b) in ChooseConnections(rooms, random))
        {
            a.Connect(b);
            CarveCorridor(map, a.Center, b.Center, horizontalFirst: random.Next(2) == 0);
        }
        PlaceDoors(map, rooms, random);

        // 6. Start, exit and treasure rooms.
        var start = rooms[random.Next(rooms.Count)];
        start.Type = RoomType.Start;
        var playerStart = start.Center;

        Int2? exit = null;
        if (rooms.Count > 1)
        {
            var distances = MapAnalysis.WalkingDistances(map, playerStart);
            var exitRoom = rooms.Where(r => r != start).MaxBy(r => distances[r.Center.Y * width + r.Center.X])!;
            exitRoom.Type = RoomType.Exit;
            exit = exitRoom.Center;
            map[exit.Value] = TileType.StairsDown;
        }
        foreach (var room in rooms.Where(r => r.Type == RoomType.Normal && r.Connections.Count == 1))
        {
            room.Type = RoomType.Treasure;
        }

        // 7. Monsters and items.
        var spawns = PlaceSpawns(map, rooms, playerStart, exit, random);

        // 8. Strip solid rock that isn't next to anything walkable.
        if (OnlyEnclosingWalls)
        {
            RemoveHiddenWalls(map);
        }

        return new GeneratedLevel(map, rooms, playerStart, exit, spawns);
    }

    /// <summary>
    /// Turns every wall with no walkable tile among its 8 neighbours into <see cref="TileType.Void"/>,
    /// leaving a one-tile wall shell around rooms and corridors.
    /// </summary>
    /// <param name="map">The map to modify.</param>
    /// <remarks>Uses only the original map state, so removing one wall never affects the decision for another.</remarks>
    public static void RemoveHiddenWalls(TileMap map)
    {
        var hidden = new List<Int2>();
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var p = new Int2(x, y);
                if (map[p] == TileType.Wall && !TouchesWalkable(map, p))
                {
                    hidden.Add(p);
                }
            }
        }
        foreach (var p in hidden)
        {
            map[p] = TileType.Void;
        }

        static bool TouchesWalkable(TileMap map, Int2 p)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dy != 0) && map.IsWalkable(p + new Int2(dx, dy)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    /// <summary>Recursively splits <paramref name="area"/> and collects the leaf partitions.</summary>
    private void Split(Rect area, Random random, List<Rect> leaves)
    {
        var canSplitH = area.Width >= MinPartitionSize * 2;
        var canSplitV = area.Height >= MinPartitionSize * 2;
        if (!canSplitH && !canSplitV)
        {
            leaves.Add(area);
            return;
        }

        // Prefer cutting across the longer side so partitions stay roughly square.
        bool vertical; // true = vertical cut line (split the width)
        if (canSplitH && canSplitV)
        {
            vertical = area.Width > area.Height * 1.25 || (area.Height <= area.Width * 1.25 && random.Next(2) == 0);
        }
        else
        {
            vertical = canSplitH;
        }

        if (vertical)
        {
            var cut = random.Next(MinPartitionSize, area.Width - MinPartitionSize + 1);
            Split(new Rect(area.X, area.Y, cut, area.Height), random, leaves);
            Split(new Rect(area.X + cut, area.Y, area.Width - cut, area.Height), random, leaves);
        }
        else
        {
            var cut = random.Next(MinPartitionSize, area.Height - MinPartitionSize + 1);
            Split(new Rect(area.X, area.Y, area.Width, cut), random, leaves);
            Split(new Rect(area.X, area.Y + cut, area.Width, area.Height - cut), random, leaves);
        }
    }

    /// <summary>
    /// Picks a random room inside a partition, leaving a one-tile margin so neighbouring rooms
    /// are always separated by at least two walls.
    /// </summary>
    private Rect? TryPlaceRoom(Rect partition, Random random)
    {
        var maxW = Math.Min(MaxRoomSize, partition.Width - 2);
        var maxH = Math.Min(MaxRoomSize, partition.Height - 2);
        if (maxW < MinRoomSize || maxH < MinRoomSize)
        {
            return null;
        }

        var w = random.Next(MinRoomSize, maxW + 1);
        var h = random.Next(MinRoomSize, maxH + 1);
        var x = random.Next(partition.X + 1, partition.Right - w);
        var y = random.Next(partition.Y + 1, partition.Bottom - h);
        return new Rect(x, y, w, h);
    }

    /// <summary>Minimum spanning tree over room centers (Prim's algorithm), plus some extra edges for loops.</summary>
    private List<(DungeonRoom A, DungeonRoom B)> ChooseConnections(List<DungeonRoom> rooms, Random random)
    {
        static int Distance(DungeonRoom a, DungeonRoom b)
            => Math.Abs(a.Center.X - b.Center.X) + Math.Abs(a.Center.Y - b.Center.Y);

        var edges = new List<(DungeonRoom, DungeonRoom)>();
        if (rooms.Count < 2)
        {
            return edges;
        }

        var inTree = new bool[rooms.Count];
        var bestDistance = Enumerable.Repeat(int.MaxValue, rooms.Count).ToArray();
        var bestParent = new int[rooms.Count];
        bestDistance[0] = 0;
        for (var step = 0; step < rooms.Count; step++)
        {
            var next = -1;
            for (var i = 0; i < rooms.Count; i++)
            {
                if (!inTree[i] && (next < 0 || bestDistance[i] < bestDistance[next]))
                {
                    next = i;
                }
            }
            inTree[next] = true;
            if (step > 0)
            {
                edges.Add((rooms[bestParent[next]], rooms[next]));
            }
            for (var i = 0; i < rooms.Count; i++)
            {
                var d = Distance(rooms[next], rooms[i]);
                if (!inTree[i] && d < bestDistance[i])
                {
                    bestDistance[i] = d;
                    bestParent[i] = next;
                }
            }
        }

        // Loops: each room may get one extra corridor to one of its two nearest rooms it isn't linked to yet.
        foreach (var room in rooms)
        {
            if (random.NextDouble() >= ExtraConnectionChance)
            {
                continue;
            }
            var candidate = rooms
                .Where(o => o != room && !edges.Contains((room, o)) && !edges.Contains((o, room)))
                .OrderBy(o => Distance(room, o))
                .ThenBy(o => o.Id)
                .Take(2)
                .ToList();
            if (candidate.Count > 0)
            {
                edges.Add((room, candidate[random.Next(candidate.Count)]));
            }
        }

        return edges;
    }

    /// <summary>Carves an L-shaped, one-tile-wide corridor between two cells. Only walls are changed.</summary>
    private static void CarveCorridor(TileMap map, Int2 from, Int2 to, bool horizontalFirst)
    {
        var corner = horizontalFirst ? new Int2(to.X, from.Y) : new Int2(from.X, to.Y);
        CarveLine(map, from, corner);
        CarveLine(map, corner, to);
    }

    private static void CarveLine(TileMap map, Int2 from, Int2 to)
    {
        var step = new Int2(Math.Sign(to.X - from.X), Math.Sign(to.Y - from.Y));
        for (var p = from; ; p += step)
        {
            if (map[p] == TileType.Wall)
            {
                map[p] = TileType.Floor;
            }
            if (p == to)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Puts doors on corridor tiles right outside a room's edge, where the corridor runs through a
    /// wall (walls on both sides along the room's edge). Corners, wide openings and tiles next to
    /// another door stay open.
    /// </summary>
    private void PlaceDoors(TileMap map, List<DungeonRoom> rooms, Random random)
    {
        foreach (var room in rooms)
        {
            var ring = room.Bounds.Inflate(1);
            for (var x = ring.Left + 1; x < ring.Right - 1; x++)
            {
                TryDoor(map, new Int2(x, ring.Top), Int2.Right, random);
                TryDoor(map, new Int2(x, ring.Bottom - 1), Int2.Right, random);
            }
            for (var y = ring.Top + 1; y < ring.Bottom - 1; y++)
            {
                TryDoor(map, new Int2(ring.Left, y), Int2.Down, random);
                TryDoor(map, new Int2(ring.Right - 1, y), Int2.Down, random);
            }
        }
    }

    private void TryDoor(TileMap map, Int2 p, Int2 along, Random random)
    {
        if (map[p] == TileType.Floor
            && map[p + along] == TileType.Wall
            && map[p - along] == TileType.Wall
            && !MapAnalysis.Neighbours4.Any(step => map[p + step] == TileType.Door) // no double doors when rooms are close
            && random.NextDouble() < DoorChance)
        {
            map[p] = TileType.Door;
        }
    }

    private List<SpawnPoint> PlaceSpawns(TileMap map, List<DungeonRoom> rooms, Int2 playerStart, Int2? exit, Random random)
    {
        var spawns = new List<SpawnPoint>();
        var taken = new HashSet<Int2> { playerStart };
        if (exit is { } e)
        {
            taken.Add(e);
        }

        // Deeper levels: 25% more monsters per level.
        var density = MonsterDensity * (1 + 0.25 * (Depth - 1));

        foreach (var room in rooms)
        {
            int monsters, items;
            switch (room.Type)
            {
                case RoomType.Start:
                    monsters = 0;
                    items = 0;
                    break;
                case RoomType.Treasure:
                    monsters = 1;
                    items = random.Next(2, 4);
                    break;
                default:
                    var expected = room.Area * density;
                    monsters = (int)expected + (random.NextDouble() < expected - (int)expected ? 1 : 0);
                    items = random.NextDouble() < ItemChance ? 1 : 0;
                    break;
            }

            AddSpawns(room, monsters, Monsters, SpawnCategory.Monster);
            AddSpawns(room, items, Items, SpawnCategory.Item);
        }
        return spawns;

        void AddSpawns(DungeonRoom room, int count, SpawnTable table, SpawnCategory category)
        {
            for (var i = 0; i < count; i++)
            {
                if (table.Pick(random, Depth) is not { } entry || FreeCell(room) is not { } cell)
                {
                    return;
                }
                taken.Add(cell);
                spawns.Add(new SpawnPoint(entry, cell, category, room.Id));
            }
        }

        Int2? FreeCell(DungeonRoom room)
        {
            // A few random tries, then give up (the room is full enough).
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var cell = new Int2(random.Next(room.Bounds.Left, room.Bounds.Right), random.Next(room.Bounds.Top, room.Bounds.Bottom));
                if (map[cell] == TileType.Floor && !taken.Contains(cell))
                {
                    return cell;
                }
            }
            return null;
        }
    }
}
