using PuzzleGame.Core.Services;

namespace PuzzleGame.UI.Screens
{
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
}
