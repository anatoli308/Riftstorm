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
    /// <summary>Checks the Riftstorm overlay files of the spell tables and the three sample power spells.</summary>
    public sealed class SpellDataOverlayTests
    {
        private const int BlazingOrb = 1001;
        private const int Earthquake = 1002;
        private const int ForceShield = 1003;

        private static readonly string[] s_Tables = { "_templates.json", "_visuals.json", "_visual_kits.json" };

        private static string SpellFolder => Path.Combine(Application.streamingAssetsPath, "spells");

        private SpellVisualKitMappingCatalog m_Mappings;
        private SpellVisualKitDefinitionCatalog m_Kits;

        [OneTimeSetUp]
        public void LoadMergedTables()
        {
            SpellCatalogLoader.ResetCacheForTesting();
            m_Mappings = new SpellVisualKitMappingCatalog(ReadMerged<SpellVisualKitMapping>("_visuals.json"));
            m_Kits = new SpellVisualKitDefinitionCatalog(ReadMerged<SpellVisualKitDefinition>("_visual_kits.json"));
        }

        private static Dictionary<string, T> ReadMerged<T>(string table)
        {
            string tablePath = Path.Combine(SpellFolder, table);
            return SpellDataOverlay.ParseMerged<T>(
                File.ReadAllText(tablePath), File.ReadAllText(SpellDataOverlay.OverlayPath(tablePath)));
        }

        private static Dictionary<string, object> ReadKeys(string path)
        {
            return SpellDataOverlay.ParseMerged<object>(File.ReadAllText(path), null);
        }

        [Test]
        public void OverlayFileSitsNextToItsTable()
        {
            Assert.That(SpellDataOverlay.OverlayPath("spells/_visuals.json"), Is.EqualTo("spells/_visuals_riftstorm.json"));
            Assert.That(SpellDataOverlay.OverlayPath("_templates.json"), Is.EqualTo("_templates_riftstorm.json"));
        }

        [Test]
        public void OverlayAddsAndReplacesEntriesByKey()
        {
            const string Table = "{\"1\":{\"id\":1,\"spranim\":\"a.sa\"},\"2\":{\"id\":2,\"spranim\":\"b.sa\"}}";
            const string Overlay = "{\"2\":{\"id\":2,\"spranim\":\"power:quake\"},\"1000\":{\"id\":1000,\"spranim\":\"c.sa\"}}";

            Dictionary<string, SpellVisualKitDefinition> merged =
                SpellDataOverlay.ParseMerged<SpellVisualKitDefinition>(Table, Overlay);

            Assert.That(merged.Count, Is.EqualTo(3));
            Assert.That(merged["1"].Spranim, Is.EqualTo("a.sa"));
            Assert.That(merged["2"].Spranim, Is.EqualTo("power:quake"));
            Assert.That(merged["1000"].Spranim, Is.EqualTo("c.sa"));
            Assert.That(SpellDataOverlay.ParseMerged<SpellVisualKitDefinition>(Table, null).Count, Is.EqualTo(2));
        }

        [TestCase(999, false)]
        [TestCase(1000, true)]
        [TestCase(1999, true)]
        [TestCase(2000, false)]
        public void RiftstormContentOwnsTheIdsFrom1000To1999(int id, bool reserved)
        {
            Assert.That(SpellDataOverlay.IsReservedId(id), Is.EqualTo(reserved));
        }

        [Test]
        public void ShippedOverlaysUseReservedIdsThatTheExportsDoNotUse()
        {
            foreach (string table in s_Tables)
            {
                string tablePath = Path.Combine(SpellFolder, table);
                Dictionary<string, object> exported = ReadKeys(tablePath);
                Dictionary<string, object> overlay = ReadKeys(SpellDataOverlay.OverlayPath(tablePath));

                Assert.That(overlay, Is.Not.Empty, table);
                foreach (string key in overlay.Keys)
                {
                    Assert.That(SpellDataOverlay.IsReservedId(int.Parse(key)), Is.True, table + " " + key);
                    Assert.That(exported.ContainsKey(key), Is.False, table + " " + key);
                }
                foreach (string key in exported.Keys)
                {
                    Assert.That(SpellDataOverlay.IsReservedId(int.Parse(key)), Is.False, table + " " + key);
                }
            }
        }

        [Test]
        public void SpellCatalogHoldsExportedAndRiftstormSpells()
        {
            Assert.That(SpellCatalogLoader.GetTemplateOrNull(29)?.Name, Is.EqualTo("Fireball(instant)"));
            Assert.That(SpellCatalogLoader.GetTemplateOrNull(BlazingOrb)?.Name, Is.EqualTo("Blazing Orb"));
            Assert.That(SpellCatalogLoader.GetTemplateOrNull(Earthquake)?.Name, Is.EqualTo("Earthquake"));
            Assert.That(SpellCatalogLoader.GetTemplateOrNull(ForceShield)?.Name, Is.EqualTo("Force Shield"));
        }

        [TestCase(BlazingOrb)]
        [TestCase(Earthquake)]
        [TestCase(ForceShield)]
        public void SampleSpellIsExecutableLearnableAndHasIconAndTooltip(int entry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(entry);

            Assert.That(spell, Is.Not.Null);
            Assert.That(spell.Entry, Is.EqualTo(entry));
            Assert.That(SpellEffectSupport.HasSupportedEffect(spell), Is.True);
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                Assert.That(SpellEffectSupport.IsSupported(spell.GetEffect(slot).Effect), Is.True, "slot " + slot);
            }
            Assert.That(SpellLearnRules.IsLearnable(spell), Is.True);
            Assert.That(SpellLearnRules.HasRanks(spell), Is.True);
            Assert.That(File.Exists(Path.Combine(Application.dataPath, "Art", "spell_icons", spell.Icon)), Is.True);
            Assert.That(SpellTooltipFormatter.Format(spell.Description, spell, null), Does.Not.Contain("$"));
        }

        [Test]
        public void BlazingOrbIsAFireMissile()
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(BlazingOrb);
            SpellTemplateEffect damage = spell.GetEffect(1);

            Assert.That(spell.IsSkillshot, Is.True);
            Assert.That(spell.Range, Is.EqualTo(610f));
            Assert.That(spell.CastTime, Is.GreaterThan(0));
            Assert.That(damage.Effect, Is.EqualTo(SpellEffect.SchoolDamage));
            Assert.That(damage.Data1, Is.EqualTo((long)SpellSchool.Fire));
        }

        [Test]
        public void EarthquakeDamagesAndStunsAroundTheCaster()
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(Earthquake);
            SpellTemplateEffect damage = spell.GetEffect(1);
            SpellTemplateEffect stun = spell.GetEffect(2);
            SpellTemplateEffect warStompStun = SpellCatalogLoader.GetTemplateOrNull(275).GetEffect(1);

            Assert.That(spell.CastTime, Is.EqualTo(0));
            Assert.That(spell.Duration, Is.EqualTo(2000));
            Assert.That(damage.Effect, Is.EqualTo(SpellEffect.SchoolDamage));
            Assert.That(damage.Data1, Is.EqualTo((long)SpellSchool.Physical));
            Assert.That(damage.TargetType, Is.EqualTo(SpellTargetType.UnitAreaSrcHostile));
            Assert.That(damage.Radius, Is.GreaterThan(0));
            Assert.That(stun.Effect, Is.EqualTo(SpellEffect.ApplyAura));
            Assert.That(stun.TargetType, Is.EqualTo(SpellTargetType.UnitAreaSrcHostile));
            Assert.That(stun.Data1, Is.EqualTo(warStompStun.Data1));
            Assert.That(stun.Data2, Is.EqualTo(warStompStun.Data2));
        }

        [Test]
        public void ForceShieldIsAnAbsorbAuraOnTheCaster()
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(ForceShield);
            SpellTemplateEffect absorb = spell.GetEffect(1);

            Assert.That(absorb.Effect, Is.EqualTo(SpellEffect.ApplyAura));
            Assert.That(absorb.Data1, Is.EqualTo((long)AuraType.AbsorbDamage));
            Assert.That(absorb.TargetType, Is.EqualTo(SpellTargetType.UnitCaster));
            Assert.That(spell.Duration, Is.GreaterThan(0));
        }

        [Test]
        public void SampleSpellKitsNameTheirPowerSheets()
        {
            SpellVisualDefinition orb = SpellVisualResolver.Resolve(BlazingOrb, m_Mappings, m_Kits);
            SpellVisualDefinition quake = SpellVisualResolver.Resolve(Earthquake, m_Mappings, m_Kits);
            bool hasShieldAura = SpellVisualResolver.TryResolveAura(
                ForceShield, m_Mappings, m_Kits, out SpellVisualPhase shieldOnTop, out _);

            Assert.That(orb.Travel.PrimaryAnim, Is.EqualTo("power:fireball"));
            Assert.That(orb.Impact.PrimaryAnim, Is.EqualTo("power:spark_orange"));
            Assert.That(orb.Casting.HasAny, Is.True);
            Assert.That(quake.Ground.PrimaryAnim, Is.EqualTo("power:quake"));
            Assert.That(quake.Ground.BelowUnits, Is.True);
            Assert.That(quake.Ground.PowerScale, Is.EqualTo(0.6f));
            Assert.That(orb.Travel.BelowUnits, Is.False);
            Assert.That(orb.Travel.PowerScale, Is.EqualTo(0f));
            Assert.That(hasShieldAura, Is.True);
            Assert.That(shieldOnTop.PrimaryAnim, Is.EqualTo("power:shield"));
            Assert.That(SpellVisualResolver.TryGetCastingKit(ForceShield, m_Mappings, m_Kits, out SpellVisualKitDefinition cast), Is.True);
            Assert.That(cast.PrimaryAnimationName, Is.EqualTo("power:runes_blue"));
        }

        [Test]
        public void EveryPowerSheetNamedByAKitExists()
        {
            string sheetFolder = Path.Combine(Application.streamingAssetsPath, PowerSheetDefinition.Folder);
            int references = 0;
            foreach (SpellVisualKitDefinition kit in m_Kits.All)
            {
                foreach (string name in new[] { kit.PrimaryAnimationName, kit.SecondaryAnimationName, kit.DirectionalAnimationName })
                {
                    if (!SpellAnimationNames.IsPowerSheet(name)) { continue; }
                    references++;
                    string file = Path.Combine(sheetFolder, SpellAnimationNames.PowerSheetName(name) + ".json");
                    Assert.That(File.Exists(file), Is.True, "kit " + kit.Id + " " + name);
                }
            }

            Assert.That(references, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void EveryKitOfTheSampleSpellsExists()
        {
            foreach (int entry in new[] { BlazingOrb, Earthquake, ForceShield })
            {
                Assert.That(m_Mappings.TryGet(entry, out SpellVisualKitMapping mapping), Is.True);
                foreach (int kit in new[] { mapping.TravelingKit, mapping.ImpactKit, mapping.CastingKit, mapping.GoKit, mapping.AuraKitOntop, mapping.AuraKitBelow })
                {
                    Assert.That(kit == 0 || m_Kits.TryGet(kit, out _), Is.True, "spell " + entry + " kit " + kit);
                }
            }
        }
    }
}
