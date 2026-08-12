using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Data.Levels
{
    /// <summary>
    /// Authoring format for a single level. Implements the Core-owned <see cref="ILevelDefinition"/>
    /// abstraction so gameplay and UI can read level content without referencing this assembly.
    /// <para>
    /// Fields are private and serialized with public read-only properties: level content is authored in
    /// the editor and must never be mutated at runtime, since ScriptableObject edits persist between
    /// play sessions in the editor and silently corrupt content.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "Level_000", menuName = "PuzzleGame/Level", order = 0)]
    public sealed class LevelData : ScriptableObject, ILevelDefinition
    {
        [Header("Identity")]
        [SerializeField]
        [Tooltip("Stable id persisted in the save file. Never change or reuse this once a level has shipped.")]
        private string levelId = "level_000";

        [SerializeField]
        [Tooltip("Zero-based campaign order. Assigned by the LevelDatabase when it validates the list.")]
        private int index;

        [SerializeField]
        [Tooltip("Localization key for the level name shown in level selection.")]
        private string displayNameKey = "level.000.name";

        [Header("Board")]
        [SerializeField, Min(1)]
        private int gridWidth = 6;

        [SerializeField, Min(1)]
        private int gridHeight = 8;

        [Header("Objectives")]
        [SerializeField, Min(0)]
        [Tooltip("Moves allowed. 0 means unlimited.")]
        private int moveLimit;

        [SerializeField, Min(0f)]
        [Tooltip("Seconds allowed. 0 means untimed.")]
        private float timeLimitSeconds;

        [SerializeField]
        [Tooltip("Score thresholds for 1, 2 and 3 stars, ascending.")]
        private int[] starThresholds = { 1000, 2500, 5000 };

        public string LevelId => levelId;
        public int Index => index;
        public string DisplayNameKey => displayNameKey;
        public int GridWidth => gridWidth;
        public int GridHeight => gridHeight;
        public int MoveLimit => moveLimit;
        public float TimeLimitSeconds => timeLimitSeconds;

        /// <summary>Score needed for <paramref name="starCount"/> stars (1..3). Returns <c>int.MaxValue</c> when undefined.</summary>
        public int GetStarThreshold(int starCount)
        {
            int arrayIndex = starCount - 1;
            return arrayIndex >= 0 && arrayIndex < starThresholds.Length
                ? starThresholds[arrayIndex]
                : int.MaxValue;
        }

        /// <summary>Called by <see cref="LevelDatabase"/> so campaign order is derived from the list, not hand-typed.</summary>
        internal void AssignIndex(int newIndex) => index = newIndex;
    }
}
