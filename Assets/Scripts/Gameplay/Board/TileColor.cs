namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// The tile kinds a board cell can hold.
    /// <para>
    /// A level uses the first <c>ColorCount</c> members rather than an arbitrary subset, so difficulty is
    /// a single number a designer can tune: fewer colours means denser matches and easier boards. The
    /// palette that gives each member its on-screen appearance lives in <c>BoardConfig</c> — nothing in
    /// the rules layer knows what red looks like.
    /// </para>
    /// </summary>
    public enum TileColor : byte
    {
        /// <summary>An empty cell. Only ever transient: gravity and refill run until no cell is empty.</summary>
        None = 0,
        Red = 1,
        Blue = 2,
        Green = 3,
        Yellow = 4,
        Purple = 5,
        Orange = 6
    }

    /// <summary>Facts about <see cref="TileColor"/> that both the rules and the view need to agree on.</summary>
    public static class TileColors
    {
        /// <summary>Number of playable colours, excluding <see cref="TileColor.None"/>.</summary>
        public const int MaxCount = 6;

        /// <summary>
        /// The fewest colours a board may use. Below three, a randomly filled board is almost always
        /// a solid mass of matches and the level generator cannot converge.
        /// </summary>
        public const int MinCount = 3;

        /// <summary>Maps a zero-based colour index to its enum member.</summary>
        public static TileColor FromIndex(int index) => (TileColor)(index + 1);

        /// <summary>Maps a colour to its zero-based index, or -1 for <see cref="TileColor.None"/>.</summary>
        public static int ToIndex(TileColor color) => (int)color - 1;
    }
}
