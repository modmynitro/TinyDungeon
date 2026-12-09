namespace TinyDungeon.Core.Math;

/// <summary>
/// Integer 2D vector used for grid and tile coordinates.
/// </summary>
/// <remarks>
/// Uses screen-style axes: +X points right and +Y points <em>down</em>, matching how tile maps are
/// stored (row-major, row 0 at the top) and the Vulkan clip space used by the renderer.
/// </remarks>
/// <param name="X">Column (horizontal) component.</param>
/// <param name="Y">Row (vertical) component; grows downwards.</param>
public readonly record struct Int2(int X, int Y)
{
    /// <summary>The origin, (0, 0).</summary>
    public static readonly Int2 Zero = new(0, 0);

    /// <summary>One step up the screen, (0, -1).</summary>
    public static readonly Int2 Up = new(0, -1);

    /// <summary>One step down the screen, (0, 1).</summary>
    public static readonly Int2 Down = new(0, 1);

    /// <summary>One step left, (-1, 0).</summary>
    public static readonly Int2 Left = new(-1, 0);

    /// <summary>One step right, (1, 0).</summary>
    public static readonly Int2 Right = new(1, 0);

    /// <summary>Component-wise addition.</summary>
    public static Int2 operator +(Int2 a, Int2 b) => new(a.X + b.X, a.Y + b.Y);

    /// <summary>Component-wise subtraction.</summary>
    public static Int2 operator -(Int2 a, Int2 b) => new(a.X - b.X, a.Y - b.Y);

    /// <summary>Scales both components by <paramref name="s"/>.</summary>
    public static Int2 operator *(Int2 a, int s) => new(a.X * s, a.Y * s);

    /// <summary>
    /// Chebyshev distance: the number of king moves (8-way steps) needed to reach <paramref name="other"/>.
    /// </summary>
    /// <param name="other">The position to measure to.</param>
    /// <returns><c>max(|dx|, |dy|)</c>.</returns>
    public int ChebyshevDistance(Int2 other) => System.Math.Max(System.Math.Abs(X - other.X), System.Math.Abs(Y - other.Y));

    /// <inheritdoc />
    public override string ToString() => $"({X}, {Y})";
}
