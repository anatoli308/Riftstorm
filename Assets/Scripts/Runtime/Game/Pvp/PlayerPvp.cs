using System;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Gameplay.Pvp;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Pvp
{
    /// <summary>What the owner of a player knows about his own PvP switches and timers.</summary>
    public struct PvpOwnerState : INetworkSerializable, IEquatable<PvpOwnerState>
    {
        /// <summary>The player switched PvP on himself.</summary>
        public bool PvpEnabled;

        /// <summary>Hardcore is on (also while its switch-off is pending).</summary>
        public bool HardcoreEnabled;

        /// <summary>Server time at which the flag ends by itself; 0 while a switch keeps it or no flag runs.</summary>
        public double FlagEndsAt;

        /// <summary>Server time at which a requested hardcore switch-off takes effect; 0 when none is pending.</summary>
        public double HardcoreEndsAt;

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref PvpEnabled);
            serializer.SerializeValue(ref HardcoreEnabled);
            serializer.SerializeValue(ref FlagEndsAt);
            serializer.SerializeValue(ref HardcoreEndsAt);
        }

        /// <inheritdoc/>
        public readonly bool Equals(PvpOwnerState other)
        {
            return PvpEnabled == other.PvpEnabled
                && HardcoreEnabled == other.HardcoreEnabled
                && FlagEndsAt.Equals(other.FlagEndsAt)
                && HardcoreEndsAt.Equals(other.HardcoreEndsAt);
        }

        /// <inheritdoc/>
        public override readonly bool Equals(object obj) => obj is PvpOwnerState other && Equals(other);

        /// <inheritdoc/>
        public override readonly int GetHashCode() => HashCode.Combine(PvpEnabled, HardcoreEnabled, FlagEndsAt, HardcoreEndsAt);
    }

    /// <summary>
    /// Open-world PvP state of a player. The server keeps the state and decides with
    /// <see cref="PvpRules"/>; every client reads <see cref="Mode"/>, the owner additionally his
    /// switches and timers. The owner sends requests; refusals come back through
    /// <see cref="PlayerItemActions.MessageReceived"/>. Must sit on the PlayerCharacter prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitStats))]
    public sealed class PlayerPvp : NetworkBehaviour
    {
        private const float TickIntervalSeconds = 0.25f;

        private readonly NetworkVariable<byte> m_Mode = new(
            value: (byte)PvpMode.None,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<PvpOwnerState> m_OwnerState = new(
            value: default,
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        private UnitStats m_Stats;
        private PlayerItemActions m_Messages;
        private PvpState m_State = PvpState.Initial;
        private float m_NextTickTime;

        /// <summary>Every peer: what observers see of this player.</summary>
        public PvpMode Mode => (PvpMode)m_Mode.Value;

        /// <summary>Every peer: other players may attack this player.</summary>
        public bool IsFlagged => Mode != PvpMode.None;

        /// <summary>Every peer: this player loses what he carries when he dies.</summary>
        public bool IsHardcore => Mode == PvpMode.Hardcore;

        /// <summary>Server and owner: the player switched PvP on himself.</summary>
        public bool IsPvpEnabled => m_OwnerState.Value.PvpEnabled;

        /// <summary>Server and owner: hardcore is on, also while its switch-off is pending.</summary>
        public bool IsHardcoreEnabled => m_OwnerState.Value.HardcoreEnabled;

        /// <summary>Server and owner: server time at which the flag ends by itself; 0 while a switch keeps it or no flag runs.</summary>
        public double FlagEndsAt => m_OwnerState.Value.FlagEndsAt;

        /// <summary>Server and owner: server time at which hardcore ends after a requested switch-off; 0 when none is pending.</summary>
        public double HardcoreEndsAt => m_OwnerState.Value.HardcoreEndsAt;

        /// <summary>Current server time in seconds, the clock of <see cref="FlagEndsAt"/> and <see cref="HardcoreEndsAt"/>.</summary>
        public double ServerTime => NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0;

        /// <summary>Every peer: <see cref="Mode"/> changed; argument is the new mode.</summary>
        public event Action<PvpMode> ModeChanged;

        /// <summary>Server and owner: a switch or a timer of the owner state changed.</summary>
        public event Action StateChanged;

        /// <summary>Every peer: a player appeared, left or changed his mode; drives lists of players.</summary>
        public static event Action RosterChanged;

        /// <summary>Owner: asks the server to switch PvP on or off.</summary>
        /// <param name="enabled">Requested position.</param>
        public void RequestSetPvp(bool enabled)
        {
            if (IsSpawned && IsOwner)
            {
                SetPvpServerRpc(enabled);
            }
        }

        /// <summary>Owner: asks the server to switch hardcore on or off.</summary>
        /// <param name="enabled">Requested position.</param>
        public void RequestSetHardcore(bool enabled)
        {
            if (IsSpawned && IsOwner)
            {
                SetHardcoreServerRpc(enabled);
            }
        }

        /// <summary>Server: this player harmed a flagged player or helped one in combat; his temporary flag runs anew.</summary>
        public void ServerNotePvpAction()
        {
            if (IsServer && IsSpawned)
            {
                ServerSetState(PvpRules.NotePvpAction(m_State, ServerTime, PvpSettings.Current));
            }
        }

        /// <summary>
        /// Server: sets the switches of a saved character. Timers are not saved: no temporary flag
        /// runs, and hardcore that was being switched off is simply on.
        /// </summary>
        /// <param name="pvpEnabled">Saved PvP switch.</param>
        /// <param name="hardcoreEnabled">Saved hardcore switch.</param>
        public void ServerRestoreSwitches(bool pvpEnabled, bool hardcoreEnabled)
        {
            if (IsServer && IsSpawned)
            {
                ServerSetState(new PvpState(pvpEnabled, hardcoreEnabled, 0.0, 0.0, double.NegativeInfinity));
            }
        }

        private void Awake()
        {
            m_Stats = GetComponent<UnitStats>();
            m_Messages = GetComponent<PlayerItemActions>();
            m_Stats.AttachPvp(this);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_Mode.OnValueChanged += OnModeValueChanged;
            m_OwnerState.OnValueChanged += OnOwnerStateValueChanged;
            if (IsServer)
            {
                m_Stats.OnServerDied += OnServerDied;
            }
            RosterChanged?.Invoke();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Mode.OnValueChanged -= OnModeValueChanged;
            m_OwnerState.OnValueChanged -= OnOwnerStateValueChanged;
            if (IsServer)
            {
                m_Stats.OnServerDied -= OnServerDied;
            }
            RosterChanged?.Invoke();
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.time < m_NextTickTime)
            {
                return;
            }
            m_NextTickTime = Time.time + TickIntervalSeconds;
            ServerSetState(PvpRules.Expire(m_State, ServerTime));
        }

        [ServerRpc]
        private void SetPvpServerRpc(bool enabled)
        {
            PvpState next = PvpRules.RequestSetPvp(
                m_State, enabled, ServerTime, m_Stats.IsDead, PvpSettings.Current, out PvpRequestResult result);
            ServerFinishRequest(next, result);
        }

        [ServerRpc]
        private void SetHardcoreServerRpc(bool enabled)
        {
            PvpState next = PvpRules.RequestSetHardcore(
                m_State, enabled, ServerTime, m_Stats.IsDead, m_Stats.IsInCombat, PvpSettings.Current, out PvpRequestResult result);
            ServerFinishRequest(next, result);
        }

        private void ServerFinishRequest(PvpState next, PvpRequestResult result)
        {
            ServerSetState(next);
            if (m_Messages != null)
            {
                m_Messages.ServerNotify(PvpRules.Message(result));
            }
        }

        private void ServerSetState(PvpState state)
        {
            m_State = state;
            double now = ServerTime;
            byte mode = (byte)PvpRules.ModeOf(state, now);
            if (m_Mode.Value != mode)
            {
                m_Mode.Value = mode;
            }
            PvpOwnerState ownerState = new()
            {
                PvpEnabled = state.PvpEnabled,
                HardcoreEnabled = PvpRules.IsHardcore(state, now),
                FlagEndsAt = PvpRules.FlagEndsAt(state, now),
                HardcoreEndsAt = state.HardcoreEnabled ? state.HardcoreEndsAt : 0.0,
            };
            if (!m_OwnerState.Value.Equals(ownerState))
            {
                m_OwnerState.Value = ownerState;
            }
        }

        private void OnServerDied(UnitStats killer)
        {
            PvpSettings settings = PvpSettings.Current;
            bool killedByPlayer = killer != null && killer != m_Stats && ((ICombatUnit)killer).IsPlayer;
            if (!PvpRules.DropsBelongingsOnDeath(PvpRules.IsHardcore(m_State, ServerTime), killedByPlayer, settings))
            {
                return;
            }
            ulong reservedFor = killedByPlayer && settings.LootReservedSeconds > 0f ? killer.OwnerClientId : GroundLootEntry.NoOwner;
            bool dropped = PlayerBelongings.ServerDropEverything(gameObject, reservedFor, settings);
            ServerSetState(PvpRules.AfterHardcoreDeath(m_State, settings));
            if ((dropped || settings.EndHardcoreOnDeath) && m_Messages != null)
            {
                m_Messages.ServerNotify(PvpRules.HardcoreDeathText(settings));
            }
        }

        private void OnModeValueChanged(byte previous, byte current)
        {
            ModeChanged?.Invoke((PvpMode)current);
            RosterChanged?.Invoke();
        }

        private void OnOwnerStateValueChanged(PvpOwnerState previous, PvpOwnerState current)
        {
            StateChanged?.Invoke();
        }
    }
}
