using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Data checks for every Riftstorm spell of the overlay files: it loads, the server can execute it,
    /// players can learn and rank it, icon and tooltip are complete and its kits resolve to shipped
    /// sheets, animations and sounds.
    /// </summary>
    public sealed class PowerSpellDataTests
    {
        private const int LastSpellEntry = 1099;
        private const int LastKitId = 1199;
        private const string RankToken = "splvl";
        private const string NoSoundMarker = "0";

        private static string SpellFolder => Path.Combine(Application.streamingAssetsPath, "spells");

        private SpellVisualKitMappingCatalog m_Mappings;
        private SpellVisualKitDefinitionCatalog m_Kits;
        private Dictionary<string, SpellVisualKitDefinition> m_ExportedKits;
        private Dictionary<string, SpellVisualKitDefinition> m_RiftstormKits;
        private HashSet<string> m_SoundFiles;

        /// <summary>
        /// Entries of the active abilities in the spell overlay file, the cases of the per-spell tests.
        /// Talents and their triggered spells (1100 and above) have their own tests.
        /// </summary>
        private static IEnumerable<int> RiftstormSpellEntries()
        {
            foreach (string key in ReadOverlay<object>("_templates.json").Keys)
            {
                int entry = int.Parse(key);
                if (entry <= LastSpellEntry)
                {
                    yield return entry;
                }
            }
        }

        private static Dictionary<string, T> ReadOverlay<T>(string table)
        {
            string overlayPath = SpellDataOverlay.OverlayPath(Path.Combine(SpellFolder, table));
            return SpellDataOverlay.ParseMerged<T>(File.ReadAllText(overlayPath), null);
        }

        private static Dictionary<string, T> ReadMerged<T>(string table)
        {
            string tablePath = Path.Combine(SpellFolder, table);
            return SpellDataOverlay.ParseMerged<T>(
                File.ReadAllText(tablePath), File.ReadAllText(SpellDataOverlay.OverlayPath(tablePath)));
        }

        [OneTimeSetUp]
        public void LoadTables()
        {
            SpellCatalogLoader.ResetCacheForTesting();
            m_Mappings = new SpellVisualKitMappingCatalog(ReadMerged<SpellVisualKitMapping>("_visuals.json"));
            m_Kits = new SpellVisualKitDefinitionCatalog(ReadMerged<SpellVisualKitDefinition>("_visual_kits.json"));
            m_ExportedKits = SpellDataOverlay.ParseMerged<SpellVisualKitDefinition>(
                File.ReadAllText(Path.Combine(SpellFolder, "_visual_kits.json")), null);
            m_RiftstormKits = ReadOverlay<SpellVisualKitDefinition>("_visual_kits.json");
            m_SoundFiles = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            string soundRoot = Path.Combine(Application.dataPath, "Art", "sounds");
            foreach (string file in Directory.GetFiles(soundRoot, "*", SearchOption.AllDirectories))
            {
                m_SoundFiles.Add(Path.GetFileName(file));
            }
        }

        [Test]
        public void OverlayHoldsTheSamplesAndThePowerAbilitySet()
        {
            List<int> entries = new(RiftstormSpellEntries());

            Assert.That(entries.Count, Is.GreaterThanOrEqualTo(23));
            foreach (int entry in entries)
            {
                Assert.That(entry, Is.InRange(SpellDataOverlay.FirstReservedId, LastSpellEntry), "spell " + entry);
            }
            foreach (string key in m_RiftstormKits.Keys)
            {
                Assert.That(int.Parse(key), Is.InRange(SpellDataOverlay.FirstReservedId, LastKitId), "kit " + key);
            }
        }

        [TestCaseSource(nameof(RiftstormSpellEntries))]
        public void SpellLoadsAndEverySlotIsExecutable(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(spell.Entry, Is.EqualTo(entry));
            Assert.That(spell.Name, Is.Not.Empty);
            Assert.That(spell.EffectCount, Is.GreaterThan(0));
            Assert.That(SpellEffectSupport.HasSupportedEffect(spell), Is.True);
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                Assert.That(SpellEffectSupport.IsSupported(spell.GetEffect(slot).Effect), Is.True, "slot " + slot);
            }
        }

        [TestCaseSource(nameof(RiftstormSpellEntries))]
        public void SpellIsLearnableAndScalesWithItsRank(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(SpellLearnRules.IsLearnable(spell), Is.True);
            Assert.That(SpellLearnRules.HasRanks(spell), Is.True);
            Assert.That(UsesRank(spell), Is.True, "no effect or duration formula uses " + RankToken);
            Assert.That(spell.ManaFormula, Is.Not.Empty);
            Assert.That(spell.Cooldown, Is.GreaterThan(0));
        }

        [TestCaseSource(nameof(RiftstormSpellEntries))]
        public void SpellHasAnIconFileAndATooltipWithoutOpenTokens(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(File.Exists(Path.Combine(Application.dataPath, "Art", "spell_icons", spell.Icon)), Is.True, spell.Icon);
            Assert.That(spell.Description, Is.Not.Empty);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, null), Does.Not.Contain("$"));
            Assert.That(spell.AuraDescription ?? string.Empty, Does.Not.Contain("$"));
        }

        [TestCaseSource(nameof(RiftstormSpellEntries))]
        public void SpellKitsResolveToShippedSheetsAnimationsAndSounds(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(m_Mappings.TryGet(entry, out SpellVisualKitMapping mapping), Is.True, "no row in _visuals_riftstorm.json");
            int kitCount = 0;
            foreach (int kitId in KitIds(mapping))
            {
                if (kitId == 0) { continue; }
                kitCount++;
                Assert.That(m_Kits.TryGet(kitId, out SpellVisualKitDefinition kit), Is.True, "kit " + kitId);
                AssertKitResolves(kit);
            }

            Assert.That(kitCount, Is.GreaterThan(0));
            Assert.That(mapping.TravelingKit != 0, Is.EqualTo(spell.Speed > 0f), "a travelling kit belongs to a spell with a flight speed");
        }

        [Test]
        public void EveryRiftstormKitIsUsedAndShowsAPowerSheet()
        {
            HashSet<int> used = new();
            foreach (int entry in RiftstormSpellEntries())
            {
                Assert.That(m_Mappings.TryGet(entry, out SpellVisualKitMapping mapping), Is.True, "spell " + entry);
                used.UnionWith(KitIds(mapping));
            }

            foreach (KeyValuePair<string, SpellVisualKitDefinition> pair in m_RiftstormKits)
            {
                Assert.That(used.Contains(int.Parse(pair.Key)), Is.True, "kit " + pair.Key + " is used by no spell");
                Assert.That(SpellAnimationNames.IsPowerSheet(pair.Value.PrimaryAnimationName), Is.True, "kit " + pair.Key);
                AssertKitResolves(pair.Value);
            }
        }

        private static bool UsesRank(SpellTemplate spell)
        {
            if (!string.IsNullOrEmpty(spell.DurationFormula) && spell.DurationFormula.Contains(RankToken))
            {
                return true;
            }
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                string formula = spell.GetEffect(slot).ScaleFormula;
                if (!string.IsNullOrEmpty(formula) && formula.Contains(RankToken)) { return true; }
            }
            return false;
        }

        private static int[] KitIds(SpellVisualKitMapping mapping)
        {
            return new[]
            {
                mapping.TravelingKit, mapping.ImpactKit, mapping.CastingKit, mapping.GoKit, mapping.AuraKitOntop, mapping.AuraKitBelow,
            };
        }

        private void AssertKitResolves(SpellVisualKitDefinition kit)
        {
            string label = "kit " + kit.Id + " ";
            foreach (string name in new[] { kit.PrimaryAnimationName, kit.SecondaryAnimationName, kit.DirectionalAnimationName })
            {
                if (string.IsNullOrEmpty(name)) { continue; }
                Assert.That(AnimationExists(name), Is.True, label + name);
            }
            if (!string.IsNullOrEmpty(kit.Sound) && kit.Sound != NoSoundMarker)
            {
                Assert.That(m_SoundFiles.Contains(kit.Sound), Is.True, label + kit.Sound);
            }
            if (!string.IsNullOrEmpty(kit.Psystem) && SpellDataOverlay.IsReservedId(kit.Id))
            {
                Assert.That(ExportedKitUsesParticles(kit.Psystem), Is.True, label + kit.Psystem);
            }
        }

        private static bool AnimationExists(string name)
        {
            if (SpellAnimationNames.IsPowerSheet(name))
            {
                string sheetFolder = Path.Combine(Application.streamingAssetsPath, PowerSheetDefinition.Folder);
                return File.Exists(Path.Combine(sheetFolder, SpellAnimationNames.PowerSheetName(name) + ".json"));
            }
            string resolved = SpellAnimationNames.ApplyDirection(name, Vector2.right);
            return AnimationFileExists(resolved) || AnimationFileExists(SpellAnimationNames.StripVariantSuffix(resolved));
        }

        private static bool AnimationFileExists(string name)
        {
            return !string.IsNullOrEmpty(name) && File.Exists(Path.Combine(SpellFolder, "animations", name + ".json"));
        }

        private bool ExportedKitUsesParticles(string particleSystem)
        {
            foreach (SpellVisualKitDefinition kit in m_ExportedKits.Values)
            {
                if (kit.Psystem == particleSystem) { return true; }
            }
            return false;
        }
    }
}
