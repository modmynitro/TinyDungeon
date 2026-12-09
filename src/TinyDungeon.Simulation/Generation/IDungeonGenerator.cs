using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>Output of an <see cref="IDungeonGenerator"/>.</summary>
/// <param name="Map">The generated terrain.</param>
/// <param name="Rooms">Rooms in generation order; useful for placing monsters and items.</param>
/// <param name="PlayerStart">A walkable cell for the player to start on.</param>
public sealed record GeneratedLevel(TileMap Map, IReadOnlyList<Rect> Rooms, Int2 PlayerStart);

/// <summary>Creates the layout of a dungeon level.</summary>
/// <remarks>
/// Implementations must take all randomness from the given <see cref="Random"/>,
/// so the same seed always gives the same level.
/// </remarks>
public interface IDungeonGenerator
{
    /// <summary>Generates a level.</summary>
    /// <param name="width">Map width in tiles.</param>
    /// <param name="height">Map height in tiles.</param>
    /// <param name="random">The only source of randomness to use.</param>
    /// <returns>The map, its rooms and the player's start position.</returns>
    GeneratedLevel Generate(int width, int height, Random random);
}
