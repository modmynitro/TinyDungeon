using TinyDungeon.Core.Time;
using TinyDungeon.Simulation.Commands;
using TinyDungeon.Simulation.Generation;
using TinyDungeon.Simulation.Systems;
using TinyDungeon.Simulation.World;

namespace TinyDungeon.Simulation;

/// <summary>
/// Entry point to the game logic.
/// </summary>
/// <remarks>
/// <para>
/// Headless: knows nothing about windows, input devices, assets or rendering. Hosts feed it
/// <see cref="IGameCommand"/>s and call <see cref="Tick"/> at a fixed rate; presenters read
/// <see cref="World"/> to draw it.
/// </para>
/// <para>
/// Deterministic: given the same seed and the same commands on the same ticks, it always reaches
/// the same state. Take every random number from <see cref="Random"/>, never from a new
/// <see cref="System.Random"/> or the clock.
/// </para>
/// </remarks>
public sealed class GameSimulation
{
    private readonly Queue<IGameCommand> _pendingCommands = new();
    private readonly List<ISystem> _systems;
    private readonly TurnSystem _turns = new();

    /// <summary>Creates a simulation, generates the first level and spawns the player and its monsters.</summary>
    /// <param name="seed">Seed for all randomness in this run.</param>
    /// <param name="generator">Level generator; defaults to <see cref="BspDungeonGenerator"/>.</param>
    /// <param name="width">Level width in tiles.</param>
    /// <param name="height">Level height in tiles.</param>
    public GameSimulation(int seed, IDungeonGenerator? generator = null, int width = 64, int height = 48)
    {
        Seed = seed;
        Random = new Random(seed);

        Level = (generator ?? new BspDungeonGenerator()).Generate(width, height, Random);
        World = new GameWorld(Level.Map);
        World.Spawn("player", Level.PlayerStart, maxHealth: 10, isPlayer: true);
        foreach (var spawn in Level.Spawns.Where(s => s.Category == SpawnCategory.Monster))
        {
            World.Spawn(spawn.Kind, spawn.Position, spawn.Entry.MaxHealth);
        }
        // TODO: item entities (they must not block movement or be attackable), using Level.Spawns.

        _systems = [new CombatSystem()];
    }

    /// <summary>The seed this simulation was created with; log it to reproduce a run.</summary>
    public int Seed { get; }

    /// <summary>The generated level: rooms, exit and spawn points, as well as the map in <see cref="World"/>.</summary>
    public GeneratedLevel Level { get; }

    /// <summary>The only source of randomness the simulation and its systems may use.</summary>
    public Random Random { get; }

    /// <summary>Current level state. Read it to render; change it only through commands and systems.</summary>
    public GameWorld World { get; }

    /// <summary>Number of completed player turns.</summary>
    public long Turn => _turns.TurnNumber;

    /// <summary>Queues an intent. It is applied on the next <see cref="Tick"/>, in the order it was queued.</summary>
    /// <param name="command">The command to apply.</param>
    public void Enqueue(IGameCommand command) => _pendingCommands.Enqueue(command);

    /// <summary>Advances the simulation by one fixed step.</summary>
    /// <param name="time">Timing for this step. <see cref="GameTime.Delta"/> should be the fixed step.</param>
    /// <remarks>Applies all queued commands first, then runs every <see cref="ISystem"/> once.</remarks>
    public void Tick(GameTime time)
    {
        while (_pendingCommands.TryDequeue(out var command))
        {
            _turns.TryPlayerAction(World, command);
        }

        foreach (var system in _systems)
        {
            system.Update(World, time);
        }
    }
}
