using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Spells;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>
    /// Pins <see cref="StatId"/> to the meaning the original data gives each id: affix names of the
    /// original generator, gem names, a hand-authored item and spells whose text names the stat.
    /// </summary>
    public sealed class StatIdDataTests
    {
        private const int EyeGouge = 59;

        private static string ItemsFile(string fileName) =>
            File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ItemCatalogLoader.SubFolder, fileName));

        private static long MaskOf(StatId stat) => 1L << ((int)stat - 1);

        private static SpellTemplateEffect StatAuraOf(int spellEntry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            Assert.That(spell, Is.Not.Null, $"spell {spellEntry}");
            for (int slot = 1; slot <= spell.EffectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                bool isStatAura = effect.Effect == SpellEffect.ApplyAura
                    && ((AuraType)effect.Data1 == AuraType.ModifyStat || (AuraType)effect.Data1 == AuraType.ModifyStatPct);
                if (isStatAura)
                {
                    return effect;
                }
            }
            Assert.Fail($"{spell.Name} has no stat aura");
            return default;
        }

        // Name = erstes Substantiv, das der Original-Generator (ItemGenerator.cpp) der Stat gibt.
        [TestCase("Novice", StatId.Mana)]
        [TestCase("Vim", StatId.Health)]
        [TestCase("Guard", StatId.ArmorValue)]
        [TestCase("Fist", StatId.Strength)]
        [TestCase("Dexterity", StatId.Agility)]
        [TestCase("Volunteering", StatId.Willpower)]
        [TestCase("Brain", StatId.Intelligence)]
        [TestCase("Grit", StatId.Courage)]
        [TestCase("Relxation", StatId.Regeneration)]
        [TestCase("Rationale", StatId.Meditate)]
        [TestCase("Attack", StatId.WeaponValue)]
        [TestCase("Bowyer", StatId.RangedWeaponValue)]
        [TestCase("Brute", StatId.MeleeCritical)]
        [TestCase("Mess", StatId.RangedCritical)]
        [TestCase("Evoker", StatId.SpellCritical)]
        [TestCase("Dodge", StatId.DodgeRating)]
        [TestCase("Barrier", StatId.BlockRating)]
        [TestCase("Frost", StatId.ResistFrost)]
        [TestCase("Flame", StatId.ResistFire)]
        [TestCase("Shades", StatId.ResistShadow)]
        [TestCase("Glim", StatId.ResistHoly)]
        [TestCase("Balance", StatId.StaffSkill)]
        [TestCase("Rock", StatId.MaceSkill)]
        [TestCase("Conflict", StatId.AxesSkill)]
        [TestCase("Squire", StatId.SwordSkill)]
        [TestCase("Bowman", StatId.RangedSkill)]
        [TestCase("Thief", StatId.DaggerSkill)]
        [TestCase("Incantation", StatId.WandSkill)]
        [TestCase("Absorption", StatId.ShieldSkill)]
        public void ExportedSingleStatAffix_GrantsTheStatItsNameStandsFor(string affixName, StatId expected)
        {
            Dictionary<int, ItemAffix> export = AffixCatalogLoader.Parse(ItemsFile("_affixes.json"));
            int found = 0;
            foreach (ItemAffix affix in export.Values)
            {
                if (affix.Name != affixName || affix.StatType2 != 0)
                {
                    continue;
                }
                found++;
                Assert.That((StatId)affix.StatType1, Is.EqualTo(expected), $"affix {affix.Entry} '{affix.Name}'");
            }
            Assert.That(found, Is.EqualTo(1), $"single-stat affix named '{affixName}'");
        }

        [Test]
        public void ExportedAffixes_OnlyCarryStatsTheCatalogDescribes()
        {
            foreach (ItemAffix affix in AffixCatalogLoader.Parse(ItemsFile("_affixes.json")).Values)
            {
                for (int slot = 0; slot < 4; slot++)
                {
                    int statType = affix.GetStat(slot).Item1;
                    if (statType != 0)
                    {
                        Assert.That(StatCatalog.TryGet((StatId)statType, out StatInfo _), Is.True, $"stat {statType} of affix {affix.Entry}");
                    }
                }
            }
        }

        [TestCase("+1 Strength", StatId.Strength)]
        [TestCase("+1 Agility", StatId.Agility)]
        [TestCase("+1 Willpower", StatId.Willpower)]
        [TestCase("+1 Intellect", StatId.Intelligence)]
        [TestCase("+1 Courage", StatId.Courage)]
        public void ExportedGem_GrantsTheStatInItsName(string gemName, StatId expected)
        {
            string pattern = "\"name\":\\s*\"" + Regex.Escape(gemName) + "\"[^}]*?\"stat_1\":\\s*(\\d+)";
            Match match = Regex.Match(ItemsFile("_gems.json"), pattern);
            Assert.That(match.Success, Is.True, gemName);
            Assert.That(int.Parse(match.Groups[1].Value), Is.EqualTo((int)expected), gemName);
        }

        [Test]
        public void RecruitsLongbow_GrantsRangedSkill()
        {
            const int recruitsLongbow = 1032;
            ItemTemplate bow = ItemCatalogLoader.GetTemplateOrNull(recruitsLongbow);
            Assert.That(bow, Is.Not.Null);
            Assert.That(bow.Name, Is.EqualTo("Recruit's Longbow"));
            Assert.That((StatId)bow.StatType2, Is.EqualTo(StatId.RangedSkill));
        }

        // Spell und die Stat, die seine Beschreibung nennt.
        [TestCase(3, StatId.ParryChanceBonus, TestName = "BlessingOfDefense_AddsParryChance")]
        [TestCase(19, StatId.BlockRating, TestName = "ShieldBlock_RaisesBlockRating")]
        [TestCase(22, StatId.Intelligence, TestName = "VimOfWisdom_RaisesIntelligence")]
        [TestCase(23, StatId.SpellCritical, TestName = "BoonOfClairvoyance_RaisesSpellCritical")]
        [TestCase(42, StatId.RangedCooldown, TestName = "ArrowFlurry_CutsTheRangedCooldown")]
        [TestCase(61, StatId.Health, TestName = "BlessingOfHealth_RaisesHealth")]
        [TestCase(241, StatId.ArmorValue, TestName = "GraveShard_LowersArmor")]
        [TestCase(266, StatId.Strength, TestName = "ScrollOfStrength_RaisesStrength")]
        public void SpellStatMask_TargetsExactlyTheStatItsTextNames(int spellEntry, StatId expected)
        {
            Assert.That(StatAuraOf(spellEntry).Data2, Is.EqualTo(MaskOf(expected)));
        }

        [Test]
        public void EyeGouge_LowersTheWeaponAndShieldSkillsOfItsOriginalMask()
        {
            long mask = StatAuraOf(EyeGouge).Data2;
            StatId[] lowered =
            {
                StatId.StaffSkill, StatId.MaceSkill, StatId.AxesSkill, StatId.SwordSkill,
                StatId.DaggerSkill, StatId.WandSkill, StatId.ShieldSkill,
            };
            long known = 0L;
            foreach (StatId stat in lowered)
            {
                Assert.That(mask & MaskOf(stat), Is.Not.EqualTo(0L), stat.ToString());
                known |= MaskOf(stat);
            }
            foreach (StatInfo info in StatCatalog.All)
            {
                bool expected = (known & MaskOf(info.Id)) != 0L;
                Assert.That((mask & MaskOf(info.Id)) != 0L, Is.EqualTo(expected), info.Name);
            }
        }
    }
}
