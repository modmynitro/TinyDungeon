using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.Entities;
using TinyDungeon.Simulation.Systems;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Commands;

/// <summary>
/// Moves an entity one step. Moving into a living entity attacks it instead ("bump to attack").
/// </summary>
/// <param name="Actor">Entity that moves.</param>
/// <param name="Direction">Step to take, normally one of the <see cref="Int2"/> direction constants.</param>
public sealed record MoveCommand(EntityId Actor, Int2 Direction) : IGameCommand
{
    /// <inheritdoc />
    /// <returns>
    /// <see langword="true"/> if the actor moved or attacked; <see langword="false"/> if the actor
    /// does not exist or the target cell is blocked.
    /// </returns>
    public bool Execute(GameWorld world)
    {
        var actor = world.Entities.FirstOrDefault(e => e.Id == Actor);
        if (actor is null)
        {
            return false;
        }

        var target = actor.Position + Direction;
        if (world.EntityAt(target) is { } other && other.IsAlive)
        {
            CombatSystem.Attack(world, actor, other);
            return true;
        }

        return MovementSystem.TryMove(world, actor, Direction);
    }
}
