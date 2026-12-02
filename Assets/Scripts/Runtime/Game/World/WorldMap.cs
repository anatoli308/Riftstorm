using UnityEngine;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// One map of the world, placed on the map prefab's grid: identity, cell coordinates and the
    /// anchors where players spawn and respawn on it.
    /// </summary>
    public sealed class WorldMap : MonoBehaviour
    {
        [Tooltip("Id used by portals to name this map.")]
        [SerializeField] private int m_MapId;

        [Tooltip("Cells per side.")]
        [SerializeField, Min(1)] private int m_Size = 1;

        [SerializeField] private Transform[] m_SpawnPoints = System.Array.Empty<Transform>();

        /// <summary>Id used by portals to name this map.</summary>
        public int MapId => m_MapId;

        /// <summary>Cells per side.</summary>
        public int Size => m_Size;

        /// <summary>Returns a spawn anchor for a connected player, spread by client id.</summary>
        public Vector3 GetSpawnPosition(ulong clientId)
        {
            if (m_SpawnPoints.Length == 0) { return transform.position; }
            return m_SpawnPoints[(int)(clientId % (ulong)m_SpawnPoints.Length)].position;
        }

        /// <summary>World position of a map position; whole numbers are cell corners.</summary>
        public Vector3 CellToWorld(float x, float y)
        {
            return transform.TransformPoint(CellMapSpace.ToGridLocal(m_Size, x, y));
        }

        /// <summary>Map position of a world position.</summary>
        public Vector2 WorldToCell(Vector3 position)
        {
            return CellMapSpace.FromGridLocal(m_Size, transform.InverseTransformPoint(position));
        }

        /// <summary>Checks whether a world position lies on this map's cells.</summary>
        public bool Contains(Vector3 position)
        {
            Vector2 cell = WorldToCell(position);
            return cell.x >= 0f && cell.y >= 0f && cell.x < m_Size && cell.y < m_Size;
        }
    }
}
