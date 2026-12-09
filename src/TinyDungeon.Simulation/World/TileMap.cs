using TinyDungeon.Core.Math;

namespace TinyDungeon.Simulation.World;

/// <summary>
/// Dense, fixed-size grid of tiles for one dungeon level.
/// </summary>
/// <remarks>
/// Stored row-major; (0, 0) is the top-left cell. Reading outside the map is allowed and yields
/// <see cref="TileType.Void"/>, so neighbour checks don't need bounds tests. Writing outside throws.
/// </remarks>
public sealed class TileMap
{
    private readonly TileType[] _tiles;

    /// <summary>Creates a map with every cell set to <paramref name="fill"/>.</summary>
    /// <param name="width">Number of columns; must be positive.</param>
    /// <param name="height">Number of rows; must be positive.</param>
    /// <param name="fill">Initial tile for every cell. Generators usually start from solid walls.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> or <paramref name="height"/> is not positive.</exception>
    public TileMap(int width, int height, TileType fill = TileType.Wall)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _tiles = new TileType[width * height];
        Array.Fill(_tiles, fill);
    }

    /// <summary>Number of columns.</summary>
    public int Width { get; }

    /// <summary>Number of rows.</summary>
    public int Height { get; }

    /// <summary>Returns whether <paramref name="p"/> lies inside the map.</summary>
    /// <param name="p">Cell to test.</param>
    public bool InBounds(Int2 p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

    /// <summary>Gets or sets the tile at <paramref name="p"/>.</summary>
    /// <param name="p">Cell position.</param>
    /// <returns>The tile, or <see cref="TileType.Void"/> when <paramref name="p"/> is outside the map.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Setting a cell outside the map.</exception>
    public TileType this[Int2 p]
    {
        get => InBounds(p) ? _tiles[p.Y * Width + p.X] : TileType.Void;
        set
        {
            if (!InBounds(p))
            {
                throw new ArgumentOutOfRangeException(nameof(p), p, "Position is outside the map.");
            }
            _tiles[p.Y * Width + p.X] = value;
        }
    }

    /// <summary>Gets or sets the tile at column <paramref name="x"/>, row <paramref name="y"/>.</summary>
    /// <param name="x">Column.</param>
    /// <param name="y">Row.</param>
    /// <returns>The tile, or <see cref="TileType.Void"/> when the cell is outside the map.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Setting a cell outside the map.</exception>
    public TileType this[int x, int y]
    {
        get => this[new Int2(x, y)];
        set => this[new Int2(x, y)] = value;
    }

    /// <summary>Returns whether the terrain at <paramref name="p"/> can be walked on. Ignores entities.</summary>
    /// <param name="p">Cell to test; out-of-bounds cells are never walkable.</param>
    public bool IsWalkable(Int2 p) => this[p].IsWalkable();

    /// <summary>Sets every cell inside <paramref name="area"/> to <paramref name="type"/>.</summary>
    /// <param name="area">Cells to fill. Parts outside the map are skipped.</param>
    /// <param name="type">Tile to write.</param>
    public void Fill(Rect area, TileType type)
    {
        for (var y = area.Top; y < area.Bottom; y++)
        {
            for (var x = area.Left; x < area.Right; x++)
            {
                if (InBounds(new Int2(x, y)))
                {
                    this[x, y] = type;
                }
            }
        }
    }
}
