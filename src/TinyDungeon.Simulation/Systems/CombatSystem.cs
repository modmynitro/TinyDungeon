using TinyDungeon.Core.Time;
using TinyDungeon.Simulation.Entities;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation.Systems;

/// <summary>
/// Combat rules: resolving attacks, and (each tick) removing dead monsters.
/// </summary>
public sealed class CombatSystem : ISystem
{
    /// <summary>Damage dealt by every attack until per-monster stats are wired up.</summary>
    // TODO: pull attack/defense from assets/data definitions.
    public const int DefaultDamage = 1;

    /// <summary>Resolves one melee attack.</summary>
    /// <param name="world">World both entities live in.</param>
    /// <param name="attacker">Entity making the attack.</param>
    /// <param name="defender">Entity being hit; its <see cref="Entity.Health"/> is reduced.</param>
    /// <remarks>The defender is not removed here; dead entities are cleaned up in <see cref="Update"/>.</remarks>
    public static void Attack(GameWorld world, Entity attacker, Entity defender)
    {
        _ = world;
        _ = attacker;
        defender.Health = defender.Health.Damage(DefaultDamage);
    }

    /// <summary>Despawns every dead entity except the player.</summary>
    /// <param name="world">World to clean up.</param>
    /// <param name="time">Unused.</param>
    /// <remarks>The player is kept so the game can show a death screen.</remarks>
    public void Update(GameWorld world, GameTime time)
    {
        foreach (var dead in world.Entities.Where(e => !e.IsAlive && e != world.Player).ToList())
        {
            world.Despawn(dead);
        }
    }
}
