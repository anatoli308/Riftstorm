using System.Collections.Generic;
using Riftstorm.Game.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Paints a cell map onto a grid the way the map format draws it: soft ground blocks first,
    /// then the three cell layers. The first two cell layers always lie below units, the third is
    /// sorted against them.
    /// </summary>
    internal static class MapLayerPainter
    {
        private const string GroundName = "World";
        private const int GroundOrder = -1000;

        /// <summary>
        /// Edge length in cells of one tilemap of a cell layer. The renderer prepares every tile of a
        /// visible tilemap each frame, so small regions keep that work close to what is on screen.
        /// </summary>
        private const int RegionCells = 20;

        /// <summary>Cell layer names with their sorting orders.</summary>
        private static readonly (string Name, int Order)[] s_CellLayers =
        {
            ("Layer 1", -900),
            ("Layer 2", -800),
            ("Layer 3", 0),
        };

        /// <summary>Creates the ground tilemap and the three cell layers below the grid.</summary>
        internal static void Build(Grid grid, CellMapFile map, MapSpriteLibrary library, Material material)
        {
            if (map.Terrains.Count > 0) { PaintGround(grid, map, library, material); }
            for (int layer = 0; layer < CellMapFile.LayerCount; layer++)
            {
                PaintCellLayer(grid, s_CellLayers[layer].Name, material, s_CellLayers[layer].Order, map, library, layer);
            }
        }

        private static void PaintGround(Grid grid, CellMapFile map, MapSpriteLibrary library, Material material)
        {
            Tilemap ground = CreateTilemap(grid.transform, GroundName, material, GroundOrder, TilemapRenderer.Mode.Chunk);
            // Overlapping soft blocks blend in block order.
            ground.GetComponent<TilemapRenderer>().sortOrder = TilemapRenderer.SortOrder.TopRight;
            List<Vector3Int> positions = new(map.Terrains.Count);
            List<TileBase> tiles = new(map.Terrains.Count);
            foreach (KeyValuePair<int, string> terrain in map.Terrains)
            {
                Tile tile = library.GetTile(terrain.Value);
                if (tile == null) { continue; }
                Vector2Int anchor = CellMapSpace.TerrainAnchorCell(map.Size, terrain.Key);
                positions.Add(CellMapSpace.ToGridCell(map.Size, anchor.x, anchor.y));
                tiles.Add(tile);
            }
            ground.SetTiles(positions.ToArray(), tiles.ToArray());
        }

        private static void PaintCellLayer(Grid grid, string name, Material material, int order, CellMapFile map,
            MapSpriteLibrary library, int layer)
        {
            Dictionary<Vector2Int, List<TileChangeData>> regions = new();
            foreach (CellMapFile.Cell cell in map.Cells)
            {
                CellMapFile.Layer entry = cell.Layers[layer];
                Tile tile = entry.Texture != null ? library.GetTile(entry.Texture) : null;
                if (tile == null) { continue; }
                Vector2Int region = new(cell.X / RegionCells, cell.Y / RegionCells);
                if (!regions.TryGetValue(region, out List<TileChangeData> changes))
                {
                    changes = new List<TileChangeData>();
                    regions.Add(region, changes);
                }
                changes.Add(new TileChangeData(
                    CellMapSpace.ToGridCell(map.Size, cell.X, cell.Y), tile, Color.white, ScaleMatrix(entry.Scale)));
            }
            if (regions.Count == 0) { return; }

            Transform parent = new GameObject(name).transform;
            parent.SetParent(grid.transform, false);
            foreach (KeyValuePair<Vector2Int, List<TileChangeData>> region in regions)
            {
                // Each tile sorts by its cell so tall sprites overlap in screen order.
                Tilemap tilemap = CreateTilemap(parent, $"{name} {region.Key.x}-{region.Key.y}", material, order,
                    TilemapRenderer.Mode.Individual);
                tilemap.SetTiles(region.Value.ToArray(), true);
                tilemap.CompressBounds();
                FitCullingBounds(tilemap);
            }
        }

        /// <summary>
        /// Widens the renderer bounds by how far the sprites reach beyond their cells. Unity culls a
        /// tilemap by its cell bounds, which would drop a tall tree whose cell lies just off screen.
        /// </summary>
        private static void FitCullingBounds(Tilemap tilemap)
        {
            Bounds cells = tilemap.localBounds;
            Vector2 overhang = Vector2.zero;
            foreach (Vector3Int position in tilemap.cellBounds.allPositionsWithin)
            {
                Sprite sprite = tilemap.GetSprite(position);
                if (sprite == null) { continue; }
                Vector3 scale = tilemap.GetTransformMatrix(position).lossyScale;
                Vector3 anchor = tilemap.CellToLocalInterpolated(new Vector3(position.x + 0.5f, position.y + 0.5f, 0f));
                // A mirrored tile swaps the left and right extent, so take the larger one for both sides.
                float halfWidth = Mathf.Max(Mathf.Abs(sprite.bounds.min.x), Mathf.Abs(sprite.bounds.max.x)) * Mathf.Abs(scale.x);
                float top = anchor.y + sprite.bounds.max.y * Mathf.Abs(scale.y);
                float bottom = anchor.y + sprite.bounds.min.y * Mathf.Abs(scale.y);
                overhang.x = Mathf.Max(overhang.x, anchor.x + halfWidth - cells.max.x, cells.min.x - (anchor.x - halfWidth));
                overhang.y = Mathf.Max(overhang.y, top - cells.max.y, cells.min.y - bottom);
            }
            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            renderer.detectChunkCullingBounds = TilemapRenderer.DetectChunkCullingBounds.Manual;
            renderer.chunkCullingBounds = overhang;
        }

        /// <summary>Tile transform for a cell layer scale: 0 keeps the size, a negative value mirrors.</summary>
        internal static Matrix4x4 ScaleMatrix(float scale)
        {
            float size = Mathf.Approximately(scale, 0f) ? 1f : Mathf.Abs(scale);
            return Matrix4x4.Scale(new Vector3(scale < 0f ? -size : size, size, 1f));
        }

        private static Tilemap CreateTilemap(Transform parent, string name, Material material, int order,
            TilemapRenderer.Mode mode)
        {
            GameObject owner = new(name, typeof(Tilemap), typeof(TilemapRenderer));
            owner.transform.SetParent(parent, false);
            TilemapRenderer renderer = owner.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.mode = mode;
            return owner.GetComponent<Tilemap>();
        }
    }
}
