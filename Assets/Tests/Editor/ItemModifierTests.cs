using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.UI;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Base stats by item level, rarity tiers, modifier rolls, the affix overlay, display names and shields.</summary>
    public sealed class ItemModifierTests
    {
        private const int LongswordDamage = 9;
        private const int PlateArmor = 8;

        private static string ItemsFile(string fileName) =>
            File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ItemCatalogLoader.SubFolder, fileName));

        private static ItemTemplate Generated(string model, int level, int quality)
        {
            foreach (ItemTemplate template in ItemCatalogLoader.AllTemplates.Values)
            {
                if (template.Generated == 1 && template.Model == model && template.RequiredLevel == level && template.Quality == quality)
                {
                    return template;
                }
            }
            Assert.Fail($"no generated template for {model}, level {level}, quality {quality}");
            return null;
        }

        private static ItemAffix Affix(int entry, string name, bool prefix, int stat, int minLevel = 1, int maxLevel = 5) => new()
        {
            Entry = entry, Name = name, NameSingleNoun = prefix ? 0 : 1, StatType1 = stat, StatValue1 = 4f,
            MinLevel = minLevel, MaxLevel = maxLevel,
        };

        // ---- Base stats ----

        [TestCase(1, 2, 9)]
        [TestCase(10, 2, 19)]
        [TestCase(25, 2, 35)]
        [TestCase(1, 6, 13)]
        [TestCase(10, 6, 27)]
        [TestCase(25, 6, 51)]
        [TestCase(25, 1, 28)]
        public void WeaponDamage_GrowsWithItemLevelAndQuality(int level, int quality, int expected)
        {
            Assert.AreEqual(expected, ItemBaseStatRules.Default.WeaponDamage(LongswordDamage, level, quality));
        }

        [TestCase(EquipType.Chest, 1, 2, 8)]
        [TestCase(EquipType.Chest, 10, 2, 17)]
        [TestCase(EquipType.Chest, 25, 2, 31)]
        [TestCase(EquipType.Chest, 25, 6, 45)]
        [TestCase(EquipType.Legs, 1, 2, 6)]
        [TestCase(EquipType.Helm, 1, 2, 5)]
        [TestCase(EquipType.Hands, 1, 2, 4)]
        [TestCase(EquipType.Feet, 1, 2, 4)]
        [TestCase(EquipType.Shield, 1, 2, 8)]
        [TestCase(EquipType.Ring, 25, 6, 0)]
        [TestCase(EquipType.Weapon, 25, 6, 0)]
        public void Armor_FollowsSlotWeightLevelAndQuality(EquipType type, int level, int quality, int expected)
        {
            Assert.AreEqual(expected, ItemBaseStatRules.Default.Armor(PlateArmor, type, level, quality));
        }

        [Test]
        public void ItemLevel_FallsBackFromItemLevelToRequiredLevelToOne()
        {
            Assert.AreEqual(7, ItemBaseStatRules.ItemLevel(new ItemTemplate { ItemLevel = 7, RequiredLevel = 3 }));
            Assert.AreEqual(3, ItemBaseStatRules.ItemLevel(new ItemTemplate { RequiredLevel = 3 }));
            Assert.AreEqual(1, ItemBaseStatRules.ItemLevel(new ItemTemplate()));
            Assert.AreEqual(1, ItemBaseStatRules.ItemLevel(null));
        }

        [Test]
        public void ShippedTemplates_GetBaseStatsFromModelLevelAndQuality()
        {
            Assert.AreEqual(38, ItemBaseStats.WeaponDamageOf(Generated("longsword", 25, 3), LongswordDamage));
            Assert.AreEqual(10, ItemBaseStats.WeaponDamageOf(Generated("longsword", 1, 3), LongswordDamage));
            Assert.AreEqual(45, ItemBaseStats.ArmorOf(Generated("plate_cuirass", 25, 6)));
            Assert.AreEqual(8, ItemBaseStats.ArmorOf(Generated("plate_cuirass", 1, 2)));
            Assert.AreEqual(3, ItemBaseStats.ArmorOf(Generated("mage_vest_alt2", 1, 2)), "model missing in equipment.json");
            Assert.AreEqual(0, ItemBaseStats.ArmorOf(Generated("longsword", 1, 3)));
        }

        [Test]
        public void ShippedFiles_EqualTheCodeDefaults()
        {
            List<string> warnings = new();
            ItemBaseStatRules rules = ItemBaseStatRules.FromJson(ItemsFile(ItemRulesLoader.BaseStatsFileName), warnings.Add);
            RarityTiers tiers = RarityTiers.FromJson(ItemsFile(ItemRulesLoader.RarityFileName), warnings.Add);
            CollectionAssert.IsEmpty(warnings);

            ItemBaseStatRules defaults = ItemBaseStatRules.Default;
            Assert.AreEqual(defaults.DamageGrowthPerLevel, rules.DamageGrowthPerLevel);
            Assert.AreEqual(defaults.ArmorGrowthPerLevel, rules.ArmorGrowthPerLevel);
            Assert.AreEqual(defaults.UnlistedModelArmor, rules.UnlistedModelArmor);
            foreach (EquipType type in Enum.GetValues(typeof(EquipType)))
            {
                Assert.AreEqual(defaults.SlotWeight(type), rules.SlotWeight(type), type.ToString());
            }
            for (int quality = RarityTiers.MinQuality; quality <= RarityTiers.MaxQuality; quality++)
            {
                Assert.AreEqual(defaults.QualityFactor(quality), rules.QualityFactor(quality), $"factor {quality}");
                RarityTier expected = RarityTiers.Default.Of(quality);
                RarityTier shipped = tiers.Of(quality);
                Assert.AreEqual(expected.Name, shipped.Name);
                Assert.AreEqual(expected.MinAffixes, shipped.MinAffixes);
                Assert.AreEqual(expected.MaxAffixes, shipped.MaxAffixes);
                Assert.AreEqual(expected.MaxPrefixes, shipped.MaxPrefixes);
                Assert.AreEqual(expected.MaxSuffixes, shipped.MaxSuffixes);
            }
        }

        // ---- Rarity tiers and rolls ----

        [TestCase(3, 10)]
        [TestCase(4, 10)]
        [TestCase(5, 25)]
        [TestCase(6, 25)]
        [TestCase(6, 1)]
        public void Roll_KeepsCountLimitsBandAndFamiliesOverManySeeds(int quality, int level)
        {
            int gear = LootTablesLoader.Current.Gear(level, quality, GearKind.Armor, 0)[0];
            RarityTier tier = RarityTiers.Current.Of(quality);
            HashSet<int> counts = new();
            for (ulong seed = 1; seed <= 300; seed++)
            {
                ItemInstance instance = ItemFactory.Create(gear, seed);
                int prefixes = 0;
                int suffixes = 0;
                HashSet<int> families = new();
                for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
                {
                    int id = instance.GetAffix(slot).id;
                    if (id == 0)
                    {
                        continue;
                    }
                    Assert.IsTrue(AffixCatalogLoader.TryGetAffix(id, out ItemAffix affix), $"affix {id}");
                    Assert.AreEqual(RarityRules.IsPrefixSlot(slot), affix.IsPrefix, $"kind of affix {id} in slot {slot}");
                    Assert.That(level, Is.InRange(affix.MinLevel, affix.MaxLevel), $"band of affix {id}");
                    Assert.IsTrue(families.Add(affix.StatType1), $"family {affix.StatType1} twice, seed {seed}");
                    prefixes += affix.IsPrefix ? 1 : 0;
                    suffixes += affix.IsPrefix ? 0 : 1;
                }
                Assert.That(prefixes + suffixes, Is.InRange(tier.MinAffixes, tier.MaxAffixes), $"seed {seed}");
                Assert.LessOrEqual(prefixes, tier.MaxPrefixes);
                Assert.LessOrEqual(suffixes, tier.MaxSuffixes);
                counts.Add(prefixes + suffixes);
            }
            Assert.AreEqual(tier.MaxAffixes - tier.MinAffixes + 1, counts.Count, "every count of the range occurs");
        }

        [Test]
        public void RollAffixes_NeverPicksAFamilyTwiceEvenAcrossPrefixAndSuffix()
        {
            ItemAffix[] catalog =
            {
                Affix(1, "Fierce", true, 4), Affix(2, "Mighty", true, 4), Affix(3, "Quick", true, 5),
                Affix(4, "Ogre", false, 4), Affix(5, "Owl", false, 7),
            };
            AffixPool pool = AffixPool.Build(catalog, 3);
            RarityTier tier = new("Test", 6, 6, 3, 3);
            for (int seed = 0; seed < 50; seed++)
            {
                ItemInstance instance = ItemInstance.FromTemplate(1);
                ItemRoller.RollAffixes(ref instance, tier, pool, new System.Random(seed));
                Assert.AreEqual(3, instance.AffixCount, "three families exist: strength, agility, intelligence");
            }
        }

        [Test]
        public void AffixPool_LevelsOutsideTheBandsUseTheNearestBand()
        {
            ItemAffix[] catalog = { Affix(1, "Low", true, 4, 1, 5), Affix(2, "High", true, 4, 20, 25) };
            Assert.AreEqual(25, AffixPool.ClampLevel(catalog, 60));
            Assert.AreEqual(1, AffixPool.ClampLevel(catalog, 0));
            Assert.AreEqual(2, AffixPool.Build(catalog, 60).Prefixes[0].AffixIds[0]);
            Assert.AreSame(AffixCatalogLoader.PoolFor(25), AffixCatalogLoader.PoolFor(99), "shipped catalog above level 25");
            Assert.Greater(AffixCatalogLoader.PoolFor(99).Prefixes.Count, 0);
        }

        // ---- Overlay ----

        [Test]
        public void MergeOverlay_AddsNewEntriesAndReplacesExistingOnes()
        {
            Dictionary<int, ItemAffix> catalog = AffixCatalogLoader.Parse(
                "{\"10\":{\"name\":\"Old\",\"stat_type1\":4,\"stat_value1\":2.0},\"11\":{\"name\":\"Kept\"}}");
            Dictionary<int, ItemAffix> overlay = AffixCatalogLoader.Parse(
                "{\"_comment\":{\"name\":\"note\"},\"10\":{\"name\":\"New\"},\"100001\":{\"entry\":100001,\"name\":\"Added\"}}");
            AffixCatalogLoader.MergeOverlay(catalog, overlay);
            Assert.AreEqual(3, catalog.Count);
            Assert.AreEqual("New", catalog[10].Name);
            Assert.AreEqual("Kept", catalog[11].Name);
            Assert.AreEqual("Added", catalog[100001].Name);
        }

        [Test]
        public void ShippedOverlay_UsesTheReservedRangeAndRealStatsWithPositiveValues()
        {
            Dictionary<int, ItemAffix> export = AffixCatalogLoader.Parse(ItemsFile("_affixes.json"));
            Dictionary<int, ItemAffix> overlay = AffixCatalogLoader.Parse(ItemsFile(AffixCatalogLoader.OverlayFileName));
            foreach (int entry in export.Keys)
            {
                Assert.Less(entry, AffixCatalogLoader.RiftstormFirstEntry, "exported entry inside the Riftstorm range");
            }
            Dictionary<int, int> bandsPerStat = new();
            foreach (ItemAffix affix in overlay.Values)
            {
                Assert.GreaterOrEqual(affix.Entry, AffixCatalogLoader.RiftstormFirstEntry);
                Assert.IsFalse(string.IsNullOrWhiteSpace(affix.Name), $"name of {affix.Entry}");
                Assert.IsTrue(Enum.IsDefined(typeof(StatId), affix.StatType1), $"stat {affix.StatType1} of {affix.Entry}");
                Assert.IsTrue(StatCatalog.TryGet((StatId)affix.StatType1, out StatInfo _), $"catalog entry of stat {affix.StatType1}");
                Assert.GreaterOrEqual(ItemAffixStats.ScaledValue(affix.StatValue1, 0), 1, $"lowest roll of {affix.Name}");
                Assert.LessOrEqual(affix.MinLevel, affix.MaxLevel);
                bandsPerStat[affix.StatType1] = (bandsPerStat.TryGetValue(affix.StatType1, out int bands) ? bands : 0) + 1;
                Assert.IsTrue(AffixCatalogLoader.TryGetAffix(affix.Entry, out ItemAffix loaded), "merged by the loader");
                Assert.AreEqual(affix.Name, loaded.Name);
            }
            int[] expectedStats = { 41, 42, 43, 44, 45, 46, 47, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62 };
            Assert.AreEqual(expectedStats.Length, bandsPerStat.Count);
            foreach (int stat in expectedStats)
            {
                Assert.AreEqual(4, bandsPerStat[stat], $"bands of stat {stat}");
            }
            Assert.IsTrue(AffixCatalogLoader.TryGetAffix(7541, out ItemAffix _), "export still loaded");
        }

        // ---- Names, tooltip, stacking ----

        [Test]
        public void DisplayName_FollowsTheQualityRule()
        {
            Dictionary<int, ItemAffix> affixes = new()
            {
                [1] = Affix(1, "Fierce", true, 42), [2] = Affix(2, "Quick", true, 50), [3] = Affix(3, "Sturdy", true, 61),
                [4] = Affix(4, "Ox", false, 41), [5] = Affix(5, "Leech", false, 53),
            };
            ItemAffix Find(int id) => affixes.TryGetValue(id, out ItemAffix affix) ? affix : null;
            ItemTemplate sword = new() { Entry = 9, Name = "Longsword", Quality = ItemQuality.Rare };

            Assert.AreEqual("Longsword", ItemTooltipText.DisplayName(sword, ItemInstance.FromTemplate(9), Find), "normal");

            ItemInstance magic = ItemInstance.FromTemplate(9);
            magic.SetAffix(0, 1, 40);
            magic.SetAffix(RarityRules.FirstSuffixSlot, 4, 40);
            Assert.AreEqual("Fierce Longsword of the Ox", ItemTooltipText.DisplayName(sword, magic, Find), "magic");

            ItemInstance rare = ItemInstance.FromTemplate(9);
            rare.SetAffix(0, 1, 10);
            rare.SetAffix(1, 2, 90);
            rare.SetAffix(2, 3, 50);
            rare.SetAffix(3, 4, 20);
            rare.SetAffix(4, 5, 70);
            Assert.AreEqual("Quick Longsword of the Leech", ItemTooltipText.DisplayName(sword, rare, Find), "best prefix and suffix");
        }

        [Test]
        public void Tooltip_ShowsBaseArmorAboveTheModifiersAndOneLinePerModifier()
        {
            Dictionary<int, ItemAffix> affixes = new();
            ItemInstance instance = ItemInstance.FromTemplate(3);
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                affixes[slot + 1] = Affix(slot + 1, "A" + slot, RarityRules.IsPrefixSlot(slot), 4 + slot);
                instance.SetAffix(slot, slot + 1, 100);
            }
            ItemTooltipContext context = new()
            {
                FindAffix = id => affixes.TryGetValue(id, out ItemAffix affix) ? affix : null,
                BaseArmor = _ => 31,
            };
            ItemTemplate chest = new() { Entry = 3, Name = "Cuirass", Quality = ItemQuality.Legendary, EquipType = EquipType.Chest };
            string[] lines = ItemTooltipText.Build(chest, instance, 1, context).Description.Split('\n');
            Assert.AreEqual("Armor 31", lines[0]);
            Assert.AreEqual(1 + RarityRules.MaxAffixSlots, lines.Length);
            StringAssert.StartsWith("Legendary", ItemTooltipText.Build(chest, instance, 1, context).Meta);
        }

        [Test]
        public void Stacking_KeepsInstancesApartThatDifferInTheSixthModifier()
        {
            ItemInstance first = ItemInstance.FromTemplate(5);
            first.SetAffix(5, 77, 10);
            ItemInstance second = first;
            second.SetAffix(5, 77, 11);
            Assert.AreNotEqual(first, second);
            Assert.AreNotEqual(first.GetHashCode(), second.GetHashCode());

            InventoryItem[] slots = new InventoryItem[4];
            InventoryStacking.Add(slots, slots.Length, first, 1, 5);
            InventoryStacking.Add(slots, slots.Length, second, 1, 5);
            InventoryStacking.Add(slots, slots.Length, first, 1, 5);
            Assert.AreEqual(2, slots[0].Count);
            Assert.AreEqual(1, slots[1].Count);
            Assert.IsTrue(slots[2].IsEmpty);
        }

        // ---- Off-hands ----

        [Test]
        public void EveryOffhandTemplate_ResolvesToAShieldWithBlockAndArmor()
        {
            string json = File.ReadAllText(Path.Combine(
                Application.streamingAssetsPath, OffhandCatalogLoader.DefaultSubFolder, OffhandCatalogLoader.DefaultFileName));
            OffhandCatalog catalog = OffhandCatalog.FromJson(json);
            const int leatherMaterial = 4;
            const int leatherChestArmor = 5;
            const int chainChestArmor = 6;
            int shields = 0;
            foreach (ItemTemplate template in ItemCatalogLoader.AllTemplates.Values)
            {
                if (template.EquipType != EquipType.Shield)
                {
                    continue;
                }
                shields++;
                Assert.IsTrue(catalog.TryGet(template.Model, out OffhandDefinition offhand), $"model '{template.Model}' of {template.Entry}");
                Assert.IsTrue(offhand.CanBlock, $"{template.Model} cannot block");
                Assert.Greater(ShieldRules.EquipmentBlockRating(offhand), 0, $"block of {template.Model}");
                int chestArmor = template.ArmorType == leatherMaterial ? leatherChestArmor : chainChestArmor;
                int expected = ItemBaseStatRules.Default.Armor(
                    chestArmor, EquipType.Shield, ItemBaseStatRules.ItemLevel(template), template.Quality);
                Assert.AreEqual(expected, ItemBaseStats.ArmorOf(template), $"armour of {template.Entry}");
            }
            Assert.AreEqual(127, shields);
        }
    }
}
