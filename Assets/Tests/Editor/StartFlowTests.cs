using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Progression;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the start of a character: the choice a player makes, its validation on client and
    /// server, unique names, the starting action bar and the starting items of every class.
    /// </summary>
    public sealed class StartFlowTests
    {
        private static readonly CharacterOptions s_Options = new(new[] { 1, 2, 3, 4 }, new[] { 2, 1 });

        private static CharacterChoiceError Validate(string name, int gender = 0, int classId = 1, int head = 0)
        {
            return CharacterChoiceRules.Validate(new CharacterChoice(name, gender, classId, head), s_Options);
        }

        [TestCase("Al")]
        [TestCase("Alva")]
        [TestCase("Jean-Luc O'Neil")]
        [TestCase("Älva Örn 2")]
        [TestCase("Sixteen LettersX")]
        public void Choice_AcceptsOrdinaryNames(string name)
        {
            Assert.AreEqual(CharacterChoiceError.None, Validate(name));
        }

        [TestCase(null, CharacterChoiceError.NameTooShort)]
        [TestCase("", CharacterChoiceError.NameTooShort)]
        [TestCase("A", CharacterChoiceError.NameTooShort)]
        [TestCase("Seventeen Letters", CharacterChoiceError.NameTooLong)]
        [TestCase("Al_va", CharacterChoiceError.NameInvalidCharacters)]
        [TestCase("Al\tva", CharacterChoiceError.NameInvalidCharacters)]
        [TestCase("Al\nva", CharacterChoiceError.NameInvalidCharacters)]
        [TestCase("<b>Alva</b>", CharacterChoiceError.NameInvalidCharacters)]
        [TestCase(" Alva", CharacterChoiceError.NameSpacing)]
        [TestCase("Alva ", CharacterChoiceError.NameSpacing)]
        [TestCase("Al  va", CharacterChoiceError.NameSpacing)]
        public void Choice_RefusesBrokenNames(string name, CharacterChoiceError expected)
        {
            Assert.AreEqual(expected, Validate(name));
            Assert.IsTrue(CharacterChoiceRules.IsNameError(expected));
            Assert.IsNotEmpty(CharacterChoiceRules.Message(expected));
        }

        [Test]
        public void Choice_CountsBytesNotCharactersForTheReplicatedName()
        {
            string fourteenUmlauts = new('ä', 14);
            string fifteenUmlauts = new('ä', 15);

            Assert.AreEqual(28, Encoding.UTF8.GetByteCount(fourteenUmlauts));
            Assert.AreEqual(CharacterChoiceError.None, Validate(fourteenUmlauts));
            Assert.AreEqual(CharacterChoiceError.NameTooManyBytes, Validate(fifteenUmlauts));
            Assert.AreEqual(CharacterChoiceError.NameTooManyBytes, Validate(new string('界', 10)));
            Assert.AreEqual(CharacterChoiceError.None, Validate(new string('x', CharacterChoiceRules.MaxNameLength)));
        }

        [Test]
        public void Choice_NormalizingTrimsWhatTheFieldHolds()
        {
            Assert.AreEqual("Alva", CharacterChoiceRules.NormalizeName("  Alva \t"));
            Assert.AreEqual(string.Empty, CharacterChoiceRules.NormalizeName(null));
        }

        [Test]
        public void Choice_NeedsExistingGenderClassAndHead()
        {
            Assert.AreEqual(CharacterChoiceError.None, Validate("Alva", gender: 0, classId: 4, head: 1));
            Assert.AreEqual(CharacterChoiceError.None, Validate("Alva", gender: 1, classId: 2, head: 0));
            Assert.AreEqual(CharacterChoiceError.UnknownGender, Validate("Alva", gender: 2));
            Assert.AreEqual(CharacterChoiceError.UnknownGender, Validate("Alva", gender: -1));
            Assert.AreEqual(CharacterChoiceError.UnknownClass, Validate("Alva", classId: 0));
            Assert.AreEqual(CharacterChoiceError.UnknownClass, Validate("Alva", classId: 5));
            Assert.AreEqual(CharacterChoiceError.UnknownHead, Validate("Alva", gender: 1, head: 1));
            Assert.AreEqual(CharacterChoiceError.UnknownHead, Validate("Alva", head: -1));
            Assert.AreEqual(CharacterChoiceError.UnknownGender,
                CharacterChoiceRules.Validate(new CharacterChoice("Alva", 0, 1, 0), CharacterOptions.Empty));
            Assert.IsFalse(CharacterChoiceRules.IsNameError(CharacterChoiceError.UnknownClass));
        }

        [Test]
        public void Choice_EveryErrorHasItsOwnMessage()
        {
            HashSet<string> messages = new();
            foreach (CharacterChoiceError error in System.Enum.GetValues(typeof(CharacterChoiceError)))
            {
                string message = CharacterChoiceRules.Message(error);
                Assert.AreEqual(error == CharacterChoiceError.None, message.Length == 0, error.ToString());
                Assert.IsTrue(messages.Add(message), error.ToString());
            }
        }

        [Test]
        public void Names_AreUniqueAmongApprovedClientsIgnoringCase()
        {
            ApprovedCharacters approved = new();
            approved.Set(7, new CharacterChoice("Älva", 0, 1, 0), now: 0d);

            Assert.IsTrue(approved.IsNameTaken("Älva"));
            Assert.IsTrue(approved.IsNameTaken("älva"));
            Assert.IsTrue(approved.IsNameTaken("ÄLVA"));
            Assert.IsFalse(approved.IsNameTaken("Alva"));

            Assert.IsTrue(approved.TryGet(7, out CharacterChoice stored));
            Assert.AreEqual("Älva", stored.Name);
            Assert.IsFalse(approved.TryGet(8, out _));

            approved.Remove(7);
            Assert.IsFalse(approved.IsNameTaken("Älva"));
        }

        [Test]
        public void Names_OfConnectionsThatNeverArrivedAreFreedAfterTheGracePeriod()
        {
            ApprovedCharacters approved = new();
            approved.Set(1, new CharacterChoice("Connected", 0, 1, 0), now: 0d);
            approved.Set(2, new CharacterChoice("Lost", 0, 1, 0), now: 0d);
            approved.Set(3, new CharacterChoice("Arriving", 0, 1, 0), now: 95d);
            ulong[] connected = { 1 };

            approved.RemoveStale(connected, now: 100d);

            Assert.IsTrue(approved.IsNameTaken("Connected"));
            Assert.IsFalse(approved.IsNameTaken("Lost"));
            Assert.IsTrue(approved.IsNameTaken("Arriving"), "Approved a moment ago: still on its way.");
            Assert.AreEqual(2, approved.Count);
        }

        [Test]
        public void Appearance_ShippedFileEqualsTheBuiltInBodies()
        {
            List<string> warnings = new();
            CharacterAppearance shipped = CharacterAppearance.FromJson(ReadProgression(ProgressionLoader.AppearanceFileName), warnings.Add);
            CharacterAppearance builtIn = CharacterAppearance.Default;

            Assert.IsEmpty(warnings);
            Assert.AreNotSame(builtIn, shipped);
            Assert.AreEqual(builtIn.Genders.Count, shipped.Genders.Count);
            for (int gender = 0; gender < shipped.Genders.Count; gender++)
            {
                GenderOption option = shipped.Genders[gender];
                Assert.AreEqual(builtIn.Genders[gender].AtlasFolder, option.AtlasFolder);
                Assert.AreEqual(builtIn.Genders[gender].TextureFolder, option.TextureFolder);
                Assert.AreEqual(builtIn.Genders[gender].Heads.Count, option.Heads.Count);
                string folder = Path.Combine(Application.streamingAssetsPath, option.AtlasFolder);
                foreach (HeadOption head in option.Heads)
                {
                    Assert.IsTrue(File.Exists(Path.Combine(folder, head.Atlas + ".json")), $"{option.AtlasFolder}/{head.Atlas}");
                }
            }
        }

        [Test]
        public void Appearance_BrokenFileFallsBackToTheBuiltInBodies()
        {
            List<string> warnings = new();

            Assert.AreSame(CharacterAppearance.Default, CharacterAppearance.FromJson("{ \"genders\": [ { \"name\": \"X\" } ] }", warnings.Add));
            Assert.AreSame(CharacterAppearance.Default, CharacterAppearance.FromJson("not json", warnings.Add));
            Assert.AreSame(CharacterAppearance.Default, CharacterAppearance.FromJson(null, warnings.Add));
            Assert.AreEqual(2, warnings.Count);
        }

        [Test]
        public void Options_ListTheShippedClassesAndHeads()
        {
            CharacterOptions options = CharacterAppearance.Default.ToOptions(LoadTables());

            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, options.ClassIds);
            Assert.AreEqual(2, options.GenderCount);
            Assert.AreEqual(2, options.HeadCount(0));
            Assert.AreEqual(1, options.HeadCount(1));
            Assert.AreEqual(0, options.HeadCount(2));
        }

        [Test]
        public void ClassSummary_NamesVitalsAndTheFiveStats()
        {
            ClassArchetype paladin = LoadTables().FindClass(1);

            Assert.AreEqual("75 health, 30 mana per level  STR 15  AGI 10  WIL 5  INT 5  COU 15", ClassSummaryText.Line(paladin));
            Assert.IsEmpty(ClassSummaryText.Line(null));
        }

        [TestCase(1, new[] { 81, 13, 10, 9 })]
        [TestCase(2, new[] { 81, 31, 27, 29 })]
        [TestCase(3, new[] { 81, 82, 60, 46, 43 })]
        [TestCase(4, new[] { 81, 69, 79, 77 })]
        public void ActionBar_OfAFreshCharacterHoldsAutoAttacksThenClassAbilities(int classId, int[] expected)
        {
            ClassArchetype archetype = LoadTables().FindClass(classId);
            ProgressionRules rules = ProgressionRules.FromJson(ReadProgression(ProgressionLoader.RulesFileName), Assert.Fail);

            int[] bar = StartingActionBar.Build(archetype, rules.AlwaysKnownSpells, ItemCatalogLoader.GetTemplateOrNull, PlayerInputController.SpellSlotCount);

            Assert.AreEqual(PlayerInputController.SpellSlotCount, bar.Length);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                Assert.AreEqual(slot < expected.Length ? expected[slot] : 0, bar[slot], $"slot {slot}");
            }
            foreach (int spell in expected)
            {
                CollectionAssert.Contains(archetype.StartingSpells, spell, "The bar only holds what the class knows.");
            }
        }

        [Test]
        public void ActionBar_WithoutClassHoldsOnlyTheMeleeAttack()
        {
            int[] bar = StartingActionBar.Build(null, null, ItemCatalogLoader.GetTemplateOrNull, 3);

            CollectionAssert.AreEqual(new[] { StartingActionBar.MeleeAttackSpell, 0, 0 }, bar);
        }

        [Test]
        public void ActionBar_IsStoredPerCharacterName()
        {
            Assert.AreEqual(StartingActionBar.LoadoutKey("Älva"), StartingActionBar.LoadoutKey("älva"));
            Assert.AreNotEqual(StartingActionBar.LoadoutKey("Alva"), StartingActionBar.LoadoutKey("Bran"));
            StringAssert.EndsWith(".alva", StartingActionBar.LoadoutKey("Alva"));
        }

        [TestCase(1, new[] { EquipSlot.Hands, EquipSlot.Legs, EquipSlot.Boots, EquipSlot.Chest, EquipSlot.Offhand, EquipSlot.MainHand })]
        [TestCase(2, new[] { EquipSlot.Hands, EquipSlot.Legs, EquipSlot.Boots, EquipSlot.Chest, EquipSlot.MainHand })]
        [TestCase(3, new[] { EquipSlot.Hands, EquipSlot.Legs, EquipSlot.Boots, EquipSlot.Chest, EquipSlot.Ranged, EquipSlot.MainHand })]
        [TestCase(4, new[] { EquipSlot.Hands, EquipSlot.Legs, EquipSlot.Boots, EquipSlot.Chest, EquipSlot.Offhand, EquipSlot.MainHand })]
        public void StartingItems_ResolveAndEquipAtLevelOne(int classId, EquipSlot[] expectedSlots)
        {
            ClassArchetype archetype = LoadTables().FindClass(classId);
            List<StartingItemPlacement> placements = new();

            StartingItemRules.Plan(archetype.StartingItems, ItemCatalogLoader.GetTemplateOrNull, 1, classId, null, placements);

            Assert.AreEqual(archetype.StartingItems.Count, placements.Count, "Every starting item has a template.");
            List<EquipSlot> equipped = new();
            int potionStacks = 0;
            foreach (StartingItemPlacement placement in placements)
            {
                ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(placement.Item);
                if (!template.IsEquippable)
                {
                    Assert.IsTrue(template.HasUseEffect, template.Name);
                    Assert.AreEqual(5, placement.Count, template.Name);
                    Assert.LessOrEqual(placement.Count, template.StackCount, template.Name);
                    potionStacks++;
                    continue;
                }
                Assert.AreEqual(1, template.RequiredLevel, template.Name);
                Assert.AreNotEqual(EquipSlot.None, placement.Slot, $"{template.Name} is equipped");
                equipped.Add(placement.Slot);
            }
            Assert.AreEqual(2, potionStacks, "Minor Life and Minor Mana Potions.");
            CollectionAssert.AreEqual(expectedSlots, equipped);
        }

        [Test]
        public void StartingItems_WeaponsAndShieldsAreKnownToCombatAndFitTogether()
        {
            Dictionary<string, bool> weapons = ReadCombatIds("weapons.json");
            Dictionary<string, bool> offhands = ReadCombatIds("offhand_items.json");
            Assert.IsTrue(weapons.ContainsKey("unarmed"), "A character without a weapon fights unarmed.");

            foreach (ClassArchetype archetype in LoadTables().Classes)
            {
                foreach (StartingItem item in archetype.StartingItems)
                {
                    ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(item.Item);
                    switch (template.EquipType.ToEquipSlot())
                    {
                        case EquipSlot.MainHand:
                            Assert.IsTrue(weapons.TryGetValue(template.Model, out bool twoHanded), $"{archetype.Name}: {template.Model}");
                            Assert.IsFalse(twoHanded, $"{archetype.Name}: a two-hander would push the off-hand out");
                            break;
                        case EquipSlot.Ranged:
                            Assert.IsTrue(weapons.ContainsKey(template.Model), $"{archetype.Name}: {template.Model}");
                            break;
                        case EquipSlot.Offhand:
                            Assert.IsTrue(offhands.ContainsKey(template.Model), $"{archetype.Name}: {template.Model}");
                            break;
                    }
                }
            }
        }

        private static ProgressionTables LoadTables()
        {
            return ProgressionTables.FromJson(
                ReadProgression(ProgressionLoader.LevelsFileName), ReadProgression(ProgressionLoader.ClassesFileName), Assert.Fail);
        }

        private static string ReadProgression(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }

        /// <summary>Ids of a combat catalog file (each entry starts with its id); the value tells whether the entry is two-handed.</summary>
        private static Dictionary<string, bool> ReadCombatIds(string fileName)
        {
            string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "combat", fileName));
            Dictionary<string, bool> ids = new();
            MatchCollection matches = Regex.Matches(text, "\"id\"\\s*:\\s*\"([^\"]+)\"");
            for (int index = 0; index < matches.Count; index++)
            {
                int end = index + 1 < matches.Count ? matches[index + 1].Index : text.Length;
                string entry = text.Substring(matches[index].Index, end - matches[index].Index);
                ids[matches[index].Groups[1].Value] = entry.Contains("\"TwoHanded\"");
            }
            return ids;
        }
    }
}
