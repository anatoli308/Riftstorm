using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Characters;

namespace Riftstorm.Tests
{
    /// <summary>Saved characters as JSON (<see cref="CharacterSnapshotCodec"/>) and the store of waiting snapshots.</summary>
    public sealed class CharacterSnapshotCodecTests
    {
        private const int BackpackSlots = 20;
        private const int BagSlotCount = 4;
        private const int LargestBag = 24;
        private const int EquipSlotCount = 12;
        private const int AffixSlots = 6;
        private const int SizeBudgetBytes = CharacterSnapshotCodec.MaxStateBytes / 4;

        [Test]
        public void FullSnapshot_RoundTripsEveryField()
        {
            CharacterSnapshot saved = new()
            {
                Level = 17,
                Experience = 432,
                StatPoints = 3,
                SkillPoints = 2,
                TalentPoints = 1,
                Gold = 98765,
                Health = 321,
                Mana = 45,
                PvpEnabled = true,
                HardcoreEnabled = true,
                Position = new SnapshotPosition { Map = 3, X = 12.5f, Y = 40.25f },
            };
            saved.SpentStats["strength"] = 20;
            saved.SpentStats["fortitude"] = 7;
            saved.Spells.Add(new SnapshotSpell { Entry = 81, Rank = 1 });
            saved.Spells.Add(new SnapshotSpell { Entry = 500, Rank = 4 });
            saved.Bags.Add(new SnapshotSlotItem { Slot = 2, Item = new SnapshotItem { Template = 100003, Rarity = 1 } });
            saved.Inventory.Add(new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = 5, Count = 12, Item = new SnapshotItem { Template = 7 } });
            saved.Inventory.Add(new SnapshotStack { Bag = 2, Slot = 9, Count = 1, Item = RolledItem(4242) });
            saved.Equipment.Add(new SnapshotSlotItem { Slot = 9, Item = RolledItem(16) });

            CharacterSnapshot read = Read(CharacterSnapshotCodec.ToJson(saved));

            Assert.That(read.Version, Is.EqualTo(CharacterSnapshot.CurrentVersion));
            Assert.That(read.Level, Is.EqualTo(17));
            Assert.That(read.Experience, Is.EqualTo(432));
            Assert.That(new[] { read.StatPoints, read.SkillPoints, read.TalentPoints }, Is.EqualTo(new[] { 3, 2, 1 }));
            Assert.That(read.SpentStats, Is.EquivalentTo(new Dictionary<string, int> { ["strength"] = 20, ["fortitude"] = 7 }));
            Assert.That(read.Spells.ConvertAll(spell => spell.Entry + ":" + spell.Rank), Is.EqualTo(new[] { "81:1", "500:4" }));
            Assert.That(read.Gold, Is.EqualTo(98765));
            Assert.That(new[] { read.Health, read.Mana }, Is.EqualTo(new[] { 321, 45 }));
            Assert.That(read.PvpEnabled, Is.True);
            Assert.That(read.HardcoreEnabled, Is.True);
            Assert.That(new[] { read.Position.Map, read.Position.X, read.Position.Y }, Is.EqualTo(new[] { 3f, 12.5f, 40.25f }));
            Assert.That(read.Bags.Count, Is.EqualTo(1));
            Assert.That(new[] { read.Bags[0].Slot, read.Bags[0].Item.Template, read.Bags[0].Item.Rarity }, Is.EqualTo(new[] { 2, 100003, 1 }));
            Assert.That(read.Inventory.Count, Is.EqualTo(2));
            Assert.That(new[] { read.Inventory[0].Bag, read.Inventory[0].Slot, read.Inventory[0].Count, read.Inventory[0].Item.Template },
                Is.EqualTo(new[] { SnapshotStack.Backpack, 5, 12, 7 }));
            Assert.That(new[] { read.Inventory[1].Bag, read.Inventory[1].Slot, read.Inventory[1].Count }, Is.EqualTo(new[] { 2, 9, 1 }));
            AssertRolledItem(read.Inventory[1].Item, 4242);
            Assert.That(read.Equipment[0].Slot, Is.EqualTo(9));
            AssertRolledItem(read.Equipment[0].Item, 16);
        }

        [Test]
        public void Json_UsesSnakeCaseKeysAndOmitsWhatAnItemDoesNotHave()
        {
            CharacterSnapshot snapshot = new() { StatPoints = 1 };
            snapshot.Inventory.Add(new SnapshotStack { Slot = 0, Count = 1, Item = new SnapshotItem { Template = 7 } });

            string json = CharacterSnapshotCodec.ToJson(snapshot);

            Assert.That(json, Does.Contain("\"version\":1").And.Contain("\"stat_points\":1").And.Contain("\"talent_points\":0")
                .And.Contain("\"spent_stats\":{}").And.Contain("\"pvp_enabled\":false").And.Contain("\"hardcore_enabled\":false"));
            Assert.That(json, Does.Contain("\"item\":{\"template\":7}"), "no rarity, affixes, gems or enchant for a plain item");
            Assert.That(json, Does.Not.Contain("\"position\""), "no position without a map");
            Assert.That(json, Does.Not.Contain("\n").And.Not.Contain(": "), "compact");
        }

