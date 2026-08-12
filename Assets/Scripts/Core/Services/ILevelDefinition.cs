namespace PuzzleGame.Core.Services
{
    /// <summary>
    /// Read-only view of a level, defined in Core so that gameplay, UI and managers can consume level
    /// content without depending on the concrete <c>LevelData</c> ScriptableObject in the Data assembly.
    /// <para>
    /// This is the Dependency Inversion Principle applied to content: the abstraction lives with the
    /// consumers, the implementation lives with the authoring format. Swapping ScriptableObjects for
    /// JSON or a remote catalogue later touches only the Data assembly.
    /// </para>
    /// </summary>
    public interface ILevelDefinition
    {
        /// <summary>Zero-based position of this level in the campaign order.</summary>
        int Index { get; }

        /// <summary>Stable identifier persisted in the save file. Never reuse or renumber a shipped id.</summary>
        string LevelId { get; }

        /// <summary>Localization key for the level's display name.</summary>
        string DisplayNameKey { get; }

        /// <summary>Board width in cells. Interpretation is left to the gameplay assembly.</summary>
        int GridWidth { get; }

        /// <summary>Board height in cells.</summary>
        int GridHeight { get; }

        /// <summary>Move budget for a three-star clear. Zero means "unlimited".</summary>
        int MoveLimit { get; }

        /// <summary>Time budget in seconds. Zero means "untimed".</summary>
        float TimeLimitSeconds { get; }

        /// <summary>
        /// Score needed to earn <paramref name="starCount"/> stars, where <paramref name="starCount"/>
        /// runs from 1 to 3. Returns <see cref="int.MaxValue"/> when the level does not define that tier.
        /// <para>
        /// Part of the abstraction rather than the concrete asset because the win condition itself is
        /// "reach the one-star score": gameplay cannot decide whether a level has been cleared without
        /// it, and gameplay must not reference the authoring format to find out.
        /// </para>
        /// </summary>
        int GetStarThreshold(int starCount);
    }

    /// <summary>
    /// Read-only view of the level catalogue, so <c>ILevelService</c> can be authored against content
    /// it does not own.
    /// </summary>
    public interface ILevelCatalog
    {
        /// <summary>Total number of levels shipped in the build.</summary>
        int Count { get; }

        /// <summary>Returns the level at <paramref name="index"/>, or <c>null</c> when out of range.</summary>
        ILevelDefinition GetByIndex(int index);

        /// <summary>Returns the level with the given persisted id, or <c>null</c> when unknown.</summary>
        ILevelDefinition GetById(string levelId);
    }
}
