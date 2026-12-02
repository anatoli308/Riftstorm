using System;
using System.Collections.Generic;
using System.Text;
using Riftstorm.Game.UI.Console;
using Riftstorm.Game.World;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>Server-supported chat channels.</summary>
    public enum ChatChannel : byte
    {
        /// <summary>All connected players.</summary>
        World = 1,
        /// <summary>Players in the same region.</summary>
        Region = 2,
    }

    /// <summary>
    /// Server-autoritative Identit&#228;t des Spielers (aktuell: Anzeigename).
    /// Der Server liest den w&#228;hrend des Approval-Schritts vom Client
    /// gesendeten Namen aus dem <see cref="ConnectionManager"/> und legt ihn
    /// in einer <see cref="NetworkVariable{T}"/> ab, sodass alle Clients ihn
    /// f&#252;r Nametags / UI auswerten k&#246;nnen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerIdentity : NetworkBehaviour, Combat.INameSource
    {
        private const int k_MaxChatCharacters = 200;
        private const int k_MaxChatBytes = 509;
        private const double k_ChatIntervalSeconds = 0.5;
        private double m_NextChatTime;
        private readonly NetworkVariable<FixedString32Bytes> m_DisplayName = new(
            value: default,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>Aktueller Anzeigename als Managed-String (Allocation bei jedem Lesen \u2014 sparsam nutzen).</summary>
        public string DisplayName => m_DisplayName.Value.ToString();

        /// <summary>Wird ausgel&#246;st, wenn sich der Anzeigename &#228;ndert (auch initial bei Spawn).</summary>
        public event Action<string> DisplayNameChanged;

        /// <summary>Sends a chat message through the owner player to the server.</summary>
        public void SendChat(ChatChannel channel, string message)
        {
            if (!IsSpawned || !IsOwner || !IsClient)
            {
                ConsoleLog.Error("Chat requires a connected local player.");
                return;
            }
            if (!IsValidChatChannel(channel) || !IsValidChatMessage(message))
            {
                ConsoleLog.Error("Invalid chat channel or message. Messages must be 1-200 characters, without control characters, and at most 509 UTF-8 bytes.");
                return;
            }
            SendChatServerRpc(channel, new FixedString512Bytes(message.Trim()));
        }

        /// <summary>Sends a message to the world channel.</summary>
        public void SendWorldChat(string message) => SendChat(ChatChannel.World, message);

        private static bool IsValidChatChannel(ChatChannel channel) =>
            channel == ChatChannel.World || channel == ChatChannel.Region;

        private static bool IsValidChatMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || message.Length > k_MaxChatCharacters
                || Encoding.UTF8.GetByteCount(message) > k_MaxChatBytes)
            {
                return false;
            }
            foreach (char character in message)
            {
                if (char.IsControl(character))
                {
                    return false;
                }
            }
            return true;
        }

        [ServerRpc]
        private void SendChatServerRpc(ChatChannel channel, FixedString512Bytes message)
        {
            string text = message.ToString();
            if (!IsValidChatChannel(channel) || !IsValidChatMessage(text))
            {
                RejectWorldChatClientRpc("Invalid chat message.", OwnerRpcParams());
                return;
            }
            if (Time.realtimeSinceStartupAsDouble < m_NextChatTime)
            {
                RejectWorldChatClientRpc("Please wait before sending another message.", OwnerRpcParams());
                return;
            }
            ClientRpcParams recipients = default;
            if (channel == ChatChannel.Region)
            {
                WorldMaps maps = FindFirstObjectByType<WorldMaps>();
                WorldMap map = maps != null ? maps.FindAt(transform.position) : null;
                if (map == null)
                {
                    RejectWorldChatClientRpc("Region chat is unavailable at your current location.", OwnerRpcParams());
                    return;
                }

                List<ulong> ids = new();
                foreach (NetworkClient client in NetworkManager.ConnectedClientsList)
                {
                    NetworkObject player = client.PlayerObject;
                    if (player != null && map.Contains(player.transform.position))
                    {
                        ids.Add(client.ClientId);
                    }
                }
                recipients = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = ids.ToArray() } };
            }
            m_NextChatTime = Time.realtimeSinceStartupAsDouble + k_ChatIntervalSeconds;
            ReceiveChatClientRpc(channel, new FixedString512Bytes(text.Trim()), recipients);
        }

        private ClientRpcParams OwnerRpcParams()
        {
            return new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } } };
        }

        [ClientRpc]
        private void ReceiveChatClientRpc(ChatChannel channel, FixedString512Bytes message, ClientRpcParams rpcParams = default)
        {
            string label = channel == ChatChannel.World ? "1. World" : "2. Falkenfurt";
            ConsoleLog.Add($"[{label}] {DisplayName}: {message}", ConsoleChannel.Chat);
        }

        [ClientRpc]
        private void RejectWorldChatClientRpc(string reason, ClientRpcParams rpcParams = default)
        {
            ConsoleLog.Warning(reason);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_DisplayName.OnValueChanged += OnDisplayNameChanged;

            if (IsServer)
            {
                string name = ResolveOwnerName();
                m_DisplayName.Value = new FixedString32Bytes(Clamp32(name));
            }
            else
            {
                // Remote-Clients holen den aktuellen Wert direkt nach Spawn.
                DisplayNameChanged?.Invoke(DisplayName);
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_DisplayName.OnValueChanged -= OnDisplayNameChanged;
        }

        private void OnDisplayNameChanged(FixedString32Bytes _, FixedString32Bytes current)
        {
            DisplayNameChanged?.Invoke(current.ToString());
        }

        private string ResolveOwnerName()
        {
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (entry == null || entry.ConnectionManager == null)
            {
                return "Player";
            }
            if (entry.ConnectionManager.TryGetApprovedName(OwnerClientId, out string approved) &&
                !string.IsNullOrWhiteSpace(approved))
            {
                return approved;
            }
            return "Player";
        }

        private static string Clamp32(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return "Player";
            }
            // FixedString32Bytes h&#228;lt bis zu 29 UTF-8-Bytes Nutzlast.
            const int maxChars = 24;
            return s.Length <= maxChars ? s : s.Substring(0, maxChars);
        }
    }
}
