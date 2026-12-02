using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Server-seitige, deterministische Item-Roll-Engine. Pure Static — keine
    /// Unity-Dependencies in der Hot-Path-Logik (nur Logging).
    /// <para>
    /// Eingaben: Template-Id, Ziel-Rarity, Seed. Ausgabe: <see cref="ItemInstance"/>
    /// mit aufgeloesten Affix-Ids und Quality-Scores. Der Seed wird in
    /// <see cref="System.Random"/> gefuettert, damit dasselbe Tripel
    /// reproduzierbar dasselbe Item liefert (wichtig fuer Loot-Recovery
    /// / Replays / Tests).
    /// </para>
    /// <para>
    /// Anzahl und Aufteilung der Affixe kommen aus <see cref="RarityTiers"/>: die Anzahl wird
    /// gleichverteilt zwischen min und max gezogen, dann die Zahl der Prefixe gleichverteilt
    /// innerhalb der Grenzen; Prefixe belegen die Slots 0..2, Suffixe 3..5. Gezogen wird erst
    /// eine Familie (primaerer Stat-Typ), dann ein Affix daraus — keine Familie zweimal pro Item.
    /// Gems werden nicht gerollt.
    /// </para>
    /// <para>
    /// Der Pool folgt dem Item-Level (<see cref="ItemBaseStatRules.ItemLevel"/>); Level ausserhalb
    /// der Baender des Katalogs nutzen das naechste Band (<see cref="AffixPool"/>).
    /// </para>
    /// </summary>
    public static class ItemRoller
    {
        private const int MaxScore = 100;

        /// <summary>
        /// Rollt eine konkrete Item-Instanz fuer das gegebene Template.
        /// Bei unbekanntem Template wird eine Instanz mit nur dem Template-Feld
        /// zurueckgegeben (kein Affix-Pool, keine Stats); der Aufrufer kann
        /// trotzdem damit weiterarbeiten.
        /// </summary>
        public static ItemInstance Roll(int templateId, ItemRarity rarity, ulong seed)
        {
            if (templateId <= 0)
            {
                return ItemInstance.Empty;
            }

            ItemInstance instance = ItemInstance.FromTemplate(templateId);
            instance.Rarity = rarity;

            RarityTier tier = RarityTiers.Current.Of(ItemQuality.FromRarity(rarity));
            if (tier.MaxAffixes <= 0)
            {
                return instance;
            }

            int itemLevel = ItemBaseStatRules.ItemLevel(ItemCatalogLoader.GetTemplateOrNull(templateId));
            // Seed wird auf int beschnitten — Determinismus pro (player, template, slot)
            // ist Aufrufer-Sache; hier reicht der Mix aus seed-bits.
            System.Random rng = new(unchecked((int)(seed ^ (seed >> 32))));
            RollAffixes(ref instance, tier, AffixCatalogLoader.PoolFor(itemLevel), rng);
            return instance;
        }

        /// <summary>
        /// Rolls the modifiers of <paramref name="instance"/>: a count inside the tier's range,
        /// split into prefixes and suffixes within the tier's limits, no family twice.
        /// </summary>
        /// <param name="instance">Instance whose affix slots are filled.</param>
        /// <param name="tier">Rarity tier of the item.</param>
        /// <param name="pool">Families of the item's level.</param>
        /// <param name="rng">Random source; the same sequence gives the same item.</param>
        public static void RollAffixes(ref ItemInstance instance, in RarityTier tier, AffixPool pool, System.Random rng)
        {
            int count = rng.Next(tier.MinAffixes, tier.MaxAffixes + 1);
            int mostPrefixes = Math.Min(Math.Min(tier.MaxPrefixes, RarityRules.MaxPrefixSlots), count);
            int mostSuffixes = Math.Min(tier.MaxSuffixes, RarityRules.MaxSuffixSlots);
            int fewestPrefixes = Math.Min(mostPrefixes, Math.Max(0, count - mostSuffixes));
            int prefixes = rng.Next(fewestPrefixes, mostPrefixes + 1);

            HashSet<int> usedFamilies = new();
            int rolledPrefixes = Fill(ref instance, pool.Prefixes, 0, prefixes, usedFamilies, rng);
            // Fehlende Prefix-Familien werden als Suffixe nachgezogen, soweit die Stufe es erlaubt.
            int suffixes = Math.Min(mostSuffixes, count - rolledPrefixes);
            Fill(ref instance, pool.Suffixes, RarityRules.FirstSuffixSlot, suffixes, usedFamilies, rng);
        }

        /// <summary>
        /// Hilfsfunktion zum Mischen von drei Werten (z. B. PlayerId, TemplateId,
        /// Slot) in einen 64-Bit-Seed. SplitMix64-Variante — schnell und gut
        /// streuend, ohne Crypto-Anspruch.
        /// </summary>
        public static ulong MakeSeed(ulong a, ulong b, ulong c)
        {
            ulong x = a;
            x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
            x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
            x ^= x >> 31;
            x ^= b + 0x9E3779B97F4A7C15UL + (x << 6) + (x >> 2);
            x ^= c + 0x9E3779B97F4A7C15UL + (x << 6) + (x >> 2);
            return x;
        }

        // ---- Internals --------------------------------------------------

        /// <summary>Fills up to <paramref name="count"/> slots from <paramref name="firstSlot"/> on; returns how many found a family.</summary>
        private static int Fill(
            ref ItemInstance instance, IReadOnlyList<AffixFamily> families, int firstSlot, int count,
            HashSet<int> usedFamilies, System.Random rng)
        {
            int filled = 0;
            while (filled < count)
            {
                AffixFamily family = PickUnusedFamily(families, usedFamilies, rng);
                if (family == null)
                {
                    break;
                }
                usedFamilies.Add(family.PrimaryStat);
                int affixId = family.AffixIds[rng.Next(0, family.AffixIds.Count)];
                instance.SetAffix(firstSlot + filled, affixId, (byte)rng.Next(0, MaxScore + 1));
                filled++;
            }
            return filled;
        }

        private static AffixFamily PickUnusedFamily(IReadOnlyList<AffixFamily> families, HashSet<int> usedFamilies, System.Random rng)
        {
            int available = 0;
            for (int index = 0; index < families.Count; index++)
            {
                available += usedFamilies.Contains(families[index].PrimaryStat) ? 0 : 1;
            }
            if (available == 0)
            {
                return null;
            }
            int pick = rng.Next(0, available);
            for (int index = 0; index < families.Count; index++)
            {
                if (usedFamilies.Contains(families[index].PrimaryStat))
                {
                    continue;
                }
                if (pick-- == 0)
                {
                    return families[index];
                }
            }
            return null;
        }
    }
}
