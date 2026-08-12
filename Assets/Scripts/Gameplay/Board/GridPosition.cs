using System;

namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// An integer cell coordinate on the puzzle grid, with the origin at the bottom-left cell.
    /// <para>
    /// This exists instead of <c>Vector2Int</c> so the board model stays free of engine types. The rules
    /// half of this assembly is plain C# and runs in an EditMode test without a scene, a camera or a
    /// single frame of play mode, which is what makes the match, gravity and cascade logic cheap enough
    /// to test exhaustively.
    /// </para>
    /// </summary>
    public readonly struct GridPosition : IEquatable<GridPosition>
    {
        public readonly int X;
        public readonly int Y;

        public GridPosition(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>The cell one row above this one. Gravity pulls tiles toward decreasing Y.</summary>
        public GridPosition Above => new(X, Y + 1);

        /// <summary>The cell one row below this one.</summary>
        public GridPosition Below => new(X, Y - 1);

        public GridPosition Left => new(X - 1, Y);

        public GridPosition Right => new(X + 1, Y);

        /// <summary>True when the two cells share an edge. Diagonals are deliberately not adjacent.</summary>
        public static bool AreAdjacent(GridPosition a, GridPosition b)
        {
            int dx = a.X - b.X;
            int dy = a.Y - b.Y;

            // Exactly one axis differs, and by exactly one cell.
            return (dx == 0 && (dy == 1 || dy == -1))
                   || (dy == 0 && (dx == 1 || dx == -1));
        }

        public bool Equals(GridPosition other) => X == other.X && Y == other.Y;

        public override bool Equals(object obj) => obj is GridPosition other && Equals(other);

        public override int GetHashCode() => unchecked((X * 397) ^ Y);

        public static bool operator ==(GridPosition a, GridPosition b) => a.Equals(b);

        public static bool operator !=(GridPosition a, GridPosition b) => !a.Equals(b);

        public override string ToString() => $"({X},{Y})";
    }
}
