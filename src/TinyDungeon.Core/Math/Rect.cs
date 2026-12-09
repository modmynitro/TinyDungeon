namespace TinyDungeon.Core.Math;

/// <summary>
/// Integer axis-aligned rectangle, e.g. a room in tile space.
/// </summary>
/// <remarks>
/// Edges are half-open: <see cref="Left"/>/<see cref="Top"/> are inside the rectangle,
/// <see cref="Right"/>/<see cref="Bottom"/> are the first column/row <em>outside</em> it.
/// </remarks>
/// <param name="X">Left edge (inclusive).</param>
/// <param name="Y">Top edge (inclusive).</param>
/// <param name="Width">Width in cells; the rectangle is empty when zero or negative.</param>
/// <param name="Height">Height in cells; the rectangle is empty when zero or negative.</param>
public readonly record struct Rect(int X, int Y, int Width, int Height)
{
    /// <summary>Left edge, inclusive. Same as <see cref="X"/>.</summary>
    public int Left => X;

    /// <summary>Top edge, inclusive. Same as <see cref="Y"/>.</summary>
    public int Top => Y;

    /// <summary>Right edge, exclusive (<c>X + Width</c>).</summary>
    public int Right => X + Width;

    /// <summary>Bottom edge, exclusive (<c>Y + Height</c>).</summary>
    public int Bottom => Y + Height;

    /// <summary>Center cell, rounded towards the top-left for even sizes.</summary>
    public Int2 Center => new(X + Width / 2, Y + Height / 2);

    /// <summary>Returns whether the cell <paramref name="p"/> lies inside the rectangle.</summary>
    /// <param name="p">Cell to test.</param>
    public bool Contains(Int2 p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;

    /// <summary>Returns whether this rectangle and <paramref name="o"/> share at least one cell.</summary>
    /// <param name="o">The other rectangle.</param>
    public bool Intersects(Rect o) => Left < o.Right && Right > o.Left && Top < o.Bottom && Bottom > o.Top;

    /// <summary>Grows the rectangle by <paramref name="amount"/> cells on every side (shrinks if negative).</summary>
    /// <param name="amount">Cells to add on each side.</param>
    /// <returns>A new, larger rectangle with the same center.</returns>
    public Rect Inflate(int amount) => new(X - amount, Y - amount, Width + amount * 2, Height + amount * 2);
}
