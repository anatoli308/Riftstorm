using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Interest management for the NPCs placed below this object. The server shows an NPC only to
    /// clients whose player is near it, so a client neither receives nor simulates the rest of the
    /// map. The placed NPCs spawn without observers (set on the instances by the map importer).
    /// A client parks the instances it has not been shown; Netcode reactivates them when shown.
    /// </summary>
    public sealed class NpcVisibility : MonoBehaviour
    {
        [Tooltip("Distance in world units at which the server shows an NPC to a player.")]
        [SerializeField, Min(1f)] private float m_ShowDistance = 24f;

        [Tooltip("Distance at which the server hides it again. Larger than the show distance, so an NPC at the edge does not flicker.")]
        [SerializeField, Min(1f)] private float m_HideDistance = 30f;

        [Tooltip("Network ticks between two visibility passes.")]
        [SerializeField, Min(1)] private int m_RefreshTicks = 15;

        [Tooltip("NPCs shown to one client per pass. Each spawn is several kilobytes; a whole town at once overflows the transport's receive queue.")]
        [SerializeField, Min(1)] private int m_MaxShowsPerPass = 4;

        private readonly HashSet<ulong> m_SynchronizedClients = new();
        private NetworkObject[] m_Npcs = System.Array.Empty<NetworkObject>();
        private NetworkManager m_Network;
        private int m_TicksUntilRefresh;

        private void OnEnable()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening)
            {
                return;
            }
            m_Network = network;
            m_Npcs = GetComponentsInChildren<NetworkObject>(true);
            m_Network.NetworkTickSystem.Tick += OnTick;
            m_Network.OnClientConnectedCallback += OnClientConnected;
            m_Network.OnClientDisconnectCallback += OnClientDisconnected;
            if (m_Network.IsServer)
            {
                foreach (ulong clientId in m_Network.ConnectedClientsIds)
                {
                    m_SynchronizedClients.Add(clientId);
                }
            }
            else if (m_Network.IsConnectedClient)
            {
                ParkHiddenNpcs();
            }
        }

        private void OnDisable()
        {
            if (m_Network == null)
            {
                return;
            }
            if (m_Network.NetworkTickSystem != null)
            {
                m_Network.NetworkTickSystem.Tick -= OnTick;
            }
            m_Network.OnClientConnectedCallback -= OnClientConnected;
            m_Network.OnClientDisconnectCallback -= OnClientDisconnected;
            m_SynchronizedClients.Clear();
            m_Network = null;
        }

        /// <summary>A client counts once it has finished synchronizing; showing objects earlier is not safe.</summary>
        private void OnClientConnected(ulong clientId)
        {
            if (m_Network.IsServer)
            {
                m_SynchronizedClients.Add(clientId);
                m_TicksUntilRefresh = 0;
            }
            else if (clientId == m_Network.LocalClientId)
            {
                ParkHiddenNpcs();
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            m_SynchronizedClients.Remove(clientId);
        }

        private void OnTick()
        {
            if (--m_TicksUntilRefresh > 0)
            {
                return;
            }
            m_TicksUntilRefresh = m_RefreshTicks;
            if (m_Network.IsServer)
            {
                // A pass that ran out of its show budget continues on the next tick.
                if (!RefreshObservers()) { m_TicksUntilRefresh = 1; }
            }
            else if (m_Network.IsConnectedClient)
            {
                // Before synchronization ends, Netcode still has to register the active instances.
                ParkHiddenNpcs();
            }
        }

        /// <summary>
        /// Server: shows NPCs that came into range of a player and hides those that left it.
        /// Returns false while a client still has NPCs in range waiting to be shown.
        /// </summary>
        private bool RefreshObservers()
        {
            float showSqr = m_ShowDistance * m_ShowDistance;
            float hideSqr = Mathf.Max(m_HideDistance, m_ShowDistance) * Mathf.Max(m_HideDistance, m_ShowDistance);
            bool complete = true;
            foreach (ulong clientId in m_SynchronizedClients)
            {
                if (clientId == NetworkManager.ServerClientId
                    || !m_Network.ConnectedClients.TryGetValue(clientId, out NetworkClient client)
                    || client.PlayerObject == null)
                {
                    continue;
                }
                Vector2 player = client.PlayerObject.transform.position;
                int showsLeft = m_MaxShowsPerPass;
                for (int index = 0; index < m_Npcs.Length; index++)
                {
                    NetworkObject npc = m_Npcs[index];
                    if (npc == null || !npc.IsSpawned)
                    {
                        continue;
                    }
                    float distanceSqr = ((Vector2)npc.transform.position - player).sqrMagnitude;
                    bool visible = npc.IsNetworkVisibleTo(clientId);
                    if (!visible && distanceSqr <= showSqr)
                    {
                        if (showsLeft == 0)
                        {
                            complete = false;
                            continue;
                        }
                        showsLeft--;
                        npc.NetworkShow(clientId);
                    }
                    else if (visible && distanceSqr > hideSqr)
                    {
                        npc.NetworkHide(clientId);
                    }
                }
            }
            return complete;
        }

        /// <summary>
        /// Client: deactivates placed NPCs that are not spawned locally. Netcode leaves a hidden
        /// in-scene object active, where it would keep animating and drawing its nameplate.
        /// </summary>
        private void ParkHiddenNpcs()
        {
            for (int index = 0; index < m_Npcs.Length; index++)
            {
                NetworkObject npc = m_Npcs[index];
                if (npc != null && !npc.IsSpawned && npc.gameObject.activeSelf)
                {
                    npc.gameObject.SetActive(false);
                }
            }
        }
    }
}
