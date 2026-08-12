namespace PuzzleGame.UI.Screens
{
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
}
