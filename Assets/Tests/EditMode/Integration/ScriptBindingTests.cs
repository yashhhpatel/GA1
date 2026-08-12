using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PuzzleGame.Tests.EditMode.Integration
{
    /// <summary>
    /// Asserts that every type Unity has to serialize a reference to actually lives in a file it can bind.
    /// <para>
    /// Unity resolves a <see cref="MonoBehaviour"/> or <see cref="ScriptableObject"/> script reference by
    /// file name. When two such classes share one <c>.cs</c> file, only the one matching the file name is
    /// bindable; the rest can be added in memory and appear to work for the rest of the editor session,
    /// then deserialize to <c>m_Script: {fileID: 0}</c> — a missing script — the next time the asset is
    /// loaded.
    /// </para>
    /// <para>
    /// This has already cost this project twice: once with the installer assets, which silently booted a
    /// game with no services, and once with the UI screens, where the prefab kept exactly one of its
    /// seven screens. Both times everything compiled and every unit test passed. This test is the
    /// cheapest possible guard against a third occurrence.
    /// </para>
    /// </summary>
    [TestFixture]
    public sealed class ScriptBindingTests
    {
        /// <summary>Only the project's own assemblies; package types are not ours to police.</summary>
        private const string AssemblyPrefix = "PuzzleGame.";

        [Test]
        public void EverySerializableComponentType_LivesInAFileUnityCanBind()
        {
            HashSet<Type> bindable = BindableTypes();
            var unbindable = new List<string>();

            foreach (Type type in ProjectTypesNeedingAScript())
            {
                if (!bindable.Contains(type))
                {
                    unbindable.Add($"{type.FullName} (expected {type.Name}.cs)");
                }
            }

            Assert.That(unbindable, Is.Empty,
                "These types cannot have a script reference serialized, so any asset or prefab " +
                "referencing them will load with a missing script:" + Environment.NewLine +
                string.Join(Environment.NewLine, unbindable));
        }

        /// <summary>
        /// Concrete MonoBehaviour and ScriptableObject types declared by the project. Abstract types are
        /// excluded: nothing is ever added or created as one, so nothing serializes a reference to one.
        /// </summary>
        private static IEnumerable<Type> ProjectTypesNeedingAScript()
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!assembly.GetName().Name.StartsWith(AssemblyPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                // Test assemblies define helper types that are never serialized into an asset.
                if (assembly.GetName().Name.Contains(".Tests"))
                {
                    continue;
                }

                foreach (Type type in assembly.GetTypes())
                {
                    bool needsScript = typeof(MonoBehaviour).IsAssignableFrom(type)
                                       || typeof(ScriptableObject).IsAssignableFrom(type);

                    if (needsScript && !type.IsAbstract && !type.IsGenericTypeDefinition)
                    {
                        yield return type;
                    }
                }
            }
        }

        /// <summary>
        /// Every type Unity can currently resolve a script reference for.
        /// <para>
        /// <see cref="MonoScript.GetClass"/> returns the single class whose name matches the file, and
        /// null for anything else — which is precisely the condition being tested, straight from the
        /// source Unity itself uses.
        /// </para>
        /// </summary>
        private static HashSet<Type> BindableTypes()
        {
            var bindable = new HashSet<Type>();

            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);

                Type type = script != null ? script.GetClass() : null;
                if (type != null)
                {
                    bindable.Add(type);
                }
            }

            return bindable;
        }

        [Test]
        public void NoProjectAsset_HasAMissingScriptReference()
        {
            var broken = new List<string>();

            foreach (string path in ProjectAssetPaths(".prefab", ".asset"))
            {
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    // A null entry in the loaded set is Unity's representation of a component or
                    // ScriptableObject whose script could not be resolved.
                    if (asset == null)
                    {
                        broken.Add(path);
                        break;
                    }
                }
            }

            Assert.That(broken.Distinct(), Is.Empty,
                "These assets contain a component or object whose script cannot be resolved:" +
                Environment.NewLine + string.Join(Environment.NewLine, broken.Distinct()));
        }

        private static IEnumerable<string> ProjectAssetPaths(params string[] extensions)
        {
            foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                foreach (string extension in extensions)
                {
                    if (path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return path;
                        break;
                    }
                }
            }
        }
    }
}
