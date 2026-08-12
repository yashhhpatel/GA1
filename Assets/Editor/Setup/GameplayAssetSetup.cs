using System.IO;
using PuzzleGame.Gameplay;
using PuzzleGame.Gameplay.View;
using UnityEditor;
using UnityEngine;

namespace PuzzleGame.Editor.Setup
{
    /// <summary>
    /// Generates the assets the puzzle board needs to run: a tile sprite, a tile prefab and a
    /// <see cref="BoardConfig"/>.
    /// <para>
    /// Same reasoning as the rest of the setup wizard — a written "create a sprite, set its pixels per
    /// unit, add a SpriteRenderer" checklist drifts, and the numbers in it matter. The sprite in
    /// particular has to agree with <see cref="BoardConfig.CellSize"/> or the board renders with tiles
    /// that overlap or float apart, which looks like a layout bug and is actually an import setting.
    /// </para>
    /// <para>Re-running is safe: nothing that already exists is overwritten.</para>
    /// </summary>
    public static class GameplayAssetSetup
    {
        private const string SpriteFolder = "Assets/Art/Sprites";
        private const string PrefabFolder = "Assets/Prefabs/Gameplay";
        private const string ConfigFolder = "Assets/ScriptableObjects/Config";

        private const string TileSpritePath = SpriteFolder + "/Tile.png";
        private const string TilePrefabPath = PrefabFolder + "/Tile.prefab";
        private const string BoardConfigPath = ConfigFolder + "/BoardConfig.asset";

        /// <summary>Texture resolution of the generated tile. One tile is one world unit at this size.</summary>
        private const int TileTextureSize = 128;

        /// <summary>
        /// Transparent margin baked into the sprite, in pixels. This is what separates neighbouring tiles
        /// visually, so the gap survives any change to the board's cell size.
        /// </summary>
        private const int TileMargin = 8;

        /// <summary>Corner radius of the rounded square, in pixels.</summary>
        private const int TileCornerRadius = 26;

        /// <summary>
        /// Creates the tile sprite, the tile prefab and the board config if they are missing.
        /// </summary>
        [MenuItem("Tools/PuzzleGame/Create Gameplay Assets", priority = 22)]
        public static void CreateGameplayAssets()
        {
            EnsureFolder(SpriteFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            CreateTileSprite();
            CreateTilePrefab();
            CreateBoardConfig();

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Gameplay assets ready.");
        }

        /// <summary>The generated tile prefab, or null when it has not been created yet.</summary>
        public static GameObject LoadTilePrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(TilePrefabPath);

        /// <summary>The generated board config, or null when it has not been created yet.</summary>
        public static BoardConfig LoadBoardConfig() => AssetDatabase.LoadAssetAtPath<BoardConfig>(BoardConfigPath);

        /// <summary>
        /// Draws a rounded square with a soft edge and imports it as a sprite whose world size matches
        /// one board cell.
        /// </summary>
        private static void CreateTileSprite()
        {
            if (File.Exists(TileSpritePath))
            {
                return;
            }

            var texture = new Texture2D(TileTextureSize, TileTextureSize, TextureFormat.RGBA32, mipChain: false);
            var pixels = new Color32[TileTextureSize * TileTextureSize];

            for (int y = 0; y < TileTextureSize; y++)
            {
                for (int x = 0; x < TileTextureSize; x++)
                {
                    // Coverage is computed as a distance to the rounded rectangle rather than a hard
                    // in/out test, so the edge antialiases instead of stair-stepping on a high-DPI phone.
                    float coverage = RoundedSquareCoverage(x, y);
                    pixels[(y * TileTextureSize) + x] = new Color32(255, 255, 255, (byte)(coverage * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            File.WriteAllBytes(TileSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(TileSpritePath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(TileSpritePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;

                // One tile spans exactly one world unit, so BoardConfig.CellSize is the only number that
                // controls board scale.
                importer.spritePixelsPerUnit = TileTextureSize;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            Debug.Log($"[Setup] Created {TileSpritePath}");
        }

        /// <summary>
        /// Signed coverage of the rounded square at a pixel, from 0 (outside) to 1 (inside), with a
        /// one-pixel transition band.
        /// </summary>
        private static float RoundedSquareCoverage(int x, int y)
        {
            float half = (TileTextureSize * 0.5f) - TileMargin;
            float centre = (TileTextureSize - 1) * 0.5f;

            // Distance from the centre of the square, folded into the first quadrant.
            float dx = Mathf.Abs(x - centre);
            float dy = Mathf.Abs(y - centre);

            // Distance outside the inner (un-rounded) box, which is what the corner radius rounds off.
            float ox = Mathf.Max(dx - (half - TileCornerRadius), 0f);
            float oy = Mathf.Max(dy - (half - TileCornerRadius), 0f);

            float distance = Mathf.Sqrt((ox * ox) + (oy * oy)) - TileCornerRadius;

            // Also clip against the straight edges, for pixels that are outside the box but not near a corner.
            distance = Mathf.Max(distance, Mathf.Max(dx - half, dy - half));

            return Mathf.Clamp01(0.5f - distance);
        }

        private static void CreateTilePrefab()
        {
            if (File.Exists(TilePrefabPath))
            {
                return;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TileSpritePath);
            var tile = new GameObject("Tile");

            var renderer = tile.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;

            tile.AddComponent<TileView>();

            PrefabUtility.SaveAsPrefabAsset(tile, TilePrefabPath);
            Object.DestroyImmediate(tile);

            Debug.Log($"[Setup] Created {TilePrefabPath}");
        }

        private static void CreateBoardConfig()
        {
            if (File.Exists(BoardConfigPath))
            {
                return;
            }

            var config = ScriptableObject.CreateInstance<BoardConfig>();
            AssetDatabase.CreateAsset(config, BoardConfigPath);

            Debug.Log($"[Setup] Created {BoardConfigPath}");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
