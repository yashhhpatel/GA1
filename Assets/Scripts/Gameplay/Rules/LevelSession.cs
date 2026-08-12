using System;
using PuzzleGame.Core.Services;

namespace PuzzleGame.Gameplay.Rules
{
    /// <summary>How a level ended, or that it has not.</summary>
    public enum LevelOutcome
    {
        InProgress = 0,
        Won = 1,
        Lost = 2
    }

    /// <summary>
    /// The scoreboard and the win/lose rules for one attempt at a level.
    /// <para>
    /// Deliberately separate from the board: the board knows how tiles behave, this knows what the player
    /// is trying to achieve. Splitting them means a new mode — timed blitz, endless, move-limited — is a
    /// different session over the same board, not a fork of the board code.
    /// </para>
    /// <para><b>The rules, in full:</b></para>
    /// <list type="number">
    /// <item>Each resolved swap adds its score and spends one move.</item>
    /// <item>The attempt ends when the move budget or the time budget runs out.</item>
    /// <item>A level with neither budget ends when the three-star score is reached, so it can still end.</item>
    /// <item>The player wins if the final score reaches the one-star threshold, and loses otherwise.</item>
    /// </list>
    /// <para>
    /// Note what rule 2 does <i>not</i> say: the attempt does not end the instant the target is reached.
    /// The player keeps their remaining moves and can push for a second or third star, which is what
    /// makes the star thresholds worth reading before playing rather than after.
    /// </para>
    /// </summary>
    public sealed class LevelSession
    {
        /// <summary>The highest star tier a level can award.</summary>
        public const int MaxStars = 3;

        private readonly ILevelDefinition _level;

        /// <summary>Raised once, when the attempt ends. Carries the same value as <see cref="Outcome"/>.</summary>
        public event Action<LevelOutcome> Finished;

        /// <summary>The level being attempted.</summary>
        public ILevelDefinition Level => _level;

        /// <summary>Points scored so far.</summary>
        public int Score { get; private set; }

        /// <summary>Swaps that produced a match. Rejected swaps are not counted.</summary>
        public int MovesUsed { get; private set; }

        /// <summary>Seconds of gameplay elapsed, excluding paused time.</summary>
        public float ElapsedSeconds { get; private set; }

        /// <summary>Longest cascade the player has produced, for the end-of-level summary.</summary>
        public int LongestCascade { get; private set; }

        /// <summary>The current outcome; <see cref="LevelOutcome.InProgress"/> until the attempt ends.</summary>
        public LevelOutcome Outcome { get; private set; } = LevelOutcome.InProgress;

        /// <summary>True once the attempt has ended. Input must be refused from this point.</summary>
        public bool IsFinished => Outcome != LevelOutcome.InProgress;

        /// <summary>True when this level restricts the number of moves.</summary>
        public bool HasMoveLimit => _level.MoveLimit > 0;

        /// <summary>True when this level is on a timer.</summary>
        public bool HasTimeLimit => _level.TimeLimitSeconds > 0f;

        /// <summary>Moves left, or <see cref="int.MaxValue"/> on an unlimited level.</summary>
        public int MovesRemaining => HasMoveLimit ? Math.Max(0, _level.MoveLimit - MovesUsed) : int.MaxValue;

        /// <summary>Seconds left, or <see cref="float.PositiveInfinity"/> on an untimed level.</summary>
        public float TimeRemaining => HasTimeLimit
            ? Math.Max(0f, _level.TimeLimitSeconds - ElapsedSeconds)
            : float.PositiveInfinity;

        /// <summary>Stars the player has earned at the current score, 0 to <see cref="MaxStars"/>.</summary>
        public int Stars => StarsForScore(Score);

        /// <summary>The score that clears the level. Below this, the attempt is a loss.</summary>
        public int TargetScore => _level.GetStarThreshold(1);

        /// <summary>Progress toward the one-star target, clamped to 0..1, for the HUD's progress bar.</summary>
        public float TargetProgress
        {
            get
            {
                int target = TargetScore;
                return target <= 0 || target == int.MaxValue
                    ? 0f
                    : Math.Min(1f, Score / (float)target);
            }
        }

        public LevelSession(ILevelDefinition level)
            => _level = level ?? throw new ArgumentNullException(nameof(level));

        /// <summary>
        /// Records a resolved move. Only call this for swaps the resolver accepted — a rejected swap must
        /// not cost the player a move, or the game feels like it is punishing exploration.
        /// </summary>
        public void RegisterMove(MoveResult result)
        {
            if (IsFinished || result == null || result.IsEmpty)
            {
                return;
            }

            Score += result.TotalScore;
            MovesUsed++;
            LongestCascade = Math.Max(LongestCascade, result.CascadeCount);

            EvaluateEnd();
        }

        /// <summary>
        /// Advances the level clock. Call once per frame from gameplay only — not while paused, and not
        /// during the end-of-level screen, or a distracted player loses a level they had already won.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (IsFinished || deltaTime <= 0f)
            {
                return;
            }

            ElapsedSeconds += deltaTime;
            EvaluateEnd();
        }

        /// <summary>
        /// Ends the attempt as a loss because the player quit or the board could not be revived. Scored
        /// as a loss regardless of the score reached, since the level was not played to its budget.
        /// </summary>
        public void Abandon()
        {
            if (!IsFinished)
            {
                Finish(LevelOutcome.Lost);
            }
        }

        /// <summary>Stars a given score would earn on this level.</summary>
        public int StarsForScore(int score)
        {
            int stars = 0;

            for (int tier = 1; tier <= MaxStars; tier++)
            {
                int threshold = _level.GetStarThreshold(tier);

                // Thresholds are ascending, so the first one out of reach ends the climb.
                if (threshold == int.MaxValue || score < threshold)
                {
                    break;
                }

                stars = tier;
            }

            return stars;
        }

        private void EvaluateEnd()
        {
            bool outOfMoves = HasMoveLimit && MovesUsed >= _level.MoveLimit;
            bool outOfTime = HasTimeLimit && ElapsedSeconds >= _level.TimeLimitSeconds;

            if (outOfMoves || outOfTime)
            {
                Finish(Stars > 0 ? LevelOutcome.Won : LevelOutcome.Lost);
                return;
            }

            // An unbudgeted level has no natural end, so the top tier becomes the finish line. Without
            // this, a level authored with no limits could never be completed at all.
            if (!HasMoveLimit && !HasTimeLimit && Stars >= MaxStars)
            {
                Finish(LevelOutcome.Won);
            }
        }

        private void Finish(LevelOutcome outcome)
        {
            Outcome = outcome;
            Finished?.Invoke(outcome);
        }
    }
}
