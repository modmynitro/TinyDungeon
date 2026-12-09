using TinyDungeon.Core.Math;
using TinyDungeon.Simulation.Entities;

namespace TinyDungeon.Simulation.World;

/// <summary>
/// All mutable simulation state for the current level: the tile map and the entities on it.
/// </summary>
/// <remarks>
/// Read freely by presenters; only commands and systems should modify it.
/// </remarks>
public sealed class GameWorld
{
    private readonly List<Entity> _entities = [];
    private int _nextEntityId = 1;

    /// <summary>Creates an empty world on the given map.</summary>
    /// <param name="map">Terrain for this level.</param>
    public GameWorld(TileMap map)
    {
        Map = map;
    }

    /// <summary>Terrain of the current level.</summary>
    public TileMap Map { get; }

    /// <summary>Every entity in the level, in spawn order.</summary>
    public IReadOnlyList<Entity> Entities => _entities;

    /// <summary>The player-controlled entity, or <see langword="null"/> if none has been spawned (or it was despawned).</summary>
    public Entity? Player { get; private set; }

    /// <summary>Creates a new entity and adds it to the world.</summary>
    /// <param name="kind">Data key such as <c>"player"</c> or <c>"goblin"</c>; see <see cref="Entity.Kind"/>.</param>
    /// <param name="position">Starting cell. Not checked for walkability or occupancy.</param>
    /// <param name="maxHealth">Starting and maximum health.</param>
    /// <param name="isPlayer">When <see langword="true"/>, the entity becomes <see cref="Player"/>.</param>
    /// <returns>The new entity, with a unique <see cref="Entity.Id"/>.</returns>
    public Entity Spawn(string kind, Int2 position, int maxHealth, bool isPlayer = false)
    {
        var entity = new Entity(new EntityId(_nextEntityId++), kind)
        {
            Position = position,
            Health = new Health(maxHealth, maxHealth),
        };
        _entities.Add(entity);
        if (isPlayer)
        {
            Player = entity;
        }
        return entity;
    }

    /// <summary>Removes an entity from the world. Clears <see cref="Player"/> if it was the player.</summary>
    /// <param name="entity">The entity to remove; ignored if it is not in this world.</param>
    public void Despawn(Entity entity)
    {
        _entities.Remove(entity);
        if (ReferenceEquals(entity, Player))
        {
            Player = null;
        }
    }

    /// <summary>Finds the entity standing on <paramref name="position"/>.</summary>
    /// <param name="position">Cell to look at.</param>
    /// <returns>The first entity on that cell, or <see langword="null"/> if it is empty.</returns>
    /// <remarks>Linear scan; fine for a few hundred entities, replace with a spatial index if that grows.</remarks>
    public Entity? EntityAt(Int2 position) => _entities.FirstOrDefault(e => e.Position == position);
}
