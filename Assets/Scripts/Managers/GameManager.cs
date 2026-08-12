using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Core.StateMachine;
using PuzzleGame.Managers.States;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Managers
{
    /// <summary>
    /// The application's flow coordinator: it owns the state machine and orchestrates the other services
    /// during transitions (select a level → load the scene → start playing).
    /// <para>
    /// <b>Why this is not a singleton:</b> every consumer resolves <see cref="IGameFlowService"/> from the
    /// <c>ServiceLocator</c> instead of reaching for a static <c>GameManager.Instance</c>. That keeps the
    /// dependency visible at the point of use, allows a test to register a fake flow service, and stops
    /// this class from becoming the god-object that every other script talks to directly.
    /// </para>
    /// <para>
    /// <b>What it does not do:</b> it holds no puzzle rules, no board state and no scoring. Those belong
    /// to the Gameplay assembly, which reports results back through the event bus.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour, IGameFlowService, IInitializable, IDisposableService
    {
        private readonly GameStateMachine _stateMachine = new();

        private ISceneService _sceneService;
        private ILevelService _levelService;
        private IUIService _uiService;
        private IAudioService _audioService;
        private IInputService _inputService;
        private bool _preventScreenDimming;

        private int _currentLevelIndex = -1;
        private float _levelStartTime;

        /// <inheritdoc />
        public GameState CurrentState => _stateMachine.CurrentState;

        /// <inheritdoc />
        public bool IsPaused { get; private set; }

        /// <summary>Injected by the installer before initialization.</summary>
        public void Construct(
            ISceneService sceneService,
            ILevelService levelService,
            IUIService uiService,
            IAudioService audioService,
            IInputService inputService,
            bool preventScreenDimming)
        {
            _sceneService = sceneService;
            _levelService = levelService;
            _uiService = uiService;
            _audioService = audioService;
            _inputService = inputService;
            _preventScreenDimming = preventScreenDimming;
        }

        /// <inheritdoc />
        public void Initialize()
        {
            BuildStateMachine();
            SubscribeToEvents();
            _stateMachine.TransitionTo(GameState.Booting);
            GameLog.Info(GameLog.Category.Core, "Game flow service ready.");
        }

        /// <summary>
        /// Declares every legal transition in one place. Reading this method should tell a new engineer
        /// the entire shape of the game's flow without opening another file.
        /// </summary>
        private void BuildStateMachine()
        {
            _stateMachine.RegisterState(new BootingState(),
                GameState.MainMenu);

            _stateMachine.RegisterState(new MainMenuState(_uiService, _audioService),
                GameState.LevelSelection, GameState.Settings, GameState.Loading);

            _stateMachine.RegisterState(new LevelSelectionState(_uiService),
                GameState.MainMenu, GameState.Loading, GameState.Settings);

            _stateMachine.RegisterState(new LoadingState(_inputService),
                GameState.Playing, GameState.MainMenu, GameState.LevelSelection);

            _stateMachine.RegisterState(new PlayingState(_uiService, _inputService, _preventScreenDimming),
                GameState.Paused, GameState.LevelComplete, GameState.LevelFailed, GameState.Loading);

            _stateMachine.RegisterState(new PausedState(_uiService),
                GameState.Playing, GameState.Settings, GameState.Loading);

            _stateMachine.RegisterState(new LevelCompleteState(_uiService, _audioService),
                GameState.Loading, GameState.LevelSelection, GameState.MainMenu);

            _stateMachine.RegisterState(new LevelFailedState(_uiService, _audioService),
                GameState.Loading, GameState.Playing, GameState.LevelSelection, GameState.MainMenu);

            _stateMachine.RegisterState(new SettingsState(_uiService),
                GameState.MainMenu, GameState.Paused, GameState.LevelSelection);
        }

        private void SubscribeToEvents()
        {
            EventBus.Subscribe<LevelCompletedEvent>(OnLevelCompleted);
            EventBus.Subscribe<LevelFailedEvent>(OnLevelFailed);
        }

        private void UnsubscribeFromEvents()
        {
            EventBus.Unsubscribe<LevelCompletedEvent>(OnLevelCompleted);
            EventBus.Unsubscribe<LevelFailedEvent>(OnLevelFailed);
        }

        /// <inheritdoc />
        public void ChangeState(GameState state) => _stateMachine.TransitionTo(state);

        /// <inheritdoc />
        public async Awaitable StartLevelAsync(int levelIndex)
        {
            if (_sceneService.IsLoading)
            {
                return;
            }

            if (_levelService.GetStatus(levelIndex) == LevelStatus.Locked)
            {
                GameLog.Warning(GameLog.Category.Level, $"Refused to start locked level {levelIndex}.");
                return;
            }

            _currentLevelIndex = levelIndex;
            _levelService.SetCurrentLevel(levelIndex);

            _stateMachine.TransitionTo(GameState.Loading);
            await _sceneService.LoadSceneAsync(SceneId.Gameplay);

            _audioService.PlayMusic(AudioKeys.GameplayTheme);
            _levelStartTime = Time.time;
            _stateMachine.TransitionTo(GameState.Playing);
        }

        /// <inheritdoc />
        public Awaitable RestartLevelAsync() => StartLevelAsync(_currentLevelIndex);

        /// <inheritdoc />
        public async Awaitable LoadNextLevelAsync()
        {
            int nextIndex = _currentLevelIndex + 1;

            if (nextIndex >= _levelService.LevelCount)
            {
                // End of the campaign — send the player somewhere meaningful rather than failing silently.
                GameLog.Info(GameLog.Category.Level, "Campaign complete; returning to level selection.");
                await GoToLevelSelectionAsync();
                return;
            }

            await StartLevelAsync(nextIndex);
        }

        /// <inheritdoc />
        public async Awaitable QuitToMenuAsync()
        {
            SetPaused(false);
            _stateMachine.TransitionTo(GameState.Loading);
            await _sceneService.LoadSceneAsync(SceneId.MainMenu);
            _stateMachine.TransitionTo(GameState.MainMenu);
        }

        /// <inheritdoc />
        public async Awaitable GoToLevelSelectionAsync()
        {
            _stateMachine.TransitionTo(GameState.Loading);
            await _sceneService.LoadSceneAsync(SceneId.LevelSelection);
            _stateMachine.TransitionTo(GameState.LevelSelection);
        }

        /// <inheritdoc />
        public void SetPaused(bool isPaused)
        {
            if (IsPaused == isPaused)
            {
                return;
            }

            // Only gameplay can be paused; pausing on a menu would freeze the UI's own animations.
            if (isPaused && CurrentState != GameState.Playing)
            {
                return;
            }

            IsPaused = isPaused;

            // Time.timeScale drives gameplay only. UI transitions and music fades use unscaled time
            // precisely so they keep running while this is zero.
            Time.timeScale = isPaused ? 0f : 1f;
            _inputService.IsEnabled = !isPaused;

            _stateMachine.TransitionTo(isPaused ? GameState.Paused : GameState.Playing);
            EventBus.Publish(new GamePausedEvent(isPaused));
        }

        private void OnLevelCompleted(LevelCompletedEvent evt)
        {
            _levelService.RecordCompletion(evt.LevelIndex, evt.Stars, evt.DurationSeconds);
            _stateMachine.TransitionTo(GameState.LevelComplete);
        }

        private void OnLevelFailed(LevelFailedEvent evt) => _stateMachine.TransitionTo(GameState.LevelFailed);

        /// <summary>
        /// Seconds spent in the current attempt, excluding paused time. Gameplay uses this when it
        /// publishes <see cref="LevelCompletedEvent"/>.
        /// </summary>
        public float CurrentLevelDuration => CurrentState == GameState.Playing || CurrentState == GameState.Paused
            ? Time.time - _levelStartTime
            : 0f;

        /// <summary>
        /// Mobile focus loss must pause immediately. The player did not choose to leave — a call came in —
        /// and returning to a level that kept running is a guaranteed one-star review.
        /// </summary>
        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused && CurrentState == GameState.Playing)
            {
                SetPaused(true);
            }
        }

        /// <inheritdoc />
        public void DisposeService()
        {
            UnsubscribeFromEvents();
            Time.timeScale = 1f;
        }
    }
}
