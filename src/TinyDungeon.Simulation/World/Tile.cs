namespace TinyDungeon.Simulation.World;

/// <summary>Kind of terrain stored in a <see cref="TileMap"/> cell.</summary>
/// <remarks>Stored as a <see cref="byte"/> to keep maps compact.</remarks>
public enum TileType : byte
{
    /// <summary>Nothing; also what out-of-bounds reads return. Not walkable, not drawn.</summary>
    Void = 0,

    /// <summary>Solid rock or masonry. Blocks movement.</summary>
    Wall,

    /// <summary>Open ground.</summary>
    Floor,

    /// <summary>A doorway. Currently always open and walkable.</summary>
    Door,

    /// <summary>Leads to the next dungeon level. Walkable.</summary>
    StairsDown,
}

/// <summary>Rules about <see cref="TileType"/> values.</summary>
public static class TileTypeExtensions
{
    /// <summary>Returns whether entities may stand on tiles of this type.</summary>
    /// <param name="type">The tile type to check.</param>
    public static bool IsWalkable(this TileType type) => type is TileType.Floor or TileType.Door or TileType.StairsDown;
}
