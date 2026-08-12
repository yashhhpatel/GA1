using PuzzleGame.Core.Services;

namespace PuzzleGame.Core.Events
{
    /// <summary>
    /// The project's event vocabulary. Every message is a readonly struct so publishing never allocates,
    /// and every field is set through the constructor so an event cannot be published half-built.
    /// <para>
    /// Keep this file the single source of truth for cross-subsystem events. Gameplay-internal messages
    /// that never leave their own assembly should stay there rather than leaking into Core.
    /// </para>
    /// </summary>
    public readonly struct GameStateChangedEvent : IGameEvent
    {
        public readonly GameState Previous;
        public readonly GameState Current;

        public GameStateChangedEvent(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>Raised the moment a scene transition begins, before the loading screen fades in.</summary>
    public readonly struct SceneLoadStartedEvent : IGameEvent
    {
        public readonly SceneId Scene;

        public SceneLoadStartedEvent(SceneId scene) => Scene = scene;
    }

    /// <summary>Raised once per frame while a scene loads. <see cref="Progress"/> is normalized 0..1.</summary>
    public readonly struct SceneLoadProgressEvent : IGameEvent
    {
        public readonly SceneId Scene;
        public readonly float Progress;

        public SceneLoadProgressEvent(SceneId scene, float progress)
        {
            Scene = scene;
            Progress = progress;
        }
    }

    /// <summary>Raised after the target scene is active and its objects have run <c>Awake</c>/<c>Start</c>.</summary>
    public readonly struct SceneLoadCompletedEvent : IGameEvent
    {
        public readonly SceneId Scene;

        public SceneLoadCompletedEvent(SceneId scene) => Scene = scene;
    }

    /// <summary>Raised when a level has been selected and its data is ready, before gameplay starts.</summary>
    public readonly struct LevelLoadedEvent : IGameEvent
    {
        public readonly int LevelIndex;

        public LevelLoadedEvent(int levelIndex) => LevelIndex = levelIndex;
    }

    /// <summary>Raised when the player completes a level. Gameplay owns the scoring; listeners just react.</summary>
    public readonly struct LevelCompletedEvent : IGameEvent
    {
        public readonly int LevelIndex;
        public readonly int Stars;
        public readonly float DurationSeconds;

        public LevelCompletedEvent(int levelIndex, int stars, float durationSeconds)
        {
            LevelIndex = levelIndex;
            Stars = stars;
            DurationSeconds = durationSeconds;
        }
    }

    /// <summary>
    /// Raised whenever the player's standing in the current level changes — after a scored move, and
    /// once per second while a timed level runs down.
    /// <para>
    /// This is the one piece of gameplay state the HUD needs, and it crosses an assembly boundary: the UI
    /// assembly must not reference Gameplay, and Gameplay must not reach into a screen to set a label.
    /// Publishing a snapshot keeps both true, and keeps the HUD working when there is no board at all,
    /// which is what a level-select preview or a replay viewer needs.
    /// </para>
    /// </summary>
    public readonly struct LevelProgressEvent : IGameEvent
    {
        public readonly int Score;

        /// <summary>Score that clears the level, i.e. the one-star threshold.</summary>
        public readonly int TargetScore;

        /// <summary>Stars earned at the current score, 0..3.</summary>
        public readonly int Stars;

        /// <summary>Moves left, or <see cref="int.MaxValue"/> when the level does not limit moves.</summary>
        public readonly int MovesRemaining;

        /// <summary>Seconds left, or <see cref="float.PositiveInfinity"/> when the level is untimed.</summary>
        public readonly float SecondsRemaining;

        public LevelProgressEvent(int score, int targetScore, int stars, int movesRemaining, float secondsRemaining)
        {
            Score = score;
            TargetScore = targetScore;
            Stars = stars;
            MovesRemaining = movesRemaining;
            SecondsRemaining = secondsRemaining;
        }

        /// <summary>True when this level restricts the number of moves.</summary>
        public bool HasMoveLimit => MovesRemaining != int.MaxValue;

        /// <summary>True when this level is on a timer.</summary>
        public bool HasTimeLimit => !float.IsPositiveInfinity(SecondsRemaining);
    }

    /// <summary>Raised when a level ends without a win (out of moves, out of time, player quit).</summary>
    public readonly struct LevelFailedEvent : IGameEvent
    {
        public readonly int LevelIndex;

        public LevelFailedEvent(int levelIndex) => LevelIndex = levelIndex;
    }

    /// <summary>Raised whenever the pause state flips, including via <c>OnApplicationPause</c> on mobile.</summary>
    public readonly struct GamePausedEvent : IGameEvent
    {
        public readonly bool IsPaused;

        public GamePausedEvent(bool isPaused) => IsPaused = isPaused;
    }

    /// <summary>Raised after a screen finishes its show transition.</summary>
    public readonly struct ScreenOpenedEvent : IGameEvent
    {
        public readonly ScreenId Screen;

        public ScreenOpenedEvent(ScreenId screen) => Screen = screen;
    }

    /// <summary>Raised after a screen finishes its hide transition.</summary>
    public readonly struct ScreenClosedEvent : IGameEvent
    {
        public readonly ScreenId Screen;

        public ScreenClosedEvent(ScreenId screen) => Screen = screen;
    }

    /// <summary>Raised after player progress or settings have been committed to disk.</summary>
    public readonly struct SaveCompletedEvent : IGameEvent
    {
        public readonly bool Success;

        public SaveCompletedEvent(bool success) => Success = success;
    }

    /// <summary>Raised when an audio channel's volume or mute state changes, so UI sliders can resync.</summary>
    public readonly struct AudioSettingsChangedEvent : IGameEvent
    {
        public readonly AudioChannel Channel;
        public readonly float Volume;

        public AudioSettingsChangedEvent(AudioChannel channel, float volume)
        {
            Channel = channel;
            Volume = volume;
        }
    }
}
