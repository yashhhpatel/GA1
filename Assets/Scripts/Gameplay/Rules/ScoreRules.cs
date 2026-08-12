using System;

namespace PuzzleGame.Gameplay.Rules
{
    /// <summary>
    /// Turns a cleared group into points.
    /// <para>
    /// The two levers are group size and cascade depth, and both are superlinear on purpose. A player who
    /// spots a five-tile L or sets up a chain that resolves three times over should out-score a player
    /// making the same number of three-matches by a wide margin, because that is the skill the game is
    /// actually asking for. A flat points-per-tile rule makes every move worth the same and removes the
    /// reason to look at the board.
    /// </para>
    /// <para>
    /// A struct with explicit values rather than constants, so a level or a game mode can hand the
    /// resolver different economics without a second implementation.
    /// </para>
    /// </summary>
    public readonly struct ScoreRules
    {
        /// <summary>Points every cleared tile is worth.</summary>
        public readonly int PointsPerTile;

        /// <summary>Extra points for each tile beyond the three-tile minimum, paid on top of the flat rate.</summary>
        public readonly int BonusPerExtraTile;

        /// <summary>
        /// How much each cascade beyond the first adds to the multiplier. At 0.5, the second resolution
        /// of a chain scores 1.5x, the third 2x, and so on.
        /// </summary>
        public readonly float CascadeMultiplierStep;

        public ScoreRules(int pointsPerTile, int bonusPerExtraTile, float cascadeMultiplierStep)
        {
            PointsPerTile = Math.Max(0, pointsPerTile);
            BonusPerExtraTile = Math.Max(0, bonusPerExtraTile);
            CascadeMultiplierStep = Math.Max(0f, cascadeMultiplierStep);
        }

        /// <summary>
        /// The shipping economics, tuned so a typical three-match is worth 180 and the star thresholds
        /// on <c>LevelData</c> (1000 / 2500 / 5000) sit at roughly 6, 12 and 22 competent moves.
        /// </summary>
        public static ScoreRules Default => new(pointsPerTile: 60, bonusPerExtraTile: 40, cascadeMultiplierStep: 0.5f);

        /// <summary>
        /// Points awarded for clearing <paramref name="groupSize"/> tiles as the
        /// <paramref name="cascadeIndex"/>-th resolution of a single move, counting from zero.
        /// </summary>
        public int ScoreForGroup(int groupSize, int cascadeIndex)
        {
            if (groupSize <= 0)
            {
                return 0;
            }

            int extraTiles = Math.Max(0, groupSize - Board.MatchFinder.MinimumMatchLength);
            int baseScore = (groupSize * PointsPerTile) + (extraTiles * BonusPerExtraTile);

            float multiplier = 1f + (Math.Max(0, cascadeIndex) * CascadeMultiplierStep);

            return (int)Math.Round(baseScore * multiplier, MidpointRounding.AwayFromZero);
        }
    }
}
