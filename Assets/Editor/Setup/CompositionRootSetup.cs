using System.Collections.Generic;
using PuzzleGame.Core.Bootstrap;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Levels;
using PuzzleGame.Effects;
using PuzzleGame.Input;
using PuzzleGame.Managers.Installers;
using PuzzleGame.UI.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Wires the composition root: creates every installer asset, connects the configs each one needs,
    /// orders them, lists them on the <see cref="BootstrapConfig"/>, and points the Bootstrap scene's
    /// <see cref="GameBootstrapper"/> at that config.
    /// <para>
    /// The framework was fully implemented but never connected — <c>BootstrapConfig</c> shipped with an
    /// empty installer list, which means the bootstrapper ran, registered nothing, and left every service
    /// lookup failing. That is the least debuggable possible failure: the code is correct and the game
    /// still does nothing.
    /// </para>
    /// <para>
    /// Install order is the part that cannot be guessed. Each installer resolves the services it depends
    /// on at install time, so an installer that runs too early throws on a missing service. The order
    /// below is derived from those dependencies and documented next to each entry.
    /// </para>
    /// </summary>
    public static class CompositionRootSetup
    {
        private const string InstallerFolder = "Assets/ScriptableObjects/Installers";
        private const string ConfigFolder = "Assets/ScriptableObjects/Config";
        private const string LevelFolder = "Assets/ScriptableObjects/Levels";

        /// <summary>
        /// Install order. The values are spaced by ten so an installer can be slipped between two
        /// existing ones without renumbering the rest.
        /// </summary>
        private const int SaveOrder = 0;      // Nothing. Audio and Level both read player data on install.
        private const int InputOrder = 10;    // Nothing. UI resolves IInputService, so it must precede UI.
        private const int AudioOrder = 20;    // ISaveService.
        private const int EffectsOrder = 30;  // Nothing.
        private const int LevelOrder = 40;    // ISaveService.
        private const int SceneOrder = 50;    // Nothing.
        private const int UIOrder = 60;       // IInputService.
        private const int GameOrder = 70;     // Every other service; must be last.

        /// <summary>Creates and connects everything the bootstrapper needs to build a running game.</summary>
        [MenuItem("Tools/PuzzleGame/Wire Composition Root", priority = 25)]
        public static void WireCompositionRoot()
        {
            SetupFolders.EnsureFolder(InstallerFolder);

            GameConfig gameConfig = Load<GameConfig>($"{ConfigFolder}/GameConfig.asset");
            AudioConfig audioConfig = Load<AudioConfig>($"{ConfigFolder}/AudioConfig.asset");
            LevelDatabase levelDatabase = Load<LevelDatabase>($"{LevelFolder}/LevelDatabase.asset");
            GameObject uiRootPrefab = UIRootBuilder.CreateUIRootPrefab();

            var installers = new List<ServiceInstaller>
            {
                Configure<SaveInstaller>("SaveInstaller", SaveOrder,
                    ("gameConfig", gameConfig)),

                Configure<InputInstaller>("InputInstaller", InputOrder),

                Configure<AudioInstaller>("AudioInstaller", AudioOrder,
                    ("audioConfig", audioConfig)),

                Configure<EffectsInstaller>("EffectsInstaller", EffectsOrder),

                Configure<LevelInstaller>("LevelInstaller", LevelOrder,
                    ("levelDatabase", levelDatabase), ("gameConfig", gameConfig)),

                Configure<SceneInstaller>("SceneInstaller", SceneOrder),

                Configure<UIInstaller>("UIInstaller", UIOrder,
                    ("uiRootPrefab", uiRootPrefab != null ? uiRootPrefab.GetComponent<UIManager>() : null)),

                Configure<GameInstaller>("GameInstaller", GameOrder,
                    ("gameConfig", gameConfig))
            };

            BootstrapConfig bootstrapConfig = WriteBootstrapConfig(installers);
            WireBootstrapScene(bootstrapConfig);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            VerifyInstallersResolve(bootstrapConfig);
            Debug.Log($"[Setup] Composition root wired with {installers.Count} installers.");
        }

        /// <summary>
        /// Re-reads the saved config and checks that every installer slot still resolves.
        /// <para>
        /// This exists because of a failure that reached a shipped player build undetected: three
        /// installers shared one source file, so Unity could not resolve their script reference, their
        /// assets deserialized to null, and the bootstrapper skipped them. Compilation passed, the tests
        /// passed, the player built — and the game booted into a shell with no scene service. A
        /// serialized reference that survives the editor session but not a reload is invisible to every
        /// other kind of check, so it gets its own.
        /// </para>
        /// </summary>
        private static void VerifyInstallersResolve(BootstrapConfig bootstrapConfig)
        {
            IReadOnlyList<ServiceInstaller> installers = bootstrapConfig.Installers;
            var empty = new List<int>();

            for (int i = 0; i < installers.Count; i++)
            {
                if (installers[i] == null)
                {
                    empty.Add(i);
                }
            }

            if (empty.Count == 0)
            {
                return;
            }

            Debug.LogError(
                $"[Setup] {empty.Count} installer slot(s) on BootstrapConfig do not resolve " +
                $"(indices {string.Join(", ", empty)}). The game will boot with missing services. " +
                "The usual cause is a ScriptableObject class whose file name does not match its type " +
                "name — Unity cannot bind a script reference for those.", bootstrapConfig);
        }

        /// <summary>
        /// Loads or creates an installer asset, sets its install order, and assigns the named serialized
        /// references. Existing assets keep their identity so scene and config references survive.
        /// </summary>
        private static TInstaller Configure<TInstaller>(
            string assetName, int installOrder, params (string Field, Object Value)[] references)
            where TInstaller : ServiceInstaller
        {
            string path = $"{InstallerFolder}/{assetName}.asset";
            var installer = AssetDatabase.LoadAssetAtPath<TInstaller>(path);

            if (installer == null)
            {
                installer = ScriptableObject.CreateInstance<TInstaller>();
                AssetDatabase.CreateAsset(installer, path);
                Debug.Log($"[Setup] Created {path}");
            }

            var serialized = new SerializedObject(installer);
            serialized.FindProperty("installOrder").intValue = installOrder;

            foreach ((string field, Object value) in references)
            {
                SerializedProperty property = serialized.FindProperty(field);

                if (property == null)
                {
                    Debug.LogWarning($"[Setup] {assetName} has no serialized field '{field}'.", installer);
                    continue;
                }

                // Only overwrite an empty slot: re-running setup must not clobber a reference someone
                // deliberately swapped, which is the whole reason the wizard is safe to re-run.
                if (property.objectReferenceValue == null)
                {
                    property.objectReferenceValue = value;
                }

                if (value == null)
                {
                    Debug.LogWarning(
                        $"[Setup] {assetName}.{field} could not be assigned because the asset is missing. " +
                        "Run Tools > PuzzleGame > Project Setup Wizard first.", installer);
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return installer;
        }

        private static BootstrapConfig WriteBootstrapConfig(List<ServiceInstaller> installers)
        {
            string path = $"{ConfigFolder}/BootstrapConfig.asset";
            var config = AssetDatabase.LoadAssetAtPath<BootstrapConfig>(path);

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<BootstrapConfig>();
                AssetDatabase.CreateAsset(config, path);
                Debug.Log($"[Setup] Created {path}");
            }

            var serialized = new SerializedObject(config);
            SerializedProperty list = serialized.FindProperty("installers");
            list.arraySize = installers.Count;

            for (int i = 0; i < installers.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = installers[i];
            }

            serialized.FindProperty("firstScene").enumValueIndex = SceneIdEnumIndex(SceneId.MainMenu);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }

        /// <summary>
        /// Assigns the bootstrap config to the GameBootstrapper in the Bootstrap scene, then saves it.
        /// <para>
        /// Done by opening the scene rather than by editing a prefab, because the bootstrapper is a scene
        /// object — it is the one thing that cannot live in a prefab, since it is what loads everything else.
        /// </para>
        /// </summary>
        private static void WireBootstrapScene(BootstrapConfig bootstrapConfig)
        {
            const string bootstrapScenePath = "Assets/Scenes/Bootstrap.unity";

            if (!System.IO.File.Exists(bootstrapScenePath))
            {
                Debug.LogWarning($"[Setup] '{bootstrapScenePath}' does not exist yet; run the Project Setup Wizard.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[Setup] Bootstrap wiring skipped because open scenes were not saved.");
                return;
            }

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            UnityEngine.SceneManagement.Scene scene =
                EditorSceneManager.OpenScene(bootstrapScenePath, OpenSceneMode.Single);

            GameBootstrapper bootstrapper = Object.FindFirstObjectByType<GameBootstrapper>();

            if (bootstrapper == null)
            {
                var host = new GameObject("[Bootstrap]");
                bootstrapper = host.AddComponent<GameBootstrapper>();
                Debug.Log("[Setup] Added a missing GameBootstrapper to the Bootstrap scene.");
            }

            var serialized = new SerializedObject(bootstrapper);
            serialized.FindProperty("bootstrapConfig").objectReferenceValue = bootstrapConfig;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != bootstrapScenePath)
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// Ordinal position of a <see cref="SceneId"/> in its enum member list, which is what
        /// <see cref="SerializedProperty.enumValueIndex"/> expects — not the member's numeric value.
        /// </summary>
        private static int SceneIdEnumIndex(SceneId id)
        {
            SceneId[] values = (SceneId[])System.Enum.GetValues(typeof(SceneId));

            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == id)
                {
                    return i;
                }
            }

            return 0;
        }

        private static TAsset Load<TAsset>(string path) where TAsset : Object
            => AssetDatabase.LoadAssetAtPath<TAsset>(path);
    }
}
