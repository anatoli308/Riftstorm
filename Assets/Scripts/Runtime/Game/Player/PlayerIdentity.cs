using System;
using System.Collections.Generic;
using System.Text;
using Riftstorm.Core.Characters;
using Riftstorm.Game.UI.Console;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Access;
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
    /// Server-autoritative Identit&#228;t des Spielers: Anzeigename, Geschlecht und Kopf.
    /// Der Server liest die w&#228;hrend des Approval-Schritts gepr&#252;fte Charakterwahl
    /// aus dem <see cref="ConnectionManager"/> und legt sie in
    /// <see cref="NetworkVariable{T}"/>s ab, sodass alle Clients sie
    /// f&#252;r Nametags, UI und den K&#246;rperaufbau auswerten k&#246;nnen.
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

        private readonly NetworkVariable<byte> m_Gender = new(
            value: 0,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> m_Head = new(
            value: 0,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> m_AccessLevel = new(
            value: 0,
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>Access level for console commands; known on the server and the owning client, <see cref="GmLevel.Player"/> elsewhere.</summary>
        public GmLevel AccessLevel => GmLevels.FromByte(m_AccessLevel.Value);

        /// <summary>Server: sets the access level of this player.</summary>
        /// <param name="level">Level from the server's access list.</param>
        public void ServerSetAccessLevel(GmLevel level)
        {
            if (IsServer && IsSpawned)
            {
                m_AccessLevel.Value = (byte)level;
            }
        }

        /// <summary>
        /// Server: whether this player may use the console command <paramref name="command"/>
        /// (<see cref="CommandAccessRules"/>). A refused player is told so.
        /// </summary>
        /// <param name="command">Command name without the slash.</param>
        public bool ServerAuthorize(string command)
        {
            if (!IsServer || !IsSpawned)
            {
                return false;
            }
            if (CommandAccessRules.IsAllowed(command, AccessLevel))
            {
                return true;
            }
            CommandRefusedClientRpc(OwnerRpcParams());
            return false;
        }

        [ClientRpc]
        private void CommandRefusedClientRpc(ClientRpcParams rpcParams = default)
        {
            ConsoleLog.Warning(CommandAccessRules.RefusedMessage);
        }

        /// <summary>Gender of the body (index in the appearance data); correct on every peer once spawned.</summary>
        public int Gender => m_Gender.Value;

        /// <summary>Head of the body (index among the heads of <see cref="Gender"/>); correct on every peer once spawned.</summary>
        public int Head => m_Head.Value;

        /// <summary>Every peer: gender or head changed after the spawn.</summary>
        public event Action AppearanceChanged;

        /// <summary>Server: the character the owner chose; <see cref="CharacterChoice.Default"/> without an approved choice.</summary>
        public CharacterChoice ServerCharacter { get; private set; } = CharacterChoice.Default;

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
            m_Gender.OnValueChanged += OnAppearanceValueChanged;
            m_Head.OnValueChanged += OnAppearanceValueChanged;

            if (IsServer)
            {
                ServerCharacter = ResolveOwnerCharacter();
                m_DisplayName.Value = new FixedString32Bytes(ServerCharacter.Name);
                m_Gender.Value = (byte)ServerCharacter.Gender;
                m_Head.Value = (byte)ServerCharacter.Head;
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
            m_Gender.OnValueChanged -= OnAppearanceValueChanged;
            m_Head.OnValueChanged -= OnAppearanceValueChanged;
        }

        private void OnAppearanceValueChanged(byte previous, byte current)
        {
            AppearanceChanged?.Invoke();
        }

        private void OnDisplayNameChanged(FixedString32Bytes _, FixedString32Bytes current)
        {
            DisplayNameChanged?.Invoke(current.ToString());
        }

        /// <summary>The character the approval stored for the owner; it was validated there.</summary>
        private CharacterChoice ResolveOwnerCharacter()
        {
            ApplicationEntryPoint entry = ApplicationEntryPoint.Singleton;
            if (entry != null && entry.ConnectionManager != null
                && entry.ConnectionManager.TryGetApprovedCharacter(OwnerClientId, out CharacterChoice approved))
            {
                return approved;
            }
            return CharacterChoice.Default;
        }
    }
}
