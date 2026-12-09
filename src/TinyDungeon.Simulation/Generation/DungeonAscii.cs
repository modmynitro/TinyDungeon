using System.Text;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>Draws a generated level as text, for debugging and tests.</summary>
/// <remarks>
/// Legend: <c>#</c> wall, <c>.</c> floor, <c>+</c> door, <c>&gt;</c> stairs down, <c>@</c> player start,
/// <c>M</c> monster (or the first letter of its kind, upper case), <c>$</c> item, space for void.
/// </remarks>
public static class DungeonAscii
{
    /// <summary>Renders the level, one line per map row.</summary>
    /// <param name="level">The level to draw.</param>
    /// <param name="showMonsterKinds">Use the first letter of each monster's kind instead of <c>M</c>.</param>
    /// <returns>The map as text, rows separated by <c>\n</c>.</returns>
    public static string Render(GeneratedLevel level, bool showMonsterKinds = true)
    {
        var map = level.Map;
        var grid = new char[map.Height][];
        for (var y = 0; y < map.Height; y++)
        {
            grid[y] = new char[map.Width];
            for (var x = 0; x < map.Width; x++)
            {
                grid[y][x] = map[x, y] switch
                {
                    TileType.Wall => '#',
                    TileType.Floor => '.',
                    TileType.Door => '+',
                    TileType.StairsDown => '>',
                    _ => ' ',
                };
            }
        }

        foreach (var spawn in level.Spawns)
        {
            grid[spawn.Position.Y][spawn.Position.X] = spawn.Category == SpawnCategory.Item
                ? '$'
                : showMonsterKinds ? char.ToUpperInvariant(spawn.Kind[0]) : 'M';
        }
        grid[level.PlayerStart.Y][level.PlayerStart.X] = '@';

        var sb = new StringBuilder(map.Height * (map.Width + 1));
        foreach (var row in grid)
        {
            sb.Append(row).Append('\n');
        }
        return sb.ToString();
    }
}
