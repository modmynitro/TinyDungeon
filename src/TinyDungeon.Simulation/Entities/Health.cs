namespace TinyDungeon.Simulation.Entities;

/// <summary>Immutable hit-point pair. Operations return a new value; assign it back to the entity.</summary>
/// <param name="Current">Remaining hit points, between 0 and <paramref name="Max"/>.</param>
/// <param name="Max">Upper limit for healing.</param>
public readonly record struct Health(int Current, int Max)
{
    /// <summary>Subtracts damage, clamped at zero.</summary>
    /// <param name="amount">Hit points to remove.</param>
    /// <returns>The reduced health.</returns>
    public Health Damage(int amount) => this with { Current = System.Math.Max(0, Current - amount) };

    /// <summary>Adds hit points, clamped at <see cref="Max"/>.</summary>
    /// <param name="amount">Hit points to restore.</param>
    /// <returns>The increased health.</returns>
    public Health Heal(int amount) => this with { Current = System.Math.Min(Max, Current + amount) };
}
