using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>What an action bar slot tells the player about pressing it right now.</summary>
    public enum ActionSlotState
    {
        /// <summary>The slot holds nothing.</summary>
        Empty = 0,
        /// <summary>A press would be accepted.</summary>
        Ready = 1,
        /// <summary>Everything fits, but a cooldown, the global cooldown or the swing timer runs.</summary>
        OnCooldown = 2,
        /// <summary>Not enough mana (or health for a health cost).</summary>
        NoMana = 3,
        /// <summary>The target is farther away than the range.</summary>
        OutOfRange = 4,
        /// <summary>The target is closer than the minimum range.</summary>
        TooClose = 5,
        /// <summary>No target, or the selected unit is not a valid target of this ability.</summary>
        NoTarget = 6,
        /// <summary>The caster cannot use it at all: dead, prevented, missing weapon, no item left.</summary>
        Unusable = 7,
    }

    /// <summary>
    /// Decides the state of an action bar slot with the checks the server uses for a cast
    /// (<see cref="SpellCaster.ValidateIgnoringCooldowns"/> on the target
    /// <see cref="SpellCastTargeting"/> picks). Display only; the server still decides every press.
    /// </summary>
    public static class ActionSlotStateRules
    {
        /// <summary>State of an ability slot.</summary>
        /// <param name="spell">Ability on the slot; <c>null</c> is unusable.</param>
        /// <param name="caster">The local player.</param>
        /// <param name="selected">Unit the player has selected, or <c>null</c>.</param>
        /// <param name="cooldownRemainingMs">Remaining time the slot shows as its cooldown; 0 when none runs.</param>
        public static ActionSlotState Evaluate(SpellTemplate spell, ICombatUnit caster, ICombatUnit selected, int cooldownRemainingMs)
        {
            if (spell == null || caster == null)
            {
                return ActionSlotState.Unusable;
            }
            ICombatUnit target = SpellCastTargeting.ResolvePrimaryTarget(caster, spell, selected);
            ActionSlotState state = FromCastResult(SpellCaster.ValidateIgnoringCooldowns(caster, spell, target));
            return state == ActionSlotState.Ready && cooldownRemainingMs > 0 ? ActionSlotState.OnCooldown : state;
        }

        /// <summary>State of an item slot: unusable without a piece in the inventory, else the state of the item's use spell.</summary>
        /// <param name="useSpell">Use spell of the item; <c>null</c> is unusable.</param>
        /// <param name="count">Pieces of the item in the inventory.</param>
        /// <param name="caster">The local player.</param>
        /// <param name="selected">Unit the player has selected, or <c>null</c>.</param>
        /// <param name="cooldownRemainingMs">Remaining time the slot shows as its cooldown; 0 when none runs.</param>
        public static ActionSlotState EvaluateItem(SpellTemplate useSpell, int count, ICombatUnit caster, ICombatUnit selected,
            int cooldownRemainingMs)
        {
            return count <= 0 ? ActionSlotState.Unusable : Evaluate(useSpell, caster, selected, cooldownRemainingMs);
        }

        /// <summary>Groups the reasons a cast can be refused into what the slot shows.</summary>
        /// <param name="result">Result of the cast validation without timers.</param>
        public static ActionSlotState FromCastResult(CastResult result)
        {
            switch (result)
            {
                case CastResult.Success:
                    return ActionSlotState.Ready;
                case CastResult.NotEnoughMana:
                case CastResult.NotEnoughHealth:
                    return ActionSlotState.NoMana;
                case CastResult.OutOfRange:
                    return ActionSlotState.OutOfRange;
                case CastResult.TooClose:
                    return ActionSlotState.TooClose;
                case CastResult.NoTarget:
                case CastResult.InvalidTarget:
                case CastResult.TargetDead:
                case CastResult.TargetSelf:
                case CastResult.TargetFriendly:
                case CastResult.TargetHostile:
                case CastResult.TargetInCombat:
                case CastResult.TargetAuraRequired:
                case CastResult.TargetStateRequired:
                    return ActionSlotState.NoTarget;
                default:
                    return ActionSlotState.Unusable;
            }
        }

        /// <summary>
        /// Which timer a slot shows: the longer one of its own cooldown and the timer it shares with
        /// other slots (global cooldown, or the swing timer for auto-attacks).
        /// </summary>
        /// <param name="ownRemainingMs">Remaining cooldown of the slot's spell.</param>
        /// <param name="ownTotalMs">Full cooldown of the slot's spell; 0 when unknown.</param>
        /// <param name="sharedRemainingMs">Remaining global cooldown or swing timer.</param>
        /// <param name="sharedTotalMs">Full length of that shared timer.</param>
        /// <param name="totalMs">Full length of the shown timer; 0 when none runs.</param>
        /// <returns>Remaining time of the shown timer; 0 when none runs.</returns>
        public static int ShownCooldown(int ownRemainingMs, int ownTotalMs, int sharedRemainingMs, int sharedTotalMs, out int totalMs)
        {
            if (ownRemainingMs > 0 && ownRemainingMs >= sharedRemainingMs)
            {
                totalMs = ownTotalMs > 0 ? ownTotalMs : ownRemainingMs;
                return ownRemainingMs;
            }
            if (sharedRemainingMs > 0)
            {
                totalMs = sharedTotalMs > 0 ? sharedTotalMs : sharedRemainingMs;
                return sharedRemainingMs;
            }
            totalMs = 0;
            return 0;
        }
    }
}
