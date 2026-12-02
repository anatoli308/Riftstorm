using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Absorb-Schilde (<see cref="AuraType.AbsorbDamage"/>): jeder Schild-Effekt fuehrt seinen
    /// verbleibenden Vorrat in <see cref="AuraEffect.AbsorbRemaining"/>. Der Vorrat wird beim
    /// Anlegen und bei jedem erneuten Anwenden auf die volle Kapazitaet gesetzt und ist die
    /// einzige Groesse, die Schaden verbraucht.
    /// </summary>
    public static class AuraAbsorbPool
    {
        /// <summary>Volle Kapazitaet des Schild-Effekts <paramref name="effectIndex"/> bei den aktuellen Stacks.</summary>
        public static long Capacity(Aura aura, int effectIndex) => System.Math.Max(0L, aura.GetEffectValue(effectIndex));

        /// <summary>Fuellt jeden Schild-Effekt von <paramref name="aura"/> auf seine Kapazitaet auf.</summary>
        public static void Refill(Aura aura)
        {
            for (int e = 0; e < aura.Effects.Count; e++)
            {
                if (aura.Effects[e].AuraType == AuraType.AbsorbDamage)
                {
                    aura.Effects[e].AbsorbRemaining = Capacity(aura, e);
                }
            }
        }

        /// <summary>
        /// Zieht bis zu <paramref name="incomingDamage"/> aus den Schilden ab, deren Schul-Maske
        /// <paramref name="school"/> abdeckt, in der Reihenfolge der Auren.
        /// </summary>
        /// <param name="auras">Aktive Auren des Traegers.</param>
        /// <param name="incomingDamage">Schaden vor dem Schild.</param>
        /// <param name="school">Schule des Schadens.</param>
        /// <param name="anyDepleted">True, wenn dabei ein Schild leer wurde.</param>
        /// <returns>Absorbierter Betrag.</returns>
        public static int Consume(IReadOnlyList<Aura> auras, int incomingDamage, SpellSchool school, out bool anyDepleted)
        {
            anyDepleted = false;
            int remaining = incomingDamage;
            for (int a = 0; a < auras.Count && remaining > 0; a++)
            {
                List<AuraEffect> effects = auras[a].Effects;
                for (int e = 0; e < effects.Count && remaining > 0; e++)
                {
                    AuraEffect effect = effects[e];
                    if (effect.AuraType != AuraType.AbsorbDamage
                        || effect.AbsorbRemaining <= 0
                        || !SpellSchools.MaskCovers(effect.MiscValue, school))
                    {
                        continue;
                    }
                    int take = (int)System.Math.Min(remaining, effect.AbsorbRemaining);
                    effect.AbsorbRemaining -= take;
                    remaining -= take;
                    anyDepleted |= effect.AbsorbRemaining <= 0;
                }
            }
            return Mathf.Max(0, incomingDamage - remaining);
        }

        /// <summary>True, wenn <paramref name="aura"/> einen leeren Schild traegt und damit endet.</summary>
        public static bool IsDepleted(Aura aura)
        {
            for (int e = 0; e < aura.Effects.Count; e++)
            {
                AuraEffect effect = aura.Effects[e];
                if (effect.AuraType == AuraType.AbsorbDamage && effect.AbsorbRemaining <= 0) { return true; }
            }
            return false;
        }
    }
}
