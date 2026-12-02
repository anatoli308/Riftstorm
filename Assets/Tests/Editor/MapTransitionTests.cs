using NUnit.Framework;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Checks which positions trigger a passage between two maps placed side by side.</summary>
    public sealed class MapTransitionTests
    {
        private GameObject m_Root;
        private MapTransitions m_Transitions;
        private WorldMap m_Cave;

        [SetUp]
        public void BuildWorld()
        {
            m_Root = new GameObject("Maps");
            WorldMap field = CreateMap("field", 1, 40, 0f);
            m_Cave = CreateMap("cave", 2, 20, 100f);
            CreatePortal(field, "Cave Mouth", 10.5f, 12.5f, 2, new Vector2(3.5f, 4.5f), 0);
            CreatePortal(field, "Wall Door", 20.5f, 20.5f, 2, new Vector2(8.5f, 8.5f), 1);
            m_Root.AddComponent<WorldMaps>();
            m_Transitions = m_Root.AddComponent<MapTransitions>();
        }

        [TearDown]
        public void DestroyWorld() => Object.DestroyImmediate(m_Root);

        [Test]
        public void PortalTriggersOnlyOnItsOwnCell()
        {
            WorldMap field = m_Root.transform.Find("field").GetComponent<WorldMap>();

            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(10.1f, 12.9f))?.name, Is.EqualTo("Cave Mouth"));
            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(11.1f, 12.5f)), Is.Null);
            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(10.5f, 11.9f)), Is.Null);
        }

        [Test]
        public void WallPortalAlsoTriggersOnNeighbouringCells()
        {
            WorldMap field = m_Root.transform.Find("field").GetComponent<WorldMap>();

            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(19.5f, 21.5f))?.name, Is.EqualTo("Wall Door"));
            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(21.9f, 20.5f))?.name, Is.EqualTo("Wall Door"));
            Assert.That(m_Transitions.FindPortalAt(field.CellToWorld(22.1f, 20.5f)), Is.Null);
        }

        [Test]
        public void TargetLiesOnTheOtherMapAndNowhereNearThePortal()
        {
            WorldMap field = m_Root.transform.Find("field").GetComponent<WorldMap>();
            MapPortal portal = m_Transitions.FindPortalAt(field.CellToWorld(10.5f, 12.5f));
            WorldMaps maps = m_Root.GetComponent<WorldMaps>();

            WorldMap target = maps.Find(portal.TargetMapId);
            Vector3 arrival = target.CellToWorld(portal.TargetCell.x, portal.TargetCell.y);

            Assert.That(target, Is.SameAs(m_Cave));
            Assert.That(maps.FindAt(arrival), Is.SameAs(m_Cave));
            Assert.That(Vector2.Distance(m_Cave.WorldToCell(arrival), new Vector2(3.5f, 4.5f)), Is.LessThan(1e-3f));
            Assert.That(m_Transitions.FindPortalAt(arrival), Is.Null);
        }

        private WorldMap CreateMap(string name, int id, int size, float x)
        {
            GameObject owner = new(name, typeof(Grid));
            owner.transform.SetParent(m_Root.transform, false);
            owner.transform.position = new Vector3(x, 0f, 0f);
            WorldMap map = owner.AddComponent<WorldMap>();
            SerializedObject serialized = new(map);
            serialized.FindProperty("m_MapId").intValue = id;
            serialized.FindProperty("m_Size").intValue = size;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return map;
        }

        private static void CreatePortal(WorldMap map, string name, float x, float y, int targetMap, Vector2 targetCell, int reach)
        {
            GameObject owner = new(name);
            owner.transform.SetParent(map.transform, false);
            owner.transform.position = map.CellToWorld(x, y);
            SerializedObject serialized = new(owner.AddComponent<MapPortal>());
            serialized.FindProperty("m_TargetMapId").intValue = targetMap;
            serialized.FindProperty("m_TargetCell").vector2Value = targetCell;
            serialized.FindProperty("m_Reach").intValue = reach;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
