using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Levels;
using PuzzleGame.Gameplay;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;
using PuzzleGame.Gameplay.View;
using UnityEditor;
using UnityEngine;

namespace PuzzleGame.Tests.EditMode.Integration
{
    /// <summary>
    /// Asserts the shipped content is playable: the campaign has levels, each is winnable in principle,
    /// and the board has the assets it needs to draw itself.
    /// <para>
    /// The rules are covered exhaustively by the unit tests, but they are covered against
    /// <c>FakeLevel</c>. These check the levels a player will actually be handed.
    /// </para>
    /// </summary>
    [TestFixture]
    public sealed class ContentIntegrityTests
    {
        private const string LevelDatabasePath = "Assets/ScriptableObjects/Levels/LevelDatabase.asset";
        private const string BoardConfigPath = "Assets/ScriptableObjects/Config/BoardConfig.asset";
        private const string TilePrefabPath = "Assets/Prefabs/Gameplay/Tile.prefab";

        private static LevelDatabase LoadDatabase()
        {
            var database = AssetDatabase.LoadAssetAtPath<LevelDatabase>(LevelDatabasePath);
            Assert.IsNotNull(database, $"No level database at '{LevelDatabasePath}'.");
            return database;
        }

        private static BoardConfig LoadBoardConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<BoardConfig>(BoardConfigPath);
            Assert.IsNotNull(config, $"No board config at '{BoardConfigPath}'.");
            return config;
        }

        [Test]
        public void LevelDatabase_ContainsLevels()
        {
            // An empty catalogue makes the Gameplay scene report "no level was selected", which reads as
            // a crash rather than as missing content.
            Assert.That(LoadDatabase().Count, Is.GreaterThan(0));
        }

        [Test]
        public void EveryLevel_ResolvesByIndex()
        {
            LevelDatabase database = LoadDatabase();

            for (int i = 0; i < database.Count; i++)
            {
                Assert.IsNotNull(database.GetByIndex(i), $"Level slot {i} is empty.");
            }
        }

        [Test]
        public void EveryLevel_HasAUniqueStableId()
        {
            LevelDatabase database = LoadDatabase();
            var seen = new HashSet<string>();

            for (int i = 0; i < database.Count; i++)
            {
                string id = database.GetByIndex(i).LevelId;

                Assert.That(string.IsNullOrWhiteSpace(id), Is.False, $"Level {i} has no id.");

                // Save progress is keyed by id, so a duplicate silently merges two levels' progress.
                Assert.That(seen.Add(id), Is.True, $"Duplicate level id '{id}' at index {i}.");
            }
        }

        [Test]
        public void EveryLevel_KnowsItsOwnIndex()
        {
            LevelDatabase database = LoadDatabase();

            for (int i = 0; i < database.Count; i++)
            {
                Assert.That(database.GetByIndex(i).Index, Is.EqualTo(i),
                    "LevelCompletedEvent carries this index; a stale one records progress against the wrong level.");
            }
        }

        [Test]
        public void EveryLevel_HasABoardLargeEnoughToMatchOn()
        {
            LevelDatabase database = LoadDatabase();

            for (int i = 0; i < database.Count; i++)
            {
                ILevelDefinition level = database.GetByIndex(i);

                Assert.That(level.GridWidth, Is.GreaterThanOrEqualTo(MatchFinder.MinimumMatchLength),
                    $"Level {i} is too narrow for a horizontal match.");
                Assert.That(level.GridHeight, Is.GreaterThanOrEqualTo(MatchFinder.MinimumMatchLength),
                    $"Level {i} is too short for a vertical match.");
            }
        }

        [Test]
        public void EveryLevel_HasAscendingStarThresholds()
        {
            LevelDatabase database = LoadDatabase();

            for (int i = 0; i < database.Count; i++)
            {
                ILevelDefinition level = database.GetByIndex(i);

                int one = level.GetStarThreshold(1);
                int two = level.GetStarThreshold(2);
                int three = level.GetStarThreshold(3);

                Assert.That(one, Is.GreaterThan(0), $"Level {i} has no target score, so it cannot be won.");
                Assert.That(one, Is.Not.EqualTo(int.MaxValue), $"Level {i} has an unreachable target.");

                // LevelSession stops climbing at the first tier it cannot reach, so out-of-order
                // thresholds make the higher stars silently unobtainable.
                Assert.That(two, Is.GreaterThan(one), $"Level {i}: two stars must cost more than one.");
                Assert.That(three, Is.GreaterThan(two), $"Level {i}: three stars must cost more than two.");
            }
        }

