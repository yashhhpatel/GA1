using System.Collections.Generic;
using System.IO;
using PuzzleGame.Data.Levels;
using UnityEditor;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Generates a starter campaign of <see cref="LevelData"/> assets and registers them in the
    /// <see cref="LevelDatabase"/>.
    /// <para>
    /// The wizard already creates an empty level database, which leaves the game unplayable in a way that
    /// looks like a bug: the Gameplay scene loads and immediately reports that no level was selected.
    /// This fills it with a playable ramp so the project runs end to end out of the box.
    /// </para>
    /// <para>
    /// <b>These numbers are a starting point, not a tuned campaign.</b> The thresholds are derived from
    /// the score model rather than from play data — roughly 40%, 62% and 85% of what an average move rate
    /// yields over the move budget. Expect to move them after the first playtest; that is what they are
    /// there for.
    /// </para>
    /// </summary>
    public static class LevelContentSetup
    {
        private const string LevelFolder = "Assets/ScriptableObjects/Levels";
        private const string DatabasePath = LevelFolder + "/LevelDatabase.asset";

        /// <summary>Points an average move is worth, used to derive the star thresholds.</summary>
        private const int AssumedScorePerMove = 250;

        /// <summary>Fractions of the expected total score that earn one, two and three stars.</summary>
        private static readonly float[] StarFractions = { 0.40f, 0.62f, 0.85f };

        /// <summary>
        /// The campaign shape: move budgets tighten, and two levels swap the move budget for a clock so
        /// the pacing changes rather than only getting harder.
        /// </summary>
        private static readonly LevelSpec[] Campaign =
        {
            new(moveLimit: 30, timeLimitSeconds: 0f),
            new(moveLimit: 28, timeLimitSeconds: 0f),
            new(moveLimit: 26, timeLimitSeconds: 0f),
            new(moveLimit: 25, timeLimitSeconds: 0f),
            new(moveLimit: 0, timeLimitSeconds: 120f),
            new(moveLimit: 24, timeLimitSeconds: 0f),
            new(moveLimit: 22, timeLimitSeconds: 0f),
            new(moveLimit: 21, timeLimitSeconds: 0f),
            new(moveLimit: 0, timeLimitSeconds: 90f),
            new(moveLimit: 20, timeLimitSeconds: 0f)
        };

        /// <summary>Creates any missing level assets and rebuilds the database's ordered list.</summary>
        [MenuItem("Tools/PuzzleGame/Create Starter Levels", priority = 23)]
        public static void CreateStarterLevels()
        {
            var levels = new List<LevelData>(Campaign.Length);

            for (int i = 0; i < Campaign.Length; i++)
            {
                levels.Add(CreateLevelIfMissing(i, Campaign[i]));
            }

            RegisterInDatabase(levels);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Setup] Starter campaign ready: {levels.Count} levels.");
        }

        private static LevelData CreateLevelIfMissing(int index, LevelSpec spec)
        {
            string path = $"{LevelFolder}/Level_{index:000}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);

            if (existing != null)
            {
                return existing;
            }

            var level = ScriptableObject.CreateInstance<LevelData>();
            AssetDatabase.CreateAsset(level, path);

            // The fields are private, as they should be — an authoring format that exposes setters gets
            // mutated at runtime eventually, and ScriptableObject edits persist between play sessions.
            var serialized = new SerializedObject(level);
            serialized.FindProperty("levelId").stringValue = $"level_{index:000}";
            serialized.FindProperty("index").intValue = index;
            serialized.FindProperty("displayNameKey").stringValue = $"level.{index:000}.name";
            serialized.FindProperty("gridWidth").intValue = 6;
            serialized.FindProperty("gridHeight").intValue = 8;
            serialized.FindProperty("moveLimit").intValue = spec.MoveLimit;
            serialized.FindProperty("timeLimitSeconds").floatValue = spec.TimeLimitSeconds;

            SerializedProperty thresholds = serialized.FindProperty("starThresholds");
            thresholds.arraySize = StarFractions.Length;

            int expectedScore = ExpectedScore(spec);
            for (int tier = 0; tier < StarFractions.Length; tier++)
            {
                // Rounded to a whole hundred: a target of 4,653 reads as a bug in the UI, and the
                // precision is imaginary anyway.
                int threshold = Mathf.RoundToInt(expectedScore * StarFractions[tier] / 100f) * 100;
                thresholds.GetArrayElementAtIndex(tier).intValue = Mathf.Max(100, threshold);
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Setup] Created {path}");

            return level;
        }

        /// <summary>
        /// Total score an average player is expected to reach. A timed level is converted to a move
        /// budget first, at a deliberately unhurried three seconds per move — the clock is meant to
        /// create pressure, not to be an unreachable target.
        /// </summary>
        private static int ExpectedScore(LevelSpec spec)
        {
            int effectiveMoves = spec.MoveLimit > 0
                ? spec.MoveLimit
                : Mathf.RoundToInt(spec.TimeLimitSeconds / 3f);

            return effectiveMoves * AssumedScorePerMove;
        }

        private static void RegisterInDatabase(List<LevelData> levels)
        {
            var database = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);

            if (database == null)
            {
                database = ScriptableObject.CreateInstance<LevelDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
                Debug.Log($"[Setup] Created {DatabasePath}");
            }

            var serialized = new SerializedObject(database);
            SerializedProperty list = serialized.FindProperty("levels");
            list.arraySize = levels.Count;

            for (int i = 0; i < levels.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>One row of the campaign table.</summary>
        private readonly struct LevelSpec
        {
            public readonly int MoveLimit;
            public readonly float TimeLimitSeconds;

            public LevelSpec(int moveLimit, float timeLimitSeconds)
            {
                MoveLimit = moveLimit;
                TimeLimitSeconds = timeLimitSeconds;
            }
        }
    }
}
