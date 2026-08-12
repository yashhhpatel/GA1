using System;
using System.Collections.Generic;

namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// A set of same-coloured cells that clear together.
    /// <para>
    /// A group is not the same thing as a run: an L or T shape is one group of five, not a run of three
    /// plus a run of three sharing a corner. Scoring rewards group size, so the difference is worth real
    /// points to the player and the finder merges overlapping runs before reporting them.
    /// </para>
    /// </summary>
    public sealed class MatchGroup
    {
        private readonly List<GridPosition> _positions;

        /// <summary>The colour every cell in the group shares.</summary>
        public TileColor Color { get; }

        /// <summary>The cells that clear.</summary>
        public IReadOnlyList<GridPosition> Positions => _positions;

        /// <summary>How many tiles clear. Three is the minimum; larger groups score disproportionately more.</summary>
        public int Size => _positions.Count;

        internal MatchGroup(TileColor color, List<GridPosition> positions)
        {
            Color = color;
            _positions = positions;
        }

        public override string ToString() => $"{Color} x{Size}";
    }

    /// <summary>
    /// Finds every group of three or more same-coloured tiles in a row or column.
    /// <para>
    /// The instance holds the scratch buffers the scan needs so that resolving a cascade — which runs
    /// this repeatedly — does not allocate once per iteration. Create one per board and reuse it; it is
    /// not safe to share across threads, which the single-threaded gameplay loop never does.
    /// </para>
    /// </summary>
    public sealed class MatchFinder
    {
        /// <summary>The shortest run that counts as a match.</summary>
        public const int MinimumMatchLength = 3;

        private readonly List<Run> _runs = new();
        private readonly Dictionary<GridPosition, int> _runByCell = new();
        private readonly List<int> _parents = new();
        private readonly Dictionary<int, List<GridPosition>> _cellsByRoot = new();

        /// <summary>
        /// Collects every match on the board into <paramref name="results"/>, which is cleared first.
        /// </summary>
        /// <returns>The number of groups found.</returns>
        public int FindMatches(BoardModel board, List<MatchGroup> results)
        {
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            _runs.Clear();
            _runByCell.Clear();
            _parents.Clear();

            CollectRuns(board, horizontal: true);
            CollectRuns(board, horizontal: false);

            if (_runs.Count == 0)
            {
                return 0;
            }

            MergeOverlappingRuns();
            BuildGroups(results);

            return results.Count;
        }

        /// <summary>
        /// True when the tile at <paramref name="position"/> is part of a match.
        /// <para>
        /// Used by the generator and the deadlock check, which ask the question millions of times across
        /// a session and cannot afford a whole-board scan for each answer.
        /// </para>
        /// </summary>
        public static bool HasMatchAt(BoardModel board, GridPosition position)
        {
            TileColor color = board[position];
            if (color == TileColor.None)
            {
                return false;
            }

            int horizontal = 1
                             + CountInDirection(board, position, -1, 0, color)
                             + CountInDirection(board, position, 1, 0, color);

            if (horizontal >= MinimumMatchLength)
            {
                return true;
            }

            int vertical = 1
                           + CountInDirection(board, position, 0, -1, color)
                           + CountInDirection(board, position, 0, 1, color);

            return vertical >= MinimumMatchLength;
        }

        /// <summary>True when any cell on the board is currently part of a match.</summary>
        public static bool HasAnyMatch(BoardModel board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (HasMatchAt(board, new GridPosition(x, y)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int CountInDirection(BoardModel board, GridPosition origin, int stepX, int stepY, TileColor color)
        {
            int count = 0;
            int x = origin.X + stepX;
            int y = origin.Y + stepY;

            while (board.Contains(x, y) && board[x, y] == color)
            {
                count++;
                x += stepX;
                y += stepY;
            }

            return count;
        }

        /// <summary>
        /// Walks every row (or column) once, emitting a run each time a same-coloured stretch of at least
        /// <see cref="MinimumMatchLength"/> ends.
        /// </summary>
        private void CollectRuns(BoardModel board, bool horizontal)
        {
            int outerCount = horizontal ? board.Height : board.Width;
            int innerCount = horizontal ? board.Width : board.Height;

            for (int outer = 0; outer < outerCount; outer++)
            {
                TileColor runColor = TileColor.None;
                int runStart = 0;

                // Runs to innerCount inclusive: the extra iteration flushes a run that reaches the edge.
                for (int inner = 0; inner <= innerCount; inner++)
                {
                    TileColor current = inner < innerCount
                        ? (horizontal ? board[inner, outer] : board[outer, inner])
                        : TileColor.None;

                    if (current == runColor)
                    {
                        continue;
                    }

                    if (runColor != TileColor.None && inner - runStart >= MinimumMatchLength)
                    {
                        AddRun(runColor, horizontal, outer, runStart, inner - runStart);
                    }

                    runColor = current;
                    runStart = inner;
                }
            }
        }

        private void AddRun(TileColor color, bool horizontal, int outer, int start, int length)
        {
            int runIndex = _runs.Count;
            _runs.Add(new Run(color, horizontal, outer, start, length));
            _parents.Add(runIndex);

            for (int i = 0; i < length; i++)
            {
                GridPosition cell = horizontal
                    ? new GridPosition(start + i, outer)
                    : new GridPosition(outer, start + i);

                // A cell can belong to at most one horizontal and one vertical run. The first writer
                // records itself; the second finds it here and unions the two runs into one group.
                if (_runByCell.TryGetValue(cell, out int otherRun))
                {
                    Union(runIndex, otherRun);
                }
                else
                {
                    _runByCell[cell] = runIndex;
                }
            }
        }

        private void MergeOverlappingRuns()
        {
            // Path-compress once up front so the grouping pass below is a flat lookup.
            for (int i = 0; i < _parents.Count; i++)
            {
                _parents[i] = Find(i);
            }
        }

        private void BuildGroups(List<MatchGroup> results)
        {
            _cellsByRoot.Clear();

            for (int runIndex = 0; runIndex < _runs.Count; runIndex++)
            {
                Run run = _runs[runIndex];
                int root = _parents[runIndex];

                if (!_cellsByRoot.TryGetValue(root, out List<GridPosition> cells))
                {
                    cells = new List<GridPosition>(run.Length);
                    _cellsByRoot[root] = cells;
                }

                for (int i = 0; i < run.Length; i++)
                {
                    GridPosition cell = run.Horizontal
                        ? new GridPosition(run.Start + i, run.Outer)
                        : new GridPosition(run.Outer, run.Start + i);

                    // The crossing cell of an L or T belongs to both runs; only count it once.
                    if (!cells.Contains(cell))
                    {
                        cells.Add(cell);
                    }
                }
            }

            foreach (KeyValuePair<int, List<GridPosition>> entry in _cellsByRoot)
            {
                results.Add(new MatchGroup(_runs[entry.Key].Color, entry.Value));
            }
        }

        private int Find(int index)
        {
            while (_parents[index] != index)
            {
                _parents[index] = _parents[_parents[index]];
                index = _parents[index];
            }

            return index;
        }

        private void Union(int a, int b)
        {
            int rootA = Find(a);
            int rootB = Find(b);

            if (rootA != rootB)
            {
                _parents[rootB] = rootA;
            }
        }

        private readonly struct Run
        {
            public readonly TileColor Color;
            public readonly bool Horizontal;

            /// <summary>Row index for a horizontal run, column index for a vertical one.</summary>
            public readonly int Outer;

            public readonly int Start;
            public readonly int Length;

            public Run(TileColor color, bool horizontal, int outer, int start, int length)
            {
                Color = color;
                Horizontal = horizontal;
                Outer = outer;
                Start = start;
                Length = length;
            }
        }
    }
}
