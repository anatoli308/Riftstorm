using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Game.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Item tooltip text, inventory slot moves, armour model resolution and the HUD pointer guard rule.</summary>
    public sealed class InventoryUiTests
    {
        private const int AbstractAffix = 10;
        private const int SingleNounAffix = 20;

        private static readonly Dictionary<int, ItemAffix> s_Affixes = new()
        {
            [AbstractAffix] = new ItemAffix { Entry = AbstractAffix, Name = "Burning Light", NameSingleNoun = 0, StatType1 = 4, StatValue1 = 10f },
            [SingleNounAffix] = new ItemAffix
            {
                Entry = SingleNounAffix, Name = "Novice", NameSingleNoun = 1, StatType1 = 5, StatValue1 = 8f, StatType2 = 2, StatValue2 = 20f,
            },
        };

        private static ItemAffix FindAffix(int id) => s_Affixes.TryGetValue(id, out ItemAffix affix) ? affix : null;

        private static ItemTemplate Chainmail() => new()
        {
            Entry = 500, Name = "Chainmail", Quality = ItemQuality.Rare, EquipType = EquipType.Chest, ItemLevel = 12,
            RequiredLevel = 10, StatType1 = 3, StatValue1 = 25, SellPrice = 12.5f,
        };

        private static ItemInstance Rolled(int templateId, int prefix, byte prefixScore, int suffix, byte suffixScore)
        {
            ItemInstance instance = ItemInstance.FromTemplate(templateId);
            instance.SetAffix(0, prefix, prefixScore);
            instance.SetAffix(RarityRules.FirstSuffixSlot, suffix, suffixScore);
            return instance;
        }

        private static ItemTooltipContext Context(int playerLevel) => new()
        {
            PlayerLevel = playerLevel,
            FindAffix = FindAffix,
            QualityColor = _ => new Color32(0x3B, 0x8C, 0xFF, 0xFF),
            UseDescription = spell => spell == 89 ? "Restores 50 health." : null,
        };

        private static InventoryItem Stack(int templateId, int count) => new(ItemInstance.FromTemplate(templateId), count);

        // ---- Tooltip ----

        [TestCase(1, "Junk")]
        [TestCase(2, "Normal")]
        [TestCase(3, "Magic")]
        [TestCase(4, "Rare")]
        [TestCase(5, "Epic")]
        [TestCase(6, "Legendary")]
        public void QualityLabel_NamesTheSixQualities(int quality, string label)
        {
            Assert.AreEqual(label, ItemTooltipText.QualityLabel(quality));
        }

        [Test]
        public void DisplayName_WithoutAffixes_IsTheTemplateName()
        {
            Assert.AreEqual("Chainmail", ItemTooltipText.DisplayName(Chainmail(), ItemInstance.FromTemplate(500), FindAffix));
        }

        [Test]
        public void DisplayName_PrefixLeadsAndSingleNounSuffixTakesTheArticle()
        {
            Assert.AreEqual("Burning Light Chainmail",
                ItemTooltipText.DisplayName(Chainmail(), Rolled(500, AbstractAffix, 50, 0, 0), FindAffix));
            Assert.AreEqual("Chainmail of the Novice",
                ItemTooltipText.DisplayName(Chainmail(), Rolled(500, 0, 0, SingleNounAffix, 50), FindAffix));
            Assert.AreEqual("Burning Light Chainmail of the Novice",
                ItemTooltipText.DisplayName(Chainmail(), Rolled(500, AbstractAffix, 50, SingleNounAffix, 50), FindAffix));
        }

        [Test]
        public void DisplayName_UnknownAffixIsLeftOut()
        {
            Assert.AreEqual("Chainmail", ItemTooltipText.DisplayName(Chainmail(), Rolled(500, 999, 50, 0, 0), FindAffix));
        }

        [Test]
        public void Build_NameCarriesTheQualityColourAndMetaTheLabel()
        {
            ItemTooltipContent content = ItemTooltipText.Build(Chainmail(), ItemInstance.FromTemplate(500), 1, Context(20));
            Assert.AreEqual("<color=#3B8CFF>Chainmail</color>", content.Name);
            StringAssert.StartsWith("Rare", content.Meta);
            StringAssert.Contains("Chest", content.Meta);
            StringAssert.Contains("iLvl 12", content.Meta);
        }

        [Test]
        public void Build_AffixBonusesAreOwnColouredLinesWithTheAppliedValues()
        {
            ItemInstance instance = Rolled(500, AbstractAffix, 100, SingleNounAffix, 0);
            string[] lines = ItemTooltipText.Build(Chainmail(), instance, 1, Context(20)).Description.Split('\n');

            Assert.AreEqual("+25 Armor", lines[0], "template stat stays uncoloured");
            int strength = ItemAffixStats.ScaledValue(10f, 100);
            int agility = ItemAffixStats.ScaledValue(8f, 0);
            int health = ItemAffixStats.ScaledValue(20f, 0);
            Assert.AreEqual($"<color={ItemTooltipText.BonusColor}>+{strength} Strength</color>", lines[1]);
            Assert.AreEqual($"<color={ItemTooltipText.BonusColor}>+{agility} Agility</color>", lines[2]);
            Assert.AreEqual($"<color={ItemTooltipText.BonusColor}>+{health} Health</color>", lines[3]);
        }

        [Test]
        public void Build_RequiredLevelIsRedOnlyBelowIt()
        {
            string below = ItemTooltipText.Build(Chainmail(), ItemInstance.FromTemplate(500), 1, Context(9)).Description;
            string reached = ItemTooltipText.Build(Chainmail(), ItemInstance.FromTemplate(500), 1, Context(10)).Description;
            StringAssert.Contains($"<color={ItemTooltipText.UnmetColor}>Requires level 10.</color>", below);
            StringAssert.Contains("Requires level 10.", reached);
            StringAssert.DoesNotContain(ItemTooltipText.UnmetColor, reached);
        }

        [Test]
        public void Build_ConsumableShowsUseLineStackAndPrice()
        {
            ItemTemplate potion = new()
            {
                Entry = 1, Name = "Minor Life Potion", Quality = ItemQuality.Common, StackCount = 5, Spell1 = 89, RequiredLevel = 1, SellPrice = 5f,
            };
            ItemTooltipContent content = ItemTooltipText.Build(potion, ItemInstance.FromTemplate(1), 3, Context(1));
            StringAssert.Contains("Consumable", content.Meta);
            StringAssert.Contains($"<color={ItemTooltipText.UseColor}>Use: Restores 50 health.</color>", content.Description);
            StringAssert.Contains("Stack: 3 / 5", content.Description);
            StringAssert.Contains("Sell: 5 Gold", content.Description);
            StringAssert.DoesNotContain("Requires level", content.Description);
        }

        // ---- Slot move ----

        [Test]
        public void Move_ToEmptySlot_MovesTheWholeStack()
        {
            InventoryItem from = Stack(1, 4);
            InventoryItem to = InventoryItem.Empty;
            Assert.IsTrue(InventoryStacking.Move(ref from, ref to, 5));
            Assert.IsTrue(from.IsEmpty);
            Assert.AreEqual(Stack(1, 4), to);
        }

        [Test]
        public void Move_OntoDifferentItem_Swaps()
        {
            InventoryItem from = Stack(1, 4);
            InventoryItem to = Stack(2, 1);
            Assert.IsTrue(InventoryStacking.Move(ref from, ref to, 5));
            Assert.AreEqual(Stack(2, 1), from);
            Assert.AreEqual(Stack(1, 4), to);
        }

        [Test]
        public void Move_OntoSameStack_MergesAndKeepsTheOverflow()
        {
            InventoryItem from = Stack(1, 4);
            InventoryItem to = Stack(1, 3);
            Assert.IsTrue(InventoryStacking.Move(ref from, ref to, 5));
            Assert.AreEqual(Stack(1, 2), from);
            Assert.AreEqual(Stack(1, 5), to);
        }

        [Test]
        public void Move_OntoSameStackWithRoom_EmptiesTheSource()
        {
            InventoryItem from = Stack(1, 2);
            InventoryItem to = Stack(1, 3);
            Assert.IsTrue(InventoryStacking.Move(ref from, ref to, 5));
            Assert.IsTrue(from.IsEmpty);
            Assert.AreEqual(Stack(1, 5), to);
        }

        [Test]
        public void Move_OntoFullOrUnstackableSameItem_Swaps()
        {
            InventoryItem from = Stack(1, 2);
            InventoryItem full = Stack(1, 5);
            Assert.IsTrue(InventoryStacking.Move(ref from, ref full, 5));
            Assert.AreEqual(Stack(1, 5), from);
            Assert.AreEqual(Stack(1, 2), full);

            InventoryItem sword = Stack(7, 1);
            InventoryItem sameSword = Stack(7, 1);
            Assert.IsTrue(InventoryStacking.Move(ref sword, ref sameSword, 1));
            Assert.AreEqual(1, sword.Count);
            Assert.AreEqual(1, sameSword.Count);
        }

        [Test]
        public void Move_FromEmptySlot_ChangesNothing()
        {
            InventoryItem from = InventoryItem.Empty;
            InventoryItem to = Stack(2, 1);
            Assert.IsFalse(InventoryStacking.Move(ref from, ref to, 5));
            Assert.IsTrue(from.IsEmpty);
            Assert.AreEqual(Stack(2, 1), to);
        }

        [TestCase(0, 1, true)]
        [TestCase(48, 0, true)]
        [TestCase(3, 3, false)]
        [TestCase(-1, 2, false)]
        [TestCase(2, -1, false)]
        [TestCase(49, 2, false)]
        [TestCase(2, 49, false)]
        public void IsValidMove_NeedsTwoDifferentSlotsInsideTheInventory(int from, int to, bool valid)
        {
            const int slotCount = 49;
            Assert.AreEqual(valid, InventoryStacking.IsValidMove(from, to, slotCount));
        }

        [TestCase(EquipSlot.Chest, EquipType.Chest, true)]
        [TestCase(EquipSlot.Ring1, EquipType.Ring, true)]
        [TestCase(EquipSlot.Ring2, EquipType.Ring, true)]
        [TestCase(EquipSlot.Chest, EquipType.Legs, false)]
        [TestCase(EquipSlot.Ring2, EquipType.Chest, false)]
        [TestCase(EquipSlot.Chest, EquipType.None, false)]
        public void SlotAccepts_MatchesEquipTypeAndBothRingSlots(EquipSlot slot, EquipType type, bool accepted)
        {
            Assert.AreEqual(accepted, EquipRules.SlotAccepts(slot, type));
        }

        // ---- Armour visuals ----

        [Test]
        public void ArmorVisuals_ResolveLayerAndAtlasFromJson()
        {
            ArmorVisuals visuals = ArmorVisuals.FromJson(
                "{\"body\":{\"default_chest\":\"chest\",\"head_short\":\"head\"},"
                + "\"models\":{\"plate_helm\":{\"layer\":\"head\",\"atlas\":\"plate_helm\"},\"broken\":{\"layer\":\"wings\",\"atlas\":\"x\"}}}",
                null);
            Assert.IsTrue(visuals.TryResolve("Plate_Helm", out ArmorLayer layer, out string atlas));
            Assert.AreEqual(ArmorLayer.Head, layer);
            Assert.AreEqual("plate_helm", atlas);
            Assert.IsFalse(visuals.TryResolve("broken", out _, out _));
            Assert.IsFalse(visuals.TryResolve("0", out _, out _));
            Assert.IsFalse(visuals.TryResolve(null, out _, out _));
            Assert.AreEqual(ArmorLayer.Chest, visuals.LayerOfBodyAtlas("default_chest"));
            Assert.AreEqual(ArmorLayer.None, visuals.LayerOfBodyAtlas("longsword"));
        }

        [Test]
        public void ArmorVisuals_BrokenFileGivesAnEmptyMapping()
        {
            List<string> warnings = new();
            ArmorVisuals visuals = ArmorVisuals.FromJson("{ not json", warnings.Add);
            Assert.IsFalse(visuals.TryResolve("plate_helm", out _, out _));
            Assert.AreEqual(1, warnings.Count);
        }

        [TestCase(EquipSlot.Chest, ArmorLayer.Chest)]
        [TestCase(EquipSlot.Legs, ArmorLayer.Legs)]
        [TestCase(EquipSlot.Boots, ArmorLayer.Feet)]
        [TestCase(EquipSlot.Hands, ArmorLayer.Hands)]
        [TestCase(EquipSlot.Helm, ArmorLayer.Head)]
        [TestCase(EquipSlot.MainHand, ArmorLayer.None)]
        [TestCase(EquipSlot.Belt, ArmorLayer.None)]
        public void ArmorVisuals_OnlyFiveSlotsCoverABodyLayer(EquipSlot slot, ArmorLayer layer)
        {
            Assert.AreEqual(layer, ArmorVisuals.LayerOfSlot(slot));
        }

        [TestCase("player_male")]
        [TestCase("player_female")]
        public void ShippedArmorVisuals_EveryArmourModelResolvesToAnExistingAtlas(string genderFolder)
        {
            ArmorVisualsLoader.ResetCacheForTesting();
            ArmorVisuals visuals = ArmorVisualsLoader.Current;
            string folder = Path.Combine(Application.streamingAssetsPath, genderFolder);
            HashSet<string> models = new();
            foreach (ItemTemplate template in ItemCatalogLoader.AllTemplates.Values)
            {
                ArmorLayer slotLayer = ArmorVisuals.LayerOfSlot(template.EquipType.ToEquipSlot());
                if (slotLayer == ArmorLayer.None || string.IsNullOrEmpty(template.Model) || template.Model == "0")
                {
                    continue;
                }
                Assert.IsTrue(visuals.TryResolve(template.Model, out ArmorLayer layer, out string atlas),
                    $"item {template.Entry} model '{template.Model}' has no entry");
                Assert.AreEqual(slotLayer, layer, $"item {template.Entry} model '{template.Model}'");
                if (models.Add(template.Model))
                {
                    Assert.IsTrue(File.Exists(Path.Combine(folder, atlas + ".json")), $"{genderFolder}/{atlas}.json");
                }
            }
            Assert.GreaterOrEqual(models.Count, 30);
        }

        [Test]
        public void ShippedArmorVisuals_KnowTheDefaultBodyLayers()
        {
            ArmorVisualsLoader.ResetCacheForTesting();
            ArmorVisuals visuals = ArmorVisualsLoader.Current;
            Assert.AreEqual(ArmorLayer.Legs, visuals.LayerOfBodyAtlas("default_legs"));
            Assert.AreEqual(ArmorLayer.Feet, visuals.LayerOfBodyAtlas("default_feet"));
            Assert.AreEqual(ArmorLayer.Chest, visuals.LayerOfBodyAtlas("default_chest"));
            Assert.AreEqual(ArmorLayer.Hands, visuals.LayerOfBodyAtlas("default_hands"));
            Assert.AreEqual(ArmorLayer.Head, visuals.LayerOfBodyAtlas("head_short"));
            Assert.AreEqual(ArmorLayer.Head, visuals.LayerOfBodyAtlas("head_long"));
        }

        // ---- Pointer guard ----

        [Test]
        public void PointerGuard_OnlyPickableHudElementsBlockTheWorld()
        {
            VisualElement panelRoot = new();
            VisualElement documentRoot = new();
            VisualElement window = new();
            VisualElement anchor = new() { pickingMode = PickingMode.Ignore };
            List<VisualElement> documentRoots = new() { documentRoot };

            Assert.IsFalse(HudPointerProbe.Blocks(null, panelRoot, documentRoots), "nothing under the pointer");
            Assert.IsFalse(HudPointerProbe.Blocks(panelRoot, panelRoot, documentRoots), "panel root");
            Assert.IsFalse(HudPointerProbe.Blocks(documentRoot, panelRoot, documentRoots), "document root");
            Assert.IsFalse(HudPointerProbe.Blocks(anchor, panelRoot, documentRoots), "transparent full-screen anchor");
            Assert.IsTrue(HudPointerProbe.Blocks(window, panelRoot, documentRoots), "window element");
        }
    }
}
