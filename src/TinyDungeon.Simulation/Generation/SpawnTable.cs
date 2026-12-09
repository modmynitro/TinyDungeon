namespace TinyDungeon.Simulation.Generation;

/// <summary>Whether a spawn is a creature or an item.</summary>
public enum SpawnCategory
{
    /// <summary>A hostile creature; becomes an entity.</summary>
    Monster,

    /// <summary>A pick-up lying on the floor.</summary>
    Item,
}

/// <summary>Something that can be spawned, and how likely it is.</summary>
/// <param name="Kind">Data key, matching the ids in <c>assets/data/monsters.json</c> / <c>items.json</c>.</param>
/// <param name="Weight">Relative chance of being picked among the eligible entries.</param>
/// <param name="MinDepth">First dungeon depth (1 = first level) on which it can appear.</param>
/// <param name="MaxHealth">Hit points for monsters; ignored for items.</param>
public sealed record SpawnEntry(string Kind, int Weight, int MinDepth = 1, int MaxHealth = 1);

/// <summary>Weighted list of things to spawn, filtered by dungeon depth.</summary>
/// <remarks>
/// The simulation does not read asset files, so these tables only reference data by id.
/// Keep the defaults in sync with <c>assets/data</c>, or build tables from it in the game project.
/// </remarks>
/// <param name="entries">The entries to pick from.</param>
public sealed class SpawnTable(IReadOnlyList<SpawnEntry> entries)
{
    /// <summary>Default monsters, matching <c>assets/data/monsters.json</c>.</summary>
    public static SpawnTable DefaultMonsters { get; } = new(
    [
        new SpawnEntry("rat", Weight: 6, MinDepth: 1, MaxHealth: 3),
        new SpawnEntry("goblin", Weight: 3, MinDepth: 1, MaxHealth: 6),
        new SpawnEntry("ogre", Weight: 1, MinDepth: 3, MaxHealth: 15),
    ]);

    /// <summary>Default items, matching <c>assets/data/items.json</c>.</summary>
    public static SpawnTable DefaultItems { get; } = new(
    [
        new SpawnEntry("gold", Weight: 5),
        new SpawnEntry("potion_small", Weight: 3),
        new SpawnEntry("short_sword", Weight: 1, MinDepth: 2),
    ]);

    /// <summary>All entries, regardless of depth.</summary>
    public IReadOnlyList<SpawnEntry> Entries { get; } = entries;

    /// <summary>Picks a random entry that may appear at <paramref name="depth"/>, weighted by <see cref="SpawnEntry.Weight"/>.</summary>
    /// <param name="random">Source of randomness.</param>
    /// <param name="depth">Current dungeon depth (1 = first level).</param>
    /// <returns>The chosen entry, or <see langword="null"/> if nothing is allowed at this depth.</returns>
    public SpawnEntry? Pick(Random random, int depth)
    {
        var total = 0;
        foreach (var entry in Entries)
        {
            if (entry.MinDepth <= depth && entry.Weight > 0)
            {
                total += entry.Weight;
            }
        }
        if (total == 0)
        {
            return null;
        }

        var roll = random.Next(total);
        foreach (var entry in Entries)
        {
            if (entry.MinDepth > depth || entry.Weight <= 0)
            {
                continue;
            }
            if (roll < entry.Weight)
            {
                return entry;
            }
            roll -= entry.Weight;
        }
        return null; // unreachable
    }
}

/// <summary>A monster or item to place when the level is loaded.</summary>
/// <param name="Entry">What to spawn.</param>
/// <param name="Position">Walkable cell to place it on.</param>
/// <param name="Category">Monster or item.</param>
/// <param name="RoomId">Room it was placed in.</param>
public sealed record SpawnPoint(SpawnEntry Entry, Core.Math.Int2 Position, SpawnCategory Category, int RoomId)
{
    /// <summary>Shortcut for <see cref="SpawnEntry.Kind"/>.</summary>
    public string Kind => Entry.Kind;
}
