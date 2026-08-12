using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;
using PuzzleGame.Gameplay.View;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Gameplay
{
    /// <summary>
    /// The Gameplay scene's root object and the boundary between the application shell and the puzzle.
    /// <para>
    /// The direction of dependency here is the point of the whole module. Gameplay <b>pulls</b> what it
    /// needs from services — the current level, input, camera framing — and <b>pushes</b> results back as
    /// events. It never calls the GameManager to change state: it reports that a level was completed, and
    /// the shell decides what completing a level means. That is what keeps the puzzle rules testable in
    /// isolation and stops the shell and the board from growing knowledge of each other's internals.
    /// </para>
    /// <para>
    /// This class holds no rules of its own. It is wiring: services in, <see cref="MatchThreeGame"/> in
    /// the middle, <see cref="BoardView"/> and the event bus out.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayEntryPoint : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Board presentation and difficulty settings.")]
        private BoardConfig boardConfig;

        [SerializeField]
        [Tooltip("Renderer for the board. Usually a child object of this one.")]
        private BoardView boardView;

        [SerializeField]
        [Tooltip("Fixed random seed for reproducible boards. Leave at 0 to seed from the clock.")]
        private int debugSeed;

        private ILevelService _levelService;
        private IInputService _inputService;
        private IGameFlowService _gameFlow;
        private ICameraService _cameraService;
        private IAudioService _audioService;
        private IEffectsService _effectsService;

        private MatchThreeGame _game;
        private BoardInputController _boardInput;
        private float _levelStartTime;

        /// <summary>The level this scene was loaded to play.</summary>
        public ILevelDefinition CurrentLevel { get; private set; }

        /// <summary>The running game, for tests and debug tooling. Null before <c>Start</c> completes.</summary>
        public MatchThreeGame Game => _game;

        private void Start()
        {
            if (!ServiceLocator.IsReady)
            {
                // Someone pressed Play from the Gameplay scene directly. Say so clearly rather than
                // throwing a null reference from somewhere deeper.
                GameLog.Error(GameLog.Category.Gameplay,
                    "Services are not initialized. Enter play mode from the Bootstrap scene " +
                    "(Tools > PuzzleGame > Play From Bootstrap).");
                return;
            }

            _levelService = ServiceLocator.Get<ILevelService>();
            _inputService = ServiceLocator.Get<IInputService>();
            _gameFlow = ServiceLocator.Get<IGameFlowService>();
            ServiceLocator.TryGet(out _cameraService);
            ServiceLocator.TryGet(out _audioService);
            ServiceLocator.TryGet(out _effectsService);

            CurrentLevel = _levelService.CurrentLevel;

            if (CurrentLevel == null)
            {
                GameLog.Error(GameLog.Category.Gameplay, "No level was selected before the Gameplay scene loaded.");
                return;
            }

            if (boardConfig == null || boardView == null)
            {
                GameLog.Error(GameLog.Category.Gameplay,
                    "GameplayEntryPoint is missing its board config or board view.", this);
                return;
            }

            BuildLevel(CurrentLevel);
        }

        private void OnDestroy()
        {
            UnsubscribeFromInput();

            if (_game != null)
            {
                _game.Session.Finished -= OnLevelFinished;
                _game.BoardReshuffled -= OnBoardReshuffled;
            }

            if (_boardInput != null)
            {
                _boardInput.SwapRequested -= OnSwapRequested;
            }

            // Paired with Initialize. The scene teardown would collect these anyway, but returning the
            // pool explicitly keeps the lifetime symmetric and makes a leak visible if this class is ever
            // reused without a scene reload.
            if (boardView != null)
            {
                boardView.Teardown();
            }
        }

        private void Update()
        {
            // The session clock must not run while a modal is up or the level is over. The shell owns
            // that decision, so the shell is asked rather than second-guessed.
            if (_game == null || _game.Session.IsFinished || _gameFlow.IsPaused
                || _gameFlow.CurrentState != GameState.Playing)
            {
                return;
            }

            float previousSeconds = Mathf.Floor(_game.Session.ElapsedSeconds);
            _game.Tick(Time.deltaTime);

            // A timed level's HUD only needs a new number when the displayed second changes; publishing
            // every frame would wake every listener sixty times a second to say nothing.
            if (_game.Session.HasTimeLimit && Mathf.Floor(_game.Session.ElapsedSeconds) > previousSeconds)
            {
                PublishProgress();
            }
        }

        /// <summary>Builds the board for <paramref name="level"/> and hands control to the player.</summary>
        private void BuildLevel(ILevelDefinition level)
        {
            IRandomSource random = debugSeed != 0
                ? new SystemRandomSource(debugSeed)
                : new SystemRandomSource();

            _game = new MatchThreeGame(level, boardConfig.ColorCount, random);
            _game.Session.Finished += OnLevelFinished;
            _game.BoardReshuffled += OnBoardReshuffled;

            if (!_game.Start())
            {
                GameLog.Warning(GameLog.Category.Gameplay,
                    $"Level '{level.LevelId}' generated a board with no legal opening move.");
            }

            boardView.Initialize(_game.Board, boardConfig);
            _cameraService?.FrameBoard(boardView.BoardWorldSize, boardConfig.BoardPadding);

            _boardInput = new BoardInputController(boardView, () => _cameraService?.GameplayCamera);
            _boardInput.SwapRequested += OnSwapRequested;

            SubscribeToInput();
            _levelStartTime = Time.time;

            PublishProgress();
            EventBus.Publish(new LevelLoadedEvent(level.Index));

            GameLog.Info(GameLog.Category.Gameplay,
                $"Level '{level.LevelId}' ready ({level.GridWidth}x{level.GridHeight}, " +
                $"{boardConfig.ColorCount} colours, target {_game.Session.TargetScore}).");
        }

        private void SubscribeToInput()
        {
            _inputService.Pressed += OnPointerPressed;
            _inputService.Dragged += OnPointerDragged;
            _inputService.Released += OnPointerReleased;
        }

        private void UnsubscribeFromInput()
        {
            if (_inputService == null)
            {
                return;
            }

            _inputService.Pressed -= OnPointerPressed;
            _inputService.Dragged -= OnPointerDragged;
            _inputService.Released -= OnPointerReleased;
        }

        private void OnPointerPressed(Vector2 screenPosition) => _boardInput?.OnPressed(screenPosition);

        private void OnPointerDragged(Vector2 screenPosition) => _boardInput?.OnDragged(screenPosition);

        private void OnPointerReleased(Vector2 screenPosition) => _boardInput?.OnReleased(screenPosition);

        /// <summary>
        /// Plays one move end to end. Fire-and-forget from the input event, and serialized by
        /// <see cref="BoardInputController.IsEnabled"/> so a second swap cannot start while this one is
        /// still on screen.
        /// </summary>
        private async void OnSwapRequested(GridPosition from, GridPosition to)
        {
            if (_game == null || _game.Session.IsFinished || boardView.IsAnimating)
            {
                return;
            }

            _boardInput.IsEnabled = false;

            try
            {
                if (!_game.TrySwap(from, to, out MoveResult result))
                {
                    _audioService?.PlaySfx(GameplayKeys.InvalidSwapSfx);
                    await boardView.PlayRejectedSwapAsync(from, to);
                    return;
                }

                // The model is already fully resolved at this point; the view is replaying history and
                // the score is final, so the HUD can be updated before the animation finishes.
                PublishProgress();
                PlayMoveFeedback(result);

                await boardView.PlayMoveAsync(from, to, result);

                if (_game.EnsurePlayable())
                {
                    _audioService?.PlaySfx(GameplayKeys.ReshuffleSfx);
                    await boardView.PlayReshuffleAsync();
                }
            }
            finally
            {
                // Reopened only while the level is still live. The session can finish partway through
                // this animation — the last move of a budget resolves while its cascade is still on
                // screen — and re-enabling input then would let a tap land on a board that is over.
                if (_boardInput != null)
                {
                    _boardInput.IsEnabled = !_game.Session.IsFinished;
                }
            }
        }

        private void PlayMoveFeedback(MoveResult result)
        {
            _audioService?.PlaySfx(result.CascadeCount > 1 ? GameplayKeys.CascadeSfx : GameplayKeys.MatchSfx);

            if (_effectsService == null)
            {
                return;
            }

            foreach (CascadeStep step in result.Steps)
            {
                foreach (MatchGroup group in step.Matches)
                {
                    foreach (GridPosition cell in group.Positions)
                    {
                        _effectsService.PlayEffect(GameplayKeys.ClearEffect, boardView.CellToWorld(cell));
                    }
                }
            }

            if (result.LargestGroup >= boardConfig.ShakeGroupThreshold)
            {
                _cameraService?.Shake(boardConfig.ShakeAmplitude, durationSeconds: 0.2f);
                _effectsService.PlayHaptic();
            }
        }

        private void OnBoardReshuffled()
            => GameLog.Info(GameLog.Category.Gameplay, "Board had no legal moves and was reshuffled.");

        private void OnLevelFinished(LevelOutcome outcome)
        {
            _boardInput.ClearSelection();
            _boardInput.IsEnabled = false;

            if (outcome == LevelOutcome.Won)
            {
                ReportLevelCompleted(_game.Session.Stars);
            }
            else
            {
                ReportLevelFailed();
            }
        }

        private void PublishProgress()
        {
            LevelSession session = _game.Session;

            EventBus.Publish(new LevelProgressEvent(
                session.Score,
                session.TargetScore,
                session.Stars,
                session.MovesRemaining,
                session.TimeRemaining));
        }

        /// <summary>
        /// Reports a win. The GameManager listens and drives the state transition and the save write.
        /// </summary>
        public void ReportLevelCompleted(int stars)
            => EventBus.Publish(new LevelCompletedEvent(CurrentLevel.Index, stars, Time.time - _levelStartTime));

        /// <summary>Reports a loss.</summary>
        public void ReportLevelFailed()
            => EventBus.Publish(new LevelFailedEvent(CurrentLevel.Index));
    }
}
