using Riftstorm.Game.Combat;
using Riftstorm.Game.Movement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Owns the maps of the Game scene. All maps lie side by side in one scene, far enough apart
    /// that nothing on one map is in range of another; changing the map is a teleport.
    /// </summary>
    public sealed class WorldMaps : MonoBehaviour
    {
        [Tooltip("Map on which players enter the world.")]
        [SerializeField] private WorldMap m_StartMap;

        private WorldMap[] m_Maps;

        /// <summary>Map on which players enter the world.</summary>
        public WorldMap StartMap => m_StartMap;

        private WorldMap[] Maps => m_Maps ??= GetComponentsInChildren<WorldMap>(true);

        /// <summary>Returns the map with the given id, or <c>null</c>.</summary>
        public WorldMap Find(int mapId)
        {
            foreach (WorldMap map in Maps)
            {
                if (map.MapId == mapId) { return map; }
            }
            return null;
        }

        /// <summary>Returns the map whose cells contain a world position, or <c>null</c>.</summary>
        public WorldMap FindAt(Vector3 position)
        {
            foreach (WorldMap map in Maps)
            {
                if (map.Contains(position)) { return map; }
            }
            return null;
        }

        /// <summary>Server: puts a player on a spawn anchor of a map and makes it the respawn point.</summary>
        public void ServerPlaceOnMap(NetworkObject player, WorldMap map)
        {
            ServerMoveTo(player, map, map.GetSpawnPosition(player.OwnerClientId));
        }

        /// <summary>Server: moves a player to a position on a map; respawning happens on that map's anchors.</summary>
        public void ServerMoveTo(NetworkObject player, WorldMap map, Vector3 position)
        {
            if (player.TryGetComponent(out PlayerMovement movement)) { movement.ServerTeleportTo(position); }
            if (player.TryGetComponent(out PlayerCombat combat))
            {
                combat.ServerSetRespawnPosition(map.GetSpawnPosition(player.OwnerClientId));
            }
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        /// <summary>Players created in Boot exist before this scene; they enter the start map once it has loaded.</summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (scene != gameObject.scene || network == null || !network.IsServer || m_StartMap == null) { return; }
            Physics2D.SyncTransforms();
            foreach (NetworkClient client in network.ConnectedClientsList)
            {
                if (client.PlayerObject != null) { ServerPlaceOnMap(client.PlayerObject, m_StartMap); }
            }
        }
    }
}
