namespace Riftstorm.Game.Npc
{
    /// <summary>How an NPC in combat fights its target in the current tick.</summary>
    public enum NpcAttackStance
    {
        /// <summary>Chase the target into melee range and swing.</summary>
        Melee = 0,
        /// <summary>Stand and attack with the ranged attack spell.</summary>
        RangedHold = 1,
        /// <summary>Walk towards the target until the ranged attack can reach it.</summary>
        RangedApproach = 2,
    }

    /// <summary>Everything <see cref="NpcAttackStanceRules.Decide"/> needs; distances and ranges in map cells.</summary>
    public readonly struct NpcAttackStanceInput
    {
        /// <summary>Whether the NPC owns a ranged attack spell at all.</summary>
        public bool HasRangedAttack { get; }

        /// <summary>Whether the ranged attack can be cast right now (mana, mechanics), range aside.</summary>
        public bool Castable { get; }

        /// <summary>Distance between the feet of NPC and target.</summary>
        public float DistanceCells { get; }

        /// <summary>Melee range of the NPC.</summary>
        public float MeleeRangeCells { get; }

        /// <summary>Largest range of the ranged attack spell.</summary>
        public float RangeCells { get; }

        /// <summary>Smallest range of the ranged attack spell; zero when it has none.</summary>
        public float RangeMinCells { get; }

        /// <summary>Whether the straight line to the target is free of obstacles.</summary>
        public bool LineFree { get; }

        /// <summary>Whether the NPC already stood in <see cref="NpcAttackStance.RangedHold"/> in the last tick.</summary>
        public bool WasHolding { get; }

        /// <summary>Creates the input of one decision.</summary>
        public NpcAttackStanceInput(bool hasRangedAttack, bool castable, float distanceCells, float meleeRangeCells,
            float rangeCells, float rangeMinCells, bool lineFree, bool wasHolding)
        {
            HasRangedAttack = hasRangedAttack;
            Castable = castable;
            DistanceCells = distanceCells;
            MeleeRangeCells = meleeRangeCells;
            RangeCells = rangeCells;
            RangeMinCells = rangeMinCells;
            LineFree = lineFree;
            WasHolding = wasHolding;
        }
    }

    /// <summary>
    /// Rules of the basic attack of an NPC: which spell is its ranged attack and whether it
    /// fights at range or in melee. An NPC never moves away from its target.
    /// </summary>
    public static class NpcAttackStanceRules
    {
        /// <summary>Spell "Ranged Attack": the shot of an NPC that carries a ranged weapon.</summary>
        public const int RangedAutoAttackSpellId = 82;

        /// <summary>An approaching NPC stops at this share of the spell range, so a small step of the target does not move it again.</summary>
        public static float StopRangeFraction => NpcTuning.Current.RangedStopRangeFraction;

        /// <summary>
        /// Spell an NPC attacks with from a distance, or 0 for a pure melee NPC. Casters and ranged
        /// NPCs use their <c>spell_primary</c>; any NPC with a ranged weapon shoots with
        /// <see cref="RangedAutoAttackSpellId"/>.
        /// </summary>
        /// <param name="aiType">Combat style of the template.</param>
        /// <param name="spellPrimary">Template field <c>spell_primary</c>; zero or less when unset.</param>
        /// <param name="rangedWeaponValue">Template field <c>ranged_weapon_value</c>.</param>
        public static int RangedAttackSpell(NpcAiType aiType, int spellPrimary, int rangedWeaponValue)
        {
            bool fightsAtRange = aiType == NpcAiType.Caster || aiType == NpcAiType.Ranged;
            if (fightsAtRange && spellPrimary > 0)
            {
                return spellPrimary;
            }
            return rangedWeaponValue > 0 ? RangedAutoAttackSpellId : 0;
        }

        /// <summary>
        /// Ranged weapon damage of an NPC. A template without a <c>ranged_weapon_value</c> of its
        /// own shoots and throws with its melee weapon value; otherwise a ranged attack spell
        /// (basic attack or a slot such as Throw Weapon) would deal no weapon damage.
        /// </summary>
        /// <param name="template">Template of the NPC.</param>
        /// <param name="meleeWeaponValue">Melee weapon damage the NPC uses, defaults applied.</param>
        public static int RangedWeaponValue(NpcTemplate template, int meleeWeaponValue)
        {
            return template.RangedWeaponValue > 0 ? template.RangedWeaponValue : meleeWeaponValue;
        }

        /// <summary>
        /// Seconds between the starts of two ranged attacks: the template's <c>ranged_speed</c>
        /// when it is set, otherwise <paramref name="fallbackSeconds"/>.
        /// </summary>
        /// <param name="rangedSpeedMs">Template field <c>ranged_speed</c> in milliseconds.</param>
        /// <param name="fallbackSeconds">Cadence of a template without ranged speed.</param>
        public static float CadenceSeconds(float rangedSpeedMs, float fallbackSeconds)
        {
            return rangedSpeedMs > 0f ? rangedSpeedMs / 1000f : fallbackSeconds;
        }

        /// <summary>
        /// Decides the stance for one tick. Melee wins when there is no usable ranged attack, when
        /// the target stands in melee range or closer than the minimum range. Otherwise the NPC
        /// holds once the target is inside <see cref="StopRangeFraction"/> of the range with a free
        /// line, keeps holding up to the full range, and approaches in every other case.
        /// </summary>
        public static NpcAttackStance Decide(in NpcAttackStanceInput input)
        {
            if (!input.HasRangedAttack || !input.Castable)
            {
                return NpcAttackStance.Melee;
            }
            if (input.DistanceCells <= input.MeleeRangeCells)
            {
                return NpcAttackStance.Melee;
            }
            if (input.RangeMinCells > 0f && input.DistanceCells < input.RangeMinCells)
            {
                return NpcAttackStance.Melee;
            }
            float reach = input.WasHolding ? input.RangeCells : input.RangeCells * StopRangeFraction;
            return input.LineFree && input.DistanceCells <= reach
                ? NpcAttackStance.RangedHold
                : NpcAttackStance.RangedApproach;
        }
    }
}
