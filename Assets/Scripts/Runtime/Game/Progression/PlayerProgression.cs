using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Gameplay.Progression;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Progression
{
    /// <summary>
    /// Server-authoritative character progression of a player: class, level, experience, stat
    /// and skill points, known abilities with their rank. Level and class are readable on every
    /// peer; everything else only on the server and the owning client. The rules live in
    /// <see cref="CharacterProgress"/>, <see cref="ExperienceRules"/> and <see cref="ProgressionTables"/>;
    /// this component replicates the state, validates requests and writes the resulting base
    /// values into <see cref="UnitStats"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitStats))]
    public sealed partial class PlayerProgression : NetworkBehaviour
    {
        /// <summary>Class of a player nobody chose a class for (Paladin).</summary>
        public const int DefaultClassId = 1;

        private static readonly IReadOnlyDictionary<int, int> s_NoSpells = new Dictionary<int, int>();

        private readonly NetworkVariable<byte> m_Level = new(
            value: 1,
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> m_ClassId = new(
            value: 0,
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
        private int m_PendingClassId = DefaultClassId;
        private bool m_MirrorsOwnerState;

        private UnitStats m_Stats;
        private PlayerCombat m_Combat;
        private PlayerSpellInput m_SpellInput;
        private FloatingCombatText m_FloatingText;

        // ---- Read API (every peer) ----

        /// <summary>Character level; correct on every peer.</summary>
        public int Level => m_Level.Value;

        /// <summary>Id of the class; 0 while unknown. Correct on every peer.</summary>
        public int ClassId => m_ClassId.Value;

        /// <summary>Display name of the class; empty while unknown.</summary>
        public string ClassName => CurrentClass != null ? CurrentClass.Name : string.Empty;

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

        /// <summary>Every peer: the class changed; argument is the new class id.</summary>
        public event Action<int> ClassChanged;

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

        private ClassArchetype CurrentClass => ProgressionTables.Current.FindClass(m_ClassId.Value);

        /// <summary>
        /// Server: chooses the class and starts the character at level 1. Before the network spawn
        /// the class is only remembered (repeatable); without a call <see cref="DefaultClassId"/>
        /// is used. After the spawn a different class restarts the character.
        /// </summary>
        /// <param name="classId">Id of the class from <c>progression/classes.json</c>.</param>
        public void ServerInitialise(int classId)
        {
            if (!IsSpawned)
            {
                m_PendingClassId = classId;
                return;
            }
            if (IsServer && classId != m_ClassId.Value)
            {
                ServerStartCharacter(classId);
            }
        }

        private void Awake()
        {
            m_Stats = GetComponent<UnitStats>();
            m_Combat = GetComponent<PlayerCombat>();
            m_SpellInput = GetComponent<PlayerSpellInput>();
            m_FloatingText = GetComponent<FloatingCombatText>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_OwnerClientIds[0] = OwnerClientId;
            m_OwnerRpcParams = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = m_OwnerClientIds } };
            m_Level.OnValueChanged += OnLevelValueChanged;
            m_ClassId.OnValueChanged += OnClassValueChanged;

            if (IsServer)
            {
                m_Progress = new CharacterProgress(ProgressionTables.Current, ProgressionRules.Current);
                ServerStartCharacter(m_PendingClassId);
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
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Level.OnValueChanged -= OnLevelValueChanged;
            m_ClassId.OnValueChanged -= OnClassValueChanged;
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
        /// gate and the action bar. Without class data nothing is gated.
        /// </summary>
        private void BindAbilityConsumers()
        {
            if (m_Progress == null || CurrentClass == null)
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

        private void OnClassValueChanged(byte previous, byte current)
        {
            if (!IsServer)
            {
                ApplyBaseValues();
            }
            ClassChanged?.Invoke(current);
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
        /// Writes level and class base values into <see cref="UnitStats"/>. Remote clients know no
        /// spent points and get the plain class values; health and mana are the same everywhere.
        /// </summary>
        private void ApplyBaseValues()
        {
            ClassArchetype archetype = CurrentClass;
            int level = m_Level.Value;
            if (archetype == null)
            {
                m_Stats.ApplyPlayerLevel(level);
                return;
            }
            PlayerBaseValues values = ProgressionTables.Current.BaseValues(archetype, level, m_Progress);
            m_Stats.ApplyPlayerBaseValues(level, in values);
        }

        // ---- Server state changes ----

        private void ServerStartCharacter(int classId)
        {
            ProgressionTables tables = ProgressionTables.Current;
            ClassArchetype archetype = tables.FindClass(classId) ?? tables.FindClass(DefaultClassId);
            if (archetype == null)
            {
                Debug.LogWarning($"[PlayerProgression] No class data for class {classId}; the prefab values stay active.", this);
            }
            m_ClassId.Value = archetype != null ? (byte)archetype.Id : (byte)0;
            m_Progress.Reset(archetype);
            ServerPublishAllSpells();
            ServerPublish();
            ServerRestoreVitals();
        }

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
