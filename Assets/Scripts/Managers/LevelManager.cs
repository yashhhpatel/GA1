using PuzzleGame.Core.DI;
using PuzzleGame.Core.Events;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Models;
using PuzzleGame.Utilities;
using UnityEngine;

namespace PuzzleGame.Managers
{
    /// <summary>
    /// Owns the level catalogue and the player's progression through it.
    /// <para>
    /// This manager is deliberately content-only: it answers "which levels exist, which are unlocked,
    /// how many stars does the player have" and records results. It never spawns a board or touches a
    /// gameplay object — that separation is what lets level selection and progression be tested without
    /// loading the Gameplay scene at all.
    /// </para>
    /// <para>
    /// Progress is keyed by the level's stable <c>LevelId</c>, never by its index, so inserting a level
    /// into the middle of the campaign in a later update does not shuffle existing players' progress.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelManager : MonoBehaviour, ILevelService, IInitializable
    {
        private ILevelCatalog _catalog;
        private ISaveService<SaveGameData> _saveService;
        private bool _unlockAllLevels;

        /// <inheritdoc />
        public ILevelDefinition CurrentLevel { get; private set; }

        /// <inheritdoc />
        public int LevelCount => _catalog?.Count ?? 0;

        /// <inheritdoc />
        public int HighestUnlockedIndex
        {
            get
            {
                if (_unlockAllLevels)
                {
                    return Mathf.Max(0, LevelCount - 1);
                }

                return _saveService?.Data?.Profile.HighestUnlockedLevelIndex ?? 0;
            }
        }

        /// <summary>Injected by the installer before initialization.</summary>
        public void Construct(ILevelCatalog catalog, ISaveService<SaveGameData> saveService, bool unlockAllLevels)
        {
            _catalog = catalog;
            _saveService = saveService;
            _unlockAllLevels = unlockAllLevels;
        }

        /// <inheritdoc />
        public void Initialize()
        {
            if (_catalog == null)
            {
                GameLog.Error(GameLog.Category.Level, "LevelManager has no catalogue. Check LevelInstaller.");
                return;
            }

            if (_unlockAllLevels)
            {
                GameLog.Warning(GameLog.Category.Level,
                    "All levels are unlocked (GameConfig.unlockAllLevels). Disable this before shipping.");
            }

            GameLog.Info(GameLog.Category.Level, $"Level service ready with {_catalog.Count} level(s).");
        }

        /// <inheritdoc />
        public ILevelDefinition GetLevel(int levelIndex) => _catalog?.GetByIndex(levelIndex);

        /// <inheritdoc />
        public LevelStatus GetStatus(int levelIndex)
        {
            ILevelDefinition level = GetLevel(levelIndex);
            if (level == null)
            {
                return LevelStatus.Locked;
            }

            LevelProgressData progress = _saveService?.Data?.FindProgress(level.LevelId);
            if (progress is { Completed: true })
            {
                return LevelStatus.Completed;
            }

            return levelIndex <= HighestUnlockedIndex ? LevelStatus.Unlocked : LevelStatus.Locked;
        }

        /// <inheritdoc />
        public int GetStars(int levelIndex)
        {
            ILevelDefinition level = GetLevel(levelIndex);
            if (level == null)
            {
                return 0;
            }

            return _saveService?.Data?.FindProgress(level.LevelId)?.Stars ?? 0;
        }

        /// <inheritdoc />
        public void SetCurrentLevel(int levelIndex)
        {
            ILevelDefinition level = GetLevel(levelIndex);
            if (level == null)
            {
                GameLog.Error(GameLog.Category.Level, $"Level index {levelIndex} is out of range (count {LevelCount}).");
                return;
            }

            if (GetStatus(levelIndex) == LevelStatus.Locked)
            {
                GameLog.Warning(GameLog.Category.Level, $"Level {levelIndex} is locked and was not selected.");
                return;
            }

            CurrentLevel = level;

            LevelProgressData progress = _saveService?.Data?.GetOrCreateProgress(level.LevelId);
            if (progress != null)
            {
                progress.Attempts++;
                _saveService.MarkDirty();
            }

            EventBus.Publish(new LevelLoadedEvent(levelIndex));
        }

        /// <inheritdoc />
        public void RecordCompletion(int levelIndex, int stars, float durationSeconds)
        {
            ILevelDefinition level = GetLevel(levelIndex);
            if (level == null || _saveService?.Data == null)
            {
                return;
            }

            SaveGameData save = _saveService.Data;
            LevelProgressData progress = save.GetOrCreateProgress(level.LevelId);

            int previousStars = progress.Stars;
            progress.Completed = true;
            progress.Stars = Mathf.Clamp(stars, 0, 3);
            progress.BestTimeSeconds = durationSeconds;

            // Only the improvement counts, so replaying a level for a better result cannot inflate the total.
            int gainedStars = Mathf.Max(0, progress.Stars - previousStars);
            save.Profile.TotalStars += gainedStars;
            save.Profile.HighestUnlockedLevelIndex = Mathf.Min(levelIndex + 1, Mathf.Max(0, LevelCount - 1));

            _saveService.MarkDirty();

            GameLog.Info(GameLog.Category.Level,
                $"Level {levelIndex} completed with {progress.Stars} star(s); total {save.Profile.TotalStars}.");
        }
    }
}
