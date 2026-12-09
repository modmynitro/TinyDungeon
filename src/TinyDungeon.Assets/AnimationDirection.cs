namespace TinyDungeon.Assets;

/// <summary>Playback direction of a frame range. Values match Aseprite's tag loop directions.</summary>
public enum AnimationDirection : byte
{
    /// <summary>First to last frame.</summary>
    Forward = 0,

    /// <summary>Last to first frame.</summary>
    Reverse = 1,

    /// <summary>First to last, then back (the end frames are not repeated).</summary>
    PingPong = 2,

    /// <summary>Last to first, then back (the end frames are not repeated).</summary>
    PingPongReverse = 3,
}
