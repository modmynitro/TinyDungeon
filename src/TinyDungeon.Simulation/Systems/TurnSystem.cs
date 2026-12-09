using TinyDungeon.Simulation.Commands;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Systems;

/// <summary>
/// Turn scheduling: the player acts, then every other entity gets one turn.
/// </summary>
/// <remarks>
/// The world only advances when the player does something valid, so it waits for input
/// even though the simulation itself ticks at a fixed rate.
/// </remarks>
public sealed class TurnSystem
{
    /// <summary>Number of completed turns (valid player actions).</summary>
    public long TurnNumber { get; private set; }

    /// <summary>Executes a player command and, if it succeeded, runs the monsters' turns.</summary>
    /// <param name="world">World to act on.</param>
    /// <param name="command">The player's intended action.</param>
    /// <returns><see langword="true"/> if a turn passed; <see langword="false"/> if the command was invalid.</returns>
    public bool TryPlayerAction(GameWorld world, IGameCommand command)
    {
        if (!command.Execute(world))
        {
            return false;
        }

        RunMonsterTurns(world);
        TurnNumber++;
        return true;
    }

    private static void RunMonsterTurns(GameWorld world)
    {
        // TODO: monster AI (chase / wander) producing IGameCommands.
        _ = world;
    }
}
