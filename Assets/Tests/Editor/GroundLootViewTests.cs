using System.IO;
using System.Reflection;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Sprites;
using UnityEngine;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Client side of ground loot: item to loot sheet, label text, colour and placement, shipped loot sheets.</summary>
    public sealed class GroundLootViewTests
    {
        private const int ShippedSheetCount = 39;
        private const int DropFrameCount = 6;

        private static string SheetFolder => Path.Combine(Application.streamingAssetsPath, "loot");

        private static string ArtFolder => Path.Combine(Application.dataPath, "Art", "loot");

        private static LootVisuals Shipped => LootVisualsLoader.Current;

        private static ItemTemplate Item(string model = null, EquipType equipType = EquipType.None, string icon = null, string name = "Thing")
        {
            return new ItemTemplate { Model = model, EquipType = equipType, Icon = icon, Name = name };
        }

        [TestCase("longsword", "longsword")]
        [TestCase("shortsword", "shortsword")]
        [TestCase("zweihander", "zweihander")]
        [TestCase("dagger_red", "dagger")]
        [TestCase("battle_axe", "battle_axe")]
        [TestCase("club", "club")]
        [TestCase("smith_hammer", "smith_hammer")]
        [TestCase("greatstaff_purple", "greatstaff")]
        [TestCase("staff_grey", "staff")]
        [TestCase("rod_blue", "rod")]
        [TestCase("wand", "wand")]
        public void Weapon_UsesTheSheetOfItsModel(string model, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetFor(Item(model, EquipType.Weapon)));
        }

        [TestCase("shortbow", EquipType.Ranged, "shortbow")]
        [TestCase("greatbow_orange", EquipType.Ranged, "greatbow")]
        [TestCase("buckler", EquipType.Shield, "buckler")]
        [TestCase("iron_buckler", EquipType.Shield, "buckler")]
        [TestCase("shield", EquipType.Shield, "shield")]
        public void BowAndShield_UseTheSheetOfTheirModel(string model, EquipType equipType, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetFor(Item(model, equipType)));
        }

        [TestCase("cloth_shirt", "clothes")]
        [TestCase("mage_vest_alt1", "clothes")]
        [TestCase("leather_chest", "leather_armor")]
        [TestCase("chain_cuirass", "steel_armor")]
        [TestCase("plate_cuirass", "steel_armor")]
        [TestCase(null, "clothes")]
        public void Chest_UsesTheSheetOfItsArmorKind(string model, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetFor(Item(model, EquipType.Chest)));
        }

        [TestCase(EquipType.Feet, "plate_boots", "boots")]
        [TestCase(EquipType.Belt, null, "belt")]
        [TestCase(EquipType.Ring, null, "ring")]
        [TestCase(EquipType.Helm, "plate_helm", "pouch")]
        [TestCase(EquipType.Legs, "chain_greaves", "pouch")]
        [TestCase(EquipType.Hands, "leather_gloves", "pouch")]
        [TestCase(EquipType.Necklace, null, "pouch")]
        public void OtherEquipment_UsesTheSheetOfItsSlotOrThePouch(EquipType equipType, string model, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetFor(Item(model, equipType)));
        }

        [TestCase("icon_item_potion_hp02_1.png", "Minor Life Potion", "hp_potion")]
        [TestCase("icon_item_potion_mp03_5.png", "Major Mana Serum", "mp_potion")]
        [TestCase("icon_item_skillbook_r01.png", "Tome of Fireball", "book")]
        [TestCase("icon_item_scroll12.png", "Forgotten Ledger", "book")]
        [TestCase("scroll_Smite.png", "Scroll of Smite", "scroll")]
        [TestCase("icon_item_scroll_speed_run_01.png", "Scroll of Agility I", "scroll")]
        [TestCase("icon_item_enchantstone01.png", "Rough Ruby", "gem")]
        [TestCase("icon_item_crystalball01e_r.png", "Lesser Accessory Orb", "gem")]
        [TestCase("icon_item_red_flawless.png", "Flawless Ruby", "gem")]
        [TestCase("icon_item_gold_big.png", "Major Treasury Gold", "coins100")]
        [TestCase("icon_item_claw01.png", "Bizarre Small Broken Claw", "pouch")]
        [TestCase("icon_item_key02.png", "Tower Key", "pouch")]
        public void UnequippableItem_UsesTheSheetOfItsKind(string icon, string name, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetFor(Item("0", EquipType.None, icon, name)));
        }

        [Test]
        public void UnknownItem_UsesTheFallback()
        {
            Assert.AreEqual("pouch", Shipped.SheetFor(null));
            Assert.AreEqual(-1, Shipped.RuleIndexFor(Item("no_such_model", EquipType.Weapon)));
            Assert.AreEqual("pouch", new LootVisuals().SheetFor(Item("longsword", EquipType.Weapon)));
        }

        [TestCase(1, "coins5")]
        [TestCase(24, "coins5")]
        [TestCase(25, "coins25")]
        [TestCase(99, "coins25")]
        [TestCase(100, "coins100")]
        [TestCase(50000, "coins100")]
        public void Gold_UsesTheSheetOfItsAmount(int amount, string sheet)
        {
            Assert.AreEqual(sheet, Shipped.SheetForGold(amount));
        }

        [Test]
        public void Rules_FirstMatchWinsAndAllConditionsMustHold()
        {
            const string json = @"{ ""fallback"": ""bag"", ""rules"": [
                { ""equip_type"": ""Chest"", ""model"": ""plate_*"", ""sheet"": ""a"" },
                { ""model"": ""plate_*"", ""sheet"": ""b"" },
                { ""equip_type"": ""NoSuchSlot"", ""sheet"": ""c"" },
                { ""name"": ""*"" } ] }";
            int warnings = 0;
            LootVisuals visuals = LootVisuals.FromJson(json, _ => warnings++);
            Assert.AreEqual("a", visuals.SheetFor(Item("plate_cuirass", EquipType.Chest)));
            Assert.AreEqual("b", visuals.SheetFor(Item("PLATE_helm", EquipType.Helm)));
            Assert.AreEqual("bag", visuals.SheetFor(Item("cloth_shirt", EquipType.Chest)), "rules without sheet or with an unknown slot never match");
            Assert.AreEqual("bag", visuals.SheetForGold(10));
            Assert.AreEqual(2, warnings);
        }

        [Test]
        public void Rules_BrokenFileLeavesOnlyTheFallback()
        {
            int warnings = 0;
            LootVisuals visuals = LootVisuals.FromJson("{ not json", _ => warnings++);
            Assert.AreEqual(LootVisuals.DefaultFallback, visuals.SheetFor(Item("longsword")));
            Assert.AreEqual(LootVisuals.DefaultFallback, visuals.SheetForGold(5));
            Assert.AreEqual(1, warnings);
        }

        [TestCase("dagger*", "dagger_red", true)]
        [TestCase("dagger*", "Dagger", true)]
        [TestCase("dagger*", "big_dagger", false)]
        [TestCase("*buckler", "iron_buckler", true)]
        [TestCase("*buckler", "buckler_iron", false)]
        [TestCase("*scroll*", "icon_item_scroll12.png", true)]
        [TestCase("club", "reinforced_club", false)]
        [TestCase("club", "club", true)]
        [TestCase("*", "", false)]
        [TestCase("*", "x", true)]
        [TestCase("", null, true)]
        [TestCase("club", null, false)]
        public void Pattern_ComparesWithOptionalWildcardsAtTheEnds(string pattern, string value, bool matches)
        {
            Assert.AreEqual(matches, LootVisuals.MatchesPattern(pattern, value));
        }

        [Test]
        public void ShippedTemplates_ResolveToSheetsThatExist()
        {
            foreach (ItemTemplate template in ItemCatalogLoader.AllTemplates.Values)
            {
                string sheet = Shipped.SheetFor(template);
                Assert.IsTrue(File.Exists(Path.Combine(SheetFolder, sheet + ".json")), $"item {template.Entry} -> missing sheet '{sheet}'");
            }
            foreach (LootGoldTier tier in Shipped.Gold)
            {
                Assert.IsTrue(File.Exists(Path.Combine(SheetFolder, tier.Sheet + ".json")), $"gold -> missing sheet '{tier.Sheet}'");
            }
        }

        [Test]
        public void ShippedSheets_HaveSixDropFramesEndingOnTheRestingSprite()
        {
            string[] files = Directory.GetFiles(SheetFolder, "*.json");
            Assert.AreEqual(ShippedSheetCount, files.Length);
            foreach (string file in files)
            {
                string sheet = Path.GetFileNameWithoutExtension(file);
                FlareAtlasDef atlas = FlareAtlasDef.FromJson(File.ReadAllText(file));
                Assert.AreEqual(sheet + ".png", atlas.Image, sheet);
                Assert.IsTrue(File.Exists(Path.Combine(ArtFolder, atlas.Image)), $"{sheet}: image missing");
                Assert.IsTrue(atlas.Animations.TryGetValue("power", out FlareAnimationDef drop), $"{sheet}: no drop animation");
                Assert.AreEqual(DropFrameCount, drop.FramesCount, sheet);
                Assert.AreEqual(DropFrameCount, drop.Frames.Count, sheet);
                Assert.AreEqual(FlareAnimationType.PlayOnce, drop.Type, sheet);
                Assert.Greater(drop.DurationMs, 0, sheet);
                FlareCell resting = drop.Frames[DropFrameCount - 1][0];
                Assert.IsNotNull(resting, sheet);
                Assert.Greater(resting.W, 1, $"{sheet}: resting frame is a placeholder");
                Assert.Greater(resting.H, 1, $"{sheet}: resting frame is a placeholder");
            }
        }

        [TestCase("Longsword", 1, 0, "Longsword")]
        [TestCase("Minor Life Potion", 3, 0, "Minor Life Potion (3)")]
        [TestCase(null, 0, 37, "37 Gold")]
        [TestCase("Ignored", 2, 5, "5 Gold")]
        [TestCase(null, 1, 0, "Item")]
        public void Label_ShowsNameStackOrGold(string name, int count, int gold, string text)
        {
            Assert.AreEqual(text, GroundLootLabelRules.Text(name, count, gold));
        }

        [TestCase(1, "#9D9D9D")]
        [TestCase(2, "#FFFFFF")]
        [TestCase(3, "#1EFF00")]
        [TestCase(4, "#3B8CFF")]
        [TestCase(5, "#FFD100")]
        [TestCase(6, "#B048F8")]
        [TestCase(0, "#FFFFFF")]
        [TestCase(7, "#FFFFFF")]
        public void Label_IsColouredByQuality(int quality, string html)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(html, out Color expected));
            Assert.AreEqual(expected, new LootConfig().QualityColor(quality));
        }

        [Test]
        public void QualityColours_ComeFromTheConfigAndKeepDefaultsForBrokenEntries()
        {
            LootConfig config = new() { qualityColors = new[] { "#102030", "nonsense" } };
            Assert.AreEqual((Color)new Color32(0x10, 0x20, 0x30, 0xFF), config.QualityColor(1));
            Assert.AreEqual(Color.white, config.QualityColor(2));
            Assert.AreEqual(new LootConfig().QualityColor(6), config.QualityColor(6));
        }

        [Test]
        public void ShippedConfig_MatchesTheDefaultsInCode()
        {
            LootConfigLoader.ResetCacheForTesting();
            LootConfig shipped = LootConfigLoader.Load();
            LootConfig defaults = new();
            FieldInfo[] fields = typeof(LootConfig).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.Greater(fields.Length, 10);
            foreach (FieldInfo field in fields)
            {
                Assert.AreEqual(field.GetValue(defaults), field.GetValue(shipped), field.Name);
            }
        }

        [Test]
        public void Label_SitsCentredAboveTheItem()
        {
            Rect rect = GroundLootLabelRules.Place(new Vector2(100f, 200f), new Vector2(40f, 10f), 30f, 6f, 2f);
            Assert.AreEqual(new Rect(74f, 156f, 52f, 14f), rect);
        }

        [Test]
        public void Labels_OverlappingOnesArePushedUpwardAndTheLowestStays()
        {
            Rect[] rects =
            {
                new(0f, 100f, 50f, 10f),
                new(20f, 104f, 50f, 10f),
                new(10f, 100f, 50f, 10f),
                new(300f, 100f, 50f, 10f),
            };
            GroundLootLabelRules.ResolveOverlaps(rects, rects.Length, 2f, new int[rects.Length]);
            Assert.AreEqual(104f, rects[1].y, "lowest label keeps its place");
            Assert.AreEqual(92f, rects[0].y, "pushed above the lowest with the gap");
            Assert.AreEqual(80f, rects[2].y, "pushed above both");
            Assert.AreEqual(100f, rects[3].y, "label without overlap stays");
            for (int a = 0; a < rects.Length; a++)
            {
                for (int b = a + 1; b < rects.Length; b++)
                {
                    Assert.IsFalse(rects[a].Overlaps(rects[b]), $"{a} overlaps {b}");
                }
            }
        }
    }
}
