using System;
using System.Collections.Generic;

namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// The board's state and the two mechanical operations that act on it: gravity and refill.
    /// <para>
    /// This type knows nothing about matching, scoring or moves — it is a grid that can be read, written,
    /// compacted downward and topped up. Keeping it that narrow is what lets <see cref="MatchFinder"/>,
    /// <see cref="MoveResolver"/> and the deadlock check be written, and tested, independently of each
    /// other.
    /// </para>
    /// <para>
    /// Cells are stored in a single flat array. A jagged array would cost an extra indirection per read,
    /// and the match finder reads every cell several times per resolved move, on a phone, inside a frame
    /// budget of 16ms.
    /// </para>
    /// </summary>
    public sealed class BoardModel
    {
        private readonly TileColor[] _cells;

        /// <summary>Board width in cells.</summary>
        public int Width { get; }

        /// <summary>Board height in cells.</summary>
        public int Height { get; }

        /// <summary>Total cell count.</summary>
        public int CellCount => _cells.Length;

        /// <summary>Creates an empty board. Every cell starts as <see cref="TileColor.None"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Either dimension is less than one.</exception>
        public BoardModel(int width, int height)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), width, "Board width must be at least 1.");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Board height must be at least 1.");
            }

            Width = width;
            Height = height;
            _cells = new TileColor[width * height];
        }

        /// <summary>Reads or writes a cell. Out-of-range reads return <see cref="TileColor.None"/>.</summary>
        public TileColor this[int x, int y]
        {
            get => Contains(x, y) ? _cells[Index(x, y)] : TileColor.None;
            set
            {
                if (Contains(x, y))
                {
                    _cells[Index(x, y)] = value;
                }
            }
        }

        /// <summary>Reads or writes a cell. Out-of-range reads return <see cref="TileColor.None"/>.</summary>
        public TileColor this[GridPosition position]
        {
            get => this[position.X, position.Y];
            set => this[position.X, position.Y] = value;
        }

        /// <summary>True when the coordinate is on the board.</summary>
        public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        /// <summary>True when the position is on the board.</summary>
        public bool Contains(GridPosition position) => Contains(position.X, position.Y);

        /// <summary>True when the cell is on the board and holds no tile.</summary>
        public bool IsEmpty(GridPosition position) => this[position] == TileColor.None;

        /// <summary>True when no cell anywhere on the board is empty.</summary>
        public bool IsFull()
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] == TileColor.None)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Empties every cell.</summary>
        public void Clear() => Array.Clear(_cells, 0, _cells.Length);

        /// <summary>
        /// Exchanges the contents of two cells. Off-board positions are ignored, so a swipe off the edge
        /// of the board is a no-op rather than an exception on the input path.
        /// </summary>
        public void Swap(GridPosition a, GridPosition b)
        {
            if (!Contains(a) || !Contains(b))
            {
                return;
            }

            (_cells[Index(a.X, a.Y)], _cells[Index(b.X, b.Y)]) =
                (_cells[Index(b.X, b.Y)], _cells[Index(a.X, a.Y)]);
        }

        /// <summary>
        /// Compacts every column downward so the empty cells left by a clear end up at the top, and
        /// reports each tile that moved.
        /// </summary>
        /// <param name="falls">Movements are appended to this list; it is cleared first.</param>
        public void ApplyGravity(List<TileFall> falls)
        {
            if (falls == null)
            {
                throw new ArgumentNullException(nameof(falls));
            }

            falls.Clear();

            for (int x = 0; x < Width; x++)
            {
                // writeY trails readY and marks the lowest cell still waiting to be filled, so each
                // column is compacted in a single upward pass rather than repeated settle iterations.
                int writeY = 0;

                for (int readY = 0; readY < Height; readY++)
                {
                    TileColor tile = _cells[Index(x, readY)];
                    if (tile == TileColor.None)
                    {
                        continue;
                    }

                    if (readY != writeY)
                    {
                        _cells[Index(x, writeY)] = tile;
                        _cells[Index(x, readY)] = TileColor.None;
                        falls.Add(new TileFall(new GridPosition(x, readY), new GridPosition(x, writeY)));
                    }

                    writeY++;
                }
            }
        }

        /// <summary>
        /// Fills every empty cell with a random colour and reports the new tiles.
        /// <para>
        /// Refill is deliberately unconstrained: a new tile is allowed to land in a match. That is what
        /// produces cascades, and cascades are the reward loop of the genre. Constraining refill to avoid
        /// matches would flatten the game.
        /// </para>
        /// </summary>
        /// <param name="random">Source of randomness.</param>
        /// <param name="colorCount">How many of the <see cref="TileColor"/> members this level uses.</param>
        /// <param name="spawns">New tiles are appended to this list; it is cleared first.</param>
        public void Refill(IRandomSource random, int colorCount, List<TileSpawn> spawns)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (spawns == null)
            {
                throw new ArgumentNullException(nameof(spawns));
            }

            spawns.Clear();
            int usableColors = ClampColorCount(colorCount);

            for (int x = 0; x < Width; x++)
            {
                // Counted per column so the tiles entering one column are staggered, while separate
                // columns start from the same height.
                int spawnHeight = 0;

                for (int y = 0; y < Height; y++)
                {
                    if (_cells[Index(x, y)] != TileColor.None)
                    {
                        continue;
                    }

                    TileColor color = TileColors.FromIndex(random.Next(usableColors));
                    _cells[Index(x, y)] = color;
                    spawnHeight++;
                    spawns.Add(new TileSpawn(new GridPosition(x, y), color, spawnHeight));
                }
            }
        }

        /// <summary>Copies this board's contents into a new instance, for speculative lookahead.</summary>
        public BoardModel Clone()
        {
            var clone = new BoardModel(Width, Height);
            Array.Copy(_cells, clone._cells, _cells.Length);
            return clone;
        }

        /// <summary>
        /// Constrains a designer-supplied colour count to the range the generator can actually satisfy.
        /// </summary>
        public static int ClampColorCount(int colorCount)
            => colorCount < TileColors.MinCount ? TileColors.MinCount
                : colorCount > TileColors.MaxCount ? TileColors.MaxCount
                : colorCount;

        private int Index(int x, int y) => (y * Width) + x;

        /// <summary>
        /// Renders the board bottom-row-last, matching how it appears on screen. Test failures on a 6x8
        /// grid are unreadable without this.
        /// </summary>
        public override string ToString()
        {
            var builder = new System.Text.StringBuilder(CellCount + Height);

            for (int y = Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < Width; x++)
                {
                    TileColor tile = _cells[Index(x, y)];
                    builder.Append(tile == TileColor.None ? '.' : tile.ToString()[0]);
                }

                builder.Append('\n');
            }

            return builder.ToString();
        }
    }
}
