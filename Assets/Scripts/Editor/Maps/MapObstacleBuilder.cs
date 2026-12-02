using System.Collections.Generic;
using Riftstorm.Game.Movement;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Builds the movement blocking of a cell map from its cell flags: one invisible grid collider
    /// shape per unwalkable cell, plus a blocked ring around the map.
    /// </summary>
    internal static class MapObstacleBuilder
    {
        /// <summary>Parent object of the obstacle tilemaps.</summary>
        internal const string RootName = "Obstacles";

        private const string FootprintTilePath = MapSpriteLibrary.TilesFolder + "/Solid Footprint.asset";

        /// <summary>
        /// Edge length in cells of one obstacle collider. Queries against a single collider, such as
        /// its closest point, visit every shape; one collider for a large map costs milliseconds each.
        /// </summary>
        private const int RegionCells = 16;

        /// <summary>Creates the obstacle tilemaps below the grid.</summary>
        internal static void Build(Grid grid, CellMapFile map)
        {
            Dictionary<Vector2Int, List<Vector3Int>> regions = new();
            foreach (CellMapFile.Cell cell in map.Cells)
            {
                if (cell.IsUnwalkable) { AddCell(regions, map.Size, cell.X, cell.Y); }
            }
            // Positions outside the map are invalid; a ring of blocked cells keeps units inside.
            for (int index = -1; index <= map.Size; index++)
            {
                AddCell(regions, map.Size, index, -1);
                AddCell(regions, map.Size, index, map.Size);
                AddCell(regions, map.Size, -1, index);
                AddCell(regions, map.Size, map.Size, index);
            }

            Tile footprint = GetFootprintTile();
            Transform root = new GameObject(RootName) { layer = WorldCollision2D.ObstacleLayer }.transform;
            root.SetParent(grid.transform, false);
            foreach (KeyValuePair<Vector2Int, List<Vector3Int>> region in regions)
            {
                BuildRegion(root, $"{RootName} {region.Key.x}-{region.Key.y}", region.Value, footprint);
            }
        }

        private static void AddCell(Dictionary<Vector2Int, List<Vector3Int>> regions, int mapSize, int x, int y)
        {
            Vector2Int region = new(Mathf.FloorToInt((float)x / RegionCells), Mathf.FloorToInt((float)y / RegionCells));
            if (!regions.TryGetValue(region, out List<Vector3Int> cells))
            {
                cells = new List<Vector3Int>();
                regions.Add(region, cells);
            }
            cells.Add(CellMapSpace.ToGridCell(mapSize, x, y));
        }

        /// <summary>
        /// One collider shape per blocked cell. A composite collider drops cells that touch others
        /// only at a corner, which is how most trees stand.
        /// </summary>
        private static void BuildRegion(Transform root, string name, List<Vector3Int> cells, Tile footprint)
        {
            GameObject owner = new(name, typeof(Tilemap)) { layer = WorldCollision2D.ObstacleLayer };
            owner.transform.SetParent(root, false);
            Tilemap tilemap = owner.GetComponent<Tilemap>();
            // On a Z-as-Y grid the cell collider sits half a Z cell below the tile anchor.
            tilemap.tileAnchor = new Vector3(0.5f, 0.5f, 0.5f);
            TileBase[] tiles = new TileBase[cells.Count];
            for (int index = 0; index < tiles.Length; index++) { tiles[index] = footprint; }
            tilemap.SetTiles(cells.ToArray(), tiles);
            tilemap.CompressBounds();

            owner.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            owner.AddComponent<TilemapCollider2D>();
        }

        private static Tile GetFootprintTile()
        {
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(FootprintTilePath);
            if (tile != null) { return tile; }
            System.IO.Directory.CreateDirectory(MapSpriteLibrary.TilesFolder);
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, FootprintTilePath);
            return tile;
        }
    }
}
