using System.IO;
using UnityEditor;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Shared folder creation for the setup scripts.
    /// <para>
    /// <c>AssetDatabase.CreateFolder</c> only creates one level and silently fails when the parent does
    /// not exist, which turns into a confusing "asset could not be created at path" further down. This
    /// creates the whole chain.
    /// </para>
    /// </summary>
    public static class SetupFolders
    {
        /// <summary>Creates <paramref name="path"/> and any missing parents. Existing folders are left alone.</summary>
        public static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
