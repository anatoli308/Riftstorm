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
    /// server, unique names, the starting action bar and the starting items of a new character.
    /// </summary>
    public sealed class StartFlowTests
    {
        private static readonly CharacterOptions s_Options = new(new[] { 2, 1 });

        private static CharacterChoiceError Validate(string name, int gender = 0, int head = 0)
        {
            return CharacterChoiceRules.Validate(new CharacterChoice(name, gender, head), s_Options);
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
        public void Choice_NeedsExistingGenderAndHead()
        {
            Assert.AreEqual(CharacterChoiceError.None, Validate("Alva", gender: 0, head: 1));
            Assert.AreEqual(CharacterChoiceError.None, Validate("Alva", gender: 1, head: 0));
            Assert.AreEqual(CharacterChoiceError.UnknownGender, Validate("Alva", gender: 2));
            Assert.AreEqual(CharacterChoiceError.UnknownGender, Validate("Alva", gender: -1));
            Assert.AreEqual(CharacterChoiceError.UnknownHead, Validate("Alva", gender: 1, head: 1));
            Assert.AreEqual(CharacterChoiceError.UnknownHead, Validate("Alva", head: -1));
            Assert.AreEqual(CharacterChoiceError.UnknownGender,
                CharacterChoiceRules.Validate(new CharacterChoice("Alva", 0, 0), CharacterOptions.Empty));
            Assert.IsFalse(CharacterChoiceRules.IsNameError(CharacterChoiceError.UnknownHead));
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
            approved.Set(7, new CharacterChoice("Älva", 0, 0), now: 0d);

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
            approved.Set(1, new CharacterChoice("Connected", 0, 0), now: 0d);
            approved.Set(2, new CharacterChoice("Lost", 0, 0), now: 0d);
            approved.Set(3, new CharacterChoice("Arriving", 0, 0), now: 95d);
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
        public void Options_ListTheShippedHeads()
        {
            CharacterOptions options = CharacterAppearance.Default.ToOptions();

            Assert.AreEqual(2, options.GenderCount);
            Assert.AreEqual(2, options.HeadCount(0));
            Assert.AreEqual(1, options.HeadCount(1));
            Assert.AreEqual(0, options.HeadCount(2));
        }

        [Test]
        public void StartSummary_NamesThePointsOfAFreshCharacter()
        {
            Assert.AreEqual("25 stat points and 3 skill points to spend", LoadStart().SummaryLine());

            CharacterStart single = new(1, 0, new int[PrimaryStats.Count], 1, 1, new int[0], new StartingItem[0]);
            Assert.AreEqual("1 stat point and 1 skill point to spend", single.SummaryLine());
        }

        [Test]
        public void ActionBar_OfAFreshCharacterHoldsTheTwoAutoAttacks()
        {
            ProgressionRules rules = ProgressionRules.FromJson(ReadProgression(ProgressionLoader.RulesFileName), Assert.Fail);

            int[] bar = StartingActionBar.Build(LoadStart(), rules.AlwaysKnownSpells, PlayerInputController.SpellSlotCount);

            Assert.AreEqual(PlayerInputController.SpellSlotCount, bar.Length);
            Assert.AreEqual(StartingActionBar.MeleeAttackSpell, bar[0]);
            Assert.AreEqual(StartingActionBar.RangedAttackSpell, bar[1]);
            for (int slot = 2; slot < bar.Length; slot++)
            {
                Assert.AreEqual(0, bar[slot], $"slot {slot}");
            }
        }

        [Test]
        public void ActionBar_AddsStartingAbilitiesThatAreNotAlwaysKnown()
        {
            CharacterStart start = new(1, 0, new int[PrimaryStats.Count], 0, 0, new[] { 245, 13, 81, 10 }, new StartingItem[0]);

            int[] bar = StartingActionBar.Build(start, new[] { 81, 82, 245, 273 }, 5);

            CollectionAssert.AreEqual(new[] { 81, 82, 13, 10, 0 }, bar);
        }

        [Test]
        public void ActionBar_IsStoredPerCharacterName()
        {
            Assert.AreEqual(StartingActionBar.LoadoutKey("Älva"), StartingActionBar.LoadoutKey("älva"));
            Assert.AreNotEqual(StartingActionBar.LoadoutKey("Alva"), StartingActionBar.LoadoutKey("Bran"));
            StringAssert.EndsWith(".alva", StartingActionBar.LoadoutKey("Alva"));
        }

        [Test]
        public void StartingItems_EquipClothBladeBarricadeAndShortbow_StaffAndPotionsGoToTheInventory()
        {
            CharacterStart start = LoadStart();
            List<StartingItemPlacement> placements = new();

            StartingItemRules.Plan(start.StartingItems, ItemCatalogLoader.GetTemplateOrNull, 1, null, placements);

            (string Name, EquipSlot Slot, int Count)[] expected =
            {
                ("Shirt", EquipSlot.Chest, 1), ("Pants", EquipSlot.Legs, 1), ("Shoes", EquipSlot.Boots, 1),
                ("Handwraps", EquipSlot.Hands, 1), ("Blade", EquipSlot.MainHand, 1), ("Barricade", EquipSlot.Offhand, 1),
                ("Shortbow", EquipSlot.Ranged, 1), ("Staff", EquipSlot.None, 1),
                ("Minor Life Potion", EquipSlot.None, 5), ("Minor Mana Potion", EquipSlot.None, 5),
                ("Worn Pouch", EquipSlot.None, 1),
            };
            Assert.AreEqual(expected.Length, placements.Count, "Every starting item has a template.");
            for (int index = 0; index < expected.Length; index++)
            {
                ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(placements[index].Item);
                Assert.AreEqual(expected[index].Name, template.Name, $"item {index}");
                Assert.AreEqual(expected[index].Slot, placements[index].Slot, template.Name);
                Assert.AreEqual(expected[index].Count, placements[index].Count, template.Name);
                Assert.LessOrEqual(template.RequiredLevel, 1, template.Name);
                if (!template.IsEquippable && !template.IsBag)
                {
                    Assert.IsTrue(template.HasUseEffect, template.Name);
                    Assert.LessOrEqual(placements[index].Count, template.StackCount, template.Name);
                }
            }
        }

        [Test]
        public void StartingItems_WeaponsAndShieldsAreKnownToCombatAndFitTogether()
        {
            Dictionary<string, bool> weapons = ReadCombatIds("weapons.json");
            Dictionary<string, bool> offhands = ReadCombatIds("offhand_items.json");
            Assert.IsTrue(weapons.ContainsKey("unarmed"), "A character without a weapon fights unarmed.");

            List<StartingItemPlacement> placements = new();
            StartingItemRules.Plan(LoadStart().StartingItems, ItemCatalogLoader.GetTemplateOrNull, 1, null, placements);
            foreach (StartingItemPlacement placement in placements)
            {
                ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(placement.Item);
                switch (placement.Slot)
                {
                    case EquipSlot.MainHand:
                        Assert.IsTrue(weapons.TryGetValue(template.Model, out bool twoHanded), template.Model);
                        Assert.IsFalse(twoHanded, "a two-hander would push off-hand and ranged weapon out");
                        break;
                    case EquipSlot.Ranged:
                        Assert.IsTrue(weapons.ContainsKey(template.Model), template.Model);
                        break;
                    case EquipSlot.Offhand:
                        Assert.IsTrue(offhands.ContainsKey(template.Model), template.Model);
                        break;
                }
            }
        }

        private static CharacterStart LoadStart()
        {
            return CharacterStart.FromJson(ReadProgression(ProgressionLoader.CharacterFileName), Assert.Fail);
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
