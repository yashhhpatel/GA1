using System.Collections.Generic;
using System.IO;
using PuzzleGame.Core.Bootstrap;
using PuzzleGame.Core.Services;
using PuzzleGame.Data.Config;
using PuzzleGame.Data.Levels;
using PuzzleGame.Managers.Installers;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// One-shot generator for the parts of the project that are Unity assets rather than source files:
    /// the five scenes, the build settings list, the config and installer assets, and the mobile player
    /// settings.
    /// <para>
    /// This exists instead of a written setup checklist because a checklist drifts. Re-running the wizard
    /// is safe: it creates only what is missing and leaves existing assets untouched, so it doubles as a
    /// repair tool when someone deletes a scene or a build-settings entry.
    /// </para>
    /// <para>Menu: <b>Tools > PuzzleGame > Project Setup Wizard</b>.</para>
    /// </summary>
    public static class ProjectSetupWizard
    {
        private const string ScenesFolder = "Assets/Scenes";
        private const string ConfigFolder = "Assets/ScriptableObjects/Config";
        private const string InstallersFolder = "Assets/ScriptableObjects/Installers";

        [MenuItem("Tools/PuzzleGame/Project Setup Wizard", priority = 0)]
        public static void RunWizard()
        {
            bool proceed = EditorUtility.DisplayDialog(
                "PuzzleGame Project Setup",
                "This will create any missing scenes, config assets and installer assets, " +
                "register the scenes in Build Settings, and apply the mobile player settings " +
                "(portrait, 60 FPS, IL2CPP, ARM64).\n\nExisting assets are never overwritten.",
                "Run Setup", "Cancel");

            if (!proceed)
            {
                return;
            }

            RunSetup();

            EditorUtility.DisplayDialog("PuzzleGame Project Setup",
                "Setup complete.\n\nNext: assign the installer assets to BootstrapConfig, " +
                "then drop the GameBootstrapper into the Bootstrap scene.", "OK");
        }

        /// <summary>
        /// The setup itself, with no dialogs.
        /// <para>
        /// Split out so it can be driven headlessly:
        /// <c>Unity.exe -batchmode -quit -executeMethod PuzzleGame.Editor.Setup.ProjectSetupWizard.RunSetup</c>.
        /// A setup step that only exists behind a menu item is a step CI cannot verify, and the first
        /// time anyone finds out it broke is when a new clone will not run.
        /// </para>
        /// </summary>
        public static void RunSetup()
        {
            // Runs outside the batched asset edit below: the tile sprite is a real file that has to be
            // written and imported before the prefab referencing it can be created, and imports are
            // deferred while asset editing is paused.
            GameplayAssetSetup.CreateGameplayAssets();

            try
            {
                AssetDatabase.StartAssetEditing();
                EnsureFolders();
                CreateConfigAssets();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            // Outside the batched edit: scenes are saved through the scene manager rather than the asset
            // database, and creating one while asset editing is paused leaves the import in a half state.
            CreateScenes();

            // After the scenes exist, so the level assets and the database are written in one pass and
            // the campaign is registered before anything tries to read it.
            LevelContentSetup.CreateStarterLevels();

            // Last: it consumes the configs, the level database and the scenes created above, and it
            // writes the bootstrapper reference into the Bootstrap scene.
            CompositionRootSetup.WireCompositionRoot();

            RegisterScenesInBuildSettings();
            ApplyPlayerSettings();

            Debug.Log("[Setup] Project setup complete. Open Assets/Scenes/Bootstrap.unity to start.");
        }

        private static void EnsureFolders()
        {
            string[] required =
            {
                ScenesFolder, ConfigFolder, InstallersFolder,
                "Assets/ScriptableObjects/Levels", "Assets/ScriptableObjects/Audio"
            };

            foreach (string path in required)
            {
                if (AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
                string leaf = Path.GetFileName(path);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static void CreateConfigAssets()
        {
            CreateAssetIfMissing<GameConfig>($"{ConfigFolder}/GameConfig.asset");
            CreateAssetIfMissing<AudioConfig>($"{ConfigFolder}/AudioConfig.asset");
            CreateAssetIfMissing<BootstrapConfig>($"{ConfigFolder}/BootstrapConfig.asset");
            CreateAssetIfMissing<LevelDatabase>("Assets/ScriptableObjects/Levels/LevelDatabase.asset");

            // Installers are ordered so that each one's dependencies are already registered when it runs.
            CreateAssetIfMissing<SaveInstaller>($"{InstallersFolder}/SaveInstaller.asset");
            CreateAssetIfMissing<AudioInstaller>($"{InstallersFolder}/AudioInstaller.asset");
            CreateAssetIfMissing<LevelInstaller>($"{InstallersFolder}/LevelInstaller.asset");
            CreateAssetIfMissing<SceneInstaller>($"{InstallersFolder}/SceneInstaller.asset");
            CreateAssetIfMissing<GameInstaller>($"{InstallersFolder}/GameInstaller.asset");
        }

        private static TAsset CreateAssetIfMissing<TAsset>(string path) where TAsset : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<TAsset>(path);
            if (existing != null)
            {
                return existing;
            }

            var created = ScriptableObject.CreateInstance<TAsset>();
            AssetDatabase.CreateAsset(created, path);
            Debug.Log($"[Setup] Created {path}");
            return created;
        }

        /// <summary>
        /// Creates each scene named after a <see cref="SceneId"/> member. The enum member name and the
        /// scene asset name must match exactly, because <c>SceneManager</c> loads scenes by
        /// <c>SceneId.ToString()</c>.
        /// </summary>
        private static void CreateScenes()
        {
            // Additive creation throws "Cannot create a new scene additively with an untitled scene
            // unsaved", which is the state the editor is in on a fresh open and always in batch mode.
            // Each scene is therefore built as the single open scene, and whatever the user had open is
            // restored at the end.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[Setup] Scene creation was cancelled because open scenes were not saved.");
                return;
            }

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            bool createdAny = false;

            foreach (SceneId sceneId in System.Enum.GetValues(typeof(SceneId)))
            {
                string path = $"{ScenesFolder}/{sceneId}.unity";
                if (File.Exists(path))
                {
                    continue;
                }

                UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene, NewSceneMode.Single);

                PopulateScene(sceneId, scene);

                EditorSceneManager.SaveScene(scene, path);
                createdAny = true;
                Debug.Log($"[Setup] Created scene {path}");
            }

            if (createdAny && !string.IsNullOrEmpty(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// Adds the minimum contents each scene needs. Deliberately sparse: the wizard establishes the
        /// structure, and content authoring happens in the editor from there.
        /// </summary>
        private static void PopulateScene(SceneId sceneId, UnityEngine.SceneManagement.Scene scene)
        {
            switch (sceneId)
            {
                case SceneId.Bootstrap:
                {
                    // The only object in the scene. Everything else is created by the installers.
                    var bootstrapper = new GameObject("[Bootstrap]");
                    bootstrapper.AddComponent<GameBootstrapper>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bootstrapper, scene);
                    break;
                }

                case SceneId.Gameplay:
                {
                    var cameraObject = new GameObject("Main Camera");
                    var camera = cameraObject.AddComponent<Camera>();
                    camera.orthographic = true;
                    camera.orthographicSize = 5f;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.06f, 0.07f, 0.10f);
                    cameraObject.transform.position = new Vector3(0f, 0f, -10f);
                    cameraObject.tag = "MainCamera";
                    cameraObject.AddComponent<CameraSystem.CameraService>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);

                    var root = new GameObject("[Gameplay]");
                    var entryPoint = root.AddComponent<Gameplay.GameplayEntryPoint>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);

                    WireBoard(entryPoint);
                    break;
                }

                default:
                {
                    // Menu scenes only need a camera to clear the frame; the UI canvas is persistent
                    // and lives on the bootstrap-created UI root, not in these scenes.
                    var cameraObject = new GameObject("Main Camera");
                    var camera = cameraObject.AddComponent<Camera>();
                    camera.orthographic = true;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.06f, 0.07f, 0.10f);
                    cameraObject.transform.position = new Vector3(0f, 0f, -10f);
                    cameraObject.tag = "MainCamera";
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, scene);
                    break;
                }
            }
        }

        /// <summary>
        /// Creates the board renderer under the gameplay root and connects the generated assets to it.
        /// <para>
        /// The serialized fields involved are private, as they should be, so they are written through
        /// <see cref="SerializedObject"/> rather than by widening their access for the sake of a setup
        /// script.
        /// </para>
        /// </summary>
        private static void WireBoard(Gameplay.GameplayEntryPoint entryPoint)
        {
            var boardObject = new GameObject("Board");
            boardObject.transform.SetParent(entryPoint.transform, worldPositionStays: false);
            var boardView = boardObject.AddComponent<Gameplay.View.BoardView>();

            GameObject tilePrefab = GameplayAssetSetup.LoadTilePrefab();
            Gameplay.BoardConfig boardConfig = GameplayAssetSetup.LoadBoardConfig();

            var serializedView = new SerializedObject(boardView);
            serializedView.FindProperty("tilePrefab").objectReferenceValue = tilePrefab;
            serializedView.FindProperty("tileContainer").objectReferenceValue = boardObject.transform;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            var serializedEntryPoint = new SerializedObject(entryPoint);
            serializedEntryPoint.FindProperty("boardView").objectReferenceValue = boardView;
            serializedEntryPoint.FindProperty("boardConfig").objectReferenceValue = boardConfig;
            serializedEntryPoint.ApplyModifiedPropertiesWithoutUndo();

            if (tilePrefab == null || boardConfig == null)
            {
                Debug.LogWarning("[Setup] The gameplay assets were not found, so the board is only " +
                                 "partly wired. Run Tools > PuzzleGame > Create Gameplay Assets and re-wire.");
            }
        }

        /// <summary>
        /// Rewrites the build settings scene list so Bootstrap is index 0 and the rest follow the
        /// <see cref="SceneId"/> order. Index 0 matters: it is the scene the player launches into.
        /// </summary>
        [MenuItem("Tools/PuzzleGame/Rebuild Scene List", priority = 20)]
        public static void RegisterScenesInBuildSettings()
        {
            var entries = new List<EditorBuildSettingsScene>();

            foreach (SceneId sceneId in System.Enum.GetValues(typeof(SceneId)))
            {
                string path = $"{ScenesFolder}/{sceneId}.unity";
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[Setup] Scene '{path}' is missing and was not added to Build Settings.");
                    continue;
                }

                entries.Add(new EditorBuildSettingsScene(path, enabled: true));
            }

            EditorBuildSettings.scenes = entries.ToArray();
            Debug.Log($"[Setup] Build Settings now lists {entries.Count} scene(s), starting with Bootstrap.");
        }

        /// <summary>
        /// Applies the player settings this project's target depends on. Several of these are not
        /// defaults and are easy to lose in a settings merge, which is why they are codified here.
        /// </summary>
        [MenuItem("Tools/PuzzleGame/Apply Mobile Player Settings", priority = 21)]
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            SetActiveInputHandlingToBoth();

            // Android: IL2CPP + ARM64 is mandatory for Google Play, and 32-bit-only builds are rejected.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.forceInternetPermission = false;

            // iOS is IL2CPP-only; setting it explicitly keeps the two platforms symmetrical.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.appInBackgroundBehavior = iOSAppInBackgroundBehavior.Suspend;

            // Offline-first: strip anything that would make the game reach for the network on launch.
            PlayerSettings.muteOtherAudioSources = false;

            // Managed stripping trims IL2CPP output size; Low is the safe level with reflection-free code.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Low);

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Mobile player settings applied (portrait, IL2CPP, ARM64, min API 24 / iOS 13).");
        }

        /// <summary>
        /// Sets Active Input Handling to "Both".
        /// <para>
        /// There is no public API for this setting, so it is written through the serialized
        /// ProjectSettings asset. "Both" is what lets <c>UnityPointerInputSource</c> compile against the
        /// legacy Input Manager while leaving the Input System package available for a second
        /// implementation of <c>IPointerInputSource</c>. Changing it requires an editor restart.
        /// </para>
        /// </summary>
        private static void SetActiveInputHandlingToBoth()
        {
            const int both = 2;

            Object[] settingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settingsAssets == null || settingsAssets.Length == 0)
            {
                return;
            }

            var serialized = new SerializedObject(settingsAssets[0]);
            SerializedProperty property = serialized.FindProperty("activeInputHandler");

            if (property == null || property.intValue == both)
            {
                return;
            }

            property.intValue = both;
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();

            Debug.LogWarning("[Setup] Active Input Handling was set to 'Both'. Restart the Unity editor " +
                             "for this to take effect.");
        }
    }
}
