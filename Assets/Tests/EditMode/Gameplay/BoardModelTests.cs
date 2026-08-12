using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using static PuzzleGame.Tests.EditMode.Gameplay.BoardTestHelpers;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// Covers the two mechanical operations every cascade depends on. If gravity or refill is wrong,
    /// every other test in this suite is testing the wrong board.
    /// </summary>
    [TestFixture]
    public sealed class BoardModelTests
    {
        private readonly List<TileFall> _falls = new();
        private readonly List<TileSpawn> _spawns = new();

        [Test]
        public void Indexer_OutOfRange_ReadsAsEmptyRatherThanThrowing()
        {
            var board = new BoardModel(3, 3);

            // The match finder walks off the edge of the board constantly; making that an exception
            // would mean a bounds check at every one of those call sites.
            Assert.That(board[-1, 0], Is.EqualTo(TileColor.None));
            Assert.That(board[0, 99], Is.EqualTo(TileColor.None));
        }

        [Test]
        public void ApplyGravity_CompactsColumnDownward()
        {
            BoardModel board = BoardFrom(
                "R",
                ".",
                "B",
                ".");

            board.ApplyGravity(_falls);

            Assert.That(ToRows(board), Is.EqualTo(new[] { ".", ".", "R", "B" }));
        }

        [Test]
        public void ApplyGravity_ReportsEveryTileThatMoved()
        {
            BoardModel board = BoardFrom(
                "R",
                ".",
                "B");

            board.ApplyGravity(_falls);

            // B falls from y=0 to y=0 (it does not move); R falls from y=2 to y=1.
            Assert.That(_falls.Count, Is.EqualTo(1));
            Assert.That(_falls[0].From, Is.EqualTo(new GridPosition(0, 2)));
            Assert.That(_falls[0].To, Is.EqualTo(new GridPosition(0, 1)));
        }

        [Test]
        public void ApplyGravity_LeavesSettledColumnUntouched()
        {
            BoardModel board = BoardFrom(
                "R",
                "B",
                "G");

            board.ApplyGravity(_falls);

            Assert.That(_falls, Is.Empty);
            Assert.That(ToRows(board), Is.EqualTo(new[] { "R", "B", "G" }));
        }

        [Test]
        public void Refill_FillsEveryEmptyCell()
        {
            BoardModel board = BoardFrom(
                "..",
                "R.",
                "RB");

            board.Refill(new ScriptedRandomSource(0), colorCount: 5, _spawns);

            Assert.That(board.IsFull(), Is.True);
            Assert.That(_spawns.Count, Is.EqualTo(3));
        }

        [Test]
        public void Refill_StaggersSpawnHeightsWithinAColumnButNotAcrossThem()
        {
            BoardModel board = BoardFrom(
                "..",
                ".B",
                ".B");

            board.Refill(new ScriptedRandomSource(0), colorCount: 5, _spawns);

            // Column 0 refills three cells and column 1 refills one, and each column counts from 1 —
            // otherwise a column that lost one tile would drop it from far off-screen.
            Assert.That(_spawns.Count, Is.EqualTo(4));
            Assert.That(SpawnHeightsForColumn(0), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(SpawnHeightsForColumn(1), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void Refill_HonoursTheColorCount()
        {
            var board = new BoardModel(4, 4);

            board.Refill(new ScriptedRandomSource(0, 1, 2, 3, 4, 5), colorCount: 3, _spawns);

            foreach (TileSpawn spawn in _spawns)
            {
                Assert.That(TileColors.ToIndex(spawn.Color), Is.InRange(0, 2),
                    "A level using three colours must never be handed a fourth.");
            }
        }

        [Test]
        public void Clone_ProducesAnIndependentCopy()
        {
            BoardModel board = BoardFrom("RB", "GY");
            BoardModel clone = board.Clone();

            clone[0, 0] = TileColor.Purple;

            Assert.That(board[0, 0], Is.EqualTo(TileColor.Green));
        }

        [Test]
        public void Swap_OffBoardPosition_IsIgnored()
        {
            BoardModel board = BoardFrom("RB");

            // A swipe off the edge of the board reaches this path on every level, every session.
            Assert.DoesNotThrow(() => board.Swap(new GridPosition(0, 0), new GridPosition(-1, 0)));
            Assert.That(ToRows(board), Is.EqualTo(new[] { "RB" }));
        }

        private int[] SpawnHeightsForColumn(int column)
        {
            var heights = new List<int>();

            foreach (TileSpawn spawn in _spawns)
            {
                if (spawn.Position.X == column)
                {
                    heights.Add(spawn.SpawnHeight);
                }
            }

            return heights.ToArray();
        }
    }
}
