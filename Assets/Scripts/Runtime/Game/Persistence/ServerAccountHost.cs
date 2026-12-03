using System;
using System.Collections.Generic;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Progression;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Access;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Unity.Netcode;
using UnityEngine;
using ConnectionEvent = Tolik.Riftstorm.Runtime.ConnectionManagement.ConnectionEvent;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Server: owns the account connection of this process. Creates <see cref="ServerAccounts"/>
    /// when the server starts listening and hands it to the connection approval, reads the spawned
    /// players for it (<see cref="CharacterPersistence.Capture"/>), tells it when a player started
    /// or is leaving (<see cref="CharacterStartFlow"/>), ticks it every frame and keeps the
    /// process alive on quit until the last saves are through. Created by code after the first
    /// scene; on a client it stays disabled.
    /// </summary>
    public sealed class ServerAccountHost : MonoBehaviour, IServerCharacterSource
    {
        /// <summary><see cref="ServerSaveAll"/> without an account connection.</summary>
        public const int NoAccountConnection = -1;

        // Laenger wartet ein Beenden nicht auf den Kontodienst.
        private const double QuitFlushSeconds = 10d;

        private static ServerAccountHost s_Instance;

        private readonly Dictionary<ulong, GameObject> m_Players = new();

        private ConnectionManager m_Connection;
        private ServerAccounts m_Accounts;
        private WorldMaps m_Maps;
        private bool m_QuitPending;
        private bool m_QuitAllowed;
        private double m_QuitDeadline;

        /// <summary>
        /// Server: access level of the account of <paramref name="clientId"/>;
        /// <see cref="GmLevel.Player"/> for a guest and without an account connection.
        /// </summary>
        /// <param name="clientId">Owner of a player object.</param>
        public static GmLevel AccessLevelOf(ulong clientId)
        {
            ServerAccounts accounts = s_Instance != null ? s_Instance.m_Accounts : null;
            return accounts != null && accounts.Sessions.TryGet(clientId, out AccountSession session)
                ? GmLevels.FromByte((byte)Mathf.Clamp(session.GmLevel, 0, byte.MaxValue))
                : GmLevel.Player;
        }

        /// <summary>
        /// Server: makes every account character due for a save (<c>/saveall</c>).
        /// </summary>
        /// <returns>Number of characters that will be saved; <see cref="NoAccountConnection"/> without an account connection.</returns>
        public static int ServerSaveAll()
        {
            ServerAccounts accounts = s_Instance != null ? s_Instance.m_Accounts : null;
            return accounts != null && !accounts.IsStopped ? accounts.SaveAll() : NoAccountConnection;
        }

        /// <summary>What the account service gets for a captured snapshot: its JSON, its level and the name of its map.</summary>
        /// <param name="snapshot">Snapshot of <see cref="CharacterPersistence.Capture"/>.</param>
        /// <param name="mapNameOf">Name of a map id; may return <c>null</c>.</param>
        public static CharacterStateCapture ToCapture(CharacterSnapshot snapshot, Func<int, string> mapNameOf)
        {
            string mapName = snapshot.Position != null ? mapNameOf(snapshot.Position.Map) : null;
            return new CharacterStateCapture(CharacterSnapshotCodec.ToJson(snapshot), snapshot.Level, mapName);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (s_Instance != null || entry == null || entry.ConnectionManager == null)
            {
                return;
            }
            GameObject host = new(nameof(ServerAccountHost));
            DontDestroyOnLoad(host);
            s_Instance = host.AddComponent<ServerAccountHost>();
            s_Instance.Attach(entry.ConnectionManager);
        }

        private void Attach(ConnectionManager connection)
        {
            m_Connection = connection;
            m_Connection.EventManager.AddListener<ConnectionEvent>(OnConnectionEvent);
            CharacterStartFlow.ServerPlayerStarted += OnPlayerStarted;
            CharacterStartFlow.ServerPlayerLeaving += OnPlayerLeaving;
            Application.wantsToQuit += OnWantsToQuit;
            enabled = false;
            // Der Server kann schon lauschen: die Reihenfolge der Start-Methoden der Assemblies ist nicht festgelegt.
            if (IsServerListening())
            {
                StartAccounts();
            }
        }

        private void OnDestroy()
        {
            if (m_Connection != null)
            {
                m_Connection.EventManager.RemoveListener<ConnectionEvent>(OnConnectionEvent);
                CharacterStartFlow.ServerPlayerStarted -= OnPlayerStarted;
                CharacterStartFlow.ServerPlayerLeaving -= OnPlayerLeaving;
                Application.wantsToQuit -= OnWantsToQuit;
            }
            if (s_Instance == this)
            {
                s_Instance = null;
            }
        }

        private void Update()
        {
            m_Accounts.Tick();
            if (m_QuitPending && (!m_Accounts.HasPendingWork || Time.realtimeSinceStartupAsDouble >= m_QuitDeadline))
            {
                if (m_Accounts.HasPendingWork)
                {
                    Debug.LogError("[ServerAccountHost] Quitting although saves are still under way: the account service did not answer in time.");
                }
                m_QuitPending = false;
                m_QuitAllowed = true;
                Application.Quit();
            }
            else if (!m_QuitPending && m_Accounts.IsStopped && !m_Accounts.HasPendingWork)
            {
                enabled = false;
            }
        }

        private void OnConnectionEvent(ConnectionEvent connectionEvent)
        {
            bool needsAccounts = m_Accounts == null || m_Accounts.IsStopped;
            if (connectionEvent.status == ConnectStatus.Success && needsAccounts && IsServerListening())
            {
                StartAccounts();
            }
        }

        private bool IsServerListening()
        {
            NetworkManager networkManager = m_Connection.NetworkManager;
            return networkManager != null && networkManager.IsServer && networkManager.IsListening;
        }

        private void StartAccounts()
        {
            if (m_Accounts != null && m_Accounts.HasPendingWork)
            {
                Debug.LogWarning("[ServerAccountHost] The server starts again while saves of its last run are still under way; they are dropped.");
            }
            AccountSettings settings = AccountSettings.Current;
            ServerKey key = ServerKey.ReadForThisProcess();
            string serviceUrl = ServerAuthUrl.ReadForThisProcess(settings);
            m_Accounts = new ServerAccounts(settings, AccountServiceClient.ForServer(settings, key, serviceUrl),
                () => Time.realtimeSinceStartupAsDouble, AccountLog.ToUnityConsole())
            {
                CharacterSource = this,
            };
            m_Players.Clear();
            m_Connection.UseServerAccounts(m_Accounts);
            enabled = true;
            Debug.Log($"[ServerAccountHost] Account service {serviceUrl}, server name '{settings.ServerName}', guests {(settings.GuestLogins ? "allowed" : "refused")}.");
        }

        private void OnPlayerStarted(GameObject player, SnapshotApplyResult result)
        {
            if (m_Accounts == null || !player.TryGetComponent(out NetworkObject networkObject))
            {
                return;
            }
            ulong clientId = networkObject.OwnerClientId;
            if (!m_Accounts.Sessions.TryGet(clientId, out _))
            {
                return;
            }
            m_Players[clientId] = player;
            m_Accounts.PlayerStarted(clientId, result == null || result.Applied);
        }

        private void OnPlayerLeaving(GameObject player)
        {
            if (m_Accounts == null || !player.TryGetComponent(out NetworkObject networkObject))
            {
                return;
            }
            ulong clientId = networkObject.OwnerClientId;
            m_Accounts.PlayerLeaving(clientId);
            m_Players.Remove(clientId);
        }

        /// <summary>
        /// A quit waits until the last saves reached the account service, at most
        /// <see cref="QuitFlushSeconds"/>; a server that still runs is shut down first, which
        /// saves everybody who is still here.
        /// </summary>
        private bool OnWantsToQuit()
        {
            if (m_Accounts == null || m_QuitAllowed)
            {
                return true;
            }
            if (!m_Accounts.IsStopped)
            {
                StopServer();
            }
            if (!m_Accounts.HasPendingWork)
            {
                return true;
            }
            if (!m_QuitPending)
            {
                m_QuitPending = true;
                m_QuitDeadline = Time.realtimeSinceStartupAsDouble + QuitFlushSeconds;
                enabled = true;
                Debug.Log("[ServerAccountHost] Quit delayed until the last character saves are through.");
            }
            return false;
        }

        /// <summary>Ends a server that still listens (its state then stops the accounts); else only the accounts.</summary>
        private void StopServer()
        {
            if (IsServerListening())
            {
                m_Connection.RequestShutdown();
            }
            if (!m_Accounts.IsStopped)
            {
                m_Accounts.Stop();
            }
        }

        /// <inheritdoc/>
        public bool TryCapture(ulong clientId, out CharacterStateCapture capture)
        {
            capture = default;
            if (!m_Players.TryGetValue(clientId, out GameObject player) || player == null)
            {
                return false;
            }
            try
            {
                capture = ToCapture(CharacterPersistence.Capture(player), MapNames.Find);
                return true;
            }
            catch (Exception exception)
            {
                // Ein Spieler, der sich nicht lesen laesst, darf weder das Abmelden noch das Speichern der anderen stoppen.
                Debug.LogException(exception, player);
                return false;
            }
        }

        /// <inheritdoc/>
        public bool TryDescribe(ulong clientId, out int level, out string mapName)
        {
            level = 1;
            mapName = string.Empty;
            if (!m_Players.TryGetValue(clientId, out GameObject player) || player == null)
            {
                return false;
            }
            if (player.TryGetComponent(out PlayerProgression progression))
            {
                level = progression.Level;
            }
            if (m_Maps == null)
            {
                m_Maps = FindFirstObjectByType<WorldMaps>();
            }
            WorldMap map = m_Maps != null ? m_Maps.FindAt(player.transform.position) : null;
            mapName = (map != null ? MapNames.Find(map.MapId) : null) ?? string.Empty;
            return true;
        }
    }
}
