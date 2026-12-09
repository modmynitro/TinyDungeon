using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>
/// Simple roguelike generator: places random rectangular rooms that don't overlap,
/// and links each new room to the previous one with an L-shaped corridor.
/// </summary>
/// <remarks>
/// Every room is reachable from the first one. The player starts in the first room
/// and the stairs down are placed in the last one. Places no doors and spawns nothing;
/// handy for tests. The game uses <see cref="BspDungeonGenerator"/>.
/// </remarks>
public sealed class RoomsAndCorridorsGenerator : IDungeonGenerator
{
    /// <summary>Upper limit on the number of rooms. Fewer are placed if the map fills up.</summary>
    public int MaxRooms { get; init; } = 12;

    /// <summary>Smallest room width/height in tiles, inclusive.</summary>
    public int MinRoomSize { get; init; } = 4;

    /// <summary>Largest room width/height in tiles, inclusive.</summary>
    public int MaxRoomSize { get; init; } = 10;

    /// <inheritdoc />
    /// <remarks>
    /// If no room fits (the map is smaller than <see cref="MinRoomSize"/>), the whole interior
    /// becomes a single room so the result is always playable.
    /// </remarks>
    public GeneratedLevel Generate(int width, int height, Random random)
    {
        var map = new TileMap(width, height, TileType.Wall);
        var rooms = new List<Rect>();

        // Try a few times per room; a candidate is thrown away when it overlaps an existing room
        // or touches one (rooms are inflated by 1, so a wall always separates them).
        for (var attempt = 0; attempt < MaxRooms * 4 && rooms.Count < MaxRooms; attempt++)
        {
            var w = random.Next(MinRoomSize, MaxRoomSize + 1);
            var h = random.Next(MinRoomSize, MaxRoomSize + 1);
            if (w >= width - 2 || h >= height - 2)
            {
                continue;
            }

            // Keep a one-tile wall border around the map edge.
            var room = new Rect(random.Next(1, width - w - 1), random.Next(1, height - h - 1), w, h);
            if (rooms.Any(r => r.Inflate(1).Intersects(room)))
            {
                continue;
            }

            map.Fill(room, TileType.Floor);
            if (rooms.Count > 0)
            {
                Connect(map, rooms[^1].Center, room.Center, random.Next(2) == 0);
            }
            rooms.Add(room);
        }

        if (rooms.Count == 0)
        {
            // Map too small for the configured room sizes: fall back to one open room.
            var room = new Rect(1, 1, width - 2, height - 2);
            map.Fill(room, TileType.Floor);
            rooms.Add(room);
        }

        Int2? exit = null;
        if (rooms.Count > 1)
        {
            exit = rooms[^1].Center;
            map[exit.Value] = TileType.StairsDown;
        }

        var dungeonRooms = rooms.Select((r, i) => new DungeonRoom(i, r)).ToList();
        for (var i = 1; i < dungeonRooms.Count; i++)
        {
            dungeonRooms[i].Connect(dungeonRooms[i - 1]);
        }
        dungeonRooms[0].Type = RoomType.Start;
        if (dungeonRooms.Count > 1)
        {
            dungeonRooms[^1].Type = RoomType.Exit;
        }

        return new GeneratedLevel(map, dungeonRooms, rooms[0].Center, exit, []);
    }

    /// <summary>Carves an L-shaped corridor from <paramref name="a"/> to <paramref name="b"/>.</summary>
    private static void Connect(TileMap map, Int2 a, Int2 b, bool horizontalFirst)
    {
        var corner = horizontalFirst ? new Int2(b.X, a.Y) : new Int2(a.X, b.Y);
        Carve(map, a, corner);
        Carve(map, corner, b);
    }

    /// <summary>
    /// Turns walls into floor along a straight line (horizontal or vertical) from
    /// <paramref name="from"/> to <paramref name="to"/>, both ends included. Other tiles are left alone.
    /// </summary>
    private static void Carve(TileMap map, Int2 from, Int2 to)
    {
        var step = new Int2(System.Math.Sign(to.X - from.X), System.Math.Sign(to.Y - from.Y));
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
}
