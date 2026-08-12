using System.Collections.Generic;

namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// Produces an opening board that is fair to play: no tile is already part of a match, and at least
    /// one legal swap exists.
    /// <para>
    /// Filling the grid with uniform noise fails both conditions often enough to matter — on a 6x8 board
    /// with five colours, roughly one board in three opens with a free match the player did not earn.
    /// Rejecting colours that would complete a run as each cell is written costs one comparison per cell
    /// and removes the problem outright, which is far cheaper than generating and rejecting whole boards.
    /// </para>
    /// </summary>
    public sealed class BoardGenerator
    {
        /// <summary>
        /// How many times a dead board is regenerated before the generator gives up and accepts it.
        /// A dead opening board is rare; an infinite loop on a phone is not an acceptable alternative.
        /// </summary>
        private const int MaxDeadBoardRetries = 24;

        private readonly List<TileColor> _candidates = new(TileColors.MaxCount);

        /// <summary>
        /// Fills <paramref name="board"/> with a playable opening layout.
        /// </summary>
        /// <param name="board">The board to overwrite. Existing contents are discarded.</param>
        /// <param name="random">Source of randomness.</param>
        /// <param name="colorCount">How many colours this level uses.</param>
        /// <returns>False when a live board could not be produced within the retry budget.</returns>
        public bool Fill(BoardModel board, IRandomSource random, int colorCount)
        {
            int usableColors = BoardModel.ClampColorCount(colorCount);

            for (int attempt = 0; attempt <= MaxDeadBoardRetries; attempt++)
            {
                FillWithoutMatches(board, random, usableColors);

                if (DeadlockDetector.HasValidMove(board))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Rearranges a board that has run out of moves, preserving the tiles the player still has.
        /// <para>
        /// Reshuffling rather than regenerating matters: the player has been watching this board and has
        /// a sense of what is on it. Handing back the same multiset of tiles in a new arrangement reads
        /// as a shuffle; replacing them with fresh colours reads as the game cheating.
        /// </para>
        /// </summary>
        /// <returns>False when no arrangement of the existing tiles has a legal move.</returns>
        public bool Reshuffle(BoardModel board, IRandomSource random)
        {
            var tiles = new List<TileColor>(board.CellCount);

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    tiles.Add(board[x, y]);
                }
            }

            for (int attempt = 0; attempt <= MaxDeadBoardRetries; attempt++)
            {
                ShuffleInPlace(tiles, random);
                WriteBack(board, tiles);

                // A shuffle that lands the player in a free match is as unfair as a free match at the
                // start of a level, so both conditions have to hold before the shuffle is accepted.
                if (!MatchFinder.HasAnyMatch(board) && DeadlockDetector.HasValidMove(board))
                {
                    return true;
                }
            }

            return false;
        }

        private void FillWithoutMatches(BoardModel board, IRandomSource random, int usableColors)
        {
            board.Clear();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    _candidates.Clear();

                    // Cells are written left-to-right, bottom-to-top, so only the two cells to the left
                    // and the two below can already have been decided — and only they can complete a run
                    // that ends at this cell.
                    TileColor bannedHorizontally = board[x - 1, y] == board[x - 2, y]
                        ? board[x - 1, y]
                        : TileColor.None;

                    TileColor bannedVertically = board[x, y - 1] == board[x, y - 2]
                        ? board[x, y - 1]
                        : TileColor.None;

                    for (int index = 0; index < usableColors; index++)
                    {
                        TileColor color = TileColors.FromIndex(index);

                        if (color != bannedHorizontally && color != bannedVertically)
                        {
                            _candidates.Add(color);
                        }
                    }

                    // With three or more colours in play at most two can be banned, so the candidate
                    // list is never empty.
                    board[x, y] = _candidates[random.Next(_candidates.Count)];
                }
            }
        }

        private static void ShuffleInPlace(List<TileColor> tiles, IRandomSource random)
        {
            // Fisher-Yates, walked downward so each draw is over the unshuffled remainder.
            for (int i = tiles.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (tiles[i], tiles[j]) = (tiles[j], tiles[i]);
            }
        }

        private static void WriteBack(BoardModel board, List<TileColor> tiles)
        {
            int index = 0;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    board[x, y] = tiles[index++];
                }
            }
        }
    }
}
