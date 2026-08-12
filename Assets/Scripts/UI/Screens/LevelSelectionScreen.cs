using PuzzleGame.Core.Services;

namespace PuzzleGame.UI.Screens
{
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
}
