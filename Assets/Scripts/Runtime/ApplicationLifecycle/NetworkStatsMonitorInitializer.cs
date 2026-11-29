#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using Unity.Multiplayer;
using Unity.Multiplayer.Tools.MetricTypes;
using Unity.Multiplayer.Tools.NetStats;
using Unity.Multiplayer.Tools.NetStatsMonitor;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.ApplicationLifecycle
{
    /// <summary>Creates a client-side development network monitor across scene changes.</summary>
    public sealed class NetworkStatsMonitorInitializer : MonoBehaviour
    {
        private NetStatsMonitorConfiguration m_Configuration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            if (Application.isBatchMode
                || MultiplayerRolesManager.ActiveMultiplayerRoleMask == MultiplayerRoleFlags.Server
                || FindFirstObjectByType<RuntimeNetStatsMonitor>() != null)
            {
                return;
            }

            GameObject host = new("NetworkStatsMonitor");
            DontDestroyOnLoad(host);
            host.AddComponent<NetworkStatsMonitorInitializer>();
        }

        private void Awake()
        {
            m_Configuration = ScriptableObject.CreateInstance<NetStatsMonitorConfiguration>();
            m_Configuration.DisplayElements = new List<DisplayElementConfiguration>
            {
                new() { Type = DisplayElementType.Counter, Label = "RTT to server", Stats = new() { MetricId.Create(DirectedMetricType.RttToServer) } },
                new() { Type = DisplayElementType.LineGraph, Stats = new() { MetricId.Create(DirectedMetricType.TotalBytesSent), MetricId.Create(DirectedMetricType.TotalBytesReceived) } },
                new() { Type = DisplayElementType.StackedAreaGraph, Stats = new() { MetricId.Create(DirectedMetricType.PacketsSent), MetricId.Create(DirectedMetricType.PacketsReceived) } },
            };

            RuntimeNetStatsMonitor monitor = gameObject.AddComponent<RuntimeNetStatsMonitor>();
            monitor.Configuration = m_Configuration;
            monitor.MaxRefreshRate = 10;
            monitor.Position.PositionLeftToRight = 1f;
            monitor.ApplyConfiguration();
        }

        private void OnDestroy()
        {
            if (m_Configuration != null)
            {
                Destroy(m_Configuration);
            }
        }
    }
}
#endif
