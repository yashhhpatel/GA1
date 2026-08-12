using PuzzleGame.Core.Services;

namespace PuzzleGame.UI.Screens
{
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
}
