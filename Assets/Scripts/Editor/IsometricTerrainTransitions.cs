using System.IO;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Precomputes soft terrain edge masks while retaining the continuous world texture phase.</summary>
    internal static class IsometricTerrainTransitions
    {
        private const int Width = 64;
        private const int Height = 32;
        private const int PitchX = Width + 4;
        private const int PitchY = Height + 4;

        /// <summary>Checks that exposed boundaries fade while neighbouring interior texels remain covered.</summary>
        [MenuItem("Riftstorm/2D/Validate Terrain Transitions")]
        public static void Validate()
        {
            string[] guids = AssetDatabase.FindAssets("t:SoftTerrainTile", new[] { IsometricTileImporter.Folder });
            if (guids.Length < 4) { throw new System.InvalidOperationException("Soft terrain assets are missing."); }
            foreach (string guid in guids)
            {
                SoftTerrainTile tile = AssetDatabase.LoadAssetAtPath<SoftTerrainTile>(AssetDatabase.GUIDToAssetPath(guid));
                SerializedObject serialized = new(tile);
                SerializedProperty phases = serialized.FindProperty("m_Phases");
                Sprite interior = (Sprite)phases.GetArrayElementAtIndex(15).objectReferenceValue;
                Sprite boundary = (Sprite)phases.GetArrayElementAtIndex(13).objectReferenceValue;
                Texture2D texture = new(2, 2);
                try
                {
                    texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(interior.texture)));
                    float covered = texture.GetPixel((int)interior.rect.x + 46, (int)interior.rect.y + 23).a;
                    float faded = texture.GetPixel((int)boundary.rect.x + 46, (int)boundary.rect.y + 23).a;
                    if (covered < 0.99f || faded > 0.2f)
                    {
                        throw new System.InvalidOperationException("Terrain boundary is not smoothly fading: " + tile.name);
                    }
                }
                finally { Object.DestroyImmediate(texture); }
            }
            Debug.Log("[TerrainTransitions] PASS: all four terrain atlases have opaque interiors and faded exposed edges.");
        }

        /// <summary>Adds soft terrain tiles as directly paintable entries in the shared palette.</summary>
        [MenuItem("Riftstorm/2D/Update Soft Terrain Palette")]
        public static void UpdatePalette()
        {
            string path = IsometricTileImporter.Folder + "/Riftstorm Isometric.prefab";
            GameObject palette = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Tilemap map = palette.GetComponentInChildren<Tilemap>();
                string[] guids = AssetDatabase.FindAssets("t:SoftTerrainTile", new[] { IsometricTileImporter.Folder });
                System.Array.Sort(guids, System.StringComparer.Ordinal);
                for (int index = 0; index < guids.Length; index++)
                {
                    SoftTerrainTile tile = AssetDatabase.LoadAssetAtPath<SoftTerrainTile>(AssetDatabase.GUIDToAssetPath(guids[index]));
                    map.SetTile(new Vector3Int(index * 4, -90, 0), tile);
                }
                PrefabUtility.SaveAsPrefabAsset(palette, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(palette); }
        }

        /// <summary>Creates a paintable overlay with 16 neighbour masks per terrain phase.</summary>
        internal static SoftTerrainTile Create(ContinuousTerrainTile source)
        {
            string path = IsometricTileImporter.Folder + "/" + source.name + " Soft.asset";
            SoftTerrainTile existing = AssetDatabase.LoadAssetAtPath<SoftTerrainTile>(path);
            if (existing != null) { return existing; }
            Texture2D texture = new(2, 2);
            Texture2D atlas = new(PitchX * 32, PitchY * 32, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(source.sprite.texture)));
                Color[] pixels = new Color[atlas.width * atlas.height];
                for (int phase = 0; phase < 64; phase++)
                {
                    TileData data = new();
                    source.GetTileData(new Vector3Int(phase % 8, phase / 8, 0), null, ref data);
                    Rect sourceRect = data.sprite.rect;
                    for (int mask = 0; mask < 16; mask++)
                    {
                        int index = phase * 16 + mask;
                        for (int row = 0; row < Height; row++)
                        {
                            for (int column = 0; column < Width; column++)
                            {
                                float horizontal = (column + 0.5f) / Width;
                                float vertical = (row + 0.5f) / Height;
                                float localX = horizontal - 0.5f;
                                float localY = (vertical - 0.5f) * 0.5f;
                                float cellX = localX + localY * 2f;
                                float cellY = -localX + localY * 2f;
                                float alpha = Mathf.Abs(cellX) <= 0.52f && Mathf.Abs(cellY) <= 0.52f ? 1f : 0f;
                                if ((mask & 1) == 0) { alpha *= Mathf.SmoothStep(0f, 1f, (cellX + 0.5f) / 0.33f); }
                                if ((mask & 2) == 0) { alpha *= Mathf.SmoothStep(0f, 1f, (0.5f - cellX) / 0.33f); }
                                if ((mask & 4) == 0) { alpha *= Mathf.SmoothStep(0f, 1f, (cellY + 0.5f) / 0.33f); }
                                if ((mask & 8) == 0) { alpha *= Mathf.SmoothStep(0f, 1f, (0.5f - cellY) / 0.33f); }
                                Color color = texture.GetPixel((int)sourceRect.x + column * 2, (int)sourceRect.y + row * 2);
                                color.a = alpha;
                                int targetX = index % 32 * PitchX + 2 + column;
                                int targetY = index / 32 * PitchY + 2 + row;
                                pixels[targetY * atlas.width + targetX] = color;
                            }
                        }
                    }
                }
                atlas.SetPixels(pixels);
                atlas.Apply();
                string imagePath = IsometricTileImporter.Folder + "/" + source.name + " Soft.png";
                File.WriteAllBytes(imagePath, atlas.EncodeToPNG());
                AssetDatabase.ImportAsset(imagePath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 4096;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(imagePath);
                Sprite[] phases = new Sprite[1024];
                SoftTerrainTile tile = ScriptableObject.CreateInstance<SoftTerrainTile>();
                tile.name = source.name + " Soft";
                AssetDatabase.CreateAsset(tile, path);
                for (int index = 0; index < phases.Length; index++)
                {
                    Sprite sprite = Sprite.Create(imported, new Rect(index % 32 * PitchX + 2, index / 32 * PitchY + 2, Width, Height), new Vector2(0.5f, 0.5f), Width, 0, SpriteMeshType.FullRect);
                    sprite.name = source.name + " " + index;
                    AssetDatabase.AddObjectToAsset(sprite, path);
                    phases[index] = sprite;
                }
                tile.Configure(phases);
                EditorUtility.SetDirty(tile);
                return tile;
            }
            finally
            {
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(atlas);
            }
        }

        /// <summary>Moves non-meadow terrain to blended overlays while preserving solid-cell ownership.</summary>
        internal static void Apply(Tilemap world, Tilemap overlays, Tilemap waterEdges)
        {
            ContinuousTerrainTile meadow = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(IsometricTileImporter.Folder + "/Meadow Terrain.asset");
            System.Collections.Generic.Dictionary<ContinuousTerrainTile, SoftTerrainTile> blends = new();
            ContinuousTerrainTile shore = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(IsometricTileImporter.Folder + "/Shore Terrain.asset");
            ContinuousTerrainTile water = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(IsometricTileImporter.Folder + "/Water Terrain.asset");
            foreach (string name in new[] { "Track", "Paving", "Shore", "Water" })
            {
                ContinuousTerrainTile terrain = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(IsometricTileImporter.Folder + "/" + name + " Terrain.asset");
                blends.Add(terrain, Create(terrain));
            }
            foreach (Vector3Int cell in world.cellBounds.allPositionsWithin)
            {
                ContinuousTerrainTile terrain = world.GetTile<ContinuousTerrainTile>(cell);
                if (terrain == null || terrain == meadow) { continue; }
                world.SetTile(cell, meadow);
                if (terrain == water)
                {
                    overlays.SetTile(cell, blends[shore]);
                    waterEdges.SetTile(cell, blends[water]);
                }
                else { overlays.SetTile(cell, blends[terrain]); }
            }
            overlays.RefreshAllTiles();
            waterEdges.RefreshAllTiles();
            UpdatePalette();
        }
    }
}