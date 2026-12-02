using System.Collections.Generic;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Bitmasken ueber <see cref="Mechanic"/>: Bit = <c>1 &lt;&lt; (Mechanic - 1)</c>. Dieselbe
    /// Kodierung nutzen <c>mechanic_immune_mask</c>, <c>prevention_type</c> und
    /// <see cref="AuraType.MechanicImmunity"/>-Auren.
    /// </summary>
    public static class MechanicMasks
    {
        /// <summary>Bit von <see cref="Mechanic.Pacify"/>.</summary>
        public const int Pacify = 1 << ((int)Mechanic.Pacify - 1);
        /// <summary>Bit von <see cref="Mechanic.Fear"/>.</summary>
        public const int Fear = 1 << ((int)Mechanic.Fear - 1);
        /// <summary>Bit von <see cref="Mechanic.Root"/>.</summary>
        public const int Root = 1 << ((int)Mechanic.Root - 1);
        /// <summary>Bit von <see cref="Mechanic.Silence"/>.</summary>
        public const int Silence = 1 << ((int)Mechanic.Silence - 1);
        /// <summary>Bit von <see cref="Mechanic.Sleep"/>.</summary>
        public const int Sleep = 1 << ((int)Mechanic.Sleep - 1);
        /// <summary>Bit von <see cref="Mechanic.Stun"/>.</summary>
        public const int Stun = 1 << ((int)Mechanic.Stun - 1);
        /// <summary>Bit von <see cref="Mechanic.Incapacitated"/>.</summary>
        public const int Incapacitated = 1 << ((int)Mechanic.Incapacitated - 1);
        /// <summary>Bit von <see cref="Mechanic.Polymorph"/>.</summary>
        public const int Polymorph = 1 << ((int)Mechanic.Polymorph - 1);
        /// <summary>Bit von <see cref="Mechanic.Stealth"/>.</summary>
        public const int Stealth = 1 << ((int)Mechanic.Stealth - 1);

        /// <summary>Mechaniken, unter denen eine Einheit sich weder bewegt noch angreift noch castet.</summary>
        public const int Incapacitating = Stun | Sleep | Incapacitated | Polymorph;
        /// <summary>Mechaniken, die <see cref="AuraManager.IsSilenced"/> ergeben.</summary>
        public const int Silencing = Silence | Incapacitated | Polymorph;
        /// <summary>Mechaniken, die <see cref="AuraManager.IsRooted"/> ergeben.</summary>
        public const int Rooting = Root | Incapacitated | Polymorph;

        /// <summary>Bit einer Mechanik; 0 fuer <see cref="Mechanic.None"/> und ungueltige Werte.</summary>
        public static int Of(Mechanic mechanic)
        {
            int index = (int)mechanic;
            return index >= 1 && index <= 31 ? 1 << (index - 1) : 0;
        }

        /// <summary>
        /// Mechanik eines Aura-Effekts: <see cref="AuraType.InflictMechanic"/> traegt sie in
        /// <see cref="AuraEffect.MiscValue"/>, die dedizierten Typen Stun/Root/Silence stehen
        /// fuer sich. Alle anderen Effekte liefern <see cref="Mechanic.None"/>.
        /// </summary>
        public static Mechanic MechanicOf(AuraEffect effect)
        {
            switch (effect.AuraType)
            {
                case AuraType.InflictMechanic:
                    return (Mechanic)effect.MiscValue;
                case AuraType.Stun:
                    return Mechanic.Stun;
                case AuraType.Root:
                    return Mechanic.Root;
                case AuraType.Silence:
                    return Mechanic.Silence;
                default:
                    return Mechanic.None;
            }
        }

        /// <summary>Vereinigung der Mechaniken aller Effekte von <paramref name="aura"/>.</summary>
        public static int OfAura(Aura aura)
        {
            int mask = 0;
            List<AuraEffect> effects = aura.Effects;
            for (int e = 0; e < effects.Count; e++)
            {
                mask |= Of(MechanicOf(effects[e]));
            }
            return mask;
        }

        /// <summary>Vereinigung der Mechaniken aller Effekte in <paramref name="auras"/>.</summary>
        public static int OfAuras(IReadOnlyList<Aura> auras)
        {
            int mask = 0;
            for (int i = 0; i < auras.Count; i++)
            {
                mask |= OfAura(auras[i]);
            }
            return mask;
        }

        /// <summary>
        /// Mechaniken, die ein <see cref="AuraType.MechanicImmunity"/>-Effekt beim Anwenden vom
        /// Traeger entfernt: seine Maske, wenn <c>data3</c> (<see cref="AuraEffect.BaseValue"/>)
        /// gesetzt ist, sonst 0. In den Daten tragen genau die Spells den Wert 1, deren Text
        /// bestehende Effekte aufhebt (Wings of Freedom, Teleport, Tactical Retreat ...); Spells,
        /// die nur Immunitaet gewaehren (Boon of Protection, Dark Resolve), tragen 0.
        /// </summary>
        public static int CleansedBy(AuraEffect effect)
        {
            if (effect.AuraType != AuraType.MechanicImmunity || effect.BaseValue == 0)
            {
                return 0;
            }
            return (int)effect.MiscValue;
        }

        /// <summary>Maske aus den drei Zustaenden, die jede <c>ICombatUnit</c> meldet.</summary>
        public static int FromFlags(bool stunned, bool silenced, bool rooted)
        {
            return (stunned ? Stun : 0) | (silenced ? Silence : 0) | (rooted ? Root : 0);
        }
    }
}
