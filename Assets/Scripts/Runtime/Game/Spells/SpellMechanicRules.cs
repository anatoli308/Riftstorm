namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Entscheidet, welche Mechanik auf dem Caster einen Spell verhindert. Dieselbe Regel
    /// gilt beim Cast-Start (<see cref="SpellCaster"/>) und fuer einen laufenden Cast
    /// (<see cref="CastInterruptRules"/>).
    /// </summary>
    /// <remarks>
    /// Stun, Sleep, Incapacitated, Polymorph und Fear verhindern jeden Spell ohne das
    /// passende <c>Ignore*</c>-Attribut. Silence, Pacify und Root verhindern nur Spells,
    /// deren <see cref="SpellTemplate.PreventionType"/> das Bit der Mechanik traegt
    /// (<see cref="MechanicMasks"/>). Die uebrigen Bits der Daten (1, 8192) haben keine
    /// bekannte Bedeutung und werden ignoriert.
    /// </remarks>
    public static class SpellMechanicRules
    {
        /// <summary>
        /// Liefert den Grund, aus dem <paramref name="spell"/> unter den aktiven Mechaniken
        /// nicht gecastet werden darf, sonst <see cref="CastResult.Success"/>.
        /// </summary>
        /// <param name="spell">Zu pruefender Spell.</param>
        /// <param name="mechanicMask">Aktive Mechaniken des Casters (<see cref="MechanicMasks"/>).</param>
        public static CastResult CheckCaster(SpellTemplate spell, int mechanicMask)
        {
            if (mechanicMask == 0)
            {
                return CastResult.Success;
            }

            SpellAttributes attributes = spell.Attributes;
            if (Blocks(mechanicMask, MechanicMasks.Stun, attributes, SpellAttributes.IgnoreStun))
            {
                return CastResult.CasterStunned;
            }
            if (Blocks(mechanicMask, MechanicMasks.Sleep, attributes, SpellAttributes.IgnoreSleep))
            {
                return CastResult.CasterSleeping;
            }
            if (Blocks(mechanicMask, MechanicMasks.Incapacitated, attributes, SpellAttributes.IgnoreIncapacitated))
            {
                return CastResult.CasterIncapacitated;
            }
            if (Blocks(mechanicMask, MechanicMasks.Polymorph, attributes, SpellAttributes.IgnorePolymorph))
            {
                return CastResult.CasterPolymorphed;
            }
            if (Blocks(mechanicMask, MechanicMasks.Fear, attributes, SpellAttributes.IgnoreFear))
            {
                return CastResult.CasterFeared;
            }

            if ((mechanicMask & MechanicMasks.Silence) != 0 && IsSubjectTo(spell, Mechanic.Silence))
            {
                return CastResult.CasterSilenced;
            }
            if ((mechanicMask & MechanicMasks.Pacify) != 0 && IsSubjectTo(spell, Mechanic.Pacify))
            {
                return CastResult.CasterPacified;
            }
            if ((mechanicMask & MechanicMasks.Root) != 0 && IsSubjectTo(spell, Mechanic.Root))
            {
                return CastResult.CasterRooted;
            }
            return CastResult.Success;
        }

        /// <summary>
        /// True, wenn <paramref name="spell"/> laut <see cref="SpellTemplate.PreventionType"/>
        /// von <paramref name="mechanic"/> verhindert wird. Auto-Attacks unterliegen Pacify
        /// auch ohne das Bit.
        /// </summary>
        public static bool IsSubjectTo(SpellTemplate spell, Mechanic mechanic)
        {
            if ((spell.PreventionType & MechanicMasks.Of(mechanic)) != 0)
            {
                return true;
            }
            return mechanic == Mechanic.Pacify && IsAutoAttack(spell);
        }

        /// <summary>True fuer Spells mit einem <see cref="SpellEffect.MeleeAtk"/>- oder <see cref="SpellEffect.RangedAtk"/>-Slot.</summary>
        public static bool IsAutoAttack(SpellTemplate spell)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellEffect effect = spell.GetEffect(slot).Effect;
                if (effect == SpellEffect.MeleeAtk || effect == SpellEffect.RangedAtk)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Blocks(int mechanicMask, int mechanicBit, SpellAttributes attributes, SpellAttributes ignore)
        {
            return (mechanicMask & mechanicBit) != 0 && (attributes & ignore) == 0;
        }
    }
}
