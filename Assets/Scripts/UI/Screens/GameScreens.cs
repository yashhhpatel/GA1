using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.UI.Core;
using TMPro;
using UnityEngine;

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

    /// <summary>
    /// Non-blocking HUD shown during play. Owns the pause entry point and mirrors the level scoreboard.
    /// <para>
    /// It reads the board through <see cref="LevelProgressEvent"/> and nothing else. The UI assembly does
    /// not reference Gameplay — a HUD that reached into the board for a score would make the two
    /// impossible to build, test or replace separately, and this screen has to keep working in contexts
    /// where there is no board at all.
    /// </para>
    /// </summary>
    public sealed class GameplayHudScreen : GameScreenBase
    {
        [SerializeField]
        [Tooltip("Displays the current score. Optional — leave empty on a HUD that does not show one.")]
        private TMP_Text scoreLabel;

        [SerializeField]
        [Tooltip("Displays moves remaining. Hidden automatically on a level with no move limit.")]
        private TMP_Text movesLabel;

        [SerializeField]
        [Tooltip("Displays time remaining. Hidden automatically on an untimed level.")]
        private TMP_Text timeLabel;

        [SerializeField]
        [Tooltip("Optional. Horizontally scaled from 0..1 as the score approaches the one-star target.")]
        private RectTransform targetProgressFill;

        [SerializeField]
        [Tooltip("Star icons enabled as each threshold is passed, in ascending order.")]
        private GameObject[] starIcons;

        /// <summary>Hooked to the Pause button.</summary>
        public void OnPausePressed() => GameFlow.SetPaused(true);

        private void OnEnable() => EventBus.Subscribe<LevelProgressEvent>(OnProgressChanged);

        private void OnDisable() => EventBus.Unsubscribe<LevelProgressEvent>(OnProgressChanged);

        private void OnProgressChanged(LevelProgressEvent progress)
        {
            // Progress arrives once per scored move and once per displayed second, so plain formatting
            // here is a handful of small strings per level rather than a per-frame allocation.
            if (scoreLabel != null)
            {
                scoreLabel.text = progress.Score.ToString();
            }

            if (movesLabel != null)
            {
                movesLabel.gameObject.SetActive(progress.HasMoveLimit);

                if (progress.HasMoveLimit)
                {
                    movesLabel.text = progress.MovesRemaining.ToString();
                }
            }

            if (timeLabel != null)
            {
                timeLabel.gameObject.SetActive(progress.HasTimeLimit);

                if (progress.HasTimeLimit)
                {
                    int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(progress.SecondsRemaining));
                    timeLabel.text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
                }
            }

            if (targetProgressFill != null)
            {
                // Scaled rather than filled, matching LoadingOverlay: it keeps this assembly free of the
                // uGUI assembly and works whatever the bar is made of.
                float fill = progress.TargetScore > 0 && progress.TargetScore != int.MaxValue
                    ? Mathf.Clamp01(progress.Score / (float)progress.TargetScore)
                    : 0f;

                Vector3 scale = targetProgressFill.localScale;
                targetProgressFill.localScale = new Vector3(fill, scale.y, scale.z);
            }

            if (starIcons == null)
            {
                return;
            }

            for (int i = 0; i < starIcons.Length; i++)
            {
                if (starIcons[i] != null)
                {
                    starIcons[i].SetActive(i < progress.Stars);
                }
            }
        }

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
