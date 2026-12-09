using Silk.NET.Input;
using TinyDungeon.Core.Math;
using TinyDungeon.Simulation;
using TinyDungeon.Simulation.Commands;

namespace TinyDungeon.Game.Input;

/// <summary>
/// Translates device input into simulation commands, so keys never reach the simulation directly.
/// </summary>
/// <remarks>Change key bindings here; the simulation only ever sees commands such as <see cref="MoveCommand"/>.</remarks>
/// <param name="simulation">Simulation that receives the commands.</param>
public sealed class InputMapper(GameSimulation simulation)
{
    /// <summary>Handles a key press. Movement keys (WASD, arrows, numpad 8/4/6/2) queue a <see cref="MoveCommand"/> for the player.</summary>
    /// <param name="key">The key that was pressed. Unbound keys are ignored.</param>
    public void OnKeyDown(Key key)
    {
        var direction = key switch
        {
            Key.W or Key.Up or Key.Keypad8 => Int2.Up,
            Key.S or Key.Down or Key.Keypad2 => Int2.Down,
            Key.A or Key.Left or Key.Keypad4 => Int2.Left,
            Key.D or Key.Right or Key.Keypad6 => Int2.Right,
            _ => (Int2?)null,
        };

        if (direction is { } dir && simulation.World.Player is { } player)
        {
            simulation.Enqueue(new MoveCommand(player.Id, dir));
        }
    }
}
