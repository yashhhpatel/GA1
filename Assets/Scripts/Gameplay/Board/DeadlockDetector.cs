namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// Answers "is there anything left to do on this board?".
    /// <para>
    /// A match-3 board can reach a state with no legal move while still being completely full. Shipping
    /// without this check is the single most common way the genre breaks: the player sees a full board,
    /// tries every swap, and concludes the game is broken — which, at that point, it is. The board is
    /// reshuffled whenever this reports a dead board.
    /// </para>
    /// </summary>
    public static class DeadlockDetector
    {
        /// <summary>True when at least one adjacent swap on the board would produce a match.</summary>
        public static bool HasValidMove(BoardModel board) => TryFindMove(board, out _, out _);

        /// <summary>
        /// Finds a swap that produces a match, if one exists. Doubles as the hint system: the first move
        /// found is the one highlighted after the player idles.
        /// </summary>
        /// <remarks>
        /// Only right and upward swaps are tried. A swap is symmetric, so testing all four directions
        /// from every cell would evaluate each candidate exactly twice.
        /// </remarks>
        public static bool TryFindMove(BoardModel board, out GridPosition from, out GridPosition to)
        {
            from = default;
            to = default;

            if (board == null)
            {
                return false;
            }

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    var origin = new GridPosition(x, y);

                    if (ProducesMatch(board, origin, origin.Right))
                    {
                        from = origin;
                        to = origin.Right;
                        return true;
                    }

                    if (ProducesMatch(board, origin, origin.Above))
                    {
                        from = origin;
                        to = origin.Above;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// True when swapping the two cells would create a match. The board is restored before returning,
        /// so callers can treat this as a pure query.
        /// </summary>
        public static bool ProducesMatch(BoardModel board, GridPosition a, GridPosition b)
        {
            if (!board.Contains(a) || !board.Contains(b))
            {
                return false;
            }

            TileColor colorA = board[a];
            TileColor colorB = board[b];

            // Swapping two identical colours changes nothing, and an empty cell is mid-cascade state
            // that the player is never allowed to touch.
            if (colorA == colorB || colorA == TileColor.None || colorB == TileColor.None)
            {
                return false;
            }

            board.Swap(a, b);
            bool matched = MatchFinder.HasMatchAt(board, a) || MatchFinder.HasMatchAt(board, b);
            board.Swap(a, b);

            return matched;
        }
    }
}
