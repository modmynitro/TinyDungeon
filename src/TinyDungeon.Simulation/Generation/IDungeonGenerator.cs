using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Generation;

/// <summary>Output of an <see cref="IDungeonGenerator"/>.</summary>
/// <param name="Map">The generated terrain.</param>
/// <param name="Rooms">All rooms, with their role and connections. <see cref="DungeonRoom.Id"/> is the index in this list.</param>
/// <param name="PlayerStart">A walkable cell for the player to start on.</param>
/// <param name="Exit">Position of the stairs down, or <see langword="null"/> if the level has none.</param>
/// <param name="Spawns">Monsters and items to place, all on distinct walkable cells.</param>
public sealed record GeneratedLevel(
    TileMap Map,
    IReadOnlyList<DungeonRoom> Rooms,
    Int2 PlayerStart,
    Int2? Exit,
    IReadOnlyList<SpawnPoint> Spawns);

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
    /// <returns>The map, its rooms, the player's start position, the exit and what to spawn.</returns>
    GeneratedLevel Generate(int width, int height, Random random);
}
