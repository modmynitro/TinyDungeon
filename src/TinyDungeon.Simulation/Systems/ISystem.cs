using TinyDungeon.Core.Time;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Systems;

/// <summary>
/// Game logic that runs once per simulation tick, after queued commands have been applied.
/// </summary>
public interface ISystem
{
    /// <summary>Advances this system by one fixed step.</summary>
    /// <param name="world">World to read and modify.</param>
    /// <param name="time">Timing for this tick; <see cref="GameTime.Delta"/> is the fixed step.</param>
    void Update(GameWorld world, GameTime time);
}
