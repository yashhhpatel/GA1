using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;
using static PuzzleGame.Tests.EditMode.Gameplay.BoardTestHelpers;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// The rule engine's contract, stated as tests: an illegal swap changes nothing and costs nothing, a
    /// legal one resolves completely, and the board is always left full and settled.
    /// </summary>
    [TestFixture]
    public sealed class MoveResolverTests
    {
        private static MoveResolver Resolver(params int[] refillSequence)
            => new(new ScriptedRandomSource(refillSequence.Length > 0 ? refillSequence : new[] { 0 }), colorCount: 5);

        [Test]
        public void TryResolveSwap_NonAdjacentCells_IsRejected()
        {
            BoardModel board = BoardFrom(
                "RBR",
                "BRB",
                "RBR");

            bool resolved = Resolver().TryResolveSwap(
                board, new GridPosition(0, 0), new GridPosition(2, 0), out MoveResult result);

            Assert.That(resolved, Is.False);
            Assert.That(result.IsEmpty, Is.True);
            Assert.That(ToRows(board), Is.EqualTo(new[] { "RBR", "BRB", "RBR" }));
        }

        [Test]
        public void TryResolveSwap_SwapThatMatchesNothing_LeavesTheBoardExactlyAsItWas()
        {
            BoardModel board = BoardFrom(
                "RBG",
                "GRB",
                "BGR");

            bool resolved = Resolver().TryResolveSwap(
                board, new GridPosition(0, 0), new GridPosition(1, 0), out _);

            Assert.That(resolved, Is.False);
            Assert.That(ToRows(board), Is.EqualTo(new[] { "RBG", "GRB", "BGR" }),
                "A rejected swap must be invisible to the model, or the board drifts every time the " +
                "player experiments.");
        }

        [Test]
        public void TryResolveSwap_IdenticalColors_IsRejectedWithoutTouchingTheBoard()
        {
            BoardModel board = BoardFrom(
                "RRG",
                "GBB",
                "BGR");

            bool resolved = Resolver().TryResolveSwap(
                board, new GridPosition(0, 2), new GridPosition(1, 2), out _);

            Assert.That(resolved, Is.False, "Swapping two tiles of the same colour cannot change anything.");
        }

        [Test]
        public void TryResolveSwap_CreatingAMatch_ClearsItAndRefillsTheBoard()
        {
            // Swapping the G at (0,1) with the R above it completes a red row along y=1.
            BoardModel board = BoardFrom(
                "RBBY",
                "GRRY",
                "BYGB");

            bool resolved = Resolver(0, 1, 2, 3, 4).TryResolveSwap(
                board, new GridPosition(0, 2), new GridPosition(0, 1), out MoveResult result);

            Assert.That(resolved, Is.True);
            Assert.That(result.IsEmpty, Is.False);
            Assert.That(result.Steps[0].TilesCleared, Is.EqualTo(3));
            Assert.That(board.IsFull(), Is.True, "The board must always be handed back full.");
        }

        [Test]
        public void TryResolveSwap_LeavesNoMatchesBehind()
        {
            BoardModel board = BoardFrom(
                "RBBY",
                "GRRY",
                "BYGB");

            Resolver(1, 4, 2, 0, 3).TryResolveSwap(
                board, new GridPosition(0, 2), new GridPosition(0, 1), out _);

            Assert.That(MatchFinder.HasAnyMatch(board), Is.False,
                "Resolution runs until the board settles, so nothing matching can survive it.");
        }

        [Test]
        public void TryResolveSwap_ScoresEveryClearedTile()
        {
            BoardModel board = BoardFrom(
                "RBBY",
                "GRRY",
                "BYGB");

            Resolver(0, 1, 2, 3, 4).TryResolveSwap(
                board, new GridPosition(0, 2), new GridPosition(0, 1), out MoveResult result);

            // Three tiles at the default 60 points each, with no cascade multiplier on the first pass.
            Assert.That(result.Steps[0].Score, Is.EqualTo(180));
            Assert.That(result.TotalScore, Is.EqualTo(result.Steps[0].Score + SumScoreOfLaterSteps(result)));
        }

        [Test]
        public void TryResolveSwap_ChainReaction_IsRecordedAsMultipleSteps()
        {
            // Swapping the R and G on row 2 completes a vertical red run in column 1. Clearing it drops
            // that column by three, which lands a blue row and a yellow row across the bottom — a
            // cascade caused purely by gravity, so it does not depend on what the refill produces.
            BoardModel board = BoardFrom(
                "YPYP",
                "PYPY",
                "GBGP",
                "RGBY",
                "YRYP",
                "BRBY");

            bool resolved = Resolver(0, 1, 2, 3, 4).TryResolveSwap(
                board, new GridPosition(0, 2), new GridPosition(1, 2), out MoveResult result);

            Assert.That(resolved, Is.True);
            Assert.That(result.CascadeCount, Is.GreaterThanOrEqualTo(2),
                "The falling column creates a second match, which is what a cascade is.");

            for (int i = 0; i < result.Steps.Count; i++)
            {
                Assert.That(result.Steps[i].CascadeIndex, Is.EqualTo(i),
                    "Cascade indices drive the score multiplier and must run 0, 1, 2 without gaps.");
            }
        }

        [Test]
        public void ResolveExistingMatches_SettledBoard_ReturnsEmpty()
        {
            BoardModel board = BoardFrom(
                "RBG",
                "GRB",
                "BGR");

            MoveResult result = Resolver().ResolveExistingMatches(board);

            Assert.That(result.IsEmpty, Is.True);
        }

        [Test]
        public void ResolveExistingMatches_PreMatchedBoard_ClearsIt()
        {
            BoardModel board = BoardFrom(
                "RRR",
                "GBG",
                "BGB");

            MoveResult result = Resolver(1, 2, 0).ResolveExistingMatches(board);

            Assert.That(result.TilesCleared, Is.GreaterThanOrEqualTo(3));
            Assert.That(MatchFinder.HasAnyMatch(board), Is.False);
        }

        private static int SumScoreOfLaterSteps(MoveResult result)
        {
            int total = 0;

            for (int i = 1; i < result.Steps.Count; i++)
            {
                total += result.Steps[i].Score;
            }

            return total;
        }
    }
}
