using System.Collections.Generic;

namespace Riftstorm.Game.Spells
{
    /// <summary>Ereignis am Traeger einer Aura, das sie vorzeitig entfernen kann.</summary>
    public enum AuraInterruptCause
    {
        /// <summary>Der Traeger beginnt einen Cast.</summary>
        CastStart,
        /// <summary>Der Traeger bewegt sich aus eigener Kraft.</summary>
        Movement,
        /// <summary>Der Traeger erleidet direkten Schaden.</summary>
        DirectDamageTaken,
        /// <summary>Der Traeger erleidet den Tick einer periodischen Aura.</summary>
        PeriodicDamageTaken,
        /// <summary>Der Traeger teilt Schaden aus.</summary>
        DamageDealt,
    }

    /// <summary>
    /// Entscheidet, welches Ereignis eine Aura entfernt: aus <see cref="Aura.InterruptFlags"/>
    /// und aus der Mechanik, die sie traegt.
    /// </summary>
    public static class AuraInterruptRules
    {
        /// <summary>Flags, die durch <paramref name="cause"/> gebrochen werden.</summary>
        public static AuraInterruptFlag FlagsBrokenBy(AuraInterruptCause cause)
        {
            switch (cause)
            {
                case AuraInterruptCause.CastStart:
                    return AuraInterruptFlag.OnCastStart;
                case AuraInterruptCause.Movement:
                    return AuraInterruptFlag.OnMovement;
                case AuraInterruptCause.DirectDamageTaken:
                    return AuraInterruptFlag.OnDamageTaken | AuraInterruptFlag.OnDirectDamageTaken;
                case AuraInterruptCause.PeriodicDamageTaken:
                    return AuraInterruptFlag.OnDamageTaken;
                case AuraInterruptCause.DamageDealt:
                    return AuraInterruptFlag.OnDamageDealt;
                default:
                    return AuraInterruptFlag.None;
            }
        }

        /// <summary>True, wenn <paramref name="cause"/> eine Aura mit <paramref name="flags"/> entfernt.</summary>
        public static bool Breaks(AuraInterruptFlag flags, AuraInterruptCause cause)
        {
            return (flags & FlagsBrokenBy(cause)) != 0;
        }

        /// <summary>
        /// Flags, die eine Mechanik unabhaengig von den Spell-Daten mitbringt: Schlaf endet
        /// durch jeden Schaden, Stealth durch einen Cast oder ausgeteilten Schaden.
        /// </summary>
        public static AuraInterruptFlag ImpliedBy(Mechanic mechanic)
        {
            switch (mechanic)
            {
                case Mechanic.Sleep:
                    return AuraInterruptFlag.OnDamageTaken;
                case Mechanic.Stealth:
                    return AuraInterruptFlag.OnCastStart | AuraInterruptFlag.OnDamageDealt;
                default:
                    return AuraInterruptFlag.None;
            }
        }

        /// <summary>Vereinigung der Flags aller <paramref name="auras"/>.</summary>
        public static AuraInterruptFlag CombinedFlags(IReadOnlyList<Aura> auras)
        {
            AuraInterruptFlag flags = AuraInterruptFlag.None;
            for (int i = 0; i < auras.Count; i++)
            {
                flags |= auras[i].InterruptFlags;
            }
            return flags;
        }
    }
}
