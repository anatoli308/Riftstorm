using NUnit.Framework;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Tests.Editor
{
    /// <summary>
    /// Armour of a full five-piece set from the shipped base stat rules and the damage an attacker of
    /// the wearer's level still deals with the default armour constants.
    /// </summary>
    public sealed class ArmorMitigationTests
    {
        private const int Cloth = 3;
        private const int Leather = 5;
        private const int Chain = 6;
        private const int Plate = 8;
        private const int Normal = 2;
        private const int Legendary = 6;
        private const int DamageBeforeArmor = 1000;

        private static readonly EquipType[] s_SetSlots =
        {
            EquipType.Chest, EquipType.Legs, EquipType.Helm, EquipType.Hands, EquipType.Feet,
        };

        private CombatTuning m_SavedTuning;

        [SetUp]
        public void UseDefaults()
        {
            m_SavedTuning = CombatTuning.Current;
            CombatTuning.Current = CombatTuning.Default;
        }

        [TearDown]
        public void RestoreSettings()
        {
            CombatTuning.Current = m_SavedTuning;
        }

        private static int SetArmor(int modelArmor, int level, int quality)
        {
            int armor = 0;
            foreach (EquipType slot in s_SetSlots)
            {
                armor += ItemBaseStatRules.Default.Armor(modelArmor, slot, level, quality);
            }
            return armor;
        }

        [TestCase(Cloth, 1, Normal, 11, 833)]
        [TestCase(Cloth, 25, Normal, 40, 912)]
        [TestCase(Leather, 10, Normal, 34, 848)]
        [TestCase(Chain, 10, Legendary, 61, 757)]
        [TestCase(Plate, 1, Normal, 27, 671)]
        [TestCase(Plate, 1, Legendary, 40, 579)]
        [TestCase(Plate, 10, Normal, 56, 772)]
        [TestCase(Plate, 25, Normal, 107, 795)]
        [TestCase(Plate, 25, Legendary, 154, 729)]
        public void FullSet_MitigatesAnEqualLevelAttacker(int modelArmor, int level, int quality, int setArmor, int damageLeft)
        {
            Assert.AreEqual(setArmor, SetArmor(modelArmor, level, quality));
            Assert.AreEqual(damageLeft, CombatFormulas.ApplyArmorReduction(DamageBeforeArmor, setArmor, level));
        }

        [TestCase(1)]
        [TestCase(10)]
        [TestCase(25)]
        public void PlateSet_MitigatesBetweenOneFifthAndNotQuiteHalfAtEqualLevel(int level)
        {
            foreach (int quality in new[] { Normal, Legendary })
            {
                int left = CombatFormulas.ApplyArmorReduction(DamageBeforeArmor, SetArmor(Plate, level, quality), level);
                Assert.That(DamageBeforeArmor - left, Is.InRange(200, 450), $"level {level}, quality {quality}");
            }
        }

        [Test]
        public void OutlevelledArmor_LosesValue()
        {
            int armor = SetArmor(Plate, 10, Normal);
            int againstEqual = CombatFormulas.ApplyArmorReduction(DamageBeforeArmor, armor, 10);
            int againstHigher = CombatFormulas.ApplyArmorReduction(DamageBeforeArmor, armor, 25);
            Assert.Greater(againstHigher, againstEqual);
        }
    }
}
