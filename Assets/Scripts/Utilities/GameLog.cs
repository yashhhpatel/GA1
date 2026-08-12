using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PuzzleGame.Utilities
{
    /// <summary>
    /// Logging façade with per-category channels.
    /// <para>
    /// Every call except <see cref="Error"/> is annotated with <see cref="ConditionalAttribute"/>, so on a
    /// release build the compiler strips the call <i>and its argument evaluation</i> entirely. That removes
    /// the string concatenation and boxing that otherwise shows up as GC pressure in mobile profiles.
    /// Define <c>PUZZLE_LOGS</c> in Player Settings to re-enable verbose logging in a release build.
    /// </para>
    /// </summary>
    public static class GameLog
    {
        private const string EnabledSymbol = "PUZZLE_LOGS";
        private const string EditorSymbol = "UNITY_EDITOR";
        private const string DevelopmentSymbol = "DEVELOPMENT_BUILD";

        /// <summary>Log categories. Colours are applied in the editor console only.</summary>
        public enum Category
        {
            Core,
            Bootstrap,
            Scene,
            UI,
            Audio,
            Save,
            Level,
            Input,
            Gameplay
        }

        [Conditional(EditorSymbol), Conditional(DevelopmentSymbol), Conditional(EnabledSymbol)]
        public static void Info(Category category, string message, Object context = null)
            => Debug.Log(Format(category, message), context);

        [Conditional(EditorSymbol), Conditional(DevelopmentSymbol), Conditional(EnabledSymbol)]
        public static void Warning(Category category, string message, Object context = null)
            => Debug.LogWarning(Format(category, message), context);

        /// <summary>
        /// Errors are intentionally <i>not</i> conditional — a production build must still surface them to
        /// the crash reporter.
        /// </summary>
        public static void Error(Category category, string message, Object context = null)
            => Debug.LogError(Format(category, message), context);

        private static string Format(Category category, string message)
        {
#if UNITY_EDITOR
            return $"<color={ColorFor(category)}><b>[{category}]</b></color> {message}";
#else
            return $"[{category}] {message}";
#endif
        }

#if UNITY_EDITOR
        private static string ColorFor(Category category) => category switch
        {
            Category.Bootstrap => "#F2A65A",
            Category.Scene => "#6BB1FF",
            Category.UI => "#C792EA",
            Category.Audio => "#7FD1B9",
            Category.Save => "#E5C07B",
            Category.Level => "#98C379",
            Category.Input => "#56B6C2",
            Category.Gameplay => "#E06C75",
            _ => "#AAAAAA"
        };
#endif
    }
}
