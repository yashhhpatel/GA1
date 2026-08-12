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
    /// <para>
    /// <b>One screen per file, and the file name must match the class.</b> Unity binds a MonoBehaviour's
    /// script reference by file name; classes sharing a file cannot be bound, so a prefab built from them
    /// saves with <c>m_Script: {fileID: 0}</c> and loses every screen on reload. This whole folder is
    /// split for that reason.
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
}
