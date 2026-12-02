using UnityEngine;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Converts map cell coordinates to the isometric Unity grid. The map format draws a cell as a
    /// 64x32 pixel diamond with screen x = (x - y) * 32 and screen y = (x + y) * 16, y pointing down.
    /// At 64 pixels per unit that is the Riftstorm grid cell (1 x 0.5) with both cell axes reversed.
    /// </summary>
    public static class CellMapSpace
    {
        /// <summary>Pixels per world unit of the original artwork.</summary>
        public const float PixelsPerUnit = 64f;

        /// <summary>
        /// Spacing of the ground blocks in cells. Derived from the shipped maps: every map has
        /// floor(size / 13) blocks per row, and block n is centred on cell 13 * n.
        /// </summary>
        public const int TerrainBlockCells = 13;

        /// <summary>World units covered by one map cell along the screen's horizontal.</summary>
        public const float WorldUnitsPerCellHorizontal = 0.70710678f;

        /// <summary>World units covered by one map cell along the screen's vertical.</summary>
        public const float WorldUnitsPerCellVertical = 0.35355339f;

        /// <summary>Unity grid cell of a map cell.</summary>
        public static Vector3Int ToGridCell(int mapSize, int x, int y)
        {
            return new Vector3Int(mapSize - 1 - y, mapSize - 1 - x, 0);
        }

        /// <summary>
        /// Position of a map position relative to the grid origin. Cell (x, y) spans
        /// [x, x + 1) and [y, y + 1); a tile on <see cref="ToGridCell"/> is drawn at (x + 0.5, y + 0.5).
        /// </summary>
        public static Vector3 ToGridLocal(int mapSize, float x, float y)
        {
            return new Vector3((x - y) * 0.5f, (2f * mapSize - x - y) * 0.25f, 0f);
        }

        /// <summary>Map position of a point relative to the grid origin; inverse of <see cref="ToGridLocal"/>.</summary>
        public static Vector2 FromGridLocal(int mapSize, Vector3 local)
        {
            float sum = 2f * mapSize - 4f * local.y;
            float difference = 2f * local.x;
            return new Vector2((sum + difference) * 0.5f, (sum - difference) * 0.5f);
        }

        /// <summary>
        /// Length in map cells of an offset given in world units. The projection squeezes the map:
        /// one cell is 0.71 units along the screen's horizontal and 0.35 along its vertical, so a
        /// range in cells is an ellipse on screen, not a circle.
        /// </summary>
        public static float CellDistance(Vector3 worldOffset)
        {
            return Mathf.Sqrt(2f * worldOffset.x * worldOffset.x + 8f * worldOffset.y * worldOffset.y);
        }

        /// <summary>World-unit radius of the circle that encloses every point within a range in cells.</summary>
        public static float EnclosingWorldRadius(float cells)
        {
            return cells * WorldUnitsPerCellHorizontal;
        }

        /// <summary>
        /// World offset that points along <paramref name="worldDirection"/> and is <paramref name="cells"/>
        /// long in map cells. A zero direction yields a zero offset.
        /// </summary>
        public static Vector2 OffsetAlong(Vector2 worldDirection, float cells)
        {
            float directionCells = CellDistance(worldDirection);
            if (directionCells < 1e-6f)
            {
                return Vector2.zero;
            }
            return worldDirection * (cells / directionCells);
        }

        /// <summary>
        /// Point on the on-screen ellipse of a range in cells, relative to its centre.
        /// Every point is <paramref name="cells"/> away from the centre in map cells.
        /// </summary>
        public static Vector2 EllipsePoint(float cells, float angleRadians)
        {
            return new Vector2(
                Mathf.Cos(angleRadians) * cells * WorldUnitsPerCellHorizontal,
                Mathf.Sin(angleRadians) * cells * WorldUnitsPerCellVertical);
        }

        /// <summary>
        /// Centre of a map cell relative to the grid origin. Unity's own cell centre adds half a
        /// Z cell on a Z-as-Y grid and does not match where tiles are drawn.
        /// </summary>
        public static Vector3 CellCentreLocal(int mapSize, int x, int y)
        {
            return ToGridLocal(mapSize, x + 0.5f, y + 0.5f);
        }

        /// <summary>Screen-plane direction of a map orientation in radians.</summary>
        public static Vector2 ToGridDirection(float orientation)
        {
            float x = Mathf.Cos(orientation);
            float y = Mathf.Sin(orientation);
            return new Vector2((x - y) * 0.5f, -(x + y) * 0.25f);
        }

        /// <summary>Number of ground blocks per row and column.</summary>
        public static int TerrainGridSize(int mapSize)
        {
            return mapSize / TerrainBlockCells;
        }

        /// <summary>Map cell on which a ground block is centred.</summary>
        public static Vector2Int TerrainAnchorCell(int mapSize, int terrainId)
        {
            int grid = TerrainGridSize(mapSize);
            return new Vector2Int(terrainId % grid * TerrainBlockCells, terrainId / grid * TerrainBlockCells);
        }
    }
}
