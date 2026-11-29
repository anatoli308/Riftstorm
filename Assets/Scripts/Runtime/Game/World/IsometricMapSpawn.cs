using Riftstorm.Game.Combat;
using Riftstorm.Game.Movement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Riftstorm.Game.World
{
    /// <summary>Owns the walkable spawn points of an isometric map.</summary>
    public sealed class IsometricMapSpawn : MonoBehaviour
    {
        [SerializeField] private Transform[] m_SpawnPoints = System.Array.Empty<Transform>();

        /// <summary>Returns a configured XY spawn position for a connected player.</summary>
        public Vector3 GetPosition(ulong clientId)
        {
            if (m_SpawnPoints.Length == 0) { return transform.position; }
            return m_SpawnPoints[(int)(clientId % (ulong)m_SpawnPoints.Length)].position;
        }

        /// <summary>Checks whether a server position belongs to this map's ground.</summary>
        public bool ContainsPosition(Vector3 position)
        {
            Transform world = transform.parent != null ? transform.parent.Find("World") : null;
            Tilemap ground = world != null ? world.GetComponent<Tilemap>() : null;
            if (ground == null)
            {
                Debug.LogError("[IsometricMapSpawn] Cannot resolve the World tilemap for region membership.");
                return false;
            }
            position.z = ground.transform.position.z;
            return ground.HasTile(ground.WorldToCell(position));
        }

        /// <summary>Subscribes to scene completion so players created in Boot enter this map.</summary>
        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        /// <summary>Releases the scene subscription.</summary>
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        /// <summary>Moves existing server-owned players after this map has loaded.</summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (scene != gameObject.scene || network == null || !network.IsServer) { return; }
            Physics2D.SyncTransforms();
            foreach (NetworkClient client in network.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null) { continue; }
                Vector3 position = GetPosition(client.ClientId);
                if (player.TryGetComponent<PlayerMovement>(out PlayerMovement movement))
                {
                    movement.ServerTeleportTo(position);
                }
                if (player.TryGetComponent<PlayerCombat>(out PlayerCombat combat))
                {
                    combat.ServerSetRespawnPosition(position);
                }
            }
        }
    }
}