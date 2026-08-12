using NUnit.Framework;
using PuzzleGame.Gameplay.Board;
using PuzzleGame.Gameplay.Rules;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// The win condition, which is the one piece of this module a designer will change most often and the
    /// one a player will notice immediately if it is wrong.
    /// </summary>
    [TestFixture]
    public sealed class LevelSessionTests
    {
        private static readonly int[] Thresholds = { 1000, 2500, 5000 };

        private static LevelSession Session(int moveLimit = 0, float timeLimit = 0f)
            => new(new FakeLevel(moveLimit: moveLimit, timeLimitSeconds: timeLimit, starThresholds: Thresholds));

        private static MoveResult Move(int score)
        {
            // Built through the resolver rather than by hand, so the test exercises the same MoveResult
            // shape the game produces.
            BoardModel board = BoardTestHelpers.BoardFrom(
                "RBBY",
                "GRRY",
                "BYGB");

            var resolver = new MoveResolver(
                new ScriptedRandomSource(0, 1, 2, 3, 4),
                colorCount: 5,
                new ScoreRules(pointsPerTile: score / 3, bonusPerExtraTile: 0, cascadeMultiplierStep: 0f));

            resolver.TryResolveSwap(board, new GridPosition(0, 2), new GridPosition(0, 1), out MoveResult result);
            return result;
        }

        [Test]
        public void NewSession_StartsInProgressWithNothingScored()
        {
            LevelSession session = Session(moveLimit: 10);

            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.InProgress));
            Assert.That(session.Score, Is.Zero);
            Assert.That(session.MovesUsed, Is.Zero);
            Assert.That(session.Stars, Is.Zero);
            Assert.That(session.MovesRemaining, Is.EqualTo(10));
        }

        [Test]
        public void RegisterMove_SpendsAMoveAndAddsTheScore()
        {
            LevelSession session = Session(moveLimit: 10);

            session.RegisterMove(Move(300));

            Assert.That(session.MovesUsed, Is.EqualTo(1));
            Assert.That(session.Score, Is.EqualTo(300));
            Assert.That(session.MovesRemaining, Is.EqualTo(9));
        }

        [Test]
        public void RegisterMove_EmptyResult_CostsNothing()
        {
            LevelSession session = Session(moveLimit: 10);

            session.RegisterMove(MoveResult.Empty);

            Assert.That(session.MovesUsed, Is.Zero,
                "A rejected swap must not cost a move, or experimenting is punished.");
        }

        [Test]
        public void ReachingTheTarget_DoesNotEndTheLevelEarly()
        {
            LevelSession session = Session(moveLimit: 10);

            session.RegisterMove(Move(3000));

            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.InProgress),
                "The player keeps their remaining moves to push for a third star.");
            Assert.That(session.Stars, Is.EqualTo(2));
        }

        [Test]
        public void RunningOutOfMoves_AboveTheTarget_IsAWin()
        {
            LevelSession session = Session(moveLimit: 2);

            session.RegisterMove(Move(600));
            session.RegisterMove(Move(600));

            Assert.That(session.Score, Is.EqualTo(1200));
            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.Won));
            Assert.That(session.Stars, Is.EqualTo(1));
        }

        [Test]
        public void RunningOutOfMoves_BelowTheTarget_IsALoss()
        {
            LevelSession session = Session(moveLimit: 2);

            session.RegisterMove(Move(300));
            session.RegisterMove(Move(300));

            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.Lost));
            Assert.That(session.Stars, Is.Zero);
        }

        [Test]
        public void RunningOutOfTime_EndsTheAttempt()
        {
            LevelSession session = Session(timeLimit: 30f);

            session.Tick(20f);
            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.InProgress));

            session.Tick(10f);
            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.Lost));
            Assert.That(session.TimeRemaining, Is.Zero);
        }

        [Test]
        public void UnlimitedLevel_EndsWhenTheTopTierIsReached()
        {
            LevelSession session = Session();

            Assert.That(session.MovesRemaining, Is.EqualTo(int.MaxValue));
            Assert.That(session.TimeRemaining, Is.EqualTo(float.PositiveInfinity));

            for (int i = 0; i < 10 && !session.IsFinished; i++)
            {
                session.RegisterMove(Move(600));
            }

            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.Won),
                "A level with no budget still has to be able to end.");
            Assert.That(session.Stars, Is.EqualTo(3));
        }

        [Test]
        public void Finished_FiresExactlyOnce()
        {
            LevelSession session = Session(moveLimit: 1);
            int calls = 0;
            session.Finished += _ => calls++;

            session.RegisterMove(Move(600));
            session.RegisterMove(Move(600));
            session.Tick(5f);

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Abandon_IsALossEvenAboveTheTarget()
        {
            LevelSession session = Session(moveLimit: 10);
            session.RegisterMove(Move(3000));

            session.Abandon();

            Assert.That(session.Outcome, Is.EqualTo(LevelOutcome.Lost),
                "The level was not played to its budget, so it was not cleared.");
        }

        [Test]
        public void TargetProgress_TracksTheOneStarThreshold()
        {
            LevelSession session = Session(moveLimit: 10);

            session.RegisterMove(Move(300));

            Assert.That(session.TargetProgress, Is.EqualTo(0.3f).Within(0.001f));
        }

        [Test]
        public void TargetProgress_IsClampedOnceTheTargetIsPassed()
        {
            LevelSession session = Session(moveLimit: 10);

            session.RegisterMove(Move(3000));

            Assert.That(session.TargetProgress, Is.EqualTo(1f));
        }
    }

    /// <summary>Covers the score curve — the reason a good move is worth more than three average ones.</summary>
    [TestFixture]
    public sealed class ScoreRulesTests
    {
        [Test]
        public void ThreeMatch_ScoresTheFlatRate()
        {
            Assert.That(ScoreRules.Default.ScoreForGroup(3, cascadeIndex: 0), Is.EqualTo(180));
        }

        [Test]
        public void LargerGroups_ScoreMoreThanTheirTileCountImplies()
        {
            ScoreRules rules = ScoreRules.Default;

            int three = rules.ScoreForGroup(3, 0);
            int five = rules.ScoreForGroup(5, 0);

            Assert.That(five, Is.GreaterThan(three * 5 / 3),
                "A five is worth more than five thirds of a three, or there is no reason to look for one.");
        }

        [Test]
        public void CascadeIndex_MultipliesTheScore()
        {
            ScoreRules rules = ScoreRules.Default;

            Assert.That(rules.ScoreForGroup(3, cascadeIndex: 1), Is.EqualTo(270));
            Assert.That(rules.ScoreForGroup(3, cascadeIndex: 2), Is.EqualTo(360));
        }

        [Test]
        public void EmptyGroup_ScoresNothing()
        {
            Assert.That(ScoreRules.Default.ScoreForGroup(0, 0), Is.Zero);
        }

        [Test]
        public void NegativeInputs_AreTreatedAsZeroRatherThanSubtractingPoints()
        {
            Assert.That(ScoreRules.Default.ScoreForGroup(-5, -5), Is.Zero);
        }
    }
}
