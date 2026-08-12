using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleGame.Data.Models
{
    /// <summary>
    /// Root of the persisted save file. Plain serializable classes rather than ScriptableObjects, because
    /// this is runtime state that must round-trip through JSON on device.
    /// <para>
    /// <b>Versioning:</b> <see cref="SchemaVersion"/> is written on every save and checked on load. Adding a
    /// field is backwards compatible (it deserializes to its default); removing or repurposing one requires
    /// a migration step in the save service. Never renumber or reuse a version.
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class SaveGameData
    {
        /// <summary>Current schema version emitted by this build. Bump when the shape changes.</summary>
        public const int CurrentSchemaVersion = 1;

        [SerializeField] private int schemaVersion = CurrentSchemaVersion;
        [SerializeField] private PlayerProfileData profile = new();
        [SerializeField] private SettingsData settings = new();
        [SerializeField] private List<LevelProgressData> levelProgress = new();

        public int SchemaVersion
        {
            get => schemaVersion;
            set => schemaVersion = value;
        }

        public PlayerProfileData Profile => profile;
        public SettingsData Settings => settings;
        public List<LevelProgressData> LevelProgress => levelProgress;

        /// <summary>
        /// Returns the progress record for <paramref name="levelId"/>, creating one when the level has
        /// never been played. Callers must still mark the save dirty after mutating the result.
        /// </summary>
        public LevelProgressData GetOrCreateProgress(string levelId)
        {
            for (int i = 0; i < levelProgress.Count; i++)
            {
                if (string.Equals(levelProgress[i].LevelId, levelId, StringComparison.Ordinal))
                {
                    return levelProgress[i];
                }
            }

            var created = new LevelProgressData(levelId);
            levelProgress.Add(created);
            return created;
        }

        /// <summary>Returns the progress record for a level, or <c>null</c> when it has never been played.</summary>
        public LevelProgressData FindProgress(string levelId)
        {
            for (int i = 0; i < levelProgress.Count; i++)
            {
                if (string.Equals(levelProgress[i].LevelId, levelId, StringComparison.Ordinal))
                {
                    return levelProgress[i];
                }
            }

            return null;
        }
    }

    /// <summary>Identity and campaign-wide progression counters.</summary>
    [Serializable]
    public sealed class PlayerProfileData
    {
        [SerializeField] private string playerId = Guid.NewGuid().ToString("N");
        [SerializeField] private int highestUnlockedLevelIndex;
        [SerializeField] private int totalStars;
        [SerializeField] private long firstLaunchUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        [SerializeField] private long lastPlayedUnixSeconds;

        /// <summary>Locally generated, offline-first identifier. Not personally identifying.</summary>
        public string PlayerId => playerId;

        public int HighestUnlockedLevelIndex
        {
            get => highestUnlockedLevelIndex;
            set => highestUnlockedLevelIndex = Mathf.Max(highestUnlockedLevelIndex, value);
        }

        public int TotalStars
        {
            get => totalStars;
            set => totalStars = Mathf.Max(0, value);
        }

        public long FirstLaunchUnixSeconds => firstLaunchUnixSeconds;

        public long LastPlayedUnixSeconds
        {
            get => lastPlayedUnixSeconds;
            set => lastPlayedUnixSeconds = value;
        }
    }

    /// <summary>Player-facing options. Mirrors what the Settings screen exposes.</summary>
    [Serializable]
    public sealed class SettingsData
    {
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float uiVolume = 1f;
        [SerializeField] private bool hapticsEnabled = true;
        [SerializeField] private bool reducedMotion;
        [SerializeField] private string languageCode = "en";

        public float MasterVolume { get => masterVolume; set => masterVolume = Mathf.Clamp01(value); }
        public float MusicVolume { get => musicVolume; set => musicVolume = Mathf.Clamp01(value); }
        public float SfxVolume { get => sfxVolume; set => sfxVolume = Mathf.Clamp01(value); }
        public float UiVolume { get => uiVolume; set => uiVolume = Mathf.Clamp01(value); }
        public bool HapticsEnabled { get => hapticsEnabled; set => hapticsEnabled = value; }

        /// <summary>Accessibility option that suppresses large screen transitions and camera shake.</summary>
        public bool ReducedMotion { get => reducedMotion; set => reducedMotion = value; }

        public string LanguageCode { get => languageCode; set => languageCode = value; }
    }

    /// <summary>Per-level results. Keyed by the level's stable id, never by its index.</summary>
    [Serializable]
    public sealed class LevelProgressData
    {
        [SerializeField] private string levelId;
        [SerializeField] private int stars;
        [SerializeField] private int bestScore;
        [SerializeField] private float bestTimeSeconds;
        [SerializeField] private int attempts;
        [SerializeField] private bool completed;

        public LevelProgressData() { }

        public LevelProgressData(string levelId) => this.levelId = levelId;

        public string LevelId => levelId;
        public int Stars { get => stars; set => stars = Mathf.Clamp(Mathf.Max(stars, value), 0, 3); }
        public int BestScore { get => bestScore; set => bestScore = Mathf.Max(bestScore, value); }
        public float BestTimeSeconds
        {
            get => bestTimeSeconds;
            set => bestTimeSeconds = bestTimeSeconds <= 0f ? value : Mathf.Min(bestTimeSeconds, value);
        }
        public int Attempts { get => attempts; set => attempts = value; }
        public bool Completed { get => completed; set => completed = completed || value; }
    }
}
