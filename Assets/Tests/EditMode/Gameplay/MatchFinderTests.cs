using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using static PuzzleGame.Tests.EditMode.Gameplay.BoardTestHelpers;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// The match finder decides what the player gets paid for, so the cases that matter here are the
    /// ambiguous shapes: an L, a T, and a run of four that must not be reported as two overlapping runs
    /// of three.
    /// </summary>
    [TestFixture]
    public sealed class MatchFinderTests
    {
        private MatchFinder _finder;
        private List<MatchGroup> _matches;

        [SetUp]
        public void SetUp()
        {
            _finder = new MatchFinder();
            _matches = new List<MatchGroup>();
        }

        [Test]
        public void FindMatches_SettledBoard_FindsNothing()
        {
            BoardModel board = BoardFrom(
                "RBG",
                "BGR",
                "GRB");

            Assert.That(_finder.FindMatches(board, _matches), Is.Zero);
        }

        [Test]
        public void FindMatches_HorizontalRunOfThree_IsOneGroup()
        {
            BoardModel board = BoardFrom(
                "BGB",
                "RRR",
                "GBG");

            Assert.That(_finder.FindMatches(board, _matches), Is.EqualTo(1));
            Assert.That(_matches[0].Color, Is.EqualTo(TileColor.Red));
            Assert.That(_matches[0].Size, Is.EqualTo(3));
        }

        [Test]
        public void FindMatches_VerticalRunOfThree_IsOneGroup()
        {
            BoardModel board = BoardFrom(
                "RBG",
                "RGB",
                "RBG");

            Assert.That(_finder.FindMatches(board, _matches), Is.EqualTo(1));
            Assert.That(_matches[0].Size, Is.EqualTo(3));
        }

        [Test]
        public void FindMatches_RunOfFour_IsOneGroupOfFourNotTwoOfThree()
        {
            BoardModel board = BoardFrom(
                "BGBG",
                "RRRR",
                "GBGB");

            Assert.That(_finder.FindMatches(board, _matches), Is.EqualTo(1));
            Assert.That(_matches[0].Size, Is.EqualTo(4),
                "A four-run scores as a four, and paying it as two threes would double-count the middle tiles.");
        }

        [Test]
        public void FindMatches_LShape_MergesIntoASingleGroupOfFive()
        {
            BoardModel board = BoardFrom(
                "RBB",
                "RBG",
                "RRR");

            int count = _finder.FindMatches(board, _matches);

            Assert.That(count, Is.EqualTo(1), "The corner tile joins the two runs into one group.");
            Assert.That(_matches[0].Size, Is.EqualTo(5));
            Assert.That(_matches[0].Color, Is.EqualTo(TileColor.Red));
        }

        [Test]
        public void FindMatches_TShape_MergesIntoASingleGroupOfFive()
        {
            BoardModel board = BoardFrom(
                "BRB",
                "RRR",
                "BRB");

            Assert.That(_finder.FindMatches(board, _matches), Is.EqualTo(1));
            Assert.That(_matches[0].Size, Is.EqualTo(5));
        }

        [Test]
        public void FindMatches_TwoSeparateMatches_AreTwoGroups()
        {
            BoardModel board = BoardFrom(
                "RRR",
                "YGY",
                "BBB");

            Assert.That(_finder.FindMatches(board, _matches), Is.EqualTo(2));
        }

        [Test]
        public void FindMatches_EmptyCellsNeverMatch()
        {
            BoardModel board = BoardFrom(
                "...",
                "...",
                "...");

            Assert.That(_finder.FindMatches(board, _matches), Is.Zero,
                "Mid-cascade the board is full of empty cells, and three of them in a row is not a match.");
        }

        [Test]
        public void HasMatchAt_AgreesWithTheFullScan()
        {
            BoardModel board = BoardFrom(
                "BGB",
                "RRR",
                "GBG");

            Assert.That(MatchFinder.HasMatchAt(board, new GridPosition(1, 1)), Is.True);
            Assert.That(MatchFinder.HasMatchAt(board, new GridPosition(1, 2)), Is.False);
        }

        [Test]
        public void FindMatches_ClearsResultsFromThePreviousCall()
        {
            BoardModel matching = BoardFrom("RRR");
            BoardModel settled = BoardFrom("RBG");

            _finder.FindMatches(matching, _matches);
            _finder.FindMatches(settled, _matches);

            Assert.That(_matches, Is.Empty, "A stale group would be cleared twice and scored twice.");
        }
    }
}
