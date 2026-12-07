namespace Bagger.Core.States;

/// <summary>Top-level state of the game. Only <see cref="Playing"/> advances the simulation.</summary>
public enum GameState
{
    /// <summary>The runtime is starting; nothing is shown yet.</summary>
    Boot,

    /// <summary>The main menu is open.</summary>
    MainMenu,

    /// <summary>The simulation is running.</summary>
    Playing,

    /// <summary>The simulation is frozen and the pause screen is open.</summary>
    Paused,
}
