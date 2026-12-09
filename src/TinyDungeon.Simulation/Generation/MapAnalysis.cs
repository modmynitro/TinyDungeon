using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>Map queries used by generators and tests.</summary>
public static class MapAnalysis
{
    /// <summary>The four orthogonal steps, the moves entities can make.</summary>
    public static readonly Int2[] Neighbours4 = [Int2.Up, Int2.Right, Int2.Down, Int2.Left];

    /// <summary>
    /// Walking distance (orthogonal steps over walkable tiles) from <paramref name="start"/> to every cell.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="start">Start cell.</param>
    /// <returns>Row-major array of distances; -1 for cells that cannot be reached (or are not walkable).</returns>
    public static int[] WalkingDistances(TileMap map, Int2 start)
    {
        var distances = new int[map.Width * map.Height];
        Array.Fill(distances, -1);
        if (!map.IsWalkable(start))
        {
            return distances;
        }

        var queue = new Queue<Int2>();
        distances[start.Y * map.Width + start.X] = 0;
        queue.Enqueue(start);
        while (queue.TryDequeue(out var p))
        {
            var d = distances[p.Y * map.Width + p.X];
            foreach (var step in Neighbours4)
            {
                var n = p + step;
                if (map.IsWalkable(n) && distances[n.Y * map.Width + n.X] < 0)
                {
                    distances[n.Y * map.Width + n.X] = d + 1;
                    queue.Enqueue(n);
                }
            }
        }
        return distances;
    }

    /// <summary>Returns every walkable cell that cannot be reached from <paramref name="start"/>.</summary>
    /// <param name="map">The map.</param>
    /// <param name="start">Start cell.</param>
    public static IEnumerable<Int2> UnreachableWalkableCells(TileMap map, Int2 start)
    {
        var distances = WalkingDistances(map, start);
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (map[x, y].IsWalkable() && distances[y * map.Width + x] < 0)
                {
                    yield return new Int2(x, y);
                }
            }
        }
    }
}
