using System;
using System.Collections.Generic;
using System.IO;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>Imports directional artwork families and places detailed scenery with small foot collisions.</summary>
    internal static class IsometricEnvironmentArt
    {
        /// <summary>Imports the configured two/four/eight-view assets without rotating their baked artwork.</summary>
        internal static Dictionary<string, Tile[]> Import(IsometricOpenWorldBuilder.Definition definition)
        {
            Dictionary<string, Tile[]> families = new();
            if (definition.AssetFamilies == null) { return families; }
            foreach (KeyValuePair<string, Family> entry in definition.AssetFamilies)
            {
                string folder = "Assets/Art/tiles/" + entry.Value.Folder;
                string[] files = Directory.GetFiles(folder, entry.Value.Pattern);
                Array.Sort(files, StringComparer.Ordinal);
                int count = Mathf.Min(8, files.Length);
                if (count == 0) { throw new InvalidDataException("No images in configured family: " + entry.Key); }
                Tile[] tiles = new Tile[count];
                for (int index = 0; index < count; index++)
                {
                    tiles[index] = IsometricTileImporter.CreateProp(entry.Key + " View " + index, files[index], entry.Value.WorldWidth);
                }
                families.Add(entry.Key, tiles);
            }
            return families;
        }

        /// <summary>Places varied woods and settlement objects while protecting main roads and clear spawns.</summary>
        internal static void Decorate(IsometricOpenWorldBuilder.Definition definition, Tilemap world,
            Tilemap solids, Tilemap buildings, Tilemap details, Dictionary<string, Tile[]> families, Tile footprint)
        {
            string[] trees = { "Oak", "Birch", "Pine" };
            for (int horizontal = -definition.Width / 2 + 8; horizontal < definition.Width / 2 - 8; horizontal += 5)
            {
                for (int vertical = -definition.Height / 2 + 8; vertical < definition.Height / 2 - 8; vertical += 5)
                {
                    int offset = Mathf.Abs(horizontal * 13 + vertical * 7 + definition.Seed);
                    Vector3Int cell = new(horizontal + offset % 3, vertical + offset / 3 % 3, 0);
                    if (Mathf.Abs(cell.x) < 26 && Mathf.Abs(cell.y) < 25 || Mathf.Abs(cell.x) <= 5
                        || Mathf.Abs(cell.y) <= 5 || Mathf.Abs(cell.y + 38) <= 5) { continue; }
                    if (!Clear(solids, cell, 1)) { continue; }
                    float density = Mathf.PerlinNoise((horizontal + definition.Seed) * 0.045f, (vertical + definition.Seed) * 0.045f);
                    if (density > 0.43f)
                    {
                        Tile[] variants = families[trees[offset % trees.Length]];
                        buildings.SetTile(cell, variants[offset % variants.Length]);
                        solids.SetTile(cell, footprint);
                        Vector3Int bush = cell + new Vector3Int(2, -1, 0);
                        if (Clear(solids, bush, 0)) { details.SetTile(bush, families["Bush"][offset % families["Bush"].Length]); }
                    }
                    else if (density < 0.25f) { buildings.SetTile(cell, families["Stump"][offset % families["Stump"].Length]); }
                }
            }
            Place(buildings, solids, families["Village Well"][0], new Vector3Int(4, 4, 0), footprint);
            Place(buildings, solids, families["Cart"][0], new Vector3Int(-11, 5, 0), footprint);
            Place(buildings, solids, families["Firewood"][0], new Vector3Int(-7, 8, 0), footprint);
            Place(buildings, solids, families["Canvas Tent"][0], new Vector3Int(-30, 16, 0), footprint);
            Place(buildings, solids, families["Campfire Art"][0], new Vector3Int(-28, 12, 0), footprint);
            buildings.SetTile(new Vector3Int(0, 3, 0), families["Campfire Art"][0]);
            foreach (int row in new[] { 0, -38 })
            {
                int river = definition.RiverX + Mathf.RoundToInt(Mathf.Sin(row * 0.075f) * 4f);
                for (int horizontal = river - 3; horizontal <= river + 3; horizontal += 3)
                {
                    Tile[] bridge = families["Wooden Bridge"];
                    details.SetTile(new Vector3Int(horizontal, row, 0), bridge[0]);
                }
            }
            AddPalette(families);
        }

        /// <summary>Checks only solid foot cells, not the artwork canopy.</summary>
        private static bool Clear(Tilemap solids, Vector3Int cell, int radius)
        {
            for (int horizontal = -radius; horizontal <= radius; horizontal++)
            {
                for (int vertical = -radius; vertical <= radius; vertical++)
                {
                    if (solids.HasTile(cell + new Vector3Int(horizontal, vertical, 0))) { return false; }
                }
            }
            return true;
        }

        /// <summary>Places a solid prop with one collision cell rather than its full visual rectangle.</summary>
        private static void Place(Tilemap buildings, Tilemap solids, Tile tile, Vector3Int cell, Tile footprint)
        {
            buildings.SetTile(cell, tile);
            solids.SetTile(cell, footprint);
        }

        /// <summary>Adds all imported artwork directions as individually paintable palette entries.</summary>
        private static void AddPalette(Dictionary<string, Tile[]> families)
        {
            string path = IsometricTileImporter.Folder + "/Riftstorm Isometric.prefab";
            GameObject palette = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Tilemap map = palette.GetComponentInChildren<Tilemap>();
                int row = 0;
                foreach (Tile[] tiles in families.Values)
                {
                    for (int index = 0; index < tiles.Length; index++) { map.SetTile(new Vector3Int(index * 4, -5 - row * 5, 0), tiles[index]); }
                    row++;
                }
                PrefabUtility.SaveAsPrefabAsset(palette, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(palette); }
        }

        /// <summary>JSON family selection: all view files retain their original baked orientation.</summary>
        internal sealed class Family
        {
            /// <summary>Directory relative to Art/tiles.</summary>
            public string Folder { get; set; }
            /// <summary>Filename pattern for the compatible views.</summary>
            public string Pattern { get; set; }
            /// <summary>Target visible width in world units.</summary>
            public float WorldWidth { get; set; }
        }
    }
}