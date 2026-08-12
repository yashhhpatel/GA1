using System.Collections.Generic;
using PuzzleGame.Core.Services;
using UnityEngine;

namespace PuzzleGame.Data.Levels
{
    /// <summary>
    /// The ordered campaign. A single asset referencing every <see cref="LevelData"/>, which gives the
    /// build one deterministic content list instead of a <c>Resources</c> folder scan.
    /// <para>
    /// Implements <see cref="ILevelCatalog"/> so <c>ILevelService</c> depends on the abstraction. When the
    /// catalogue outgrows direct references, swap the backing store for Addressables here and no consumer
    /// changes.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "PuzzleGame/Level Database", order = 1)]
    public sealed class LevelDatabase : ScriptableObject, ILevelCatalog
    {
        [SerializeField]
        [Tooltip("Campaign order. The index of each entry in this list is the level's canonical index.")]
        private List<LevelData> levels = new();

        private Dictionary<string, LevelData> _byId;

        /// <inheritdoc />
        public int Count => levels.Count;

        /// <inheritdoc />
        public ILevelDefinition GetByIndex(int index)
            => index >= 0 && index < levels.Count ? levels[index] : null;

        /// <inheritdoc />
        public ILevelDefinition GetById(string levelId)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return null;
            }

            BuildLookupIfNeeded();
            return _byId.GetValueOrDefault(levelId);
        }

        private void BuildLookupIfNeeded()
        {
            if (_byId != null && _byId.Count == levels.Count)
            {
                return;
            }

            _byId = new Dictionary<string, LevelData>(levels.Count);
            for (int i = 0; i < levels.Count; i++)
            {
                LevelData level = levels[i];
                if (level == null)
                {
                    continue;
                }

                _byId[level.LevelId] = level;
            }
        }

        private void OnEnable() => _byId = null;

#if UNITY_EDITOR
        /// <summary>
        /// Keeps each level's serialized index in sync with its position in the list, and reports
        /// duplicate ids — the one authoring mistake that silently corrupts save data.
        /// </summary>
        private void OnValidate()
        {
            var seenIds = new HashSet<string>();
            for (int i = 0; i < levels.Count; i++)
            {
                LevelData level = levels[i];
                if (level == null)
                {
                    Debug.LogWarning($"[LevelDatabase] Entry {i} is empty.", this);
                    continue;
                }

                if (level.Index != i)
                {
                    level.AssignIndex(i);
                    UnityEditor.EditorUtility.SetDirty(level);
                }

                if (!seenIds.Add(level.LevelId))
                {
                    Debug.LogError(
                        $"[LevelDatabase] Duplicate level id '{level.LevelId}' at entry {i}. " +
                        "Ids must be unique — save data is keyed by them.", this);
                }
            }

            _byId = null;
        }
#endif
    }
}
