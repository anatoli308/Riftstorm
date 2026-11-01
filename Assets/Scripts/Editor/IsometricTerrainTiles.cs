using System.IO;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Builds reusable terrain atlases sampled continuously across isometric cell boundaries.</summary>
    internal static class IsometricTerrainTiles
    {
        private const int Cycle = ContinuousTerrainTile.Cycle;
        private const int Width = 128;
        private const int Height = 64;
        private const int Padding = 2;

        /// <summary>Creates one atlas and one asset collection instead of a separate texture per map cell.</summary>
        internal static ContinuousTerrainTile Create(string name, string sourcePath)
        {
            string assetPath = IsometricTileImporter.Folder + "/" + name + " Terrain.asset";
            string imagePath = IsometricTileImporter.Folder + "/" + name + " Terrain.png";
            string sourceVersion = sourcePath + "|" + File.GetLastWriteTimeUtc(sourcePath).Ticks;
            ContinuousTerrainTile existing = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(assetPath);
            AssetImporter cachedImporter = AssetImporter.GetAtPath(imagePath);
            if (existing != null && cachedImporter != null && cachedImporter.userData == sourceVersion) { return existing; }
            Texture2D source = new(2, 2, TextureFormat.RGBA32, false);
            Texture2D atlas = new(Cycle * (Width + Padding * 2), Cycle * (Height + Padding * 2), TextureFormat.RGBA32, false);
            try
            {
                source.LoadImage(File.ReadAllBytes(sourcePath));
                Color[] pixels = new Color[atlas.width * atlas.height];
                for (int cellY = 0; cellY < Cycle; cellY++)
                {
                    for (int cellX = 0; cellX < Cycle; cellX++)
                    {
                        for (int row = 0; row < Height; row++)
                        {
                            for (int column = 0; column < Width; column++)
                            {
                                float horizontal = (column + 0.5f) / Width;
                                float vertical = (row + 0.5f) / Height;
                                float worldX = (cellX - cellY) * 0.5f + horizontal - 0.5f;
                                float worldY = (cellX + cellY + 1) * 0.25f + (vertical - 0.5f) * 0.5f;
                                Color color = source.GetPixelBilinear(
                                    0.3f + Mathf.PingPong(worldX * 0.5f + 0.5f, 1f) * 0.4f,
                                    0.3f + Mathf.PingPong(worldY + 0.5f, 1f) * 0.4f);
                                if (color.r + color.g + color.b < 0.01f
                                    || color.a < 0.001f && color.r > 0.9f && color.g > 0.9f && color.b < 0.1f)
                                {
                                    throw new InvalidDataException("Continuous terrain needs opaque texture content, not a padded prop canvas: " + sourcePath);
                                }
                                color.a = Mathf.Abs(horizontal * 2f - 1f) + Mathf.Abs(vertical * 2f - 1f) <= 1f + 2f / Height ? 1f : 0f;
                                int targetX = cellX * (Width + Padding * 2) + Padding + column;
                                int targetY = cellY * (Height + Padding * 2) + Padding + row;
                                pixels[targetY * atlas.width + targetX] = color;
                            }
                        }
                    }
                }
                atlas.SetPixels(pixels);
                atlas.Apply();
                File.WriteAllBytes(imagePath, atlas.EncodeToPNG());
                AssetDatabase.ImportAsset(imagePath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.userData = sourceVersion;
                importer.SaveAndReimport();
                if (existing != null) { return existing; }
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(imagePath);
                Sprite[] phases = new Sprite[Cycle * Cycle];
                ContinuousTerrainTile tile = ScriptableObject.CreateInstance<ContinuousTerrainTile>();
                tile.name = name;
                AssetDatabase.CreateAsset(tile, assetPath);
                for (int cellY = 0; cellY < Cycle; cellY++)
                {
                    for (int cellX = 0; cellX < Cycle; cellX++)
                    {
                        int index = cellY * Cycle + cellX;
                        Rect rect = new(cellX * (Width + Padding * 2) + Padding, cellY * (Height + Padding * 2) + Padding, Width, Height);
                        Sprite sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), Width, 0, SpriteMeshType.FullRect);
                        sprite.name = name + " " + index;
                        AssetDatabase.AddObjectToAsset(sprite, assetPath);
                        phases[index] = sprite;
                    }
                }
                tile.Configure(phases);
                EditorUtility.SetDirty(tile);
                AssetDatabase.SaveAssets();
                return tile;
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(atlas);
            }
        }

        /// <summary>Checks matching opaque texels on both sides of a real isometric tile boundary.</summary>
        internal static void ValidateEdges(ContinuousTerrainTile tile)
        {
            TileData first = new();
            TileData neighbour = new();
            tile.GetTileData(Vector3Int.zero, null, ref first);
            tile.GetTileData(Vector3Int.right, null, ref neighbour);
            Texture2D image = new(2, 2);
            try
            {
                image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(first.sprite.texture)));
                Color firstPixel = image.GetPixel((int)first.sprite.rect.x + 96, (int)first.sprite.rect.y + 48);
                Color nextPixel = image.GetPixel((int)neighbour.sprite.rect.x + 32, (int)neighbour.sprite.rect.y + 16);
                Vector3 difference = new(firstPixel.r - nextPixel.r, firstPixel.g - nextPixel.g, firstPixel.b - nextPixel.b);
                if (firstPixel.a < 0.99f || nextPixel.a < 0.99f || difference.sqrMagnitude > 0.0001f)
                {
                    throw new InvalidDataException("Terrain edge is transparent or discontinuous: " + tile.name);
                }
            }
            finally { Object.DestroyImmediate(image); }
        }

    }
}