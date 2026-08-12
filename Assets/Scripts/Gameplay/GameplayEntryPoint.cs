using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Gameplay
{
    /// <summary>
    /// The Gameplay scene's root object and the boundary between the application shell and the puzzle
    /// itself.
    /// <para>
    /// <b>Architecture module note:</b> no puzzle rules are implemented here. This class exists to fix the
    /// <i>contract</i> between the two halves of the game, so that gameplay can be built in the next
    /// module without reopening any decision made here:
    /// </para>
    /// <list type="bullet">
    /// <item>Gameplay <b>pulls</b> what it needs from services (the current level, input, camera framing).</item>
    /// <item>Gameplay <b>pushes</b> results back as events (<see cref="LevelCompletedEvent"/>,
    /// <see cref="LevelFailedEvent"/>) and never calls into the GameManager to change state itself.</item>
    /// </list>
    /// <para>
    /// That direction of dependency is what keeps the puzzle rules testable in isolation and stops the
    /// shell and the board from growing knowledge of each other's internals.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayEntryPoint : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("World-space size of the board, used to frame the camera before the first frame is drawn.")]
        private Vector2 boardWorldSize = new(6f, 8f);

        [SerializeField, Min(0f)]
        [Tooltip("World units of breathing room kept between the board and the safe-area edges.")]
        private float boardPadding = 0.5f;

        private ILevelService _levelService;
        private IInputService _inputService;
        private ICameraService _cameraService;

        private float _levelStartTime;

        /// <summary>The level this scene was loaded to play.</summary>
        public ILevelDefinition CurrentLevel { get; private set; }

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
            ServiceLocator.TryGet(out _cameraService);

            CurrentLevel = _levelService.CurrentLevel;

            if (CurrentLevel == null)
            {
                GameLog.Error(GameLog.Category.Gameplay, "No level was selected before the Gameplay scene loaded.");
                return;
            }

            _cameraService?.FrameBoard(boardWorldSize, boardPadding);
            _levelStartTime = Time.time;

            SubscribeToInput();
            BuildLevel(CurrentLevel);
        }

        private void OnDestroy() => UnsubscribeFromInput();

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

        /// <summary>
        /// Constructs the board for <paramref name="level"/>. Implemented in the gameplay module.
        /// </summary>
        private void BuildLevel(ILevelDefinition level)
        {
            GameLog.Info(GameLog.Category.Gameplay,
                $"Level '{level.LevelId}' ready ({level.GridWidth}x{level.GridHeight}).");
        }

        private void OnPointerPressed(Vector2 screenPosition) { }

        private void OnPointerDragged(Vector2 screenPosition) { }

        private void OnPointerReleased(Vector2 screenPosition) { }

        /// <summary>
        /// Reports a win. Call this from the puzzle rules; the GameManager listens and drives the
        /// state transition and the save write.
        /// </summary>
        public void ReportLevelCompleted(int stars)
            => EventBus.Publish(new LevelCompletedEvent(CurrentLevel.Index, stars, Time.time - _levelStartTime));

        /// <summary>Reports a loss.</summary>
        public void ReportLevelFailed()
            => EventBus.Publish(new LevelFailedEvent(CurrentLevel.Index));
    }
}
