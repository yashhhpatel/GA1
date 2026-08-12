using PuzzleGame.Gameplay.Board;
using UnityEngine;

namespace PuzzleGame.Gameplay
{
    /// <summary>
    /// Designer-owned presentation and difficulty settings for the puzzle board.
    /// <para>
    /// The rules layer takes only a colour <i>count</i> from this asset and nothing else. Everything
    /// below the difficulty header is timing and appearance, which the rules must never read: the moment
    /// a rule depends on an animation duration, the game becomes unplayable at a different frame rate and
    /// untestable without a scene.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "BoardConfig", menuName = "PuzzleGame/Config/Board Config", order = 10)]
    public sealed class BoardConfig : ScriptableObject
    {
        [Header("Difficulty")]
        [SerializeField, Range(TileColors.MinCount, TileColors.MaxCount)]
        [Tooltip("Tile colours in play. Fewer colours means denser matches and an easier board.")]
        private int colorCount = 5;

        [Header("Layout")]
        [SerializeField, Min(0.05f)]
        [Tooltip("World-space size of one cell. The board's world size is this times its grid dimensions.")]
        private float cellSize = 0.9f;

        [SerializeField, Min(0f)]
        [Tooltip("World units kept between the board and the edge of the safe area.")]
        private float boardPadding = 0.5f;

        [Header("Palette")]
        [SerializeField]
        [Tooltip("Tint per tile colour, in TileColor order (Red, Blue, Green, Yellow, Purple, Orange). " +
                 "Chosen to stay distinguishable for the most common colour-vision deficiencies — " +
                 "brightness and shape carry as much of the difference as hue does.")]
        private Color[] palette =
        {
            new(0.91f, 0.30f, 0.35f),
            new(0.25f, 0.55f, 0.95f),
            new(0.35f, 0.78f, 0.45f),
            new(0.98f, 0.80f, 0.25f),
            new(0.66f, 0.44f, 0.90f),
            new(0.97f, 0.55f, 0.20f)
        };

        [Header("Animation")]
        [SerializeField, Range(0.05f, 0.5f)]
        [Tooltip("Seconds for two tiles to trade places.")]
        private float swapDuration = 0.14f;

        [SerializeField, Range(0.05f, 0.5f)]
        [Tooltip("Seconds for a matched tile to shrink out.")]
        private float clearDuration = 0.16f;

        [SerializeField, Range(0.05f, 0.6f)]
        [Tooltip("Seconds for tiles to fall and refill after a clear, regardless of distance.")]
        private float fallDuration = 0.22f;

        [SerializeField, Range(0f, 0.4f)]
        [Tooltip("Pause between one cascade resolving and the next starting, so a chain reads as a chain " +
                 "rather than one long blur.")]
        private float cascadePause = 0.08f;

        [Header("Feedback")]
        [SerializeField, Min(0)]
        [Tooltip("Group size at and above which the camera shakes.")]
        private int shakeGroupThreshold = 5;

        [SerializeField, Min(0f)]
        [Tooltip("Shake amplitude in world units for a large clear.")]
        private float shakeAmplitude = 0.12f;

        public int ColorCount => BoardModel.ClampColorCount(colorCount);
        public float CellSize => cellSize;
        public float BoardPadding => boardPadding;
        public float SwapDuration => swapDuration;
        public float ClearDuration => clearDuration;
        public float FallDuration => fallDuration;
        public float CascadePause => cascadePause;
        public int ShakeGroupThreshold => shakeGroupThreshold;
        public float ShakeAmplitude => shakeAmplitude;

        /// <summary>
        /// The tint for a tile colour. Falls back to white rather than throwing, so a half-authored
        /// palette shows up as a plain board instead of taking the level down.
        /// </summary>
        public Color GetTint(TileColor color)
        {
            int index = TileColors.ToIndex(color);
            return index >= 0 && palette != null && index < palette.Length ? palette[index] : Color.white;
        }

        /// <summary>World-space size of a board with the given cell dimensions.</summary>
        public Vector2 GetBoardWorldSize(int gridWidth, int gridHeight)
            => new(gridWidth * cellSize, gridHeight * cellSize);

        private void OnValidate()
        {
            // A short palette is the difference between "two colours look similar" and "two colours are
            // both white and the level is unplayable", so it is worth flagging at author time.
            if (palette != null && palette.Length < TileColors.MaxCount)
            {
                Debug.LogWarning(
                    $"[BoardConfig] Palette has {palette.Length} entries; {TileColors.MaxCount} are needed " +
                    "to cover every tile colour.", this);
            }
        }
    }
}
