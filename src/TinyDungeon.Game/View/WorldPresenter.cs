using System.Numerics;
using TinyDungeon.Core.Time;
using TinyDungeon.Rendering;
using TinyDungeon.Simulation;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Game.View;

/// <summary>
/// Reads simulation state and turns it into sprites: the map, then the entities on top.
/// </summary>
/// <remarks>
/// Data only flows one way (simulation → presenter → renderer); the simulation has no reference back.
/// Until real art exists in <c>assets/sprites</c> and <c>assets/tilesets</c>, everything is drawn as
/// colored squares using a 1×1 white texture.
/// </remarks>
public sealed class WorldPresenter
{
    private const int LayerTiles = 0;
    private const int LayerEntities = 10;

    private readonly IRenderer _renderer;
    private readonly GameSimulation _simulation;
    private readonly SpriteBatch _batch;
    private readonly TextureHandle _white;

    /// <summary>Creates the presenter and uploads its placeholder texture.</summary>
    /// <param name="renderer">Backend to draw with.</param>
    /// <param name="simulation">Simulation whose world is drawn. Only read, never modified.</param>
    public WorldPresenter(IRenderer renderer, GameSimulation simulation)
    {
        _renderer = renderer;
        _simulation = simulation;
        _batch = new SpriteBatch(renderer);
        _white = renderer.CreateTexture(1, 1, [255, 255, 255, 255]);
    }

    /// <summary>Camera used for the world. Centered on the player every frame; tiles are 24 px.</summary>
    public Camera2D Camera { get; } = new() { PixelsPerUnit = 24f };

    /// <summary>Builds and presents one frame of the current world state.</summary>
    /// <param name="time">Render-frame timing (for animations).</param>
    /// <param name="alpha">How far between the last and next simulation tick this frame falls (0..1). Unused for now.</param>
    public void Draw(GameTime time, float alpha)
    {
        var world = _simulation.World;
        if (world.Player is { } player)
        {
            Camera.Position = new Vector2(player.Position.X + 0.5f, player.Position.Y + 0.5f);
        }

        DrawMap(world.Map);

        foreach (var entity in world.Entities)
        {
            var tint = entity == world.Player ? new Color(0.95f, 0.8f, 0.3f) : new Color(0.8f, 0.2f, 0.2f);
            _batch.Draw(_white, new Vector2(entity.Position.X + 0.1f, entity.Position.Y + 0.1f), new Vector2(0.8f), tint, LayerEntities);
        }

        _batch.Flush(Camera, Color.DungeonDark);
    }

    /// <summary>Queues one colored square per visible tile type; <see cref="TileType.Void"/> is skipped.</summary>
    private void DrawMap(TileMap map)
    {
        // TODO: cull to the camera's visible rect once maps get large.
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var tint = map[x, y] switch
                {
                    TileType.Floor => new Color(0.25f, 0.22f, 0.2f),
                    TileType.Wall => new Color(0.12f, 0.1f, 0.14f),
                    TileType.Door => new Color(0.45f, 0.3f, 0.15f),
                    TileType.StairsDown => new Color(0.3f, 0.5f, 0.8f),
                    _ => Color.Transparent,
                };
                if (tint.A > 0f)
                {
                    _batch.Draw(_white, new Vector2(x, y), Vector2.One, tint, LayerTiles);
                }
            }
        }
    }
}
