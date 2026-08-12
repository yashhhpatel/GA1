using System.Collections.Generic;
using PuzzleGame.Gameplay.Board;

namespace PuzzleGame.Gameplay.Rules
{
    /// <summary>
    /// One resolution pass of a cascade: what matched, what fell into the gaps, and what was created to
    /// refill the top.
    /// <para>
    /// The three lists are in the order the view must play them — clear, then fall, then spawn — because
    /// a fall is described relative to the board <i>after</i> the clear, and a spawn relative to the
    /// board after the fall. Replaying them out of order lands tiles in the wrong cells.
    /// </para>
    /// </summary>
    public sealed class CascadeStep
    {
        /// <summary>Zero for the match the player's swap made, incrementing for each chain reaction after it.</summary>
        public int CascadeIndex { get; }

        /// <summary>The groups that cleared in this pass.</summary>
        public IReadOnlyList<MatchGroup> Matches { get; }

        /// <summary>Tiles that fell to fill the cleared cells.</summary>
        public IReadOnlyList<TileFall> Falls { get; }

        /// <summary>Tiles created above the board to top the columns back up.</summary>
        public IReadOnlyList<TileSpawn> Spawns { get; }

        /// <summary>Points this pass was worth, cascade multiplier already applied.</summary>
        public int Score { get; }

        /// <summary>Total tiles cleared in this pass.</summary>
        public int TilesCleared { get; }

        internal CascadeStep(
            int cascadeIndex,
            IReadOnlyList<MatchGroup> matches,
            IReadOnlyList<TileFall> falls,
            IReadOnlyList<TileSpawn> spawns,
            int score,
            int tilesCleared)
        {
            CascadeIndex = cascadeIndex;
            Matches = matches;
            Falls = falls;
            Spawns = spawns;
            Score = score;
            TilesCleared = tilesCleared;
        }
    }

    /// <summary>
    /// The complete outcome of one player move, from the swap to the last tile of the last cascade.
    /// <para>
    /// The board is already in its final state by the time this is returned. The result is a recording,
    /// not a plan: the view animates it, the HUD reads its totals, and a test asserts on it — none of
    /// them can change what happened, which is what keeps the rules authoritative.
    /// </para>
    /// </summary>
    public sealed class MoveResult
    {
        private static readonly CascadeStep[] NoSteps = System.Array.Empty<CascadeStep>();

        /// <summary>Each resolution pass, in the order they happened.</summary>
        public IReadOnlyList<CascadeStep> Steps { get; }

        /// <summary>Points earned across the whole move.</summary>
        public int TotalScore { get; }

        /// <summary>Tiles cleared across the whole move.</summary>
        public int TilesCleared { get; }

        /// <summary>The largest single group cleared, used to pick the celebration effect.</summary>
        public int LargestGroup { get; }

        /// <summary>How many times the board resolved. One is a plain match; more than one is a cascade.</summary>
        public int CascadeCount => Steps.Count;

        /// <summary>True when the move cleared nothing — the swap was legal but pointless, or rejected.</summary>
        public bool IsEmpty => Steps.Count == 0;

        internal MoveResult(IReadOnlyList<CascadeStep> steps, int totalScore, int tilesCleared, int largestGroup)
        {
            Steps = steps;
            TotalScore = totalScore;
            TilesCleared = tilesCleared;
            LargestGroup = largestGroup;
        }

        /// <summary>A move that changed nothing.</summary>
        public static MoveResult Empty { get; } = new(NoSteps, 0, 0, 0);
    }
}
