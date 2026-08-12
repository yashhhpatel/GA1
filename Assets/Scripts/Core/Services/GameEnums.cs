namespace PuzzleGame.Core.Services
{
    /// <summary>
    /// High-level application states owned by the GameManager's state machine.
    /// These describe <i>what the application is doing</i>, not what the puzzle board contains.
    /// </summary>
    public enum GameState
    {
        /// <summary>Before the bootstrap sequence has completed. No gameplay systems are safe to touch.</summary>
        None = 0,
        Booting = 1,
        MainMenu = 2,
        LevelSelection = 3,
        Loading = 4,
        Playing = 5,
        Paused = 6,
        LevelComplete = 7,
        LevelFailed = 8,
        Settings = 9
    }

    /// <summary>
    /// Every scene in the build, referenced by enum rather than by string.
    /// The enum member name must match the scene asset name exactly — the setup wizard asserts this.
    /// </summary>
    public enum SceneId
    {
        Bootstrap = 0,
        MainMenu = 1,
        LevelSelection = 2,
        Gameplay = 3,
        Settings = 4
    }

    /// <summary>
    /// Identifiers for every UI screen the <c>IUIService</c> can present.
    /// Screens register themselves under one of these, so navigation code never touches concrete types.
    /// </summary>
    public enum ScreenId
    {
        None = 0,
        Loading = 1,
        MainMenu = 2,
        LevelSelection = 3,
        GameplayHud = 4,
        Pause = 5,
        Settings = 6,
        LevelComplete = 7,
        LevelFailed = 8
    }

    /// <summary>Mixer channels exposed to the player in the settings screen.</summary>
    public enum AudioChannel
    {
        Master = 0,
        Music = 1,
        Sfx = 2,
        Ui = 3
    }

    /// <summary>Progress state of a single level in the player's save file.</summary>
    public enum LevelStatus
    {
        Locked = 0,
        Unlocked = 1,
        Completed = 2
    }
}
