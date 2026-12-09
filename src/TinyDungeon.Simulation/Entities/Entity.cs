using TinyDungeon.Core.Math;

namespace TinyDungeon.Simulation.Entities;

/// <summary>Stable identifier of an <see cref="Entity"/> within one <see cref="World.GameWorld"/>.</summary>
/// <remarks>
/// Commands refer to entities by id rather than by reference, so they can be serialized, replayed or sent over a network.
/// </remarks>
/// <param name="Value">Unique, positive id; never reused within a world.</param>
public readonly record struct EntityId(int Value);

/// <summary>
/// Anything that lives on the map: the player, monsters, items lying on the floor.
/// </summary>
/// <remarks>
/// Kept as a plain class for now. It can later become an ECS entity without touching the renderer,
/// because presenters only read <see cref="Kind"/>, <see cref="Position"/> and <see cref="Health"/>.
/// </remarks>
/// <param name="id">Unique id assigned by <see cref="World.GameWorld.Spawn"/>.</param>
/// <param name="kind">Data key; see <see cref="Kind"/>.</param>
public sealed class Entity(EntityId id, string kind)
{
    /// <summary>Unique id within the world.</summary>
    public EntityId Id { get; } = id;

    /// <summary>Data key, e.g. <c>"player"</c> or <c>"goblin"</c>. Matches the ids in <c>assets/data</c>.</summary>
    public string Kind { get; } = kind;

    /// <summary>Cell the entity currently occupies.</summary>
    public Int2 Position { get; set; }

    /// <summary>Current and maximum hit points.</summary>
    public Health Health { get; set; }

    /// <summary>Whether the entity still has hit points left.</summary>
    public bool IsAlive => Health.Current > 0;
}
