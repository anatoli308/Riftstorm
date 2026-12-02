using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks the cell map reader and its coordinate conversion against the Unity grid.</summary>
    public sealed class CellMapTests
    {
        private const int MapSize = 26;

        [Test]
        public void ReadDecodesCellsTerrainZonesAndAreas()
        {
            CellMapFile map = CellMapFile.Read(BuildMap(withTerrain: true));

            Assert.That(map.Size, Is.EqualTo(MapSize));
            Assert.That(map.Cells.Count, Is.EqualTo(2));
            CellMapFile.Cell tree = map.Cells[0];
            Assert.That(new[] { tree.X, tree.Y }, Is.EqualTo(new[] { 3, 2 }));
            Assert.That(tree.IsUnwalkable, Is.True);
            Assert.That(tree.Layers[0].Texture, Is.Null);
            Assert.That(tree.Layers[2].Texture, Is.EqualTo("tree.png"));
            Assert.That(tree.Layers[2].Scale, Is.EqualTo(-0.9f));
            Assert.That(map.Cells[1].IsUnwalkable, Is.False);
            Assert.That(map.Cells[1].Layers[0].Texture, Is.EqualTo("floor.png"));
            Assert.That(map.Terrains[3], Is.EqualTo("ground.png"));
            Assert.That(map.Zones[3], Is.EqualTo(11));
            Assert.That(map.Areas[3], Is.EqualTo(7));
        }

        [Test]
        public void ReadAcceptsMapWithoutTerrainTable()
        {
            CellMapFile map = CellMapFile.Read(BuildMap(withTerrain: false));

            Assert.That(map.Terrains, Is.Empty);
            Assert.That(map.Cells.Count, Is.EqualTo(2));
        }

        [Test]
        public void ReadRejectsTruncatedFile()
        {
            byte[] data = BuildMap(withTerrain: true);
            Array.Resize(ref data, data.Length - 3);

            Assert.Throws<FormatException>(() => CellMapFile.Read(data));
        }

        [Test]
        public void CellCentreIsWhereTheGridDrawsTheTile()
        {
            GameObject owner = new("Grid");
            try
            {
                Grid grid = owner.AddComponent<Grid>();
                grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
                grid.cellSize = new Vector3(1f, 0.5f, 1f);
                Vector3 tileAnchor = new(0.5f, 0.5f, 0f);

                foreach ((int x, int y) in new[] { (0, 0), (5, 2), (MapSize - 1, MapSize - 1), (0, MapSize - 1) })
                {
                    Vector3Int cell = CellMapSpace.ToGridCell(MapSize, x, y);
                    Vector3 expected = grid.CellToLocalInterpolated(cell + tileAnchor);
                    Vector3 actual = CellMapSpace.CellCentreLocal(MapSize, x, y);

                    Assert.That(Vector3.Distance(actual, expected), Is.LessThan(1e-4f), $"cell ({x}, {y})");
                    Assert.That(grid.LocalToCell(actual), Is.EqualTo(cell), $"cell ({x}, {y})");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void AxesFollowTheOriginalScreenProjection()
        {
            Vector3 origin = CellMapSpace.ToGridLocal(MapSize, 4f, 6f);

            Assert.That(CellMapSpace.ToGridLocal(MapSize, 5f, 6f) - origin, Is.EqualTo(new Vector3(0.5f, -0.25f, 0f)));
            Assert.That(CellMapSpace.ToGridLocal(MapSize, 4f, 7f) - origin, Is.EqualTo(new Vector3(-0.5f, -0.25f, 0f)));
            Assert.That(CellMapSpace.ToGridDirection(0f), Is.EqualTo(new Vector2(0.5f, -0.25f)));
        }

        [Test]
        public void TerrainBlocksAreAnchoredEveryThirteenCells()
        {
            Assert.That(CellMapSpace.TerrainGridSize(700), Is.EqualTo(53));
            Assert.That(CellMapSpace.TerrainAnchorCell(700, 0), Is.EqualTo(new Vector2Int(0, 0)));
            Assert.That(CellMapSpace.TerrainAnchorCell(700, 53 * 2 + 5), Is.EqualTo(new Vector2Int(65, 26)));
        }

        [TestCase(3f, 0f)]
        [TestCase(0f, -5f)]
        [TestCase(2f, 2f)]
        [TestCase(-4f, 1.5f)]
        public void CellDistanceMeasuresWorldOffsetsInCells(float cellsX, float cellsY)
        {
            Vector3 from = CellMapSpace.ToGridLocal(MapSize, 7f, 9f);
            Vector3 to = CellMapSpace.ToGridLocal(MapSize, 7f + cellsX, 9f + cellsY);

            float expected = new Vector2(cellsX, cellsY).magnitude;
            Assert.That(CellMapSpace.CellDistance(to - from), Is.EqualTo(expected).Within(1e-4f));
            Assert.That((to - from).magnitude, Is.LessThanOrEqualTo(CellMapSpace.EnclosingWorldRadius(expected) + 1e-4f));
            Vector2 back = CellMapSpace.FromGridLocal(MapSize, to);
            Assert.That(Vector2.Distance(back, new Vector2(7f + cellsX, 9f + cellsY)), Is.LessThan(1e-4f));
        }

        /// <summary>Writes a two-cell map in the layout of the shipped files.</summary>
        private static byte[] BuildMap(bool withTerrain)
        {
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            writer.Write(MapSize);
            WriteNames(writer, "floor.png", "tree.png");
            writer.Write(2);
            writer.Write(2 * MapSize + 3);
            writer.Write((byte)(CellMapFile.UnwalkableFlag | CellMapFile.SightBlockingFlag));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)1);
            writer.Write(1);
            writer.Write(-0.9f);
            writer.Write(4 * MapSize + 1);
            writer.Write((byte)0);
            writer.Write((byte)1);
            writer.Write(0);
            writer.Write(0f);
            writer.Write((byte)0);
            writer.Write((byte)0);
            if (!withTerrain)
            {
                writer.Write(0);
                return stream.ToArray();
            }
            WriteNames(writer, "ground.png");
            writer.Write(1);
            writer.Write(3);
            writer.Write(0);
            writer.Write(1);
            writer.Write(3);
            writer.Write(11);
            writer.Write(1);
            writer.Write(3);
            writer.Write(7);
            return stream.ToArray();
        }

        private static void WriteNames(BinaryWriter writer, params string[] names)
        {
            writer.Write(names.Length);
            foreach (string name in names)
            {
                writer.Write(Encoding.ASCII.GetBytes(name));
                writer.Write((byte)0);
            }
        }
    }
}
