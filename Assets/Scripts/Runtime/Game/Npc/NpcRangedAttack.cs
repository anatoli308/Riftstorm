using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Ranged basic attack of one NPC: the spell it attacks with from a distance, its ranges in
    /// map cells and the time of the next attack. An NPC without such a spell fights in melee.
    /// </summary>
    public sealed class NpcRangedAttack
    {
        /// <summary>Seconds between two checks whether the attack can be cast; the check evaluates the mana formula.</summary>
        public const float CastableCheckIntervalSeconds = 0.25f;

        private float m_CadenceSeconds;
        private float m_NextAttackAt;
        private float m_NextCastableCheckAt;

        /// <summary>Spell of the ranged attack, or <c>null</c> for a pure melee NPC.</summary>
        public SpellTemplate Spell { get; private set; }

        /// <summary>Largest range of the attack in map cells.</summary>
        public float RangeCells { get; private set; }

        /// <summary>Smallest range of the attack in map cells; zero when the spell has none.</summary>
        public float RangeMinCells { get; private set; }

        /// <summary>True while the NPC stands and attacks from a distance.</summary>
        public bool IsHolding { get; private set; }

        /// <summary>Result of the last castability check (<see cref="SetCastable"/>).</summary>
        public bool IsCastable { get; private set; }

        /// <summary>Takes over the attack spell and its cadence; <c>null</c> switches the ranged attack off.</summary>
        /// <param name="spell">Spell of the ranged attack or <c>null</c>.</param>
        /// <param name="cadenceSeconds">Seconds between the starts of two attacks.</param>
        /// <param name="caster">NPC that attacks; its rank scales the range like the server validation does.</param>
        public void Configure(SpellTemplate spell, float cadenceSeconds, ICombatUnit caster = null)
        {
            Spell = spell;
            m_CadenceSeconds = cadenceSeconds;
            RangeCells = spell != null ? NpcSpellTargeting.RangeCells(spell, caster) : 0f;
            RangeMinCells = spell != null ? SpellUtils.RangeToCells(spell.RangeMin) : 0f;
            Reset();
        }

        /// <summary>Forgets stance and timers, e.g. when a fight starts or ends.</summary>
        public void Reset()
        {
            IsHolding = false;
            IsCastable = false;
            m_NextAttackAt = 0f;
            m_NextCastableCheckAt = 0f;
        }

        /// <summary>True when the castability of the attack has to be checked again.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool NeedsCastableCheck(float now)
        {
            return Spell != null && now >= m_NextCastableCheckAt;
        }

        /// <summary>Stores whether the attack can be cast right now (mana, mechanics), range aside.</summary>
        /// <param name="castable">Result of the check.</param>
        /// <param name="now">Current time in seconds.</param>
        public void SetCastable(bool castable, float now)
        {
            IsCastable = castable;
            m_NextCastableCheckAt = now + CastableCheckIntervalSeconds;
        }

        /// <summary>Decides the stance against a target and remembers whether the NPC now holds.</summary>
        /// <param name="distanceCells">Distance to the target in map cells.</param>
        /// <param name="meleeRangeCells">Melee range of the NPC in map cells.</param>
        /// <param name="lineFree">Whether the straight line to the target is free of obstacles.</param>
        public NpcAttackStance Decide(float distanceCells, float meleeRangeCells, bool lineFree)
        {
            NpcAttackStance stance = NpcAttackStanceRules.Decide(new NpcAttackStanceInput(
                Spell != null, IsCastable, distanceCells, meleeRangeCells, RangeCells, RangeMinCells, lineFree, IsHolding));
            IsHolding = stance == NpcAttackStance.RangedHold;
            return stance;
        }

        /// <summary>True when the next attack may start.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool IsDue(float now)
        {
            return Spell != null && now >= m_NextAttackAt;
        }

        /// <summary>Starts the cadence after an attack was begun or attempted.</summary>
        /// <param name="now">Current time in seconds.</param>
        public void MarkStarted(float now)
        {
            m_NextAttackAt = now + m_CadenceSeconds;
        }
    }
}