        [Test]
        public void UnknownKeys_AreIgnored()
        {
            const string json = "{\"version\":1,\"level\":4,\"future_field\":{\"a\":[1,2]},"
                + "\"spells\":[{\"entry\":81,\"rank\":2,\"cooldown\":3}],\"position\":{\"map\":2,\"x\":1,\"y\":2,\"z\":9}}";

            CharacterSnapshot read = Read(json);

            Assert.That(read.Level, Is.EqualTo(4));
            Assert.That(read.Spells[0].Rank, Is.EqualTo(2));
            Assert.That(read.Position.Map, Is.EqualTo(2));
        }

        [Test]
        public void NewerVersion_IsRefusedAndNamesBothVersions()
        {
            string json = "{\"version\":" + (CharacterSnapshot.CurrentVersion + 1) + ",\"level\":60}";

            bool read = CharacterSnapshotCodec.TryFromJson(json, out CharacterSnapshot snapshot, out string error);

            Assert.That(read, Is.False);
            Assert.That(snapshot, Is.Null);
            Assert.That(error, Does.Contain((CharacterSnapshot.CurrentVersion + 1).ToString()).And.Contain("version " + CharacterSnapshot.CurrentVersion));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("null")]
        [TestCase("[1,2]")]
        [TestCase("{}")]
        [TestCase("{\"level\":5}")]
        [TestCase("{\"version\":0}")]
        [TestCase("{\"version\":\"1\"}")]
        [TestCase("{\"version\":1.5}")]
        [TestCase("{\"version\":1,")]
        [TestCase("{\"version\":1,\"level\":\"high\"}")]
        [TestCase("{\"version\":1,\"inventory\":7}")]
        public void BrokenState_IsRefusedWithAReasonAndWithoutAnException(string json)
        {
            bool read = CharacterSnapshotCodec.TryFromJson(json, out CharacterSnapshot snapshot, out string error);

            Assert.That(read, Is.False);
            Assert.That(snapshot, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void MissingParts_GetTheirDefaults()
        {
            CharacterSnapshot read = Read("{\"version\":1}");

            Assert.That(read.Level, Is.EqualTo(1));
            Assert.That(new[] { read.Experience, read.StatPoints, read.SkillPoints, read.TalentPoints, read.Gold }, Is.All.EqualTo(0));
            Assert.That(read.Health, Is.EqualTo(CharacterSnapshot.FullVital));
            Assert.That(read.Mana, Is.EqualTo(CharacterSnapshot.FullVital));
            Assert.That(read.SpentStats, Is.Empty);
            Assert.That(read.Spells, Is.Empty);
            Assert.That(read.Bags, Is.Empty);
            Assert.That(read.Inventory, Is.Empty);
            Assert.That(read.Equipment, Is.Empty);
            Assert.That(read.Position, Is.Null);
            Assert.That(read.PvpEnabled, Is.False);
            Assert.That(read.HardcoreEnabled, Is.False);
        }

        [Test]
        public void NullListsAndEntriesWithoutAnItem_AreRemoved()
        {
            const string json = "{\"version\":1,\"spells\":null,\"spent_stats\":null,\"bags\":[null],"
                + "\"inventory\":[null,{\"slot\":1},{\"slot\":2,\"item\":{\"template\":7}}],\"equipment\":[{\"slot\":9,\"item\":null}]}";

            CharacterSnapshot read = Read(json);

            Assert.That(read.Spells, Is.Empty);
            Assert.That(read.SpentStats, Is.Empty);
            Assert.That(read.Bags, Is.Empty);
            Assert.That(read.Equipment, Is.Empty);
            Assert.That(read.Inventory.Count, Is.EqualTo(1));
            Assert.That(read.Inventory[0].Item.Template, Is.EqualTo(7));
            Assert.That(read.Inventory[0].Count, Is.EqualTo(1), "count defaults to one piece");
            Assert.That(read.Inventory[0].Bag, Is.EqualTo(SnapshotStack.Backpack), "bag defaults to the backpack");
        }

        [Test]
        public void FullInventoryOfSixAffixItems_StaysFarBelowTheStateLimit()
        {
            CharacterSnapshot snapshot = FullCharacter();

            int size = CharacterSnapshotCodec.SizeInBytes(CharacterSnapshotCodec.ToJson(snapshot));

            Assert.That(snapshot.Inventory.Count, Is.EqualTo(BackpackSlots + (BagSlotCount * LargestBag)));
            Assert.That(size, Is.LessThan(SizeBudgetBytes), $"{size} bytes of {CharacterSnapshotCodec.MaxStateBytes}");
            Assert.That(Read(CharacterSnapshotCodec.ToJson(snapshot)).Inventory.Count, Is.EqualTo(snapshot.Inventory.Count));
        }

        [Test]
        public void SizeInBytes_CountsUtf8()
        {
            Assert.That(CharacterSnapshotCodec.SizeInBytes(null), Is.EqualTo(0));
            Assert.That(CharacterSnapshotCodec.SizeInBytes("{\"a\":1}"), Is.EqualTo(7));
            Assert.That(CharacterSnapshotCodec.SizeInBytes("\u00e4"), Is.EqualTo(2));
        }

        [Test]
        public void PendingSnapshot_IsHandedOutOnceToItsClient()
        {
            PendingCharacterSnapshots.Clear();
            CharacterSnapshot snapshot = new() { Level = 9 };

            PendingCharacterSnapshots.Set(7UL, snapshot);

            Assert.That(PendingCharacterSnapshots.TryTake(8UL, out CharacterSnapshot other), Is.False);
            Assert.That(other, Is.Null);
            Assert.That(PendingCharacterSnapshots.TryTake(7UL, out CharacterSnapshot taken), Is.True);
            Assert.That(taken, Is.SameAs(snapshot));
            Assert.That(PendingCharacterSnapshots.TryTake(7UL, out CharacterSnapshot _), Is.False, "taken once");
            Assert.That(PendingCharacterSnapshots.Count, Is.EqualTo(0));
        }

        [Test]
        public void PendingSnapshot_IsForgottenByRemoveNullAndClear()
        {
            PendingCharacterSnapshots.Clear();
            PendingCharacterSnapshots.Set(1UL, new CharacterSnapshot());
            PendingCharacterSnapshots.Set(2UL, new CharacterSnapshot());
            PendingCharacterSnapshots.Set(3UL, new CharacterSnapshot());

            PendingCharacterSnapshots.Remove(1UL);
            PendingCharacterSnapshots.Set(2UL, null);

            Assert.That(PendingCharacterSnapshots.Count, Is.EqualTo(1));
            PendingCharacterSnapshots.Clear();
            Assert.That(PendingCharacterSnapshots.TryTake(3UL, out CharacterSnapshot _), Is.False);
        }

        private static CharacterSnapshot Read(string json)
        {
            Assert.That(CharacterSnapshotCodec.TryFromJson(json, out CharacterSnapshot snapshot, out string error), Is.True, error);
            Assert.That(error, Is.Null);
            return snapshot;
        }

        /// <summary>An item with every optional part: six affixes, four gems and an enchant.</summary>
        private static SnapshotItem RolledItem(int template)
        {
            SnapshotItem item = new() { Template = template, Rarity = 4, Enchant = 9, Gems = new[] { 65001, 65002, 65003, 65004 } };
            item.Affixes = new List<SnapshotAffix>();
            for (int slot = 0; slot < AffixSlots; slot++)
            {
                item.Affixes.Add(new SnapshotAffix { Slot = slot, Id = 199990 + slot, Score = 100 - slot });
            }
            return item;
        }

        private static void AssertRolledItem(SnapshotItem item, int template)
        {
            Assert.That(new[] { item.Template, item.Rarity, item.Enchant }, Is.EqualTo(new[] { template, 4, 9 }));
            Assert.That(item.Gems, Is.EqualTo(new[] { 65001, 65002, 65003, 65004 }));
            Assert.That(item.Affixes.ConvertAll(affix => affix.Slot + ":" + affix.Id + ":" + affix.Score),
                Is.EqualTo(new[] { "0:199990:100", "1:199991:99", "2:199992:98", "3:199993:97", "4:199994:96", "5:199995:95" }));
        }

        /// <summary>The largest character the inventory settings allow: every slot holds a fully rolled item.</summary>
        private static CharacterSnapshot FullCharacter()
        {
            CharacterSnapshot snapshot = new()
            {
                Level = 255, Experience = int.MaxValue, StatPoints = 65535, SkillPoints = 65535, TalentPoints = 65535,
                Gold = 999_999_999, Health = int.MaxValue, Mana = int.MaxValue, PvpEnabled = true, HardcoreEnabled = true,
                Position = new SnapshotPosition { Map = 1000, X = 1234.5678f, Y = 8765.4321f },
            };
            foreach (string stat in new[] { "strength", "agility", "willpower", "intelligence", "courage", "fortitude" })
            {
                snapshot.SpentStats[stat] = 65535;
            }
            for (int spell = 0; spell < 400; spell++)
            {
                snapshot.Spells.Add(new SnapshotSpell { Entry = 100000 + spell, Rank = 20 });
            }
            for (int slot = 0; slot < BackpackSlots; slot++)
            {
                snapshot.Inventory.Add(new SnapshotStack { Bag = SnapshotStack.Backpack, Slot = slot, Count = 1, Item = RolledItem(199000 + slot) });
            }
            for (int bag = 0; bag < BagSlotCount; bag++)
            {
                snapshot.Bags.Add(new SnapshotSlotItem { Slot = bag, Item = RolledItem(100001 + bag) });
                for (int slot = 0; slot < LargestBag; slot++)
                {
                    snapshot.Inventory.Add(new SnapshotStack { Bag = bag, Slot = slot, Count = 1, Item = RolledItem(199100 + slot) });
                }
            }
            for (int slot = 1; slot <= EquipSlotCount; slot++)
            {
                snapshot.Equipment.Add(new SnapshotSlotItem { Slot = slot, Item = RolledItem(199500 + slot) });
            }
            return snapshot;
        }
    }
}
