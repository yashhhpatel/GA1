namespace PuzzleGame.Gameplay
{
    /// <summary>
    /// Audio and effect lookup keys owned by the gameplay module.
    /// <para>
    /// The shell has its own <c>AudioKeys</c> for menu and flow sounds, in the Managers assembly, which
    /// Gameplay deliberately does not reference — the dependency runs the other way. These are the keys
    /// for sounds the board itself triggers, so they belong here, with the code that plays them.
    /// </para>
    /// </summary>
    public static class GameplayKeys
    {
        /// <summary>Played when a swap resolves into a match.</summary>
        public const string MatchSfx = "sfx.board.match";

        /// <summary>Played for each chain reaction after the first, so a cascade builds audibly.</summary>
        public const string CascadeSfx = "sfx.board.cascade";

        /// <summary>Played when a swap is rejected.</summary>
        public const string InvalidSwapSfx = "sfx.board.invalid";

        /// <summary>Played when a dead board is reshuffled.</summary>
        public const string ReshuffleSfx = "sfx.board.reshuffle";

        /// <summary>Particle burst spawned at each cleared tile.</summary>
        public const string ClearEffect = "fx.tile.clear";
    }
}
