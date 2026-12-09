using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Commands;

/// <summary>
/// An intent from outside the simulation: player input, AI, network or replay.
/// </summary>
/// <remarks>
/// The simulation never reads keyboard state directly. Hosts queue commands with
/// <see cref="GameSimulation.Enqueue"/>, and they are applied on the next tick.
/// Implementations should be immutable and refer to entities by <see cref="Entities.EntityId"/>.
/// </remarks>
public interface IGameCommand
{
    /// <summary>Applies the command to the world.</summary>
    /// <param name="world">World to modify.</param>
    /// <returns>
    /// <see langword="true"/> if the action happened and used up the actor's turn;
    /// <see langword="false"/> if it was invalid (e.g. walking into a wall) and nothing changed.
    /// </returns>
    bool Execute(GameWorld world);
}
