using TinyDungeon.Core.Math;

namespace TinyDungeon.Simulation.Generation;

/// <summary>What a room is used for.</summary>
public enum RoomType
{
    /// <summary>An ordinary room; may hold monsters and the odd item.</summary>
    Normal,

    /// <summary>Where the player starts. Never has monsters.</summary>
    Start,

    /// <summary>Holds the stairs down: the room farthest (by walking distance) from the start.</summary>
    Exit,

    /// <summary>A dead end with extra items and usually a guard.</summary>
    Treasure,
}

/// <summary>A rectangular room of a generated level.</summary>
/// <param name="id">Index in <see cref="GeneratedLevel.Rooms"/>.</param>
/// <param name="bounds">Floor area of the room (walls not included).</param>
public sealed class DungeonRoom(int id, Rect bounds)
{
    private readonly List<int> _connections = [];

    /// <summary>Index in <see cref="GeneratedLevel.Rooms"/>.</summary>
    public int Id { get; } = id;

    /// <summary>Floor area of the room. The surrounding walls are just outside these bounds.</summary>
    public Rect Bounds { get; } = bounds;

    /// <summary>The room's role.</summary>
    public RoomType Type { get; internal set; } = RoomType.Normal;

    /// <summary>Ids of the rooms this one has a corridor to.</summary>
    public IReadOnlyList<int> Connections => _connections;

    /// <summary>Center cell of the room.</summary>
    public Int2 Center => Bounds.Center;

    /// <summary>Number of floor cells.</summary>
    public int Area => Bounds.Width * Bounds.Height;

    internal void Connect(DungeonRoom other)
    {
        if (!_connections.Contains(other.Id))
        {
            _connections.Add(other.Id);
            other._connections.Add(Id);
        }
    }

    /// <inheritdoc />
    public override string ToString() => $"Room {Id} {Type} {Bounds}";
}