        [Test]
        public void EveryLevel_HasABudgetSoItCanEnd()
        {
            LevelDatabase database = LoadDatabase();

            for (int i = 0; i < database.Count; i++)
            {
                ILevelDefinition level = database.GetByIndex(i);
                bool hasBudget = level.MoveLimit > 0 || level.TimeLimitSeconds > 0f;

                // A level with neither budget only ends at the three-star score, which is a very long
                // session. Every shipped level should have one or the other.
                Assert.That(hasBudget, Is.True, $"Level {i} has neither a move limit nor a time limit.");
            }
        }

        [Test]
        public void EveryLevel_IsWinnableWithinItsBudget()
        {
            LevelDatabase database = LoadDatabase();
            BoardConfig config = LoadBoardConfig();

            for (int i = 0; i < database.Count; i++)
            {
                ILevelDefinition level = database.GetByIndex(i);

                // Only move-limited levels can be simulated deterministically; a timed level's budget
                // depends on how fast a human plays.
                if (level.MoveLimit <= 0)
                {
                    continue;
                }

                int best = SimulateBestEffortScore(level, config.ColorCount, seed: 20260813 + i);

                Assert.That(best, Is.GreaterThanOrEqualTo(level.GetStarThreshold(1)),
                    $"Level {i} ('{level.LevelId}') scored {best} playing every hinted move to the end of " +
                    $"its {level.MoveLimit}-move budget, short of its {level.GetStarThreshold(1)} target. " +
                    "The level is unwinnable as authored.");
            }
        }

        /// <summary>
        /// Plays a level to the end of its move budget, always taking the first legal move the hint
        /// finder offers. That is a weak player — it never looks for a large group or sets up a cascade —
        /// so the score it reaches is a lower bound on what a competent player can do.
        /// </summary>
        private static int SimulateBestEffortScore(ILevelDefinition level, int colorCount, int seed)
        {
            var game = new MatchThreeGame(level, colorCount, new SystemRandomSource(seed));
            game.Start();

            while (!game.Session.IsFinished)
            {
                if (!game.TryGetHint(out GridPosition from, out GridPosition to))
                {
                    game.EnsurePlayable();

                    if (!game.TryGetHint(out from, out to))
                    {
                        break;
                    }
                }

                game.TrySwap(from, to, out _);
                game.EnsurePlayable();
            }

            return game.Session.Score;
        }

        [Test]
        public void TheTilePrefab_CanBeDrawn()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TilePrefabPath);
            Assert.IsNotNull(prefab, $"No tile prefab at '{TilePrefabPath}'.");

            Assert.IsNotNull(prefab.GetComponent<TileView>(), "BoardView drives tiles through TileView.");

            var renderer = prefab.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(renderer, "A tile with no renderer produces an invisible board.");
            Assert.IsNotNull(renderer.sprite, "The tile prefab has no sprite assigned.");
        }

        [Test]
        public void TheBoardConfig_IsUsable()
        {
            BoardConfig config = LoadBoardConfig();

            Assert.That(config.ColorCount, Is.InRange(TileColors.MinCount, TileColors.MaxCount));
            Assert.That(config.CellSize, Is.GreaterThan(0f), "A zero cell size collapses the board to a point.");

            // Every colour must have a distinct tint, or two tile kinds are indistinguishable and the
            // board becomes unplayable rather than merely ugly.
            var tints = new HashSet<Color>();

            for (int i = 0; i < config.ColorCount; i++)
            {
                TileColor color = TileColors.FromIndex(i);
                Assert.That(tints.Add(config.GetTint(color)), Is.True,
                    $"Tile colour '{color}' shares a tint with another colour.");
            }
        }

        [Test]
        public void TheBoardConfig_HasSaneAnimationTimings()
        {
            BoardConfig config = LoadBoardConfig();

            // Zero-length animations would make the board snap between states, and the input gate that
            // waits for them would open before the player can see what happened.
            Assert.That(config.SwapDuration, Is.GreaterThan(0f));
            Assert.That(config.ClearDuration, Is.GreaterThan(0f));
            Assert.That(config.FallDuration, Is.GreaterThan(0f));
        }
    }
}
