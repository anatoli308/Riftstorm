using System.Collections.Generic;
using Riftstorm.Game.Items;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Server-side map changes. Every few network ticks each player's cell is compared with the
    /// portals of the map the player stands on; entering a portal cell moves the player to the
    /// portal's target.
    /// </summary>
    [RequireComponent(typeof(WorldMaps))]
    public sealed class MapTransitions : MonoBehaviour
    {
        [Tooltip("Network ticks between two checks of the player positions.")]
        [SerializeField, Min(1)] private int m_CheckTicks = 3;

        private readonly Dictionary<WorldMap, Dictionary<Vector2Int, MapPortal>> m_Portals = new();
        private readonly HashSet<ulong> m_OnPortal = new();
        private WorldMaps m_Maps;
        private NetworkManager m_Network;
        private int m_TicksUntilCheck;
        private bool m_Indexed;

        /// <summary>Returns the portal that a unit standing at a world position triggers, or <c>null</c>.</summary>
        public MapPortal FindPortalAt(Vector3 position)
        {
            if (!m_Indexed) { IndexPortals(); }
            WorldMap map = m_Maps.FindAt(position);
            if (map == null || !m_Portals.TryGetValue(map, out Dictionary<Vector2Int, MapPortal> cells)) { return null; }
            return cells.TryGetValue(Vector2Int.FloorToInt(map.WorldToCell(position)), out MapPortal portal) ? portal : null;
        }

        private void OnEnable()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsServer) { return; }
            m_Network = network;
            m_Network.NetworkTickSystem.Tick += OnTick;
        }

        private void OnDisable()
        {
            if (m_Network == null) { return; }
            if (m_Network.NetworkTickSystem != null) { m_Network.NetworkTickSystem.Tick -= OnTick; }
            m_Network = null;
            m_OnPortal.Clear();
        }

        private void IndexPortals()
        {
            m_Indexed = true;
            m_Maps = GetComponent<WorldMaps>();
            MapPortal[] portals = GetComponentsInChildren<MapPortal>(true);
            // Own cells first, so the reach of one portal never takes over the cell of another.
            foreach (MapPortal portal in portals) { Register(portal, 0); }
            foreach (MapPortal portal in portals)
            {
                if (portal.Reach > 0) { Register(portal, portal.Reach); }
            }
        }

        private void Register(MapPortal portal, int reach)
        {
            WorldMap map = portal.GetComponentInParent<WorldMap>();
            if (map == null) { return; }
            if (!m_Portals.TryGetValue(map, out Dictionary<Vector2Int, MapPortal> cells))
            {
                cells = new Dictionary<Vector2Int, MapPortal>();
                m_Portals.Add(map, cells);
            }
            Vector2Int centre = Vector2Int.FloorToInt(map.WorldToCell(portal.transform.position));
            for (int x = -reach; x <= reach; x++)
            {
                for (int y = -reach; y <= reach; y++) { cells.TryAdd(centre + new Vector2Int(x, y), portal); }
            }
        }

        private void OnTick()
        {
            if (--m_TicksUntilCheck > 0) { return; }
            m_TicksUntilCheck = m_CheckTicks;
            foreach (NetworkClient client in m_Network.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null) { continue; }
                MapPortal portal = FindPortalAt(player.transform.position);
                if (portal == null)
                {
                    m_OnPortal.Remove(client.ClientId);
                }
                else if (m_OnPortal.Add(client.ClientId))
                {
                    // Added once per visit: a player arriving on a portal cell must step off it first.
                    Travel(player, portal);
                }
            }
        }

        private void Travel(NetworkObject player, MapPortal portal)
        {
            WorldMap target = m_Maps.Find(portal.TargetMapId);
            if (target == null)
            {
                Debug.LogWarning($"[MapTransitions] Portal '{portal.name}' leads to map {portal.TargetMapId}, which is not in the scene.", portal);
                return;
            }
            if (portal.RequiredItem > 0 && !CarriesItem(player, portal.RequiredItem)) { return; }
            m_Maps.ServerMoveTo(player, target, target.CellToWorld(portal.TargetCell.x, portal.TargetCell.y));
        }

        private static bool CarriesItem(NetworkObject player, int templateId)
        {
            if (!player.TryGetComponent(out PlayerInventory inventory)) { return false; }
            for (int slot = 0; slot < inventory.Count; slot++)
            {
                InventoryItem item = inventory.GetSlot(slot);
                if (!item.IsEmpty && item.TemplateId == templateId) { return true; }
            }
            return false;
        }
    }
}
