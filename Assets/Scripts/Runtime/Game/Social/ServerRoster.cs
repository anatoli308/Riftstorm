using System.Collections.Generic;
using Riftstorm.Game.Player;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Pvp;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Social
{
    /// <summary>
    /// Server: reads the connected players for the online roster. It asks the connection list,
    /// not the spawned objects a client happens to see.
    /// </summary>
    public static class ServerRoster
    {
        private static readonly List<RosterPlayer> s_Players = new(64);
        private static WorldMaps s_Maps;

        /// <summary>The roster as <paramref name="requester"/> gets it.</summary>
        /// <param name="network">Network manager of the server.</param>
        /// <param name="requester">Client that asked.</param>
        public static RosterMessage Build(NetworkManager network, ulong requester)
        {
            s_Players.Clear();
            if (network != null && network.IsServer)
            {
                Collect(network, s_Players);
            }
            return OnlineRoster.Build(s_Players, requester);
        }

        private static void Collect(NetworkManager network, List<RosterPlayer> players)
        {
            if (s_Maps == null)
            {
                s_Maps = Object.FindFirstObjectByType<WorldMaps>();
            }
            IReadOnlyList<NetworkClient> clients = network.ConnectedClientsList;
            for (int index = 0; index < clients.Count; index++)
            {
                NetworkObject player = clients[index].PlayerObject;
                if (player == null || !player.TryGetComponent(out PlayerIdentity identity))
                {
                    continue;
                }
                WorldMap map = s_Maps != null ? s_Maps.FindAt(player.transform.position) : null;
                players.Add(new RosterPlayer
                {
                    ClientId = clients[index].ClientId,
                    Name = identity.DisplayName,
                    Level = player.TryGetComponent(out PlayerProgression progression) ? progression.Level : 1,
                    MapId = map != null ? map.MapId : 0,
                    Mode = player.TryGetComponent(out PlayerPvp pvp) ? pvp.Mode : default,
                    Access = identity.AccessLevel,
                });
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Players.Clear();
            s_Maps = null;
        }
    }
}
