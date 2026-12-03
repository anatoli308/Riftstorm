using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Game.Input;
using Riftstorm.Game.UI.Pvp;
using Riftstorm.Gameplay.Pvp;
using UnityEngine.InputSystem;

namespace Riftstorm.Tests
{
    /// <summary>Texts and decisions of the PvP HUD: status lines, confirmation, rules, list order, name tone.</summary>
    public sealed class PvpHudTextTests
    {
        [TestCase(0.0, "0:00")]
        [TestCase(-5.0, "0:00")]
        [TestCase(0.2, "0:01")]
        [TestCase(59.0, "0:59")]
        [TestCase(60.0, "1:00")]
        [TestCase(299.4, "5:00")]
        [TestCase(605.0, "10:05")]
        public void Countdown_ShowsMinutesAndSecondsRoundedUp(double seconds, string expected)
        {
            Assert.AreEqual(expected, PvpHudText.Countdown(seconds));
        }

        [Test]
        public void PvpStatus_TellsOffOnAndFlaggedWithTheRemainingTime()
        {
            Assert.AreEqual("PvP: off", PvpHudText.PvpStatus(false, false, 0.0, 100.0));
            Assert.AreEqual("PvP: on", PvpHudText.PvpStatus(true, true, 0.0, 100.0));
            Assert.AreEqual("PvP: flagged for 4:10", PvpHudText.PvpStatus(false, true, 350.0, 100.0));
            Assert.AreEqual("PvP: flagged", PvpHudText.PvpStatus(false, true, 0.0, 100.0), "hardcore keeps the flag without a timer");
        }

        [Test]
        public void HardcoreStatus_TellsOffActiveAndThePendingEnd()
        {
            Assert.AreEqual("Hardcore: off", PvpHudText.HardcoreStatus(false, 0.0, 100.0));
            Assert.AreEqual("Hardcore: ACTIVE", PvpHudText.HardcoreStatus(true, 0.0, 100.0));
            Assert.AreEqual("Hardcore: ends in 5:00", PvpHudText.HardcoreStatus(true, 400.0, 100.0));
        }

        [Test]
        public void Confirmation_WithTheDefaultsNamesEveryConsequence()
        {
            string text = PvpHudText.HardcoreConfirmation(PvpSettings.Default);

            StringAssert.StartsWith("Enable Hardcore PvP?", text);
            StringAssert.Contains("Whenever you die, you drop your inventory, your equipment and your gold.", text);
            StringAssert.Contains("Anyone can loot it at once.", text);
            StringAssert.Contains("Switching it off takes 5 minutes and is not possible in combat.", text);
            StringAssert.Contains("Such a death switches hardcore off; you can switch it on again.", text);
        }

        [TestCase(true, false, false, "you drop your inventory.")]
        [TestCase(false, true, false, "you drop your equipment.")]
        [TestCase(false, false, true, "you drop your gold.")]
        [TestCase(true, false, true, "you drop your inventory and your gold.")]
        [TestCase(false, true, true, "you drop your equipment and your gold.")]
        [TestCase(true, true, false, "you drop your inventory and your equipment.")]
        public void Confirmation_ListsOnlyWhatDrops(bool inventory, bool equipment, bool gold, string expected)
        {
            PvpSettings settings = Settings(inventory, equipment, gold, anyDeath: true, reserved: 0f, leaveInCombat: false, flagSeconds: 300f);

            StringAssert.Contains(expected, PvpHudText.HardcoreConfirmation(settings));
        }

        [Test]
        public void Confirmation_FollowsTheOtherSwitches()
        {
            string byPlayer = PvpHudText.HardcoreConfirmation(
                Settings(true, true, true, anyDeath: false, reserved: 30f, leaveInCombat: true, flagSeconds: 90f));
            StringAssert.Contains("When another player kills you, you drop", byPlayer);
            StringAssert.Contains("Your killer alone can loot it for 30 seconds.", byPlayer);
            StringAssert.Contains("Switching it off takes 90 seconds.", byPlayer);
            StringAssert.DoesNotContain("in combat", byPlayer);

            string nothing = PvpHudText.HardcoreConfirmation(
                Settings(false, false, false, anyDeath: true, reserved: 0f, leaveInCombat: false, flagSeconds: 60f));
            StringAssert.Contains("You drop nothing when you die.", nothing);
            StringAssert.DoesNotContain("loot", nothing);
            StringAssert.Contains("Switching it off takes 1 minute and is not possible in combat.", nothing);
        }

