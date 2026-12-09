using TinyDungeon.Core.Time;
using TinyDungeon.Game.View;
using TinyDungeon.Simulation;

namespace TinyDungeon.Game;

/// <summary>
/// Runs the simulation at a fixed rate and renders at whatever rate the display allows.
/// </summary>
/// <remarks>
/// Each frame, real elapsed time is added to an accumulator, and the simulation ticks in
/// <see cref="FixedStep"/> increments until the accumulator is drained. The game logic therefore behaves
/// the same at 30, 60 or 144 fps, which keeps it deterministic.
/// </remarks>
/// <param name="simulation">Game logic to advance.</param>
/// <param name="presenter">Draws the world after each round of simulation ticks.</param>
public sealed class GameLoop(GameSimulation simulation, WorldPresenter presenter)
{
    /// <summary>Length of one simulation tick in seconds (60 Hz).</summary>
    public const double FixedStep = 1.0 / 60.0;
    /// <summary>
    /// Longest frame time that is fed into the accumulator. After a long stall (debugger break, window drag)
    /// the game slows down instead of running hundreds of catch-up ticks (the "spiral of death").
    /// </summary>
    private const double MaxFrameTime = 0.25;

    private double _accumulator;
    private double _simTime;
    private long _simFrame;
    private double _realTime;
    private long _renderFrame;

    /// <summary>Advances the simulation as needed and renders one frame. Call once per window render event.</summary>
    /// <param name="delta">Real seconds since the previous frame.</param>
    public void Frame(double delta)
    {
        delta = Math.Min(delta, MaxFrameTime);
        _accumulator += delta;
        _realTime += delta;

        while (_accumulator >= FixedStep)
        {
            simulation.Tick(new GameTime(FixedStep, _simTime, _simFrame++));
            _simTime += FixedStep;
            _accumulator -= FixedStep;
        }

        // How far we are between the last tick and the next one (0..1). Presenters can use it
        // to interpolate positions so movement looks smooth at frame rates above 60 Hz.
        var alpha = (float)(_accumulator / FixedStep);
        presenter.Draw(new GameTime(delta, _realTime, _renderFrame++), alpha);
    }
}
