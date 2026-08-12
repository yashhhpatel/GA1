using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.UI.Core;

namespace PuzzleGame.UI.Screens
{
    /// <summary>
    /// Convenience base that resolves the flow service lazily.
    /// <para>
    /// Screens are created by Unity from a prefab, so they cannot take constructor dependencies. They
    /// resolve from the locator on first use instead, deliberately lazily, because a screen's Awake can
    /// run before the service it needs has been installed.
    /// </para>
    /// </summary>
    public abstract class GameScreenBase : UIScreen
    {
        private IGameFlowService _gameFlow;
        private IAudioService _audio;

        /// <summary>The application flow coordinator.</summary>
        protected IGameFlowService GameFlow => _gameFlow ??= ServiceLocator.Get<IGameFlowService>();

        /// <summary>Audio playback, for button feedback.</summary>
        protected IAudioService Audio => _audio ??= ServiceLocator.Get<IAudioService>();
    }

    /// <summary>
    /// Front-end screen. Buttons are wired to these methods in the Inspector, so the screen exposes
    /// intent ("play was pressed") and the flow service decides what that means.
    /// </summary>
    public sealed class MainMenuScreen : GameScreenBase
    {
        /// <summary>Hooked to the Play button.</summary>
        public void OnPlayPressed() => _ = GameFlow.GoToLevelSelectionAsync();

        /// <summary>Hooked to the Settings button.</summary>
        public void OnSettingsPressed() => GameFlow.ChangeState(GameState.Settings);

        /// <summary>Hooked to the Quit button. Android only; iOS guidelines discourage an in-app quit.</summary>
        public void OnQuitPressed()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            UnityEngine.Application.Quit();
#endif
        }
    }

    /// <summary>
    /// Level picker. Populating the grid is left to the level-selection module; this class owns only the
    /// navigation contract.
    /// </summary>
    public sealed class LevelSelectionScreen : GameScreenBase
    {
        /// <summary>Called by a level tile when it is tapped.</summary>
        public void OnLevelSelected(int levelIndex) => _ = GameFlow.StartLevelAsync(levelIndex);

        /// <summary>Hooked to the Back button.</summary>
        public void OnBackPressed() => GameFlow.ChangeState(GameState.MainMenu);

        /// <inheritdoc />
        public override bool HandleBackRequest()
        {
            GameFlow.ChangeState(GameState.MainMenu);
            return true;
        }
    }

    /// <summary>Non-blocking HUD shown during play. Owns the pause entry point.</summary>
    public sealed class GameplayHudScreen : GameScreenBase
    {
        /// <summary>Hooked to the Pause button.</summary>
        public void OnPausePressed() => GameFlow.SetPaused(true);

        /// <inheritdoc />
        public override bool HandleBackRequest()
        {
            // Back during play means pause, not "leave the level". Losing progress to a stray
            // back-swipe is one of the most common complaints about Android games.
            GameFlow.SetPaused(true);
            return true;
        }
    }

    /// <summary>Pause modal.</summary>
    public sealed class PauseScreen : GameScreenBase
    {
        /// <summary>Hooked to the Resume button.</summary>
        public void OnResumePressed() => GameFlow.SetPaused(false);

        /// <summary>Hooked to the Restart button.</summary>
        public void OnRestartPressed() => _ = GameFlow.RestartLevelAsync();

        /// <summary>Hooked to the Settings button.</summary>
        public void OnSettingsPressed() => GameFlow.ChangeState(GameState.Settings);

        /// <summary>Hooked to the Quit-to-menu button.</summary>
        public void OnQuitToMenuPressed() => _ = GameFlow.QuitToMenuAsync();

        /// <inheritdoc />
        public override bool HandleBackRequest()
        {
            GameFlow.SetPaused(false);
            return true;
        }
    }

    /// <summary>Results screen shown after a win.</summary>
    public sealed class LevelCompleteScreen : GameScreenBase
    {
        /// <summary>Hooked to the Next button.</summary>
        public void OnNextPressed() => _ = GameFlow.LoadNextLevelAsync();

        /// <summary>Hooked to the Replay button.</summary>
        public void OnReplayPressed() => _ = GameFlow.RestartLevelAsync();

        /// <summary>Hooked to the Level-select button.</summary>
        public void OnLevelSelectPressed() => _ = GameFlow.GoToLevelSelectionAsync();
    }

    /// <summary>Results screen shown after a loss.</summary>
    public sealed class LevelFailedScreen : GameScreenBase
    {
        /// <summary>Hooked to the Retry button.</summary>
        public void OnRetryPressed() => _ = GameFlow.RestartLevelAsync();

        /// <summary>Hooked to the Level-select button.</summary>
        public void OnLevelSelectPressed() => _ = GameFlow.GoToLevelSelectionAsync();
    }
}
