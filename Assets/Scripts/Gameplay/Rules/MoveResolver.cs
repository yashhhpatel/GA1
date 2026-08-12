using System;
using System.Collections.Generic;
using PuzzleGame.Gameplay.Board;

namespace PuzzleGame.Gameplay.Rules
{
    /// <summary>
    /// The rule engine. Takes a swap, decides whether it is legal, and resolves the entire chain reaction
    /// it sets off before returning.
    /// <para>
    /// Resolution is synchronous and complete. The alternative — stepping the cascade one frame at a
    /// time, driven by the animation — is how match-3 code usually ends up with a board state that
    /// depends on frame rate, and with input arriving mid-cascade against a board that is halfway through
    /// falling. Here the board is only ever in a settled state when anything outside this class looks at
    /// it, and the view replays a recording of how it got there.
    /// </para>
    /// </summary>
    public sealed class MoveResolver
    {
        /// <summary>
        /// Ceiling on chain reactions per move. A cascade that never terminates would hang the game; in
        /// practice chains longer than a handful of steps do not occur, so this is a guard, not a rule.
        /// </summary>
        private const int MaxCascadeDepth = 64;

        private readonly MatchFinder _finder = new();
        private readonly IRandomSource _random;
        private readonly int _colorCount;
        private readonly ScoreRules _scoreRules;

        private readonly List<MatchGroup> _matchBuffer = new();

        /// <summary>Creates a resolver for a level using <paramref name="colorCount"/> tile colours.</summary>
        public MoveResolver(IRandomSource random, int colorCount, ScoreRules scoreRules)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _colorCount = BoardModel.ClampColorCount(colorCount);
            _scoreRules = scoreRules;
        }

        /// <summary>Creates a resolver with the default scoring economics.</summary>
        public MoveResolver(IRandomSource random, int colorCount)
            : this(random, colorCount, ScoreRules.Default)
        {
        }

        /// <summary>
        /// Attempts the swap of two adjacent cells.
        /// </summary>
        /// <param name="board">The board, left in its settled post-cascade state on success and untouched on failure.</param>
        /// <param name="a">One of the two cells.</param>
        /// <param name="b">The other cell; must be edge-adjacent to <paramref name="a"/>.</param>
        /// <param name="result">The recording of everything the move caused. <see cref="MoveResult.Empty"/> on failure.</param>
        /// <returns>
        /// False when the swap is not legal — off the board, not adjacent, involves an empty cell, or
        /// produces no match. A rejected swap costs the player nothing, so the caller must not count it
        /// as a move.
        /// </returns>
        public bool TryResolveSwap(BoardModel board, GridPosition a, GridPosition b, out MoveResult result)
        {
            result = MoveResult.Empty;

            if (board == null || !board.Contains(a) || !board.Contains(b) || !GridPosition.AreAdjacent(a, b))
            {
                return false;
            }

            if (board[a] == TileColor.None || board[b] == TileColor.None || board[a] == board[b])
            {
                return false;
            }

            board.Swap(a, b);

            // Only the two swapped tiles can have created a match, so the expensive whole-board scan is
            // reserved for the resolution loop, which needs it anyway.
            if (!MatchFinder.HasMatchAt(board, a) && !MatchFinder.HasMatchAt(board, b))
            {
                board.Swap(a, b);
                return false;
            }

            result = ResolveSettledBoard(board);
            return true;
        }

        /// <summary>
        /// Clears whatever is already matching on the board and resolves the resulting cascade, without a
        /// swap.
        /// <para>
        /// Used after a reshuffle, and by level setups that deliberately open mid-cascade. Returns
        /// <see cref="MoveResult.Empty"/> when the board is already settled.
        /// </para>
        /// </summary>
        public MoveResult ResolveExistingMatches(BoardModel board)
        {
            if (board == null)
            {
                return MoveResult.Empty;
            }

            return ResolveSettledBoard(board);
        }

        private MoveResult ResolveSettledBoard(BoardModel board)
        {
            List<CascadeStep> steps = null;
            int totalScore = 0;
            int totalCleared = 0;
            int largestGroup = 0;

            for (int cascadeIndex = 0; cascadeIndex < MaxCascadeDepth; cascadeIndex++)
            {
                if (_finder.FindMatches(board, _matchBuffer) == 0)
                {
                    break;
                }

                // Copied out of the shared buffer because the step outlives this iteration — the view
                // reads it frames later, by which time the buffer has been reused several times over.
                var matches = new MatchGroup[_matchBuffer.Count];
                _matchBuffer.CopyTo(matches);

                int stepScore = 0;
                int stepCleared = 0;

                foreach (MatchGroup group in matches)
                {
                    stepScore += _scoreRules.ScoreForGroup(group.Size, cascadeIndex);
                    stepCleared += group.Size;
                    largestGroup = Math.Max(largestGroup, group.Size);

                    foreach (GridPosition cell in group.Positions)
                    {
                        board[cell] = TileColor.None;
                    }
                }

                var falls = new List<TileFall>();
                var spawns = new List<TileSpawn>();

                board.ApplyGravity(falls);
                board.Refill(_random, _colorCount, spawns);

                steps ??= new List<CascadeStep>(4);
                steps.Add(new CascadeStep(cascadeIndex, matches, falls, spawns, stepScore, stepCleared));

                totalScore += stepScore;
                totalCleared += stepCleared;
            }

            return steps == null
                ? MoveResult.Empty
                : new MoveResult(steps, totalScore, totalCleared, largestGroup);
        }
    }
}
