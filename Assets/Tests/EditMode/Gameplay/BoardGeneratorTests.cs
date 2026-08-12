using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using static PuzzleGame.Tests.EditMode.Gameplay.BoardTestHelpers;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// The two fairness guarantees the player never sees but always feels: a level never opens with a
    /// free match, and never opens — or continues — on a board with nothing to do.
    /// </summary>
    [TestFixture]
    public sealed class BoardGeneratorTests
    {
        /// <summary>
        /// Run across many seeds rather than one. A generator that is right nine times in ten looks
        /// correct in a single-seed test and produces a broken board every tenth level in the field.
        /// </summary>
        private const int SeedSweep = 200;

        [Test]
        public void Fill_NeverOpensWithAFreeMatch([Values(3, 4, 5, 6)] int colorCount)
        {
            var generator = new BoardGenerator();

            for (int seed = 0; seed < SeedSweep; seed++)
            {
                var board = new BoardModel(6, 8);
                generator.Fill(board, new SystemRandomSource(seed), colorCount);

                Assert.That(MatchFinder.HasAnyMatch(board), Is.False,
                    $"Seed {seed} with {colorCount} colours opened on a match:\n{board}");
            }
        }

        [Test]
        public void Fill_AlwaysLeavesAtLeastOneLegalMove([Values(3, 4, 5, 6)] int colorCount)
        {
            var generator = new BoardGenerator();

            for (int seed = 0; seed < SeedSweep; seed++)
            {
                var board = new BoardModel(6, 8);

                Assert.That(generator.Fill(board, new SystemRandomSource(seed), colorCount), Is.True,
                    $"Seed {seed} with {colorCount} colours produced a dead board.");
            }
        }

        [Test]
        public void Fill_FillsEveryCell()
        {
            var board = new BoardModel(6, 8);

            new BoardGenerator().Fill(board, new SystemRandomSource(1), colorCount: 5);

            Assert.That(board.IsFull(), Is.True);
        }

        [Test]
        public void Reshuffle_KeepsTheSameTiles()
        {
            var board = new BoardModel(6, 8);
            new BoardGenerator().Fill(board, new SystemRandomSource(7), colorCount: 5);
            Dictionary<TileColor, int> before = CountByColor(board);

            new BoardGenerator().Reshuffle(board, new SystemRandomSource(11));

            Assert.That(CountByColor(board), Is.EqualTo(before),
                "A shuffle rearranges what the player already has; swapping in new colours reads as cheating.");
        }

        [Test]
        public void Reshuffle_ProducesAPlayableBoard()
        {
            var board = new BoardModel(6, 8);
            new BoardGenerator().Fill(board, new SystemRandomSource(3), colorCount: 5);

            Assert.That(new BoardGenerator().Reshuffle(board, new SystemRandomSource(5)), Is.True);
            Assert.That(MatchFinder.HasAnyMatch(board), Is.False);
            Assert.That(DeadlockDetector.HasValidMove(board), Is.True);
        }

        [Test]
        public void Fill_ClampsAnOutOfRangeColorCountRatherThanFailing()
        {
            var board = new BoardModel(4, 4);

            // A designer typing 1 into the config must get a hard board, not a crash or an empty grid.
            Assert.That(new BoardGenerator().Fill(board, new SystemRandomSource(0), colorCount: 1), Is.True);
            Assert.That(board.IsFull(), Is.True);
        }
    }

    /// <summary>Covers the deadlock check itself, on boards whose answer is known by construction.</summary>
    [TestFixture]
    public sealed class DeadlockDetectorTests
    {
        [Test]
        public void HasValidMove_BoardWithASwapAvailable_IsTrue()
        {
            // Swapping the R at (2,1) down into (2,0) completes the red row along the bottom.
            BoardModel board = BoardFrom(
                "BGB",
                "GBR",
                "RRG");

            Assert.That(DeadlockDetector.HasValidMove(board), Is.True);
        }

        [Test]
        public void HasValidMove_DiagonalStripes_IsFalse()
        {
            // Diagonal stripes in three colours — cell colour is (x + y) mod 3 — are provably dead.
            // Any two cells three apart in a row or column share a colour, but the cell between them
            // never does, so no swap can ever make three contiguous.
            BoardModel board = BoardFrom(
                "BRGBRG",
                "GBRGBR",
                "RGBRGB",
                "BRGBRG",
                "GBRGBR",
                "RGBRGB");

            Assert.That(DeadlockDetector.HasValidMove(board), Is.False);
        }

        [Test]
        public void HasValidMove_Checkerboard_IsTrue()
        {
            // Worth pinning down, because a checkerboard looks dead and is not: swapping any two cells
            // vertically puts a matching colour between two others on the row, completing a triple.
            // Treating this shape as a deadlock would reshuffle a board the player could still play.
            BoardModel board = BoardFrom(
                "RBRB",
                "BRBR",
                "RBRB",
                "BRBR");

            Assert.That(DeadlockDetector.HasValidMove(board), Is.True);
        }

        [Test]
        public void TryFindMove_ReportsAdjacentCells()
        {
            BoardModel board = BoardFrom(
                "BGB",
                "GBR",
                "RRG");

            Assert.That(DeadlockDetector.TryFindMove(board, out GridPosition from, out GridPosition to), Is.True);
            Assert.That(GridPosition.AreAdjacent(from, to), Is.True,
                "The hint is shown to the player as a swap, so it has to be one.");
        }

        [Test]
        public void ProducesMatch_RestoresTheBoard()
        {
            BoardModel board = BoardFrom(
                "BGB",
                "GBR",
                "RRG");

            string[] before = ToRows(board);
            DeadlockDetector.ProducesMatch(board, new GridPosition(2, 0), new GridPosition(2, 1));

            Assert.That(ToRows(board), Is.EqualTo(before), "The check must be a pure query.");
        }
    }
}
