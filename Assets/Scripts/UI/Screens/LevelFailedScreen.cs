namespace PuzzleGame.UI.Screens
{
    /// <summary>Results screen shown after a loss.</summary>
    public sealed class LevelFailedScreen : GameScreenBase
    {
        /// <summary>Hooked to the Retry button.</summary>
        public void OnRetryPressed() => _ = GameFlow.RestartLevelAsync();

        /// <summary>Hooked to the Level-select button.</summary>
        public void OnLevelSelectPressed() => _ = GameFlow.GoToLevelSelectionAsync();
    }
}
