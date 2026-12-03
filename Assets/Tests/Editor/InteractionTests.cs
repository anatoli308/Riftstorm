using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Input;
using Riftstorm.Game.Npc;
using Riftstorm.Game.UI;
using Riftstorm.Game.Vendors;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Cursor choice, the Interact action, which NPCs can be interacted with and the shipped vendor rules.</summary>
    public sealed class InteractionTests
    {
        [TestCase(true, false, false, CursorKind.Attack)]
        [TestCase(true, true, true, CursorKind.Attack)]
        [TestCase(false, true, false, CursorKind.Interact)]
        [TestCase(false, false, true, CursorKind.Interact)]
        [TestCase(false, false, false, CursorKind.Default)]
        public void Cursor_AttackWinsThenInteractElseDefault(bool hostile, bool npc, bool loot, CursorKind expected)
        {
            Assert.AreEqual(expected, CursorRules.Choose(hostile, npc, loot));
        }

        [Test]
        public void InteractAction_IsBoundToFAndSharesItsKeyWithNoOtherDefault()
        {
            Assert.IsTrue(GameActions.TryFind("world.interact", out GameAction action));
            Assert.AreSame(GameActions.Interact, action);
            Assert.AreEqual(new InputChord(Key.F), action.DefaultPrimary);
            Assert.AreEqual(InputActionKind.Press, action.Kind);
            Assert.IsTrue(action.CanRebind(BindingSlot.Primary));
            foreach (GameAction other in GameActions.All)
            {
                if (other == action || other.Context != action.Context)
                {
                    continue;
                }
                Assert.AreNotEqual(action.DefaultPrimary, other.DefaultPrimary, other.Id);
                Assert.AreNotEqual(action.DefaultPrimary, other.DefaultSecondary, other.Id);
            }
        }

        [Test]
        public void Npc_IsInteractableOnlyWhenFriendlyAliveAndOfferingAnInteraction()
        {
            NpcTemplate vendor = new() { Entry = 1, NpcFlags = NpcFlagsMask.Vendor | NpcFlagsMask.Gossip };
            NpcTemplate talker = new() { Entry = 2, NpcFlags = NpcFlagsMask.Gossip | NpcFlagsMask.QuestGiver };

            Assert.IsTrue(NpcInteractions.IsInteractable(isFriendlyNpc: true, isDead: false, vendor));
            Assert.IsFalse(NpcInteractions.IsInteractable(isFriendlyNpc: true, isDead: true, vendor), "dead");
            Assert.IsFalse(NpcInteractions.IsInteractable(isFriendlyNpc: false, isDead: false, vendor), "hostile");
            Assert.IsFalse(NpcInteractions.IsInteractable(isFriendlyNpc: true, isDead: false, talker), "gossip is not implemented");
            Assert.IsFalse(NpcInteractions.IsInteractable(isFriendlyNpc: true, isDead: false, null));
        }

        [Test]
        public void ShippedVendorRules_EqualTheDefaultsWithoutWarnings()
        {
            List<string> warnings = new();
            string path = Path.Combine(Application.streamingAssetsPath, NpcCatalogLoader.SubFolder, VendorSettingsLoader.FileName);
            VendorSettings shipped = VendorSettings.FromJson(File.ReadAllText(path), warnings.Add);
            VendorSettings defaults = VendorSettings.Default;

            Assert.AreEqual(0, warnings.Count, string.Join("\n", warnings));
            Assert.AreNotSame(defaults, shipped, "the file itself was parsed");
            Assert.AreEqual(defaults.InteractRangeCells, shipped.InteractRangeCells);
            Assert.AreEqual(defaults.ServerRangeToleranceCells, shipped.ServerRangeToleranceCells);
            Assert.AreEqual(defaults.RestockSeconds, shipped.RestockSeconds);
            Assert.AreEqual(defaults.MaxRandomSlots, shipped.MaxRandomSlots);
            Assert.AreEqual(defaults.LevelBandBelow, shipped.LevelBandBelow);
            Assert.AreEqual(defaults.LevelBandAbove, shipped.LevelBandAbove);
            Assert.AreEqual(defaults.BandedRowsFollowBuyer, shipped.BandedRowsFollowBuyer);
            Assert.AreEqual(defaults.MinItemLevel, shipped.MinItemLevel);
            Assert.AreEqual(defaults.MaxItemLevel, shipped.MaxItemLevel);
            Assert.AreEqual(defaults.GreenChanceFactor, shipped.GreenChanceFactor);
            Assert.AreEqual(defaults.BlueChanceFactor, shipped.BlueChanceFactor);
            Assert.AreEqual(defaults.GoldChanceFactor, shipped.GoldChanceFactor);
            Assert.AreEqual(defaults.PurpleChanceFactor, shipped.PurpleChanceFactor);
            Assert.AreEqual(defaults.UseItemBuyCostRatio, shipped.UseItemBuyCostRatio);
            Assert.AreEqual(defaults.BuyPriceMultiplier, shipped.BuyPriceMultiplier);
            Assert.AreEqual(defaults.SellPriceFactor, shipped.SellPriceFactor);
            Assert.AreEqual(defaults.AffixValuePercent, shipped.AffixValuePercent);
            Assert.AreEqual(defaults.UnpricedValuePerLevel, shipped.UnpricedValuePerLevel);
            Assert.AreEqual(defaults.BuybackSlots, shipped.BuybackSlots);
            for (int preference = 0; preference <= 4; preference++)
            {
                CollectionAssert.AreEqual(defaults.ArmorTypes(preference), shipped.ArmorTypes(preference), $"armor preference {preference}");
            }
            Assert.AreEqual(4f, shipped.InteractRangeCells);
            Assert.AreEqual(600f, shipped.RestockSeconds);
            Assert.AreEqual(4f, shipped.BuyPriceMultiplier);
        }

        [Test]
        public void VendorRules_RejectValuesOutsideTheirRange()
        {
            List<string> warnings = new();
            VendorSettings settings = VendorSettings.FromJson(
                "{\"interaction\": {\"interact_range_cells\": 0, \"server_range_tolerance_cells\": 2}}", warnings.Add);

            Assert.AreEqual(4f, settings.InteractRangeCells, "0 is rejected");
            Assert.AreEqual(2f, settings.ServerRangeToleranceCells);
            Assert.Greater(warnings.Count, 0);
        }
    }
}
