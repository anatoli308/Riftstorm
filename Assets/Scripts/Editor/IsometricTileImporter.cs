using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>Creates paintable tile assets from the existing FLARE artwork.</summary>
    internal static class IsometricTileImporter
    {
        /// <summary>Folder containing generated sprites, tiles and the Unity palette.</summary>
        internal const string Folder = "Assets/Art/tiles/IsometricDemo";

        /// <summary>Imports a detailed prop with explicit world width and a ground contact pivot.</summary>
        internal static Tile CreateProp(string name, string sourcePath, float worldWidth)
        {
            string tilePath = Folder + "/" + name + ".asset";
            Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            Texture2D source = new(2, 2, TextureFormat.RGBA32, false);
            Texture2D output = null;
            try
            {
                source.LoadImage(File.ReadAllBytes(sourcePath));
                Color[] pixels = source.GetPixels();
                Color background = pixels[0];
                if (background.a > 0.99f)
                {
                    System.Collections.Generic.Queue<int> pending = new();
                    bool[] visited = new bool[pixels.Length];
                    for (int column = 0; column < source.width; column++)
                    {
                        pending.Enqueue(column);
                        pending.Enqueue((source.height - 1) * source.width + column);
                    }
                    for (int row = 0; row < source.height; row++)
                    {
                        pending.Enqueue(row * source.width);
                        pending.Enqueue(row * source.width + source.width - 1);
                    }
                    while (pending.Count > 0)
                    {
                        int index = pending.Dequeue();
                        if (visited[index]) { continue; }
                        visited[index] = true;
                        Color pixel = pixels[index];
                        if (Mathf.Abs(pixel.r - background.r) + Mathf.Abs(pixel.g - background.g) + Mathf.Abs(pixel.b - background.b) > 0.015f) { continue; }
                        pixels[index].a = 0f;
                        int column = index % source.width;
                        if (column > 0) { pending.Enqueue(index - 1); }
                        if (column < source.width - 1) { pending.Enqueue(index + 1); }
                        if (index >= source.width) { pending.Enqueue(index - source.width); }
                        if (index < pixels.Length - source.width) { pending.Enqueue(index + source.width); }
                    }
                }
                int left = source.width, right = 0, bottom = source.height, top = 0;
                for (int index = 0; index < pixels.Length; index++)
                {
                    if (pixels[index].a < 0.02f) { continue; }
                    int column = index % source.width;
                    int row = index / source.width;
                    left = Mathf.Min(left, column);
                    right = Mathf.Max(right, column);
                    bottom = Mathf.Min(bottom, row);
                    top = Mathf.Max(top, row);
                }
                if (left > right) { throw new System.InvalidOperationException("Prop has no visible pixels: " + sourcePath); }
                int width = right - left + 1;
                int height = top - bottom + 1;
                Color[] cropped = new Color[width * height];
                for (int row = 0; row < height; row++)
                {
                    System.Array.Copy(pixels, (bottom + row) * source.width + left, cropped, row * width, width);
                }
                output = new(width, height, TextureFormat.RGBA32, false);
                output.SetPixels(cropped);
                output.Apply();
                string imagePath = Folder + "/" + name + ".png";
                File.WriteAllBytes(imagePath, output.EncodeToPNG());
                AssetDatabase.ImportAsset(imagePath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = width / worldWidth;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                TextureImporterSettings settings = new();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spritePivot = new Vector2(0.5f, Mathf.Clamp(worldWidth * 0.16f * importer.spritePixelsPerUnit / height, 0.03f, 0.25f));
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                Tile tile = existing != null ? existing : ScriptableObject.CreateInstance<Tile>();
                tile.name = name;
                tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
                tile.colliderType = Tile.ColliderType.None;
                if (existing == null) { AssetDatabase.CreateAsset(tile, tilePath); }
                else { EditorUtility.SetDirty(tile); }
                return tile;
            }
            finally
            {
                Object.DestroyImmediate(source);
                if (output != null) { Object.DestroyImmediate(output); }
            }
        }

        /// <summary>Repairs existing demo tiles without replacing their asset identities.</summary>
        [MenuItem("Riftstorm/2D/Repair Legacy Ground Tiles")]
        private static void RepairGroundTiles()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            Create("Grass", "Assets/Art/tiles/ground_grassland_01.png", true, false);
            Create("Grass Variation", "Assets/Art/tiles/ground_grassland_02.png", true, false);
            Create("Path", "Assets/Art/tiles/dirt_cell_tile.png", true, false);
            Create("Sand", "Assets/Art/tiles/sand_cell_tile.png", true, false);
            Create("Water Boundary", "Assets/Art/tiles/water_cell_tile.png", true, true);
            AssetDatabase.SaveAssets();
            IsometricMapPreview.Capture();
        }

        /// <summary>Imports a ground diamond or a raised obstacle with a grid-based collider.</summary>
        internal static Tile Create(string name, string sourcePath, bool ground, bool solid)
        {
            string tilePath = Folder + "/" + name + ".asset";
            Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            Directory.CreateDirectory(Folder);
            Texture2D source = new(2, 2, TextureFormat.RGBA32, false);
            Texture2D output = null;
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(sourcePath)))
                {
                    throw new System.InvalidOperationException("Cannot decode tile: " + sourcePath);
                }
                int width = ground ? 128 : 64;
                int height = ground ? 64 : Mathf.RoundToInt(source.height * (64f / source.width));
                output = new(width, height, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[width * height];
                for (int row = 0; row < height; row++)
                {
                    for (int column = 0; column < width; column++)
                    {
                        float horizontal = (column + 0.5f) / width;
                        float vertical = (row + 0.5f) / height;
                        Color color = source.GetPixelBilinear(horizontal, vertical);
                        if (ground && Mathf.Abs(horizontal * 2f - 1f) + Mathf.Abs(vertical * 2f - 1f) > 1f + 2f / height)
                        {
                            color.a = 0f;
                        }
                        pixels[row * width + column] = color;
                    }
                }
                output.SetPixels(pixels);
                output.Apply();
                string imagePath = Folder + "/" + name + ".png";
                File.WriteAllBytes(imagePath, output.EncodeToPNG());
                AssetDatabase.ImportAsset(imagePath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = width;
                TextureImporterSettings settings = new();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spritePivot = new Vector2(0.5f, ground ? 0.5f : 16f / height);
                importer.SetTextureSettings(settings);
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                Tile tile = existing != null ? existing : ScriptableObject.CreateInstance<Tile>();
                tile.name = name;
                tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
                tile.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
                if (existing == null) { AssetDatabase.CreateAsset(tile, tilePath); }
                else { EditorUtility.SetDirty(tile); }
                return tile;
            }
            finally
            {
                Object.DestroyImmediate(source);
                if (output != null) { Object.DestroyImmediate(output); }
            }
        }
    }
}