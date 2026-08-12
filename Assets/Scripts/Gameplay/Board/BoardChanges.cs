namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// A tile that moved from one cell to another under gravity.
    /// <para>
    /// The model resolves a whole cascade in one call, long before anything is animated. It therefore has
    /// to <i>describe</i> the movement rather than perform it, so the view can replay the same result at
    /// whatever speed it likes — instantly in a test, over 180ms on screen.
    /// </para>
    /// </summary>
    public readonly struct TileFall
    {
        public readonly GridPosition From;
        public readonly GridPosition To;

        public TileFall(GridPosition from, GridPosition to)
        {
            From = from;
            To = to;
        }

        public override string ToString() => $"{From}->{To}";
    }

    /// <summary>A tile created above the board to refill an empty cell.</summary>
    public readonly struct TileSpawn
    {
        /// <summary>The cell the new tile comes to rest in.</summary>
        public readonly GridPosition Position;

        public readonly TileColor Color;

        /// <summary>
        /// How many rows above the board's top row this tile starts, counting from 1. Tiles refilling the
        /// same column get consecutive values so they enter the screen as a stream rather than overlapping.
        /// </summary>
        public readonly int SpawnHeight;

        public TileSpawn(GridPosition position, TileColor color, int spawnHeight)
        {
            Position = position;
            Color = color;
            SpawnHeight = spawnHeight;
        }

        public override string ToString() => $"{Color}@{Position}";
    }
}