        [Test]
        public void Rules_NameTheFlagDurationAndTheHelperRuleOnlyWhenItApplies()
        {
            string defaults = PvpHudText.Rules(PvpSettings.Default);
            StringAssert.Contains("Players can only attack flagged players", defaults);
            StringAssert.Contains("Attacking a flagged player or helping one who is fighting flags you for 5 minutes.", defaults);
            Assert.AreEqual(4, defaults.Split('\n').Length);

            string noHelp = PvpHudText.Rules(PvpSettings.FromJson("{ \"help_flags_helper\": false, \"flag_seconds_after_action\": 120 }", null));
            StringAssert.Contains("Attacking a flagged player flags you for 2 minutes.", noHelp);
            StringAssert.DoesNotContain("helping", noHelp);
        }

        [Test]
        public void Nearby_ListsHardcoreThenPvpThenUnflaggedEachByName()
        {
            List<PvpNearbyEntry> entries = new()
            {
                new PvpNearbyEntry { Name = "Zed", Level = 3, Mode = PvpMode.None },
                new PvpNearbyEntry { Name = "bob", Level = 5, Mode = PvpMode.Pvp },
                new PvpNearbyEntry { Name = "Ann", Level = 2, Mode = PvpMode.None },
                new PvpNearbyEntry { Name = "Cy", Level = 9, Mode = PvpMode.Hardcore },
                new PvpNearbyEntry { Name = "Al", Level = 1, Mode = PvpMode.Pvp },
            };

            PvpHudText.SortNearby(entries);

            CollectionAssert.AreEqual(new[] { "Cy", "Al", "bob", "Ann", "Zed" }, entries.ConvertAll(entry => entry.Name));
            Assert.AreEqual("Cy  -  Level 9  [Hardcore]", PvpHudText.NearbyLine(entries[0]));
            Assert.AreEqual("Al  -  Level 1  [PvP]", PvpHudText.NearbyLine(entries[1]));
            Assert.AreEqual("Ann  -  Level 2", PvpHudText.NearbyLine(entries[3]));
        }

        [Test]
        public void NameTone_OnlyAnAttackablePlayerGetsTheHostileTone()
        {
            Assert.AreEqual(PvpNameTone.Default, PvpHudText.NameTone(isPlayer: false, isSelf: false, mayHarm: true, hardcore: false), "NPCs keep their colour");
            Assert.AreEqual(PvpNameTone.Default, PvpHudText.NameTone(isPlayer: true, isSelf: false, mayHarm: false, hardcore: false), "unflagged player");
            Assert.AreEqual(PvpNameTone.Attackable, PvpHudText.NameTone(isPlayer: true, isSelf: false, mayHarm: true, hardcore: false));
            Assert.AreEqual(PvpNameTone.Default, PvpHudText.NameTone(isPlayer: true, isSelf: true, mayHarm: false, hardcore: false), "own name while flagged");
            Assert.AreEqual(PvpNameTone.Hardcore, PvpHudText.NameTone(isPlayer: true, isSelf: false, mayHarm: true, hardcore: true));
            Assert.AreEqual(PvpNameTone.Hardcore, PvpHudText.NameTone(isPlayer: true, isSelf: true, mayHarm: false, hardcore: true), "own name in hardcore");
            Assert.AreEqual(PvpNameTone.Default, PvpHudText.NameTone(null, null, PvpMode.Hardcore), "no unit");
        }

        [Test]
        public void Registry_PvpPanelActionIsAnInterfaceActionOnH()
        {
            Assert.IsTrue(GameActions.TryFind("ui.togglePvp", out GameAction action));
            Assert.AreSame(GameActions.TogglePvp, action);
            Assert.AreEqual(InputCategory.Interface, action.Category);
            Assert.AreEqual(new InputChord(Key.H), action.DefaultPrimary);
            foreach (GameAction other in GameActions.All)
            {
                if (other != action)
                {
                    Assert.AreNotEqual(action.DefaultPrimary, other.DefaultPrimary, other.Id);
                }
            }
        }

        private static PvpSettings Settings(bool inventory, bool equipment, bool gold, bool anyDeath, float reserved, bool leaveInCombat, float flagSeconds)
        {
            string json = "{ \"flag_seconds_after_action\": " + flagSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ", \"hardcore\": { \"drop_inventory\": " + Json(inventory)
                + ", \"drop_equipment\": " + Json(equipment)
                + ", \"drop_gold\": " + Json(gold)
                + ", \"drop_on_any_death\": " + Json(anyDeath)
                + ", \"loot_reserved_seconds\": " + reserved.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ", \"can_disable_in_combat\": " + Json(leaveInCombat) + " } }";
            return PvpSettings.FromJson(json, null);
        }

        private static string Json(bool value) => value ? "true" : "false";
    }
}
