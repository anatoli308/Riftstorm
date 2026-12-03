using System.Collections.Generic;
using Riftstorm.Game.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Passive Faehigkeiten (<see cref="SpellTemplate.IsPassive"/>): sie werden nie gewirkt; solange
    /// eine Einheit sie kennt, liegen ihre Aura-Slots dauerhaft auf ihr, mit den Werten des bekannten
    /// Rangs. Die Aura hat kein Ende, ist nicht dispelbar, uebersteht den Tod
    /// (<see cref="AuraDeathRules"/>) und erscheint in keiner Buff-Leiste.
    /// </summary>
    public static class PassiveAbilities
    {
        private const AuraFlags KeptFlags = AuraFlags.Positive | AuraFlags.Passive | AuraFlags.CannotDispel;

        /// <summary>True, wenn <paramref name="spell"/> gewirkt und auf eine Action-Bar gelegt werden kann: jeder Spell ausser passiven.</summary>
        /// <param name="spell">Spell-Template; darf <c>null</c> sein.</param>
        public static bool CanBeCast(SpellTemplate spell)
        {
            return spell != null && !spell.IsPassive;
        }

        /// <summary>
        /// Legt die Aura der passiven Faehigkeit auf <paramref name="holder"/> oder ersetzt ihre Werte
        /// durch die des aktuellen Rangs. Alle Aura-Slots wirken auf den Traeger, gleich welchen
        /// Ziel-Typ sie tragen; die innere Abklingzeit eines Procs bleibt erhalten.
        /// </summary>
        /// <param name="holder">Einheit, die die Faehigkeit kennt.</param>
        /// <param name="spell">Passive Faehigkeit.</param>
        /// <returns><c>true</c>, wenn die Aura danach auf dem Traeger liegt.</returns>
        public static bool Apply(ICombatUnit holder, SpellTemplate spell)
        {
            if (holder == null || holder.Auras == null || spell == null || !spell.IsPassive)
            {
                return false;
            }
            Aura fresh = Build(holder, spell);
            if (fresh == null)
            {
                return false;
            }
            AuraManager auras = holder.Auras;
            Aura existing = auras.GetAura(spell.Entry);
            if (existing == null)
            {
                return auras.ApplyAura(fresh);
            }
            // An Ort und Stelle: ein Entfernen dazwischen wuerde z. B. das Lebens-Maximum kurz senken.
            for (int i = 0; i < fresh.Effects.Count; i++)
            {
                AuraEffect previous = existing.FindEffect(fresh.Effects[i].Slot);
                if (previous != null)
                {
                    fresh.Effects[i].ProcReadyAt = previous.ProcReadyAt;
                }
            }
            existing.Effects.Clear();
            existing.Effects.AddRange(fresh.Effects);
            existing.Flags = fresh.Flags;
            auras.MarkDirty();
            return true;
        }

        /// <summary>Entfernt die Aura der passiven Faehigkeit <paramref name="spellEntry"/> (verlernt).</summary>
        /// <param name="holder">Einheit, die die Faehigkeit kannte.</param>
        /// <param name="spellEntry">Entry der Faehigkeit.</param>
        public static void Remove(ICombatUnit holder, int spellEntry)
        {
            if (holder != null && holder.Auras != null)
            {
                holder.Auras.RemoveAura(spellEntry);
            }
        }

        /// <summary>Wendet jede passive Faehigkeit aus <paramref name="knownSpells"/> (Entry zu Rang) an.</summary>
        /// <param name="holder">Einheit, die die Faehigkeiten kennt.</param>
        /// <param name="knownSpells">Bekannte Spells.</param>
        /// <returns>Anzahl der passiven Faehigkeiten, deren Aura danach liegt.</returns>
        public static int Sync(ICombatUnit holder, IReadOnlyDictionary<int, int> knownSpells)
        {
            if (holder == null || knownSpells == null)
            {
                return 0;
            }
            int applied = 0;
            foreach (KeyValuePair<int, int> known in knownSpells)
            {
                SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(known.Key);
                if (spell != null && spell.IsPassive && Apply(holder, spell))
                {
                    applied++;
                }
            }
            return applied;
        }

        /// <summary>Baut eine Aura ohne Ende mit allen Aura-Slots des Spells; <c>null</c>, wenn er keinen hat.</summary>
        private static Aura Build(ICombatUnit holder, SpellTemplate spell)
        {
            Aura combined = null;
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                Aura part = AuraFactory.Create(holder, spell, slot);
                if (part == null)
                {
                    continue;
                }
                if (combined == null)
                {
                    combined = part;
                    continue;
                }
                combined.Effects.AddRange(part.Effects);
            }
            if (combined == null)
            {
                return null;
            }
            combined.MaxDurationMs = 0;
            combined.MaxStacks = 1;
            combined.Flags = KeptFlags;
            combined.DispelType = DispelType.None;
            combined.InterruptFlags = AuraInterruptFlag.None;
            return combined;
        }
    }
}
