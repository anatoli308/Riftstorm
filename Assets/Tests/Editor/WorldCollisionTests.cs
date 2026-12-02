using NUnit.Framework;
using Riftstorm.Game.Movement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Walks a foot circle around a walled room built like the imported map's obstacles: one grid
    /// collider shape per blocked cell, spread over two colliders that meet inside the walls.
    /// </summary>
    public sealed class WorldCollisionTests
    {
        private const int RoomRadius = 3;
        private const int WallThickness = 2;
        private const float FootRadius = WorldCollision2D.DefaultFootRadius;
        /// <summary>Overlap the sweep may leave for a moment while it steps clear of a touched wall.</summary>
        private const float AllowedOverlap = 0.03f;

        private GameObject m_GridOwner;
        private Tile m_Footprint;
        private Vector2 m_RoomCentre;

        [SetUp]
        public void BuildRoom()
        {
            m_GridOwner = new GameObject("Grid");
            Grid grid = m_GridOwner.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            m_Footprint = ScriptableObject.CreateInstance<Tile>();
            m_Footprint.colliderType = Tile.ColliderType.Grid;

            Tilemap left = CreateObstacleTilemap("Obstacles Left");
            Tilemap right = CreateObstacleTilemap("Obstacles Right");
            int outer = RoomRadius + WallThickness;
            for (int x = -outer; x <= outer; x++)
            {
                for (int y = -outer; y <= outer; y++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) <= RoomRadius) { continue; }
                    (x < 0 ? left : right).SetTile(new Vector3Int(x, y, 0), m_Footprint);
                }
            }
            Bounds walls = AddCollider(left).bounds;
            walls.Encapsulate(AddCollider(right).bounds);
            Physics2D.SyncTransforms();
            m_RoomCentre = walls.center;
        }

        private Tilemap CreateObstacleTilemap(string name)
        {
            GameObject owner = new(name, typeof(Tilemap)) { layer = WorldCollision2D.ObstacleLayer };
            owner.transform.SetParent(m_GridOwner.transform, false);
            Tilemap tilemap = owner.GetComponent<Tilemap>();
            tilemap.tileAnchor = new Vector3(0.5f, 0.5f, 0.5f);
            return tilemap;
        }

        private static TilemapCollider2D AddCollider(Tilemap tilemap)
        {
            tilemap.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            TilemapCollider2D collider = tilemap.gameObject.AddComponent<TilemapCollider2D>();
            collider.ProcessTilemapChanges();
            return collider;
        }

        [TearDown]
        public void DestroyRoom()
        {
            Object.DestroyImmediate(m_GridOwner);
            Object.DestroyImmediate(m_Footprint);
        }

        [TestCase(4f / 30f, TestName = "WalkingNeverEntersAWall")]
        [TestCase(0.8f, TestName = "FastImpulseNeverCrossesAWall")]
        public void MoveKeepsTheFootCircleInsideTheRoom(float stepLength)
        {
            System.Random random = new(12345);
            float closest = float.MaxValue;

            for (int walker = 0; walker < 20; walker++)
            {
                Vector3 position = m_RoomCentre;
                Vector3 direction = Vector3.right;
                for (int step = 0; step < 2000; step++)
                {
                    if (step % 25 == 0)
                    {
                        double angle = random.Next(0, 32) * System.Math.PI / 16.0;
                        direction = new Vector3((float)System.Math.Cos(angle), (float)System.Math.Sin(angle), 0f);
                    }
                    position = WorldCollision2D.Move(position, direction * stepLength, FootRadius);

                    Vector2 offset = (Vector2)position - m_RoomCentre;
                    // The room is the diamond |x| + 2|y| < RoomRadius + 0.5 around its centre.
                    float clearance = (RoomRadius + 0.5f - Mathf.Abs(offset.x) - 2f * Mathf.Abs(offset.y)) / Mathf.Sqrt(5f);
                    Assert.That(clearance, Is.GreaterThan(FootRadius - AllowedOverlap),
                        $"walker {walker} entered a wall at step {step}: offset {offset}");
                    closest = Mathf.Min(closest, clearance);
                }
            }
            Assert.That(closest, Is.LessThan(FootRadius + 0.05f), "the walkers never reached a wall");
        }

        [Test]
        public void MoveSlidesAlongAWallIntoTheCorner()
        {
            Vector3 position = m_RoomCentre;
            Vector3 step = new Vector3(1f, 0.2f, 0f).normalized * (4f / 30f);

            for (int index = 0; index < 200; index++) { position = WorldCollision2D.Move(position, step, FootRadius); }

            // The upper right wall deflects the walker down into the room's right corner.
            Vector2 offset = (Vector2)position - m_RoomCentre;
            float cornerX = RoomRadius + 0.5f - FootRadius * Mathf.Sqrt(5f);
            Assert.That(offset.x, Is.EqualTo(cornerX).Within(0.1f));
            Assert.That(offset.y, Is.EqualTo(0f).Within(0.1f));
        }
    }
}
