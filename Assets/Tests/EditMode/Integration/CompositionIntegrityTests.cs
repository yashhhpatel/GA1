using System.Collections.Generic;
using NUnit.Framework;
using PuzzleGame.Core.Bootstrap;
using PuzzleGame.Core.DI;
using PuzzleGame.Core.Services;
using UnityEditor;
using UnityEngine;

namespace PuzzleGame.Tests.EditMode.Integration
{
    /// <summary>
    /// Asserts that the composition root is actually wired.
    /// <para>
    /// These exist because of a failure that reached a shipped player build undetected: three installer
    /// assets held an unresolvable script reference, deserialized to null, and were skipped at boot. The
    /// scripts compiled, the unit tests passed and the player built — the game simply did not run. A
    /// broken serialized reference is invisible to every check that only looks at code, so it needs
    /// checks that look at the assets.
    /// </para>
    /// </summary>
    [TestFixture]
    public sealed class CompositionIntegrityTests
    {
        private const string BootstrapConfigPath = "Assets/ScriptableObjects/Config/BootstrapConfig.asset";
        private const string InstallerFolder = "Assets/ScriptableObjects/Installers";

        /// <summary>
        /// Installer fields that must be assigned for the game to function. Deliberately a list of
        /// specific fields rather than "every object reference": <c>EffectsInstaller.effectsPrefab</c> is
        /// legitimately empty, which binds the null-object implementation.
        /// </summary>
        private static readonly (string Asset, string Field)[] RequiredReferences =
        {
            ("SaveInstaller", "gameConfig"),
            ("AudioInstaller", "audioConfig"),
            ("LevelInstaller", "levelDatabase"),
            ("LevelInstaller", "gameConfig"),
            ("UIInstaller", "uiRootPrefab"),
            ("GameInstaller", "gameConfig")
        };

        private static BootstrapConfig LoadBootstrapConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<BootstrapConfig>(BootstrapConfigPath);
            Assert.IsNotNull(config, $"No BootstrapConfig at '{BootstrapConfigPath}'. Run the Project Setup Wizard.");
            return config;
        }

        [Test]
        public void BootstrapConfig_ListsInstallers()
        {
            Assert.That(LoadBootstrapConfig().Installers.Count, Is.GreaterThan(0),
                "An empty installer list boots a game with no services at all.");
        }

        [Test]
        public void BootstrapConfig_HasNoEmptyInstallerSlots()
        {
            IReadOnlyList<ServiceInstaller> installers = LoadBootstrapConfig().Installers;
            var empty = new List<int>();

            for (int i = 0; i < installers.Count; i++)
            {
                if (installers[i] == null)
                {
                    empty.Add(i);
                }
            }

            Assert.That(empty, Is.Empty,
                $"Installer slots {string.Join(", ", empty)} do not resolve. The usual cause is a " +
                "ScriptableObject whose file name does not match its type name.");
        }

        [Test]
        public void BootstrapConfig_ProvidesEveryServiceTheGameNeeds()
        {
            var installed = new HashSet<string>();

            foreach (ServiceInstaller installer in LoadBootstrapConfig().Installers)
            {
                if (installer != null)
                {
                    installed.Add(installer.GetType().Name);
                }
            }

            // GameInstaller resolves all five of the others at install time, so a missing one is not a
            // degraded game — it is an exception during boot.
            foreach (string required in new[]
                     {
                         "SaveInstaller", "InputInstaller", "AudioInstaller",
                         "LevelInstaller", "SceneInstaller", "UIInstaller", "GameInstaller"
                     })
            {
                Assert.That(installed, Contains.Item(required), $"{required} is not in the boot sequence.");
            }
        }

        [Test]
        public void BootstrapConfig_OrdersDependenciesBeforeTheirDependents()
        {
            IReadOnlyList<ServiceInstaller> installers = LoadBootstrapConfig().Installers;
            var positions = new Dictionary<string, int>();

            for (int i = 0; i < installers.Count; i++)
            {
                if (installers[i] != null)
                {
                    positions[installers[i].GetType().Name] = i;
                }
            }

            // Each pair is (dependency, dependent) taken from what the installers resolve at install time.
            (string First, string Then)[] ordering =
            {
                ("SaveInstaller", "AudioInstaller"),
                ("SaveInstaller", "LevelInstaller"),
                ("InputInstaller", "UIInstaller"),
                ("SceneInstaller", "GameInstaller"),
                ("LevelInstaller", "GameInstaller"),
                ("UIInstaller", "GameInstaller"),
                ("AudioInstaller", "GameInstaller"),
                ("InputInstaller", "GameInstaller")
            };

            foreach ((string first, string then) in ordering)
            {
                Assert.That(positions[first], Is.LessThan(positions[then]),
                    $"{then} resolves a service registered by {first}, so it must install after it.");
            }
        }

        [Test]
        public void Installers_HaveTheirRequiredReferencesAssigned()
        {
            foreach ((string assetName, string field) in RequiredReferences)
            {
                string path = $"{InstallerFolder}/{assetName}.asset";
                var installer = AssetDatabase.LoadAssetAtPath<ServiceInstaller>(path);

                Assert.IsNotNull(installer, $"'{path}' is missing or its script reference is broken.");

                SerializedProperty property = new SerializedObject(installer).FindProperty(field);
                Assert.IsNotNull(property, $"{assetName} has no serialized field '{field}'.");
                Assert.IsNotNull(property.objectReferenceValue, $"{assetName}.{field} is not assigned.");
            }
        }

        [Test]
        public void Installers_LoadAsTheirConcreteType()
        {
            // LoadAssetAtPath returning null for a typed load is the exact symptom of the broken script
            // reference described at the top of this fixture, and it is silent everywhere else.
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { InstallerFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var installer = AssetDatabase.LoadAssetAtPath<ServiceInstaller>(path);

                Assert.IsNotNull(installer, $"'{path}' does not load as a ServiceInstaller.");
                Assert.That(installer.GetType(), Is.Not.EqualTo(typeof(ServiceInstaller)),
                    $"'{path}' loaded as the abstract base type, so its script reference is unresolved.");
            }
        }

        [Test]
        public void EveryScene_IsRegisteredInBuildSettings()
        {
            var registered = new HashSet<string>();

            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    registered.Add(System.IO.Path.GetFileNameWithoutExtension(scene.path));
                }
            }

            foreach (SceneId sceneId in System.Enum.GetValues(typeof(SceneId)))
            {
                // SceneManager loads by SceneId.ToString(), so an unregistered scene is a runtime failure
                // with no compile-time warning.
                Assert.That(registered, Contains.Item(sceneId.ToString()),
                    $"Scene '{sceneId}' is not enabled in Build Settings.");
            }
        }

        [Test]
        public void BootstrapScene_IsTheFirstSceneInTheBuild()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            Assert.That(scenes.Length, Is.GreaterThan(0));
            Assert.That(System.IO.Path.GetFileNameWithoutExtension(scenes[0].path),
                Is.EqualTo(SceneId.Bootstrap.ToString()),
                "Index 0 is the scene the player launches into; it has to be Bootstrap.");
        }
    }
}
