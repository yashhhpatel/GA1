using PuzzleGame.Core.Services;
using PuzzleGame.Core.StateMachine;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Managers.States
{
    /// <summary>
    /// Shared base for the application states. Each state is a plain C# object holding only the service
    /// references it actually needs, which keeps its Enter/Exit logic trivially readable and testable.
    /// </summary>
    public abstract class ApplicationStateBase : IGameState
    {
        /// <inheritdoc />
        public abstract GameState Id { get; }

        /// <inheritdoc />
        public virtual void Enter(GameState previousState)
            => GameLog.Info(GameLog.Category.Core, $"Enter {Id} (from {previousState}).");

        /// <inheritdoc />
        public virtual void Exit(GameState nextState) { }
    }

    /// <summary>The bootstrap sequence is running. No gameplay or UI navigation is permitted yet.</summary>
    public sealed class BootingState : ApplicationStateBase
    {
        public override GameState Id => GameState.Booting;
    }

    /// <summary>Front end. Shows the main menu screen and starts the menu music.</summary>
    public sealed class MainMenuState : ApplicationStateBase
    {
        private readonly IUIService _ui;
        private readonly IAudioService _audio;

        public MainMenuState(IUIService ui, IAudioService audio)
        {
            _ui = ui;
            _audio = audio;
        }

        public override GameState Id => GameState.MainMenu;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.MainMenu);
            _audio.PlayMusic(AudioKeys.MenuTheme);
        }
    }

    /// <summary>Level picker.</summary>
    public sealed class LevelSelectionState : ApplicationStateBase
    {
        private readonly IUIService _ui;

        public LevelSelectionState(IUIService ui) => _ui = ui;

        public override GameState Id => GameState.LevelSelection;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.LevelSelection);
        }
    }

    /// <summary>A scene transition is in flight. Input is suspended for its duration.</summary>
    public sealed class LoadingState : ApplicationStateBase
    {
        private readonly IInputService _input;

        public LoadingState(IInputService input) => _input = input;

        public override GameState Id => GameState.Loading;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _input.IsEnabled = false;
        }

        public override void Exit(GameState nextState) => _input.IsEnabled = true;
    }

    /// <summary>Active gameplay. Owns the screen-dimming override and the gameplay HUD.</summary>
    public sealed class PlayingState : ApplicationStateBase
    {
        private readonly IUIService _ui;
        private readonly IInputService _input;
        private readonly bool _preventScreenDimming;

        public PlayingState(IUIService ui, IInputService input, bool preventScreenDimming)
        {
            _ui = ui;
            _input = input;
            _preventScreenDimming = preventScreenDimming;
        }

        public override GameState Id => GameState.Playing;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);

            _input.IsEnabled = true;
            _ = _ui.ShowScreenAsync(ScreenId.GameplayHud);

            if (_preventScreenDimming)
            {
                // A puzzle can sit untouched while the player thinks, and the OS will dim the screen
                // mid-thought unless we opt out for the duration of gameplay.
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
        }

        public override void Exit(GameState nextState)
        {
            // Always hand dimming control back — leaving it disabled outside gameplay drains battery
            // and is a common cause of store-review complaints.
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }
    }

    /// <summary>Gameplay is suspended behind a modal. Time scale is zeroed by the GameManager.</summary>
    public sealed class PausedState : ApplicationStateBase
    {
        private readonly IUIService _ui;

        public PausedState(IUIService ui) => _ui = ui;

        public override GameState Id => GameState.Paused;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.Pause);
        }

        public override void Exit(GameState nextState) => _ = _ui.HideScreenAsync(ScreenId.Pause);
    }

    /// <summary>The player cleared the level. Results are already recorded by this point.</summary>
    public sealed class LevelCompleteState : ApplicationStateBase
    {
        private readonly IUIService _ui;
        private readonly IAudioService _audio;

        public LevelCompleteState(IUIService ui, IAudioService audio)
        {
            _ui = ui;
            _audio = audio;
        }

        public override GameState Id => GameState.LevelComplete;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.LevelComplete);
            _audio.PlaySfx(AudioKeys.LevelComplete);
        }
    }

    /// <summary>The player ran out of moves or time.</summary>
    public sealed class LevelFailedState : ApplicationStateBase
    {
        private readonly IUIService _ui;
        private readonly IAudioService _audio;

        public LevelFailedState(IUIService ui, IAudioService audio)
        {
            _ui = ui;
            _audio = audio;
        }

        public override GameState Id => GameState.LevelFailed;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.LevelFailed);
            _audio.PlaySfx(AudioKeys.LevelFailed);
        }
    }

    /// <summary>Options screen, reachable from both the main menu and the pause modal.</summary>
    public sealed class SettingsState : ApplicationStateBase
    {
        private readonly IUIService _ui;

        public SettingsState(IUIService ui) => _ui = ui;

        public override GameState Id => GameState.Settings;

        public override void Enter(GameState previousState)
        {
            base.Enter(previousState);
            _ = _ui.ShowScreenAsync(ScreenId.Settings);
        }

        public override void Exit(GameState nextState) => _ = _ui.HideScreenAsync(ScreenId.Settings);
    }

    /// <summary>
    /// Audio lookup keys, kept as constants so a typo is a compile error rather than a silent
    /// "no clip registered" warning at runtime.
    /// </summary>
    public static class AudioKeys
    {
        public const string MenuTheme = "music.menu";
        public const string GameplayTheme = "music.gameplay";
        public const string ButtonTap = "sfx.ui.tap";
        public const string LevelComplete = "sfx.level.complete";
        public const string LevelFailed = "sfx.level.failed";
    }
}
