using System;
using PuzzleGame.Gameplay.Board;
using UnityEngine;

namespace PuzzleGame.Gameplay.View
{
    /// <summary>
    /// Turns raw pointer positions into swap intents.
    /// <para>
    /// Both interaction styles the genre has trained players to expect are supported, because players
    /// arrive with a habit and will not switch: <b>swipe</b> a tile toward its neighbour, or <b>tap</b>
    /// one tile and then an adjacent one. They share the same selection state, so starting a swipe and
    /// releasing without travelling far enough leaves the tile selected rather than doing nothing.
    /// </para>
    /// <para>
    /// A plain class rather than a MonoBehaviour: it has no per-frame work, no Unity lifecycle, and
    /// receives everything it needs through method calls, which keeps its geometry testable.
    /// </para>
    /// </summary>
    public sealed class BoardInputController
    {
        /// <summary>
        /// Swipe distance, as a fraction of the shorter screen edge, before a drag becomes a swap.
        /// Below this, thumb jitter on a tap would fire swaps the player did not ask for.
        /// </summary>
        private const float SwipeThresholdFraction = 0.03f;

        /// <summary>Floor for the swipe threshold in pixels, for very small or unusually reported screens.</summary>
        private const float MinimumSwipeThresholdPixels = 12f;

        private readonly BoardView _view;
        private readonly Func<Camera> _cameraProvider;

        private GridPosition _selected;
        private bool _hasSelection;

        private Vector2 _pressScreenPosition;
        private bool _swipeConsumed;

        /// <summary>Raised when the player asks to swap two adjacent cells.</summary>
        public event Action<GridPosition, GridPosition> SwapRequested;

        /// <summary>Raised when the highlighted cell changes. Carries null when the selection is cleared.</summary>
        public event Action<GridPosition?> SelectionChanged;

        /// <summary>
        /// Gate for input. The entry point closes it while a move animates and while the level is over,
        /// so a player mashing the board cannot queue swaps against a board that is still moving.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        public BoardInputController(BoardView view, Func<Camera> cameraProvider)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _cameraProvider = cameraProvider ?? throw new ArgumentNullException(nameof(cameraProvider));
        }

        /// <summary>Handles a pointer press at a screen position.</summary>
        public void OnPressed(Vector2 screenPosition)
        {
            if (!IsEnabled)
            {
                return;
            }

            _pressScreenPosition = screenPosition;
            _swipeConsumed = false;

            if (!TryGetCell(screenPosition, out GridPosition cell))
            {
                ClearSelection();
                return;
            }

            // A press on the cell already selected deselects it, so a player who changes their mind is
            // not forced to make a move.
            if (_hasSelection && _selected == cell)
            {
                ClearSelection();
                return;
            }

            // Pressing an adjacent cell completes a tap-tap swap immediately; the release handler then
            // has nothing left to do.
            if (_hasSelection && GridPosition.AreAdjacent(_selected, cell))
            {
                RequestSwap(_selected, cell);
                return;
            }

            Select(cell);
        }

        /// <summary>Handles pointer movement while held.</summary>
        public void OnDragged(Vector2 screenPosition)
        {
            if (!IsEnabled || !_hasSelection || _swipeConsumed)
            {
                return;
            }

            Vector2 delta = screenPosition - _pressScreenPosition;

            if (delta.sqrMagnitude < SwipeThreshold() * SwipeThreshold())
            {
                return;
            }

            // The dominant axis wins outright. Interpolating between axes on a diagonal swipe produces a
            // swap the player did not intend roughly half the time.
            GridPosition target = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                ? (delta.x > 0f ? _selected.Right : _selected.Left)
                : (delta.y > 0f ? _selected.Above : _selected.Below);

            _swipeConsumed = true;
            RequestSwap(_selected, target);
        }

        /// <summary>Handles pointer release.</summary>
        public void OnReleased(Vector2 screenPosition)
        {
            // A release that did not travel far enough leaves the selection standing, which is what turns
            // an abandoned swipe into the first half of a tap-tap swap.
            _swipeConsumed = false;
        }

        /// <summary>Drops any selection, e.g. when the level ends or the game is paused.</summary>
        public void ClearSelection()
        {
            if (!_hasSelection)
            {
                return;
            }

            _hasSelection = false;
            SelectionChanged?.Invoke(null);
        }

        private void Select(GridPosition cell)
        {
            _selected = cell;
            _hasSelection = true;
            SelectionChanged?.Invoke(cell);
        }

        private void RequestSwap(GridPosition from, GridPosition to)
        {
            ClearSelection();
            SwapRequested?.Invoke(from, to);
        }

        private static float SwipeThreshold()
            => Mathf.Max(MinimumSwipeThresholdPixels, Mathf.Min(Screen.width, Screen.height) * SwipeThresholdFraction);

        private bool TryGetCell(Vector2 screenPosition, out GridPosition cell)
        {
            cell = default;
            Camera camera = _cameraProvider();

            if (camera == null)
            {
                return false;
            }

            // The board sits on the z=0 plane; the camera is orthographic, so its near-plane distance is
            // all ScreenToWorldPoint needs to land the ray on that plane.
            Vector3 world = camera.ScreenToWorldPoint(
                new Vector3(screenPosition.x, screenPosition.y, -camera.transform.position.z));

            return _view.TryGetCell(world, out cell);
        }
    }
}
