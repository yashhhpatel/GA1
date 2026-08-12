using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// Plays whole levels with no Unity involved.
    /// <para>
    /// This is the test that justifies the module's structure. A hundred random moves against a real
    /// board, asserting after every one that the board is still full, still settled and still playable,
    /// would take an afternoon of manual play per run and would still miss the case that matters.
    /// </para>
    /// </summary>
    [TestFixture]
    public sealed class MatchThreeGameTests
    {
        private static MatchThreeGame NewGame(int seed, int moveLimit = 0, int colorCount = 5, int[] thresholds = null)
            => new(
                new FakeLevel(gridWidth: 6, gridHeight: 8, moveLimit: moveLimit, starThresholds: thresholds),
                colorCount,
                new SystemRandomSource(seed));

        /// <summary>
        /// Thresholds far beyond anything a hundred moves can score, for the soak test below: on an
        /// unlimited level the three-star score is the finish line, and hitting it mid-test would end the
        /// session and start rejecting swaps.
        /// </summary>
        private static readonly int[] UnreachableThresholds = { 1_000_000, 2_000_000, 3_000_000 };

        [Test]
        public void Start_ProducesAFullPlayableBoard()
        {
            MatchThreeGame game = NewGame(seed: 42);

            Assert.That(game.Start(), Is.True);
            Assert.That(game.Board.IsFull(), Is.True);
            Assert.That(MatchFinder.HasAnyMatch(game.Board), Is.False);
            Assert.That(game.TryGetHint(out _, out _), Is.True);
        }

        [Test]
        public void TrySwap_BeforeStart_IsRefused()
        {
            MatchThreeGame game = NewGame(seed: 1);

            Assert.That(
                game.TrySwap(new GridPosition(0, 0), new GridPosition(1, 0), out _),
                Is.False,
                "There is no board yet, so there is nothing to swap.");
        }

        [Test]
        public void TrySwap_AfterTheLevelEnds_IsRefused()
        {
            MatchThreeGame game = NewGame(seed: 5, moveLimit: 1);
            game.Start();

            PlayOneLegalMove(game);

            Assert.That(game.Session.IsFinished, Is.True);
            Assert.That(game.TryGetHint(out GridPosition from, out GridPosition to), Is.True);
            Assert.That(game.TrySwap(from, to, out _), Is.False,
                "Input arriving during the results screen must not change the board behind it.");
        }

        [Test]
        public void PlayingManyMoves_LeavesTheBoardFullSettledAndPlayable([Values(1, 2, 3, 7, 99)] int seed)
        {
            MatchThreeGame game = NewGame(seed, thresholds: UnreachableThresholds);
            game.Start();

            for (int move = 0; move < 100; move++)
            {
                if (!game.TryGetHint(out GridPosition from, out GridPosition to))
                {
                    Assert.Fail($"Board had no legal move after {move} moves:\n{game.Board}");
                }

                Assert.That(game.TrySwap(from, to, out MoveResult result), Is.True,
                    "A hinted swap is by definition legal.");
                Assert.That(result.IsEmpty, Is.False);

                game.EnsurePlayable();

                Assert.That(game.Board.IsFull(), Is.True, $"Board had a hole after move {move}:\n{game.Board}");
                Assert.That(MatchFinder.HasAnyMatch(game.Board), Is.False,
                    $"Board was left mid-cascade after move {move}:\n{game.Board}");
            }

            Assert.That(game.Session.Score, Is.GreaterThan(0));
            Assert.That(game.Session.MovesUsed, Is.EqualTo(100));
        }

        [Test]
        public void EnsurePlayable_OnALiveBoard_DoesNothing()
        {
            MatchThreeGame game = NewGame(seed: 13);
            game.Start();

            Assert.That(game.EnsurePlayable(), Is.False,
                "A freshly generated board has a move, so reshuffling it would be a jarring no-op.");
        }

        [Test]
        public void Start_IsIdempotent()
        {
            MatchThreeGame game = NewGame(seed: 8);
            game.Start();
            string[] before = BoardTestHelpers.ToRows(game.Board);

            game.Start();

            Assert.That(BoardTestHelpers.ToRows(game.Board), Is.EqualTo(before),
                "A second Start must not reroll a board the player is already looking at.");
        }

        [Test]
        public void SameSeed_ProducesTheSameBoard()
        {
            MatchThreeGame first = NewGame(seed: 2024);
            MatchThreeGame second = NewGame(seed: 2024);

            first.Start();
            second.Start();

            Assert.That(BoardTestHelpers.ToRows(second.Board), Is.EqualTo(BoardTestHelpers.ToRows(first.Board)),
                "Reproducibility from a seed is what makes a bug report actionable.");
        }

        private static void PlayOneLegalMove(MatchThreeGame game)
        {
            Assert.That(game.TryGetHint(out GridPosition from, out GridPosition to), Is.True);
            Assert.That(game.TrySwap(from, to, out _), Is.True);
        }
    }

    /// <summary>Adjacency is the definition of a legal move, so it gets its own tests.</summary>
    [TestFixture]
    public sealed class GridPositionTests
    {
        [Test]
        public void AreAdjacent_OrthogonalNeighbours_AreAdjacent()
        {
            var origin = new GridPosition(3, 4);

            Assert.That(GridPosition.AreAdjacent(origin, origin.Left), Is.True);
            Assert.That(GridPosition.AreAdjacent(origin, origin.Right), Is.True);
            Assert.That(GridPosition.AreAdjacent(origin, origin.Above), Is.True);
            Assert.That(GridPosition.AreAdjacent(origin, origin.Below), Is.True);
        }

        [Test]
        public void AreAdjacent_Diagonal_IsNot()
        {
            Assert.That(
                GridPosition.AreAdjacent(new GridPosition(0, 0), new GridPosition(1, 1)),
                Is.False,
                "Diagonal swaps are not a mechanic in this game, and allowing them silently would break " +
                "the match finder's assumptions about what a swap can create.");
        }

        [Test]
        public void AreAdjacent_SameCell_IsNot()
        {
            var cell = new GridPosition(2, 2);

            Assert.That(GridPosition.AreAdjacent(cell, cell), Is.False);
        }

        [Test]
        public void AreAdjacent_TwoCellsApart_IsNot()
        {
            Assert.That(
                GridPosition.AreAdjacent(new GridPosition(0, 0), new GridPosition(2, 0)),
                Is.False);
        }

        [Test]
        public void Equality_ComparesCoordinates()
        {
            Assert.That(new GridPosition(1, 2), Is.EqualTo(new GridPosition(1, 2)));
            Assert.That(new GridPosition(1, 2), Is.Not.EqualTo(new GridPosition(2, 1)));
        }
    }
}
