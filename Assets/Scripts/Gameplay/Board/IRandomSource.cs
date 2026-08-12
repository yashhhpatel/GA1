using System;

namespace PuzzleGame.Gameplay.Board
{
    /// <summary>
    /// The board's only source of randomness.
    /// <para>
    /// Board generation and refill are the two places a puzzle can be unfair, and both are impossible to
    /// test against <c>UnityEngine.Random</c>, which is global mutable state shared with every particle
    /// system in the scene. Routing every draw through this interface means a test can pin a seed and
    /// assert on an exact board, and a future "daily challenge" mode can replay a level from its seed.
    /// </para>
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>Returns a value in <c>[0, maxExclusive)</c>. Returns 0 when <paramref name="maxExclusive"/> is not positive.</summary>
        int Next(int maxExclusive);
    }

    /// <summary>
    /// The shipping implementation, backed by a seeded <see cref="Random"/> so a level's board is
    /// reproducible from its seed alone.
    /// </summary>
    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        /// <summary>The seed this source was created with, so it can be persisted or logged with a bug report.</summary>
        public int Seed { get; }

        /// <summary>Creates a source seeded from the clock.</summary>
        public SystemRandomSource()
            : this(Environment.TickCount)
        {
        }

        /// <summary>Creates a reproducible source.</summary>
        public SystemRandomSource(int seed)
        {
            Seed = seed;
            _random = new Random(seed);
        }

        /// <inheritdoc />
        public int Next(int maxExclusive) => maxExclusive > 0 ? _random.Next(maxExclusive) : 0;
    }
}
