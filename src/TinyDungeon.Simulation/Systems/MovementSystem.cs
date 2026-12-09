using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.Entities;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Systems;

/// <summary>Grid movement rules.</summary>
public static class MovementSystem
{
    /// <summary>
    /// Moves <paramref name="entity"/> by <paramref name="direction"/> if the target cell is walkable and empty.
    /// </summary>
    /// <param name="world">World the entity lives in.</param>
    /// <param name="entity">Entity to move.</param>
    /// <param name="direction">Offset to apply to the entity's position.</param>
    /// <returns><see langword="true"/> if the entity moved; otherwise <see langword="false"/> and nothing changes.</returns>
    public static bool TryMove(GameWorld world, Entity entity, Int2 direction)
    {
        var target = entity.Position + direction;
        if (!world.Map.IsWalkable(target) || world.EntityAt(target) is not null)
        {
            return false;
        }

        entity.Position = target;
        return true;
    }
}
