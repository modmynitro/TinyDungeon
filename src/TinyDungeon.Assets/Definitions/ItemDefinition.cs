namespace TinyDungeon.Assets.Definitions;

/// <summary>
/// Static data for one kind of item, as stored in <c>assets/data/items.json</c>.
/// </summary>
/// <remarks>Load with <c>assets.Load&lt;ItemDefinition[]&gt;("data/items.json")</c>.</remarks>
/// <param name="Id">Unique key, e.g. <c>"short_sword"</c>.</param>
/// <param name="Name">Name shown to the player.</param>
/// <param name="Type">Category: <c>"consumable"</c>, <c>"weapon"</c>, <c>"currency"</c>, ...</param>
/// <param name="Value">Type-dependent strength: hit points healed, attack bonus, coin amount, ...</param>
/// <param name="Sprite">Asset path of the item's image, relative to the asset root.</param>
public sealed record ItemDefinition(string Id, string Name, string Type, int Value, string Sprite);
