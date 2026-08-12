using System;
using PuzzleGame.Core.Services;
using PuzzleGame.Gameplay.Board;

namespace PuzzleGame.Gameplay.Rules
{
    /// <summary>
    /// One playable level, assembled from the board, the rule engine and the session scoreboard.
    /// <para>
    /// This is the whole game as a plain object: construct it, call <see cref="Start"/>, feed it swaps,
    /// and read the result. It has no reference to Unity at all, which is why the entire rule set can be
    /// played through in an EditMode test in milliseconds — including the awkward cases, like a board
    /// that deadlocks on the last move, that are close to impossible to reproduce by hand on a device.
    /// </para>
    /// <para>
    /// The view layer above it is then only responsible for showing what already happened, and the
    /// entry point only for connecting it to the application shell.
    /// </para>
    /// </summary>
    public sealed class MatchThreeGame
    {
        private readonly BoardGenerator _generator = new();
        private readonly MoveResolver _resolver;
        private readonly IRandomSource _random;
        private readonly int _colorCount;

        /// <summary>The tile grid, settled whenever anything outside the rules layer reads it.</summary>
        public BoardModel Board { get; }

        /// <summary>Score, budgets and the win condition for this attempt.</summary>
        public LevelSession Session { get; }

        /// <summary>Raised when a dead board had to be reshuffled, so the view can announce it.</summary>
        public event Action BoardReshuffled;

        /// <summary>True once <see cref="Start"/> has produced a playable board.</summary>
        public bool IsStarted { get; private set; }

        /// <summary>
        /// Builds a game for <paramref name="level"/>.
        /// </summary>
        /// <param name="level">Board dimensions, budgets and star thresholds.</param>
        /// <param name="colorCount">Tile colours in play. Fewer colours means an easier board.</param>
        /// <param name="random">Randomness source; pass a seeded one to make a level reproducible.</param>
        /// <param name="scoreRules">Scoring economics, or <c>null</c> for <see cref="ScoreRules.Default"/>.</param>
        public MatchThreeGame(
            ILevelDefinition level,
            int colorCount,
            IRandomSource random,
            ScoreRules? scoreRules = null)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            _random = random ?? throw new ArgumentNullException(nameof(random));
            _colorCount = BoardModel.ClampColorCount(colorCount);

            Board = new BoardModel(level.GridWidth, level.GridHeight);
            Session = new LevelSession(level);
            _resolver = new MoveResolver(_random, _colorCount, scoreRules ?? ScoreRules.Default);
        }

        /// <summary>
        /// Generates the opening board. Safe to call once; later calls are ignored so a scene reload
        /// cannot silently reroll a board the player is already looking at.
        /// </summary>
        /// <returns>False when the generator could not produce a board with a legal move.</returns>
        public bool Start()
        {
            if (IsStarted)
            {
                return true;
            }

            IsStarted = true;
            return _generator.Fill(Board, _random, _colorCount);
        }

        /// <summary>
        /// Plays the swap of two adjacent cells.
        /// </summary>
        /// <returns>
        /// False when the swap is illegal or matches nothing. The board is unchanged and no move is
        /// spent, so the caller should play a rejection animation and let the player try again.
        /// </returns>
        public bool TrySwap(GridPosition a, GridPosition b, out MoveResult result)
        {
            result = MoveResult.Empty;

            if (!IsStarted || Session.IsFinished)
            {
                return false;
            }

            if (!_resolver.TryResolveSwap(Board, a, b, out result))
            {
                return false;
            }

            Session.RegisterMove(result);
            return true;
        }

        /// <summary>Advances the level clock. No-op once the attempt has ended.</summary>
        public void Tick(float deltaTime) => Session.Tick(deltaTime);

        /// <summary>
        /// Checks the board for a deadlock and reshuffles it if needed. Call after every resolved move,
        /// once the animation has settled.
        /// </summary>
        /// <returns>True when a reshuffle happened.</returns>
        public bool EnsurePlayable()
        {
            if (Session.IsFinished || DeadlockDetector.HasValidMove(Board))
            {
                return false;
            }

            if (!_generator.Reshuffle(Board, _random))
            {
                // The remaining tiles genuinely cannot be arranged into a playable board — possible on a
                // tiny board late in a level. Ending the attempt is the honest outcome; leaving the
                // player on a board with no moves is not.
                Session.Abandon();
                return false;
            }

            BoardReshuffled?.Invoke();
            return true;
        }

        /// <summary>Finds a legal swap to highlight for a player who has stalled.</summary>
        public bool TryGetHint(out GridPosition from, out GridPosition to)
            => DeadlockDetector.TryFindMove(Board, out from, out to);
    }
}
