using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Progression;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Progression
{
    /// <summary>
    /// Server-authoritative character progression of a player: level, experience, stat and skill
    /// points, known abilities with their rank. There are no classes: every character starts
    /// from <see cref="CharacterStart"/>. The level is readable on every peer; everything else
    /// only on the server and the owning client. The rules live in
    /// <see cref="CharacterProgress"/>, <see cref="ExperienceRules"/> and <see cref="ProgressionTables"/>;
    /// this component replicates the state, validates requests and writes the resulting base
    /// values into <see cref="UnitStats"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitStats))]
    public sealed partial class PlayerProgression : NetworkBehaviour
    {
        private static readonly IReadOnlyDictionary<int, int> s_NoSpells = new Dictionary<int, int>();

        private readonly NetworkVariable<byte> m_Level = new(
            value: 1,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<OwnerProgressState> m_OwnerState = new(
            value: default,
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkList<KnownSpell> m_KnownSpells = new(
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly ulong[] m_OwnerClientIds = new ulong[1];
        private ClientRpcParams m_OwnerRpcParams;

        // Server: massgeblicher Stand. Owner-Client: Spiegel der replizierten Werte. Sonst null.
        private CharacterProgress m_Progress;
        private bool m_MirrorsOwnerState;

        private UnitStats m_Stats;
        private PlayerCombat m_Combat;
        private PlayerSpellInput m_SpellInput;
        private FloatingCombatText m_FloatingText;
        private PlayerIdentity m_Identity;

        // ---- Read API (every peer) ----

        /// <summary>Character level; correct on every peer.</summary>
        public int Level => m_Level.Value;

        /// <summary>Rank title of the current level; empty at level 1.</summary>
        public string Title => ProgressionTables.Current.GetLevel(Level).Title;

        /// <summary>Highest level of the level table.</summary>
        public int MaxLevel => ProgressionTables.Current.MaxLevel;

        // ---- Read API (server and owner; 0 / empty elsewhere) ----

        /// <summary>True on the server and the owning client, where experience, points and abilities are known.</summary>
        public bool HasOwnerData => m_Progress != null;

        /// <summary>Experience within the current level.</summary>
        public int Experience => m_Progress != null ? m_Progress.Experience : 0;

        /// <summary>Experience the current level needs for the next one; 0 at the highest level.</summary>
        public int ExperienceToNextLevel => m_Progress != null ? m_Progress.ExperienceToNextLevel : 0;

        /// <summary>Unspent stat points.</summary>
        public int UnspentStatPoints => m_Progress != null ? m_Progress.StatPoints : 0;

        /// <summary>Unspent skill points.</summary>
        public int UnspentSkillPoints => m_Progress != null ? m_Progress.SkillPoints : 0;

        /// <summary>Unspent talent points.</summary>
        public int UnspentTalentPoints => m_Progress != null ? m_Progress.TalentPoints : 0;

        /// <summary>Known abilities (spell entry to rank).</summary>
        public IReadOnlyDictionary<int, int> KnownSpells => m_Progress != null ? m_Progress.SpellRanks : s_NoSpells;

        /// <summary>Stat points spent on <paramref name="stat"/>.</summary>
        /// <param name="stat">Primary stat.</param>
        public int GetSpentPoints(PrimaryStat stat) => m_Progress != null ? m_Progress.GetSpentPoints(stat) : 0;

        /// <summary>True when the player knows the ability <paramref name="spellEntry"/>.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public bool IsSpellKnown(int spellEntry) => m_Progress != null && m_Progress.IsSpellKnown(spellEntry);

        /// <summary>Rank of the ability <paramref name="spellEntry"/>; 0 when it is not known.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public int GetSpellRank(int spellEntry) => m_Progress != null ? m_Progress.GetSpellRank(spellEntry) : 0;

        // ---- Events ----

        /// <summary>Every peer: the level changed; argument is the new level.</summary>
        public event Action<int> LevelChanged;

        /// <summary>Server and owner: experience, unspent or spent points changed.</summary>
        public event Action ProgressChanged;

        /// <summary>Server and owner: an ability was learned or its rank changed.</summary>
        public event Action KnownSpellsChanged;

        /// <summary>Owner: experience gained; argument is the amount.</summary>
        public event Action<int> ExperienceGained;

        /// <summary>Every client that sees the player: a level-up happened; argument is the new level.</summary>
        public event Action<int> LeveledUp;

        /// <summary>Owner: the server refused a spend, learn or rank request.</summary>
        public event Action<ProgressionResult> RequestRefused;

        internal UnitStats Stats => m_Stats;

        /// <summary>
        /// Server: makes the character a fresh level 1 character (starting points, always known
        /// abilities, full health and mana). Every spawn starts this way; a saved character
        /// replaces it afterwards (<see cref="ServerRestoreProgress"/>).
        /// </summary>
        private void ServerStartFreshCharacter()
        {
            m_Progress.Reset(CharacterStart.Current);
            ServerPublishAllSpells();
            ServerPublish();
            ServerRestoreVitals();
        }

        private void Awake()
        {
            m_Stats = GetComponent<UnitStats>();
            m_Combat = GetComponent<PlayerCombat>();
            m_SpellInput = GetComponent<PlayerSpellInput>();
            m_FloatingText = GetComponent<FloatingCombatText>();
            m_Identity = GetComponent<PlayerIdentity>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_OwnerClientIds[0] = OwnerClientId;
            m_OwnerRpcParams = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = m_OwnerClientIds } };
            m_Level.OnValueChanged += OnLevelValueChanged;

            if (IsServer)
            {
                m_Progress = new CharacterProgress(ProgressionTables.Current, ProgressionRules.Current);
                ServerStartFreshCharacter();
                KillExperienceService.Register(this);
            }
            else if (IsOwner)
            {
                m_Progress = new CharacterProgress(ProgressionTables.Current, ProgressionRules.Current);
                m_MirrorsOwnerState = true;
                m_OwnerState.OnValueChanged += OnOwnerStateValueChanged;
                m_KnownSpells.OnListChanged += OnKnownSpellListChanged;
                MirrorKnownSpells();
                MirrorOwnerState();
            }
            else
            {
                ApplyBaseValues();
            }
            BindAbilityConsumers();
            // Erst jetzt kennt die Einheit ihre Raenge (Rang-Quelle gebunden).
            ServerSyncPassives();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Level.OnValueChanged -= OnLevelValueChanged;
            if (m_MirrorsOwnerState)
            {
                m_OwnerState.OnValueChanged -= OnOwnerStateValueChanged;
                m_KnownSpells.OnListChanged -= OnKnownSpellListChanged;
                m_MirrorsOwnerState = false;
            }
            if (IsServer)
            {
                KillExperienceService.Unregister(this);
            }
            UnbindAbilityConsumers();
            m_Progress = null;
        }

        /// <summary>
        /// Server and owner: ranks and known abilities drive spell formulas, tooltips, the cast
        /// gate and the action bar. Depends on no data lookup: remote peers have no progress.
        /// </summary>
        private void BindAbilityConsumers()
        {
            if (m_Progress == null)
            {
                return;
            }
            if (m_Combat != null)
            {
                m_Combat.SetSpellRankSource(GetSpellRank);
                m_Combat.SetKnownSpellCheck(IsSpellKnown);
            }
            if (IsOwner && m_SpellInput != null)
            {
                m_SpellInput.SetKnownSpellFilter(IsSpellKnown);
            }
        }

        private void UnbindAbilityConsumers()
        {
            if (m_Combat != null)
            {
                m_Combat.SetSpellRankSource(null);
                m_Combat.SetKnownSpellCheck(null);
            }
            if (m_SpellInput != null)
            {
                m_SpellInput.SetKnownSpellFilter(null);
            }
        }

        // ---- Replication ----

        private void OnLevelValueChanged(byte previous, byte current)
        {
            if (!IsServer)
            {
                MirrorOwnerState();
            }
            LevelChanged?.Invoke(current);
        }

        private void OnOwnerStateValueChanged(OwnerProgressState previous, OwnerProgressState current)
        {
            MirrorOwnerState();
        }

        private void OnKnownSpellListChanged(NetworkListEvent<KnownSpell> change)
        {
            MirrorKnownSpells();
            NotifyKnownSpellsChanged();
        }

        /// <summary>Client: takes over the replicated values and derives the base values from them.</summary>
        private void MirrorOwnerState()
        {
            if (m_MirrorsOwnerState)
            {
                m_OwnerState.Value.CopyTo(m_Progress, m_Level.Value);
            }
            ApplyBaseValues();
            if (m_MirrorsOwnerState)
            {
                ProgressChanged?.Invoke();
            }
        }

        private void MirrorKnownSpells()
        {
            m_Progress.ClearSpells();
            for (int index = 0; index < m_KnownSpells.Count; index++)
            {
                KnownSpell spell = m_KnownSpells[index];
                m_Progress.RestoreSpell(spell.Entry, spell.Rank);
            }
        }

        private void NotifyKnownSpellsChanged()
        {
            if (IsOwner && m_SpellInput != null)
            {
                m_SpellInput.ClearUnknownSpells();
            }
            KnownSpellsChanged?.Invoke();
        }

        /// <summary>
        /// Writes the base values of the level into <see cref="UnitStats"/>. Remote clients know no
        /// spent points and get the plain start values; health and mana are the same everywhere.
        /// </summary>
        private void ApplyBaseValues()
        {
            int level = m_Level.Value;
            PlayerBaseValues values = ProgressionTables.Current.BaseValues(CharacterStart.Current, level, m_Progress);
            m_Stats.ApplyPlayerBaseValues(level, in values);
        }

        // ---- Server state changes ----

        /// <summary>Server: replicates level, experience and points and recomputes the base values.</summary>
        private void ServerPublish()
        {
            if (m_Level.Value != m_Progress.Level)
            {
                m_Level.Value = (byte)m_Progress.Level;
            }
            OwnerProgressState state = OwnerProgressState.From(m_Progress);
            if (!m_OwnerState.Value.Equals(state))
            {
                m_OwnerState.Value = state;
            }
            ApplyBaseValues();
            ProgressChanged?.Invoke();
        }

        private void ServerPublishAllSpells()
        {
            m_KnownSpells.Clear();
            foreach (KeyValuePair<int, int> spell in m_Progress.SpellRanks)
            {
                m_KnownSpells.Add(new KnownSpell(spell.Key, spell.Value));
            }
            NotifyKnownSpellsChanged();
        }

        private void ServerPublishSpell(int spellEntry)
        {
            KnownSpell value = new(spellEntry, m_Progress.GetSpellRank(spellEntry));
            int index = 0;
            while (index < m_KnownSpells.Count && m_KnownSpells[index].Entry != spellEntry)
            {
                index++;
            }
            if (index < m_KnownSpells.Count)
            {
                m_KnownSpells[index] = value;
            }
            else
            {
                m_KnownSpells.Add(value);
            }
            ServerApplyPassive(spellEntry);
            NotifyKnownSpellsChanged();
        }

        private void ServerRestoreVitals()
        {
            if (m_Stats.IsDead)
            {
                return;
            }
            m_Stats.ServerResetHp();
            m_Stats.ServerResetMana();
        }
    }
}
