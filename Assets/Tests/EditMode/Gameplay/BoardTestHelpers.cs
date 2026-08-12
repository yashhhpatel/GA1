using System;
using System.Collections.Generic;
using PuzzleGame.Core.Services;
using PuzzleGame.Gameplay.Board;

namespace PuzzleGame.Tests.EditMode.Gameplay
{
    /// <summary>
    /// Builds boards from string art.
    /// <para>
    /// A match-3 test is only worth writing if the board it describes is readable at a glance. Building
    /// an 8x6 grid with sixty index assignments hides the one cell that matters; writing it as six rows
    /// of text puts the case being tested in plain sight, and puts the expected result next to it.
    /// </para>
    /// </summary>
    public static class BoardTestHelpers
    {
        /// <summary>
        /// Parses rows written top-down, as they appear on screen. Characters are the first letter of a
        /// <see cref="TileColor"/> — R, B, G, Y, P, O — and '.' for an empty cell.
        /// </summary>
        public static BoardModel BoardFrom(params string[] rowsTopDown)
        {
            if (rowsTopDown == null || rowsTopDown.Length == 0)
            {
                throw new ArgumentException("At least one row is required.", nameof(rowsTopDown));
            }

            int height = rowsTopDown.Length;
            int width = rowsTopDown[0].Length;
            var board = new BoardModel(width, height);

            for (int row = 0; row < height; row++)
            {
                if (rowsTopDown[row].Length != width)
                {
                    throw new ArgumentException($"Row {row} has {rowsTopDown[row].Length} cells; expected {width}.");
                }

                // Row 0 of the text is the top row of the board, so it maps to the highest Y.
                int y = height - 1 - row;

                for (int x = 0; x < width; x++)
                {
                    board[x, y] = FromChar(rowsTopDown[row][x]);
                }
            }

            return board;
        }

        /// <summary>Renders a board back to the same format, for assertion messages.</summary>
        public static string[] ToRows(BoardModel board)
        {
            var rows = new string[board.Height];

            for (int y = board.Height - 1, row = 0; y >= 0; y--, row++)
            {
                var chars = new char[board.Width];

                for (int x = 0; x < board.Width; x++)
                {
                    chars[x] = ToChar(board[x, y]);
                }

                rows[row] = new string(chars);
            }

            return rows;
        }

        /// <summary>Counts how many tiles of each colour a board holds, for shuffle-preservation checks.</summary>
        public static Dictionary<TileColor, int> CountByColor(BoardModel board)
        {
            var counts = new Dictionary<TileColor, int>();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    TileColor color = board[x, y];
                    counts.TryGetValue(color, out int existing);
                    counts[color] = existing + 1;
                }
            }

            return counts;
        }

        public static TileColor FromChar(char symbol) => symbol switch
        {
            'R' => TileColor.Red,
            'B' => TileColor.Blue,
            'G' => TileColor.Green,
            'Y' => TileColor.Yellow,
            'P' => TileColor.Purple,
            'O' => TileColor.Orange,
            '.' => TileColor.None,
            _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Unknown tile symbol.")
        };

        public static char ToChar(TileColor color)
            => color == TileColor.None ? '.' : color.ToString()[0];
    }

    /// <summary>
    /// A random source that returns a scripted sequence, so a test can dictate exactly which tiles
    /// refill the board and therefore exactly which cascades follow.
    /// </summary>
    public sealed class ScriptedRandomSource : IRandomSource
    {
        private readonly int[] _sequence;
        private int _cursor;

        /// <summary>How many draws have been taken, to assert that a test consumed what it expected.</summary>
        public int DrawCount => _cursor;

        public ScriptedRandomSource(params int[] sequence) => _sequence = sequence;

        /// <inheritdoc />
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0 || _sequence.Length == 0)
            {
                return 0;
            }

            // Wraps rather than throwing: a test that scripts three draws and triggers a four-deep
            // cascade should still produce a legal board, not an exception from the fixture.
            int value = _sequence[_cursor % _sequence.Length];
            _cursor++;

            return value % maxExclusive;
        }
    }

    /// <summary>A level definition built in code, so tests do not need a ScriptableObject asset.</summary>
    public sealed class FakeLevel : ILevelDefinition
    {
        private readonly int[] _starThresholds;

        public int Index { get; }
        public string LevelId { get; }
        public string DisplayNameKey => $"{LevelId}.name";
        public int GridWidth { get; }
        public int GridHeight { get; }
        public int MoveLimit { get; }
        public float TimeLimitSeconds { get; }

        public FakeLevel(
            int gridWidth = 6,
            int gridHeight = 8,
            int moveLimit = 0,
            float timeLimitSeconds = 0f,
            int[] starThresholds = null,
            int index = 0,
            string levelId = "test_level")
        {
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            MoveLimit = moveLimit;
            TimeLimitSeconds = timeLimitSeconds;
            _starThresholds = starThresholds ?? new[] { 1000, 2500, 5000 };
            Index = index;
            LevelId = levelId;
        }

        /// <inheritdoc />
        public int GetStarThreshold(int starCount)
        {
            int arrayIndex = starCount - 1;
            return arrayIndex >= 0 && arrayIndex < _starThresholds.Length
                ? _starThresholds[arrayIndex]
                : int.MaxValue;
        }
    }
}
