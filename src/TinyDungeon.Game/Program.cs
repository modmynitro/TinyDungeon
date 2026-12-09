using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using TinyDungeon.Assets;
using TinyDungeon.Core.Diagnostics;
using TinyDungeon.Game;
using TinyDungeon.Game.Input;
using TinyDungeon.Game.View;
using TinyDungeon.Rendering;
using TinyDungeon.Rendering.Vulkan;
using TinyDungeon.Simulation;
using TinyDungeon.Simulation.Generation;

// Composition root: the only place that knows about simulation, renderer, assets and the window together.
//
// Startup order:
//   1. Create the window (Silk.NET, Vulkan-capable).
//   2. On Load (the window and its Vulkan surface now exist): load shaders, create the renderer,
//      simulation, presenter, game loop and input bindings.
//   3. Each Render event runs one GameLoop frame; FramebufferResize forwards new sizes to the renderer.
//   4. On Closing, dispose input and the renderer (the renderer releases all GPU resources).
//
// Usage: TinyDungeon.Game [seed] [--print-map]
//   seed         level seed (random if omitted)
//   --print-map  print the generated level as ASCII and exit, without opening a window

#if DEBUG
const bool enableValidation = true;
#else
const bool enableValidation = false;
#endif

var seed = args.FirstOrDefault(a => int.TryParse(a, out _)) is { } seedArg ? int.Parse(seedArg) : Environment.TickCount;

if (args.Contains("--print-map"))
{
    var preview = new GameSimulation(seed);
    Console.WriteLine($"Seed {seed}: {preview.Level.Rooms.Count} rooms, {preview.Level.Spawns.Count} spawns");
    Console.Write(DungeonAscii.Render(preview.Level));
    return;
}

Log.Info($"Starting TinyDungeon (seed {seed})");

var options = WindowOptions.DefaultVulkan with
{
    Size = new Vector2D<int>(1280, 720),
    Title = "TinyDungeon",
    UpdatesPerSecond = 0, // the GameLoop does its own fixed-step timing
    FramesPerSecond = 0,  // present mode FIFO provides vsync
};

using var window = Window.Create(options);

VulkanRenderer? renderer = null;
IInputContext? input = null;
GameLoop? loop = null;

window.Load += () =>
{
    var assets = AssetManager.CreateDefault();
    var shaders = new VulkanShaderSources(
        assets.Load<string>("shaders/sprite.vert"),
        assets.Load<string>("shaders/sprite.frag"));

    renderer = new VulkanRenderer(window, shaders, enableValidation);

    var simulation = new GameSimulation(seed);
    var presenter = new WorldPresenter(renderer, simulation);
    loop = new GameLoop(simulation, presenter);

    input = window.CreateInput();
    var mapper = new InputMapper(simulation);
    foreach (var keyboard in input.Keyboards)
    {
        keyboard.KeyDown += (_, key, _) =>
        {
            if (key == Key.Escape)
            {
                window.Close();
                return;
            }
            mapper.OnKeyDown(key);
        };
    }
};

window.FramebufferResize += size => renderer?.Resize(size.X, size.Y);
window.Render += delta => loop?.Frame(delta);
window.Closing += () =>
{
    input?.Dispose();
    renderer?.Dispose();
    renderer = null;
};

window.Run();
Log.Info("Bye.");
