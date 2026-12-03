using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Pvp;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Pure rules of open-world PvP: flag sources, timers, switch requests and the shipped settings.</summary>
    public sealed class PvpRulesTests
    {
        private const double FlagSeconds = 300.0;

        private static PvpSettings Settings => PvpSettings.Default;

        private static PvpState SetPvp(PvpState state, bool enable, double now, bool isDead = false)
        {
            return PvpRules.RequestSetPvp(state, enable, now, isDead, Settings, out _);
        }

        private static PvpState SetHardcore(PvpState state, bool enable, double now, bool inCombat = false)
        {
            return PvpRules.RequestSetHardcore(state, enable, now, false, inCombat, Settings, out _);
        }

        [Test]
        public void FreshPlayerIsNotFlagged()
        {
            Assert.That(PvpRules.IsFlagged(PvpState.Initial, 10.0), Is.False);
            Assert.That(PvpRules.ModeOf(PvpState.Initial, 10.0), Is.EqualTo(PvpMode.None));
        }

        [Test]
        public void ManualSwitchFlagsAtOnce()
        {
            PvpState state = PvpRules.RequestSetPvp(PvpState.Initial, true, 10.0, false, Settings, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
            Assert.That(PvpRules.ModeOf(state, 10.0), Is.EqualTo(PvpMode.Pvp));
            Assert.That(PvpRules.FlagEndsAt(state, 10.0), Is.EqualTo(0.0), "a manual flag has no end");
        }

        [Test]
        public void HardcoreFlagsAndIsShownAsHardcore()
        {
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);

            Assert.That(PvpRules.IsFlagged(state, 10.0), Is.True);
            Assert.That(PvpRules.ModeOf(state, 10.0), Is.EqualTo(PvpMode.Hardcore));
        }

        [Test]
        public void PvpActionFlagsForTheConfiguredTimeAndRestartsTheTimer()
        {
            PvpState state = PvpRules.NotePvpAction(PvpState.Initial, 100.0, Settings);
            Assert.That(PvpRules.IsFlagged(state, 100.0 + FlagSeconds - 1.0), Is.True);
            Assert.That(PvpRules.IsFlagged(state, 100.0 + FlagSeconds), Is.False);
            Assert.That(PvpRules.FlagEndsAt(state, 100.0), Is.EqualTo(100.0 + FlagSeconds));

            state = PvpRules.NotePvpAction(state, 250.0, Settings);
            Assert.That(PvpRules.IsFlagged(state, 100.0 + FlagSeconds + 1.0), Is.True, "the second action restarts the timer");
            Assert.That(PvpRules.FlagEndsAt(state, 250.0), Is.EqualTo(250.0 + FlagSeconds));
        }

        [Test]
        public void ExpireClearsAnEndedTemporaryFlag()
        {
            PvpState state = PvpRules.NotePvpAction(PvpState.Initial, 100.0, Settings);

            Assert.That(PvpRules.Expire(state, 200.0).FlaggedUntil, Is.EqualTo(100.0 + FlagSeconds));
            Assert.That(PvpRules.Expire(state, 100.0 + FlagSeconds).FlaggedUntil, Is.EqualTo(0.0));
        }

        [Test]
        public void SwitchingPvpOffKeepsTheFlagForTheDelayFromTheRequest()
        {
            PvpState state = SetPvp(PvpState.Initial, true, 10.0);
            state = PvpRules.RequestSetPvp(state, false, 50.0, false, Settings, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
            Assert.That(state.PvpEnabled, Is.False, "the manual switch goes off at once");
            Assert.That(PvpRules.IsFlagged(state, 50.0 + FlagSeconds - 1.0), Is.True);
            Assert.That(PvpRules.IsFlagged(state, 50.0 + FlagSeconds), Is.False);
            Assert.That(PvpRules.FlagEndsAt(state, 50.0), Is.EqualTo(50.0 + FlagSeconds));
        }

        [Test]
        public void SwitchingPvpOffCountsFromALaterPvpAction()
        {
            PvpState state = SetPvp(PvpState.Initial, true, 10.0);
            state = SetPvp(state, false, 50.0);
            state = PvpRules.NotePvpAction(state, 120.0, Settings);

            Assert.That(PvpRules.IsFlagged(state, 120.0 + FlagSeconds - 1.0), Is.True);
            Assert.That(PvpRules.IsFlagged(state, 120.0 + FlagSeconds), Is.False);
        }

        [Test]
        public void PvpAndHardcoreCannotBeSwitchedOnWhileDead()
        {
            PvpState pvp = PvpRules.RequestSetPvp(PvpState.Initial, true, 10.0, true, Settings, out PvpRequestResult pvpResult);
            PvpState hardcore = PvpRules.RequestSetHardcore(PvpState.Initial, true, 10.0, true, false, Settings,
                out PvpRequestResult hardcoreResult);

            Assert.That(pvpResult, Is.EqualTo(PvpRequestResult.Dead));
            Assert.That(hardcoreResult, Is.EqualTo(PvpRequestResult.Dead));
            Assert.That(PvpRules.IsFlagged(pvp, 10.0) || PvpRules.IsFlagged(hardcore, 10.0), Is.False);
            Assert.That(PvpRules.Message(pvpResult), Is.EqualTo(PvpRules.DeadMessage));
        }

        [Test]
        public void SecondChangeWithinOneSecondIsRefused()
        {
            PvpState state = SetPvp(PvpState.Initial, true, 10.0);

            PvpState tooFast = PvpRules.RequestSetHardcore(state, true, 10.5, false, false, Settings, out PvpRequestResult fast);
            PvpRules.RequestSetHardcore(state, true, 11.0, false, false, Settings, out PvpRequestResult later);

            Assert.That(fast, Is.EqualTo(PvpRequestResult.TooFast));
            Assert.That(tooFast, Is.EqualTo(state));
            Assert.That(later, Is.EqualTo(PvpRequestResult.Ok));
        }

        [Test]
        public void RequestForTheCurrentPositionChangesNothing()
        {
            PvpRules.RequestSetPvp(PvpState.Initial, false, 10.0, false, Settings, out PvpRequestResult pvp);
            PvpRules.RequestSetHardcore(PvpState.Initial, false, 10.0, false, false, Settings, out PvpRequestResult hardcore);

            Assert.That(pvp, Is.EqualTo(PvpRequestResult.Unchanged));
            Assert.That(hardcore, Is.EqualTo(PvpRequestResult.Unchanged));
            Assert.That(PvpRules.Message(pvp), Is.Null);
        }

        [Test]
        public void HardcoreCannotBeSwitchedOffInCombat()
        {
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);

            PvpState refused = PvpRules.RequestSetHardcore(state, false, 20.0, false, true, Settings, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.InCombat));
            Assert.That(refused.HardcoreEndsAt, Is.EqualTo(0.0));
            Assert.That(PvpRules.Message(result), Is.EqualTo(PvpRules.InCombatMessage));
        }

        [Test]
        public void HardcoreCanBeSwitchedOffInCombatWhenTheSettingsAllowIt()
        {
            PvpSettings lenient = PvpSettings.FromJson("{ \"hardcore\": { \"can_disable_in_combat\": true } }", null);
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);

            PvpRules.RequestSetHardcore(state, false, 20.0, false, true, lenient, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
        }

        [Test]
        public void HardcoreStaysActiveUntilTheDelayHasPassed()
        {
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);
            state = PvpRules.RequestSetHardcore(state, false, 20.0, false, false, Settings, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
            Assert.That(state.HardcoreEndsAt, Is.EqualTo(20.0 + FlagSeconds), "the owner sees the pending end");
            Assert.That(PvpRules.ModeOf(state, 20.0 + FlagSeconds - 1.0), Is.EqualTo(PvpMode.Hardcore));
            Assert.That(PvpRules.ModeOf(state, 20.0 + FlagSeconds), Is.EqualTo(PvpMode.None));
            Assert.That(PvpRules.Expire(state, 20.0 + FlagSeconds).HardcoreEnabled, Is.False);
        }

        [Test]
        public void PvpActionPushesAPendingHardcoreEndBack()
        {
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);
            state = SetHardcore(state, false, 20.0);
            state = PvpRules.NotePvpAction(state, 200.0, Settings);

            Assert.That(state.HardcoreEndsAt, Is.EqualTo(200.0 + FlagSeconds));
            Assert.That(PvpRules.IsHardcore(state, 20.0 + FlagSeconds + 1.0), Is.True);
        }

        [Test]
        public void SwitchingHardcoreOnAgainCancelsThePendingEnd()
        {
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);
            state = SetHardcore(state, false, 20.0);
            state = PvpRules.RequestSetHardcore(state, true, 30.0, false, false, Settings, out PvpRequestResult result);

            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
            Assert.That(state.HardcoreEndsAt, Is.EqualTo(0.0));
            Assert.That(PvpRules.IsHardcore(state, 20.0 + FlagSeconds + 100.0), Is.True);
        }

        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, true, false)]
        public void PlayerMayHarmOnlyAFlaggedOtherPlayer(bool isSelf, bool targetFlagged, bool expected)
        {
            Assert.That(PvpRules.MayHarm(isSelf, targetFlagged), Is.EqualTo(expected));
        }

        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true)]
        public void HostileAreaOfAnUnflaggedCasterIgnoresPlayers(bool casterFlagged, bool targetFlagged, bool expected)
        {
            Assert.That(PvpRules.MayHarmByArea(false, casterFlagged, targetFlagged), Is.EqualTo(expected));
        }

        [Test]
        public void HelpingAFlaggedPlayerInCombatIsAPvpAction()
        {
            Assert.That(PvpRules.HelpIsPvpAction(false, true, true, Settings), Is.True);
            Assert.That(PvpRules.HelpIsPvpAction(false, true, false, Settings), Is.False, "not in combat");
            Assert.That(PvpRules.HelpIsPvpAction(false, false, true, Settings), Is.False, "not flagged");
            Assert.That(PvpRules.HelpIsPvpAction(true, true, true, Settings), Is.False, "helping oneself");

            PvpSettings off = PvpSettings.FromJson("{ \"help_flags_helper\": false }", null);
            Assert.That(PvpRules.HelpIsPvpAction(false, true, true, off), Is.False);
        }

        [Test]
        public void BeneficialAreaOfAnUnflaggedCasterSkipsPlayersThatWouldFlagHim()
        {
            Assert.That(PvpRules.MayHelpByArea(false, false, true, true, Settings), Is.False);
            Assert.That(PvpRules.MayHelpByArea(false, true, true, true, Settings), Is.True, "a flagged caster reaches them");
            Assert.That(PvpRules.MayHelpByArea(false, false, true, false, Settings), Is.True, "flagged but out of combat");
            Assert.That(PvpRules.MayHelpByArea(false, false, false, true, Settings), Is.True, "unflagged players are always reached");
        }

        [Test]
        public void HardcoreDeathDropsOnAnyDeathOrOnlyOnPlayerKills()
        {
            PvpSettings playerKillsOnly = PvpSettings.FromJson("{ \"hardcore\": { \"drop_on_any_death\": false } }", null);

            Assert.That(PvpRules.DropsBelongingsOnDeath(true, false, Settings), Is.True);
            Assert.That(PvpRules.DropsBelongingsOnDeath(false, true, Settings), Is.False, "not hardcore");
            Assert.That(PvpRules.DropsBelongingsOnDeath(true, false, playerKillsOnly), Is.False);
            Assert.That(PvpRules.DropsBelongingsOnDeath(true, true, playerKillsOnly), Is.True);
        }

        [Test]
        public void HardcoreDeathSwitchesHardcoreOffAndItCanBeSwitchedOnAgain()
        {
            PvpState state = SetPvp(PvpState.Initial, true, 5.0);
            state = SetHardcore(state, true, 10.0);
            state = SetHardcore(state, false, 20.0);

            PvpState afterDeath = PvpRules.AfterHardcoreDeath(state, Settings);

            Assert.That(PvpRules.IsHardcore(afterDeath, 30.0), Is.False);
            Assert.That(afterDeath.HardcoreEndsAt, Is.EqualTo(0.0), "the pending switch-off is gone too");
            Assert.That(PvpRules.ModeOf(afterDeath, 30.0), Is.EqualTo(PvpMode.Pvp), "the PvP switch stays");
            Assert.That(PvpRules.HardcoreDeathText(Settings), Is.EqualTo(PvpRules.HardcoreEndedByDeathMessage));

            PvpState again = PvpRules.RequestSetHardcore(afterDeath, true, 40.0, false, false, Settings, out PvpRequestResult result);
            Assert.That(result, Is.EqualTo(PvpRequestResult.Ok));
            Assert.That(PvpRules.ModeOf(again, 40.0), Is.EqualTo(PvpMode.Hardcore));
        }

        [Test]
        public void HardcoreDeathKeepsHardcoreWhenTheSettingsSaySo()
        {
            PvpSettings keep = PvpSettings.FromJson("{ \"hardcore\": { \"end_on_death\": false } }", null);
            PvpState state = SetHardcore(PvpState.Initial, true, 10.0);

            Assert.That(PvpRules.IsHardcore(PvpRules.AfterHardcoreDeath(state, keep), 30.0), Is.True);
            Assert.That(PvpRules.HardcoreDeathText(keep), Is.EqualTo(PvpRules.HardcoreDeathMessage));
        }

        [Test]
        public void ShippedFileEqualsTheCodeDefaults()
        {
            string path = Path.Combine(Application.streamingAssetsPath, PvpSettingsLoader.RelativePath);
            List<string> warnings = new();

            PvpSettings shipped = PvpSettings.FromJson(File.ReadAllText(path), warnings.Add);
            PvpSettings defaults = PvpSettings.Default;

            Assert.That(warnings, Is.Empty);
            Assert.That(shipped.FlagSecondsAfterAction, Is.EqualTo(defaults.FlagSecondsAfterAction).And.EqualTo(300f));
            Assert.That(shipped.HelpFlagsHelper, Is.EqualTo(defaults.HelpFlagsHelper).And.True);
            Assert.That(shipped.DropInventory, Is.EqualTo(defaults.DropInventory).And.True);
            Assert.That(shipped.DropEquipment, Is.EqualTo(defaults.DropEquipment).And.True);
            Assert.That(shipped.DropGold, Is.EqualTo(defaults.DropGold).And.True);
            Assert.That(shipped.DropOnAnyDeath, Is.EqualTo(defaults.DropOnAnyDeath).And.True);
            Assert.That(shipped.LootLifetimeSeconds, Is.EqualTo(defaults.LootLifetimeSeconds).And.EqualTo(600f));
            Assert.That(shipped.LootReservedSeconds, Is.EqualTo(defaults.LootReservedSeconds).And.EqualTo(0f));
            Assert.That(shipped.ScatterCells, Is.EqualTo(defaults.ScatterCells).And.EqualTo(2.5f));
            Assert.That(shipped.CanDisableHardcoreInCombat, Is.EqualTo(defaults.CanDisableHardcoreInCombat).And.False);
            Assert.That(shipped.EndHardcoreOnDeath, Is.EqualTo(defaults.EndHardcoreOnDeath).And.True);
        }

        [Test]
        public void WrongValueTypeKeepsTheDefaultAndWarns()
        {
            List<string> warnings = new();

            PvpSettings settings = PvpSettings.FromJson("{ \"flag_seconds_after_action\": 60, \"help_flags_helper\": 1 }", warnings.Add);

            Assert.That(settings.FlagSecondsAfterAction, Is.EqualTo(60f));
            Assert.That(settings.HelpFlagsHelper, Is.True);
            Assert.That(warnings, Has.Some.Contains("help_flags_helper"));
        }
    }
}
