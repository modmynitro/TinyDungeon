namespace TinyDungeon.Assets.Definitions;

/// <summary>
/// Static data for one kind of monster, as stored in <c>assets/data/monsters.json</c>.
/// </summary>
/// <remarks>Load with <c>assets.Load&lt;MonsterDefinition[]&gt;("data/monsters.json")</c>.</remarks>
/// <param name="Id">Unique key, e.g. <c>"goblin"</c>. Used as <c>Entity.Kind</c> in the simulation.</param>
/// <param name="Name">Name shown to the player.</param>
/// <param name="MaxHealth">Starting and maximum hit points.</param>
/// <param name="Attack">Base damage of the monster's attacks.</param>
/// <param name="Defense">Reduces incoming damage.</param>
/// <param name="Sprite">Asset path of the monster's image, relative to the asset root.</param>
public sealed record MonsterDefinition(string Id, string Name, int MaxHealth, int Attack, int Defense, string Sprite);
