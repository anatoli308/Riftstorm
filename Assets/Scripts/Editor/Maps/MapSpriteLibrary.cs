using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Turns map images into Unity sprites and Tile assets. A sprite keeps the original pixels at
    /// 64 pixels per unit and uses its hotspot as pivot, so a tile on a cell centre lands where
    /// the map format draws it. Images stay in <c>Assets/Art/tiles</c>; the Tile assets mirror
    /// that folder structure below <c>Assets/Prefabs/Tiles</c>.
    /// </summary>
    internal sealed class MapSpriteLibrary
    {
        /// <summary>Folder searched for map images by file name.</summary>
        internal const string ArtFolder = "Assets/Art/tiles";

        /// <summary>Folder of the generated Tile assets and the tilemap material.</summary>
        internal const string TilesFolder = "Assets/Prefabs/Tiles";

        private readonly Dictionary<string, string> m_ImagePaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int[]> m_Hotspots = MapSources.LoadHotspots();
        private readonly Dictionary<string, Tile> m_Tiles = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Indexes the project's map images.</summary>
        internal MapSpriteLibrary()
        {
            IEnumerable<string> files = Directory.EnumerateFiles(ArtFolder, "*.png", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .OrderBy(path => path, StringComparer.Ordinal);
            foreach (string path in files) { m_ImagePaths.TryAdd(Path.GetFileName(path), path); }
        }

        /// <summary>Images whose import settings changed since this library was created.</summary>
        internal int ReimportedCount { get; private set; }

        /// <summary>Returns the tile for an image, or <c>null</c> for names that are not sprites.</summary>
        internal Tile GetTile(string textureName)
        {
            return m_Tiles.TryGetValue(textureName, out Tile tile) ? tile : null;
        }

        /// <summary>
        /// Applies the sprite import settings and creates the Tile assets of the given images.
        /// Names that are not PNG files, such as particle systems placed on cells, are ignored.
        /// </summary>
        /// <exception cref="FileNotFoundException">An image is not in the project.</exception>
        internal void Prepare(IEnumerable<string> textureNames)
        {
            List<string> names = textureNames
                .Where(name => name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !m_Tiles.ContainsKey(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            List<string> missing = names.Where(name => !m_ImagePaths.ContainsKey(name)).ToList();
            if (missing.Count > 0)
            {
                throw new FileNotFoundException(
                    $"{missing.Count} map images are not below {ArtFolder}, for example: {string.Join(", ", missing.Take(5))}");
            }
            try
            {
                ConfigureSprites(names);
                CreateTiles(names);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void ConfigureSprites(List<string> names)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int index = 0; index < names.Count; index++)
                {
                    if (index % 100 == 0)
                    {
                        EditorUtility.DisplayProgressBar("Map sprites", "Import settings", (float)index / names.Count);
                    }
                    string path = m_ImagePaths[names[index]];
                    TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    if (importer == null) { throw new InvalidOperationException("No texture importer for " + path); }
                    if (ApplySpriteSettings(importer, names[index]))
                    {
                        importer.SaveAndReimport();
                        ReimportedCount++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        /// <summary>Applies the sprite settings and reports whether anything changed.</summary>
        private bool ApplySpriteSettings(TextureImporter importer, string name)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            Vector2 pivot = ResolvePivot(name, width, height);
            TextureImporterSettings settings = new();
            importer.ReadTextureSettings(settings);
            bool unchanged = importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, CellMapSpace.PixelsPerUnit)
                && !importer.mipmapEnabled
                && importer.npotScale == TextureImporterNPOTScale.None
                && importer.alphaIsTransparency
                && importer.filterMode == FilterMode.Bilinear
                && importer.wrapMode == TextureWrapMode.Clamp
                && importer.textureCompression == TextureImporterCompression.Uncompressed
                && settings.spriteAlignment == (int)SpriteAlignment.Custom
                && settings.spriteMeshType == SpriteMeshType.FullRect
                && (settings.spritePivot - pivot).sqrMagnitude < 1e-10f;
            if (unchanged) { return false; }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = CellMapSpace.PixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            // Block compression needs sizes divisible by four, which most of these images are not.
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // A tight mesh can clip the faint edges of soft ground images and shadows.
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePivot = pivot;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            return true;
        }

        /// <summary>Sprite pivot for the image's hotspot; images without one use the format's default.</summary>
        private Vector2 ResolvePivot(string name, int width, int height)
        {
            int x = width / 2;
            int y = (int)(height / 1.25f);
            if (m_Hotspots.TryGetValue(name, out int[] hotspot))
            {
                x = hotspot[0];
                y = hotspot[1];
            }
            return new Vector2((float)x / width, 1f - (float)y / height);
        }

        private void CreateTiles(List<string> names)
        {
            foreach (string folder in names.Select(TileFolder).Distinct()) { Directory.CreateDirectory(folder); }
            AssetDatabase.Refresh();
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int index = 0; index < names.Count; index++)
                {
                    if (index % 100 == 0)
                    {
                        EditorUtility.DisplayProgressBar("Map sprites", "Tile assets", (float)index / names.Count);
                    }
                    m_Tiles[names[index]] = CreateTile(names[index]);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Tile folder of an image: its folder below the art folder, mirrored below the tiles folder.</summary>
        private string TileFolder(string name)
        {
            string imageFolder = Path.GetDirectoryName(m_ImagePaths[name]).Replace('\\', '/');
            return TilesFolder + imageFolder.Substring(ArtFolder.Length);
        }

        private Tile CreateTile(string name)
        {
            string imagePath = m_ImagePaths[name];
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
            if (sprite == null) { throw new InvalidOperationException("Image did not import as a sprite: " + imagePath); }
            string tilePath = TileFolder(name) + "/" + Path.GetFileNameWithoutExtension(name) + ".asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            bool isNew = tile == null;
            if (isNew) { tile = ScriptableObject.CreateInstance<Tile>(); }
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            // Cells scale and mirror their sprite through the tile transform.
            tile.flags = TileFlags.None;
            if (isNew) { AssetDatabase.CreateAsset(tile, tilePath); }
            else { EditorUtility.SetDirty(tile); }
            return tile;
        }
    }
}
