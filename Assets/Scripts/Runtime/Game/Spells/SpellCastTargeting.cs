using Riftstorm.Game.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Which unit a cast goes to when the player presses an ability: the selected unit, or the
    /// caster for spells that default to him. The server decides with it; the action bar uses
    /// the same rule to show whether an ability would find a target.
    /// </summary>
    public static class SpellCastTargeting
    {
        /// <summary>
        /// Without a selection, self-only spells and purely friendly spells go to the caster.
        /// With a hostile selection, a purely friendly spell goes to the caster instead of failing.
        /// Spells that can also hit hostile units keep the selection as it is.
        /// </summary>
        /// <param name="caster">Casting unit.</param>
        /// <param name="spell">Spell to cast.</param>
        /// <param name="selected">Unit the caster has selected, or <c>null</c>.</param>
        /// <returns>The primary target, or <c>null</c> when there is none.</returns>
        public static ICombatUnit ResolvePrimaryTarget(ICombatUnit caster, SpellTemplate spell, ICombatUnit selected)
        {
            bool friendlyOnly = SpellUtils.CanTargetFriendly(spell) && !SpellUtils.CanTargetHostile(spell);
            if (selected == null)
            {
                return SpellUtils.IsSelfOnly(spell) || friendlyOnly ? caster : null;
            }
            if (friendlyOnly && !ReferenceEquals(selected, caster) && caster != null && selected.FactionId != caster.FactionId)
            {
                return caster;
            }
            return selected;
        }
    }
}
