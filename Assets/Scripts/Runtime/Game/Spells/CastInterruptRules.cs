using System;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Bitmaske aus <c>spell_template.cast_interrupt_flags</c>: Bit =
    /// <c>1 &lt;&lt; (InterruptCause - 1)</c> aus <c>SpellDefines.h</c>.
    /// </summary>
    [Flags]
    public enum CastInterruptFlag
    {
        None = 0,
        /// <summary>Nicht ausgewertet.</summary>
        StartCasting = 1 << 2,
        /// <summary>
        /// Eigene Bewegung bricht den Cast ab. Ohne das Bit haelt der Cast den Caster fest,
        /// siehe <see cref="CastInterruptRules.HoldsCasterInPlace"/>.
        /// </summary>
        Movement = 1 << 3,
        /// <summary>Nicht ausgewertet.</summary>
        DisruptMechanic = 1 << 4,
        /// <summary>Jeder erlittene Schaden bricht den Cast ab.</summary>
        DamageTaken = 1 << 5,
        /// <summary>Nur direkter Schaden bricht den Cast ab, DoT-Ticks nicht.</summary>
        DirectDamageTaken = 1 << 6,
    }

    /// <summary>
    /// Entscheidet, ob ein laufender Cast abbricht. Gilt fuer Spieler und NPCs; die
    /// Einheit wendet das Ergebnis ueber <c>UnitStats</c> an.
    /// </summary>
    public static class CastInterruptRules
    {
        /// <summary>
        /// Grund, aus dem ein laufender Cast von <paramref name="spell"/> unter den aktiven
        /// Mechaniken abbricht, sonst <see cref="CastResult.Success"/>. Ein Cast bricht genau
        /// dann ab, wenn er jetzt nicht mehr begonnen werden duerfte.
        /// </summary>
        /// <param name="spell">Spell des laufenden Casts.</param>
        /// <param name="mechanicMask">Aktive Mechaniken des Casters (<see cref="MechanicMasks"/>).</param>
        public static CastResult InterruptedByMechanics(SpellTemplate spell, int mechanicMask)
        {
            return SpellMechanicRules.CheckCaster(spell, mechanicMask);
        }

        /// <summary>True, wenn erlittener Schaden den laufenden Cast von <paramref name="spell"/> abbricht.</summary>
        /// <param name="spell">Spell des laufenden Casts.</param>
        /// <param name="periodicDamage">True fuer den Tick einer periodischen Aura.</param>
        public static bool InterruptedByDamage(SpellTemplate spell, bool periodicDamage)
        {
            CastInterruptFlag flags = (CastInterruptFlag)spell.CastInterruptFlags;
            if ((flags & CastInterruptFlag.DamageTaken) != 0)
            {
                return true;
            }
            return !periodicDamage && (flags & CastInterruptFlag.DirectDamageTaken) != 0;
        }

        /// <summary>
        /// True, wenn eigene Bewegung den laufenden Cast von <paramref name="spell"/> abbricht:
        /// der Spell traegt <see cref="CastInterruptFlag.Movement"/> und nicht
        /// <see cref="SpellAttributes.CanMoveWhileCasting"/>.
        /// </summary>
        public static bool InterruptedByMovement(SpellTemplate spell)
        {
            CastInterruptFlag flags = (CastInterruptFlag)spell.CastInterruptFlags;
            return (flags & CastInterruptFlag.Movement) != 0
                && (spell.Attributes & SpellAttributes.CanMoveWhileCasting) == 0;
        }

        /// <summary>
        /// True, wenn ein Cast von <paramref name="spell"/> den Caster an seinem Platz haelt:
        /// der Spell hat eine Cast-Zeit, traegt weder <see cref="CastInterruptFlag.Movement"/>
        /// noch <see cref="SpellAttributes.CanMoveWhileCasting"/>. Server und
        /// Owner-Vorhersage wenden waehrenddessen keine Bewegungseingabe an.
        /// </summary>
        public static bool HoldsCasterInPlace(SpellTemplate spell)
        {
            return spell.CastTime > 0
                && (spell.Attributes & SpellAttributes.CanMoveWhileCasting) == 0
                && !InterruptedByMovement(spell);
        }
    }
}
