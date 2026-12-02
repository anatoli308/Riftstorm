using NUnit.Framework;
using Riftstorm.Game.Items;
using Unity.Collections;
using Unity.Netcode;

namespace Riftstorm.Tests.Editor
{
    /// <summary>Wire format of <see cref="ItemInstance"/>: six modifiers, size, and the former two-affix layout.</summary>
    public sealed class ItemInstanceWireTests
    {
        private const int EmptyAffixBytes = 16;
        private const int BytesPerAffix = 5;

        private static ItemInstance SixAffixes()
        {
            ItemInstance instance = ItemInstance.FromTemplate(4242);
            instance.Rarity = ItemRarity.Legendary;
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                instance.SetAffix(slot, AffixCatalogLoader.RiftstormFirstEntry + slot, (byte)(10 * slot + 5));
            }
            instance.Gem2Id = 9;
            instance.EnchantLevel = 3;
            return instance;
        }

        private static ItemInstance RoundTrip(ItemInstance instance, out int bytes)
        {
            using FastBufferWriter writer = new(128, Allocator.Temp);
            writer.WriteNetworkSerializable(instance);
            bytes = writer.Length;
            using FastBufferReader reader = new(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out ItemInstance read);
            Assert.AreEqual(bytes, reader.Position, "reader consumed exactly what was written");
            return read;
        }

        [Test]
        public void SixAffixes_SurviveTheRoundTrip()
        {
            ItemInstance instance = SixAffixes();
            ItemInstance read = RoundTrip(instance, out int bytes);
            Assert.AreEqual(instance, read);
            Assert.AreEqual(instance.GetHashCode(), read.GetHashCode());
            Assert.AreEqual(6, read.AffixCount);
            Assert.AreEqual((AffixCatalogLoader.RiftstormFirstEntry + 5, (byte)55), read.GetAffix(5));
            Assert.AreEqual(EmptyAffixBytes + RarityRules.MaxAffixSlots * BytesPerAffix, bytes);
        }

        [Test]
        public void SparseAffixes_KeepTheirSlotsAndCostOnlyWhatIsUsed()
        {
            ItemInstance instance = ItemInstance.FromTemplate(7);
            instance.SetAffix(1, 8000, 100);
            instance.SetAffix(4, 9000, 0);
            ItemInstance read = RoundTrip(instance, out int bytes);
            Assert.AreEqual(instance, read);
            Assert.AreEqual((8000, (byte)100), read.GetAffix(1));
            Assert.AreEqual((9000, (byte)0), read.GetAffix(4));
            Assert.AreEqual(0, read.GetAffix(0).id);
            Assert.AreEqual(EmptyAffixBytes + 2 * BytesPerAffix, bytes);

            RoundTrip(ItemInstance.FromTemplate(7), out int plainBytes);
            Assert.AreEqual(EmptyAffixBytes, plainBytes);
            Assert.AreEqual(ItemInstance.Empty, RoundTrip(ItemInstance.Empty, out int _));
        }

        [Test]
        public void TwoAffixLayout_IsStillReadIntoPrefixAndSuffix()
        {
            using FastBufferWriter writer = new(64, Allocator.Temp);
            writer.WriteValueSafe(ItemInstance.TwoAffixVersion);
            writer.WriteValueSafe(500);
            writer.WriteValueSafe((byte)ItemRarity.Rare);
            writer.WriteValueSafe((ushort)7541);
            writer.WriteValueSafe((byte)80);
            writer.WriteValueSafe((ushort)7600);
            writer.WriteValueSafe((byte)30);
            for (ushort gem = 1; gem <= RarityRules.MaxGemSlots; gem++)
            {
                writer.WriteValueSafe(gem);
            }
            writer.WriteValueSafe((byte)5);
            Assert.AreEqual(21, writer.Length, "size of the former layout");

            using FastBufferReader reader = new(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out ItemInstance read);
            Assert.AreEqual(writer.Length, reader.Position);
            Assert.AreEqual(ItemInstance.CurrentVersion, read.Version);
            Assert.AreEqual(500, read.TemplateId);
            Assert.AreEqual(ItemRarity.Rare, read.Rarity);
            Assert.AreEqual((7541, (byte)80), read.GetAffix(0));
            Assert.AreEqual((7600, (byte)30), read.GetAffix(RarityRules.FirstSuffixSlot));
            Assert.AreEqual(2, read.AffixCount);
            Assert.AreEqual(4, read.Gem3Id);
            Assert.AreEqual(5, read.EnchantLevel);
        }

        [Test]
        public void Equality_SeesEveryAffixSlotAndScore()
        {
            ItemInstance instance = SixAffixes();
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                (int id, byte score) = instance.GetAffix(slot);
                ItemInstance otherId = instance;
                otherId.SetAffix(slot, id + 1, score);
                ItemInstance otherScore = instance;
                otherScore.SetAffix(slot, id, (byte)(score + 1));
                Assert.AreNotEqual(instance, otherId, $"id of slot {slot}");
                Assert.AreNotEqual(instance, otherScore, $"score of slot {slot}");
            }
            ItemInstance cleared = instance;
            cleared.SetAffix(2, 0, 99);
            Assert.AreEqual(0, cleared.GetAffix(2).score, "an emptied slot keeps no score");
        }
    }
}
