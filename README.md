# TinyDungeon

A small 2D dungeon crawler in C# (.NET 11) with a Vulkan renderer.

## Build & run

```sh
dotnet build                                   # whole solution
dotnet test                                    # simulation tests
dotnet run --project src/TinyDungeon.Game      # play (optional arg: seed)
dotnet run --project src/TinyDungeon.Game -- 42
dotnet run --project src/TinyDungeon.Game -- 42 --print-map   # print the level as ASCII, no window
```

Controls: WASD / arrow keys to move (bump into monsters to attack), Esc to quit.

Debug builds enable `VK_LAYER_KHRONOS_validation` when it is installed (e.g. the `vulkan-validationlayers` package).

## Layout

```
assets/                         game content, copied next to the executable on build
  sprites/ tilesets/ maps/ audio/ fonts/   (.png or .ase/.aseprite)
  data/                         JSON definitions (monsters, items, ...)
  shaders/                      GLSL, compiled to SPIR-V at runtime (Shaderc)
src/
  TinyDungeon.Core/             math, time, logging; no dependencies
  TinyDungeon.Simulation/       game logic: world, entities, systems, generation, commands
  TinyDungeon.Rendering/        backend-agnostic API: IRenderer, SpriteBatch, Camera2D
  TinyDungeon.Rendering.Vulkan/ Vulkan backend (Silk.NET)
  TinyDungeon.Assets/           asset loading/caching (images, Aseprite, JSON, text)
  TinyDungeon.Game/             executable: window, game loop, input mapping, presenters
tests/
  TinyDungeon.Simulation.Tests/ xunit v3
  TinyDungeon.Assets.Tests/     xunit v3 (Aseprite importer)
```

## Architecture rules

- **Simulation is headless.** It references only `Core`. It never sees windows, keys, textures or the renderer.
- **Input → commands.** `Game/Input` turns key presses into `IGameCommand`s queued on the simulation.
- **Simulation → presenters → renderer.** `Game/View` presenters read simulation state and push sprites into a `SpriteBatch`, which submits to an `IRenderer`.
- **Fixed timestep.** `GameLoop` ticks the simulation at 60 Hz; rendering runs at display rate.
- **Deterministic.** All randomness comes from `GameSimulation.Random`, seeded at startup.
- `Game` is the only project that references both `Simulation` and a rendering backend.
- **Documented public API.** Every public type and member in `src/` needs an XML doc comment: missing docs (CS1591) fail the build. Test projects are exempt.

## Dungeon generation

`BspDungeonGenerator` (in `Simulation/Generation`) builds each level:

1. Binary space partitioning splits the map; each partition gets one room (no overlaps, even spread).
2. A minimum spanning tree connects all rooms, plus a few extra corridors for loops.
3. Doors go where corridors enter rooms. The player starts in a random room; the stairs go in the room farthest away by walking distance; dead ends become treasure rooms.
4. Monsters and items come from weighted `SpawnTable`s; `Depth` unlocks tougher monsters and raises density.

Same seed, same level. Tweak it through the generator's `init` properties (room sizes, loop chance, door chance, densities, spawn tables).
Legend for `--print-map`: `#` wall, `.` floor, `+` door, `>` stairs, `@` player, letters = monsters, `$` items.

## Aseprite files

Save `.ase`/`.aseprite` files straight into `assets/`; there is no export step.

```csharp
var sheet = assets.Load<SpriteSheet>("sprites/hero.aseprite");      // atlas + frames + one animation per tag
var walk  = sheet.FindAnimation("Move_Down");
var (uvMin, uvMax) = sheet.GetUv(walk!.FromFrame);

var image = assets.Load<ImageData>("tilesets/walls.ase");           // first frame, flattened
var doc   = assets.Load<AsepriteFile>("sprites/hero.aseprite");     // full document: layers, slices, tilesets, user data
```

Frames are flattened like Aseprite's PNG export: visible layers only (no reference layers), with blend modes, opacity, z-index and tilemaps.
Not supported: external tileset files, user-data property maps, and blend modes on groups (a group's opacity is applied, its blend mode is not).

## Status / next steps

- [x] Vulkan instance, device, swapchain, render pass, clear, resize
- [x] BSP dungeon generator with doors, exit, treasure rooms and monster/item spawns
- [x] Movement, bump-to-attack
- [ ] Sprite pipeline + instance buffer (`VulkanRenderer` TODO(sprites))
- [ ] Texture upload (`VulkanRenderer` TODO(textures))
- [ ] Monster AI, item pick-ups, FOV, descending to the next level
