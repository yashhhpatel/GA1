using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Makes play mode always start from the Bootstrap scene, whichever scene the developer happens to
    /// have open.
    /// <para>
    /// Without this, pressing Play in the Gameplay scene skips the whole boot sequence, so no service is
    /// registered and every resolve fails. Rather than defending against that at every call site with
    /// null checks, the editor is configured to make the broken case impossible; the developer keeps
    /// working in whatever scene they like and Unity returns them to it on stop.
    /// </para>
    /// <para>Toggle from <b>Tools > PuzzleGame > Play From Bootstrap</b>.</para>
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromBootstrap
    {
        private const string MenuPath = "Tools/PuzzleGame/Play From Bootstrap";
        private const string PreferenceKey = "PuzzleGame.PlayFromBootstrap";
        private const string BootstrapScenePath = "Assets/Scenes/Bootstrap.unity";

        static PlayFromBootstrap() => EditorApplication.delayCall += Apply;

        /// <summary>Whether play mode is forced to start from Bootstrap. Stored per user, not in the project.</summary>
        public static bool IsEnabled
        {
            get => EditorPrefs.GetBool(PreferenceKey, true);
            set
            {
                EditorPrefs.SetBool(PreferenceKey, value);
                Apply();
            }
        }

        [MenuItem(MenuPath, priority = 40)]
        private static void Toggle() => IsEnabled = !IsEnabled;

        [MenuItem(MenuPath, isValidateFunction: true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, IsEnabled);
            return true;
        }

        private static void Apply()
        {
            if (!IsEnabled)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            var bootstrapScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapScenePath);

            if (bootstrapScene == null)
            {
                // Not an error on a fresh clone: the wizard has simply not run yet.
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            EditorSceneManager.playModeStartScene = bootstrapScene;
        }
    }
}
