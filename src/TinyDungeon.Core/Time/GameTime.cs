namespace TinyDungeon.Core.Time;

/// <summary>
/// Timing information passed to simulation ticks and render frames.
/// </summary>
/// <remarks>
/// For simulation ticks <see cref="Delta"/> is always the fixed step; for render frames it is the
/// real (clamped) frame time.
/// </remarks>
/// <param name="Delta">Seconds since the previous step.</param>
/// <param name="Total">Seconds elapsed since the clock started.</param>
/// <param name="Frame">Monotonic step counter, starting at 0.</param>
public readonly record struct GameTime(double Delta, double Total, long Frame);
