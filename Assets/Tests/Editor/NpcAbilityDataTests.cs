using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Data checks for the ability rows of <c>npc/_templates_riftstorm.json</c>: every such row adds
    /// abilities to a hostile template that had none in the export, names existing spells with slot
    /// numbers in the style of the export, and no ability hits harder than the bounds below at the
    /// template's level (not even a critical highest roll kills a player character of that level
    /// without spent points). Rows without spells for friendly templates (vendor flag, title) are
    /// interaction data and checked by the vendor data tests.
    /// </summary>
    public sealed class NpcAbilityDataTests
    {
        private const int HostileFaction = 3;
        private const float MaxMeleeHitsPerAbility = 2.5f;
        private const float MaxShareOfPlayerHealth = 0.6f;
        private const float PercentScale = 100f;

        private Dictionary<int, NpcTemplate> m_Exported;
        private Dictionary<int, NpcTemplate> m_OverlayRows;
        private Dictionary<int, NpcTemplate> m_Merged;
        private ProgressionTables m_Progression;
        private CharacterStart m_PlayerStart;

        [OneTimeSetUp]
        public void LoadTables()
        {
            SpellCatalogLoader.ResetCacheForTesting();
            string folder = Path.Combine(Application.streamingAssetsPath, NpcCatalogLoader.SubFolder);
            string tablePath = Path.Combine(folder, NpcCatalogLoader.TemplatesFileName);
            string tableJson = File.ReadAllText(tablePath);
            string overlayJson = File.ReadAllText(SpellDataOverlay.OverlayPath(tablePath));
            m_Exported = NpcTemplateOverlay.ParseMerged(tableJson, null);
            m_OverlayRows = NpcTemplateOverlay.ParseMerged(overlayJson, null);
            RemoveInteractionRows(m_OverlayRows, m_Exported);
            m_Merged = NpcTemplateOverlay.ParseMerged(tableJson, overlayJson);

            string progressionFolder = Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder);
            m_Progression = ProgressionTables.FromJson(
                File.ReadAllText(Path.Combine(progressionFolder, ProgressionLoader.LevelsFileName)), Assert.Fail);
            m_PlayerStart = CharacterStart.FromJson(
                File.ReadAllText(Path.Combine(progressionFolder, ProgressionLoader.CharacterFileName)), Assert.Fail);
        }

        /// <summary>Drops the rows that give no spell to a template that is not hostile.</summary>
        private static void RemoveInteractionRows(Dictionary<int, NpcTemplate> overlayRows, Dictionary<int, NpcTemplate> exported)
        {
            foreach (int entry in new List<int>(overlayRows.Keys))
            {
                bool hostile = exported.TryGetValue(entry, out NpcTemplate template) && template.Faction == HostileFaction;
                if (!hostile && !overlayRows[entry].HasCombatSpells)
                {
                    overlayRows.Remove(entry);
                }
            }
        }

        [Test]
        public void CatalogLoaderServesTheMergedTemplates()
        {
            NpcCatalogLoader.ResetCacheForTesting();

            Assert.That(m_OverlayRows, Is.Not.Empty);
            Assert.That(NpcCatalogLoader.AllTemplates.Count, Is.EqualTo(m_Exported.Count));
            foreach (int entry in m_OverlayRows.Keys)
            {
                Assert.That(NpcCatalogLoader.GetTemplateOrNull(entry).HasCombatSpells, Is.True, "template " + entry);
            }
        }

        [Test]
        public void EveryRowGivesAbilitiesToAHostileTemplateThatHadNone()
        {
            foreach (KeyValuePair<int, NpcTemplate> row in m_OverlayRows)
            {
                string label = "template " + row.Key;
                Assert.That(m_Exported.TryGetValue(row.Key, out NpcTemplate exported), Is.True, label + " is not in the export");
                Assert.That(exported.Faction, Is.EqualTo(HostileFaction), label);
                Assert.That(exported.HasCombatSpells, Is.False, label + " already has spells in the export");
                Assert.That(row.Value.HasCombatSpells, Is.True, label + " gets no spell");
            }
        }

        [Test]
        public void RowsChangeNothingButTheAbilities()
        {
            foreach (int entry in m_OverlayRows.Keys)
            {
                NpcTemplate exported = m_Exported[entry];
                NpcTemplate merged = m_Merged[entry];
                string label = "template " + entry;

                Assert.That(merged.Name, Is.EqualTo(exported.Name), label);
                Assert.That(merged.ModelId, Is.EqualTo(exported.ModelId), label);
                Assert.That(merged.MinLevel, Is.EqualTo(exported.MinLevel), label);
                Assert.That(merged.MaxLevel, Is.EqualTo(exported.MaxLevel), label);
                Assert.That(merged.Faction, Is.EqualTo(exported.Faction), label);
                Assert.That(merged.Health, Is.EqualTo(exported.Health), label);
                Assert.That(merged.Mana, Is.EqualTo(exported.Mana), label);
                Assert.That(merged.WeaponValue, Is.EqualTo(exported.WeaponValue), label);
                Assert.That(merged.RangedWeaponValue, Is.EqualTo(exported.RangedWeaponValue), label);
                Assert.That(merged.MeleeSpeed, Is.EqualTo(exported.MeleeSpeed), label);
                Assert.That(merged.Strength, Is.EqualTo(exported.Strength), label);
                Assert.That(merged.Intellect, Is.EqualTo(exported.Intellect), label);
            }
        }

        [Test]
        public void EveryNamedSpellExistsAndIsExecutable()
        {
            foreach (KeyValuePair<int, NpcTemplate> row in m_OverlayRows)
            {
                foreach (int spellId in SpellsOf(row.Value))
                {
                    SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellId);
                    Assert.That(spell, Is.Not.Null, "template " + row.Key + " spell " + spellId);
                    Assert.That(SpellEffectSupport.HasSupportedEffect(spell), Is.True, "template " + row.Key + " spell " + spellId);
                }
            }
        }

        [Test]
        public void SlotNumbersFollowTheStyleOfTheExport()
        {
            foreach (KeyValuePair<int, NpcTemplate> row in m_OverlayRows)
            {
                IReadOnlyList<NpcSpellSlotData> slots = row.Value.SpellSlots;
                for (int i = 0; i < slots.Count; i++)
                {
                    string label = "template " + row.Key + " slot " + (i + 1);
                    Assert.That(slots[i].ChancePct, Is.InRange(15f, 40f), label);
                    Assert.That(slots[i].IntervalMs, Is.InRange(1300f, 1500f), label);
                    Assert.That(slots[i].CooldownMs, Is.InRange(6000f, 30000f), label);
                }
            }
        }

        [Test]
        public void ABasicRangedAttackComesWithItsStance()
        {
            foreach (KeyValuePair<int, NpcTemplate> row in m_OverlayRows)
            {
                NpcTemplate merged = m_Merged[row.Key];
                bool fightsAtRange = merged.AiType == NpcAiType.Caster || merged.AiType == NpcAiType.Ranged;
                string label = "template " + row.Key;

                Assert.That(merged.SpellPrimary > 0, Is.EqualTo(fightsAtRange), label);
                if (merged.AiType == NpcAiType.Ranged)
                {
                    Assert.That(merged.RangedSpeed, Is.InRange(1500f, 3000f), label);
                }
                if (merged.SpellPrimary > 0)
                {
                    Assert.That(SpellCatalogLoader.GetTemplateOrNull(merged.SpellPrimary).Range, Is.GreaterThan(0f), label);
                }
            }
        }

        [Test]
        public void RiftstormAbilitiesStayInsideTheDamageBoundsAtTheTemplateLevel()
        {
            int checkedAbilities = 0;
            foreach (KeyValuePair<int, NpcTemplate> row in m_OverlayRows)
            {
                NpcTemplate template = m_Merged[row.Key];
                int level = Mathf.Max(template.MinLevel, template.MaxLevel);
                float meleeHit = MeleeHit(template);
                float playerHealth = m_Progression.MaxHealth(
                    m_PlayerStart, Mathf.Clamp(level, 1, m_Progression.MaxLevel));

                foreach (int spellId in SpellsOf(row.Value))
                {
                    if (!SpellDataOverlay.IsReservedId(spellId)) { continue; }
                    SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellId);
                    HighestDamage(spell, template, level, out float direct, out float overTime, out bool dealsDamage);
                    string label = "template " + row.Key + " (level " + level + ") " + spell.Name;
                    checkedAbilities++;

                    Assert.That(direct, Is.LessThanOrEqualTo(MaxMeleeHitsPerAbility * meleeHit), label + " direct hit vs melee hit " + meleeHit);
                    Assert.That(direct + overTime, Is.LessThanOrEqualTo(MaxMeleeHitsPerAbility * meleeHit), label + " total vs melee hit " + meleeHit);
                    Assert.That(direct + overTime, Is.LessThanOrEqualTo(MaxShareOfPlayerHealth * playerHealth), label + " total vs player health " + playerHealth);
                    Assert.That(direct * CombatTuning.Current.CritMultiplier + overTime, Is.LessThan(playerHealth), label + " critical hit vs player health " + playerHealth);
                    if (dealsDamage)
                    {
                        Assert.That(direct + overTime, Is.GreaterThan(0f), label + " deals nothing");
                    }
                }
            }

            Assert.That(checkedAbilities, Is.GreaterThan(0));
        }

        private static IEnumerable<int> SpellsOf(NpcTemplate template)
        {
            if (template.SpellPrimary > 0) { yield return template.SpellPrimary; }
            IReadOnlyList<NpcSpellSlotData> slots = template.SpellSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                yield return slots[i].Id;
            }
        }

        /// <summary>Base damage of the NPC's melee swing: weapon value plus the attack power bonus.</summary>
        private static float MeleeHit(NpcTemplate template)
        {
            return template.WeaponValue
                + DerivedStatRules.AttackPower(template.Strength) / CombatTuning.Current.AttackPowerPerDamagePoint;
        }

        /// <summary>
        /// Highest roll of the spell cast by <paramref name="template"/> at <paramref name="level"/> and rank 1,
        /// before mitigation and crit, computed with the rules of the server (SpellEffectValueRules, CombatFormulas).
        /// </summary>
        private static void HighestDamage(SpellTemplate spell, NpcTemplate template, int level,
            out float direct, out float overTime, out bool dealsDamage)
        {
            CombatTuning tuning = CombatTuning.Current;
            SpellFormulaContext context = new(
                clvl: level, splvl: SpellRankRules.DefaultRank, value: 0,
                str: template.Strength, intStat: template.Intellect, wil: template.Willpower, cur: template.Courage);
            int strengthBonus = DerivedStatRules.AttackPower(template.Strength) / tuning.AttackPowerPerDamagePoint;
            direct = 0f;
            overTime = 0f;
            dealsDamage = false;

            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                int value = SpellEffectValueRules.Evaluate(effect, context);
                switch (effect.Effect)
                {
                    case SpellEffect.SchoolDamage:
                    {
                        bool magical = SpellSchools.IsMagical(SpellSchools.OfDamageEffect(spell, effect));
                        int bonus = magical
                            ? DerivedStatRules.SpellPower(template.Intellect) / tuning.SpellPowerPerDamagePoint
                            : strengthBonus + template.WeaponValue;
                        direct += (value + bonus) * (1f + SpellEffectValueRules.VariancePercent(effect) / PercentScale);
                        dealsDamage = true;
                        break;
                    }
                    case SpellEffect.WeaponDamage:
                        direct += (template.WeaponValue * value / PercentScale + strengthBonus) * (1f + tuning.DamageVarianceFraction);
                        dealsDamage = true;
                        break;
                    case SpellEffect.ApplyAura:
                    case SpellEffect.ApplyAreaAura:
                        if ((AuraType)effect.Data1 == AuraType.PeriodicDamage)
                        {
                            overTime += value * SpellEffectValueRules.PeriodicTickCount(spell, null);
                            dealsDamage = true;
                        }
                        break;
                }
            }
        }
    }
}
