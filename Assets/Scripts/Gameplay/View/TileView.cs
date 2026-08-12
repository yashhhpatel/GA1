using PuzzleGame.Gameplay.Board;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Gameplay.View
{
    /// <summary>
    /// One tile on screen.
    /// <para>
    /// Holds no rules and no board coordinate — it is told where to be and what colour to wear, and the
    /// <see cref="BoardView"/> owns the mapping from cell to instance. Keeping the coordinate out of the
    /// tile is what makes pooling safe: a recycled instance carries no stale identity from its last life.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class TileView : MonoBehaviour, IPoolable
    {
        private SpriteRenderer _renderer;
        private Transform _transform;

        /// <summary>The colour this instance is currently showing.</summary>
        public TileColor Color { get; private set; }

        /// <summary>Cached transform; every animation writes to it once per frame.</summary>
        public Transform Transform
        {
            get
            {
                if (_transform == null)
                {
                    _transform = transform;
                }

                return _transform;
            }
        }

        private void Awake()
        {
            _transform = transform;
            _renderer = GetComponent<SpriteRenderer>();
        }

        /// <summary>Sets the tile's colour and tint together, so the two can never disagree.</summary>
        public void SetColor(TileColor color, Color tint)
        {
            Color = color;

            if (_renderer == null)
            {
                _renderer = GetComponent<SpriteRenderer>();
            }

            _renderer.color = tint;
        }

        /// <summary>Sets the uniform scale used by the clear and spawn animations.</summary>
        public void SetScale(float scale) => Transform.localScale = new Vector3(scale, scale, 1f);

        /// <summary>Sets the local position within the board.</summary>
        public void SetLocalPosition(Vector3 localPosition) => Transform.localPosition = localPosition;

        /// <summary>Draw order, used to keep falling tiles above settled ones.</summary>
        public void SetSortingOrder(int order)
        {
            if (_renderer != null)
            {
                _renderer.sortingOrder = order;
            }
        }

        /// <inheritdoc />
        public void OnSpawned() => SetScale(1f);

        /// <inheritdoc />
        public void OnDespawned()
        {
            // Reset the scale the clear animation shrank it to, or the next spawn from the pool appears
            // as an invisible tile that the player cannot see but can still match.
            SetScale(1f);
            SetSortingOrder(0);
            Color = TileColor.None;
        }
    }
}
