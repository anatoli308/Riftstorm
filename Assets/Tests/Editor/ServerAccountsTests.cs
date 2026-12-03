using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Riftstorm.Core.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the server side of the account connection with a service and players in memory:
    /// join, start, leave, disconnect, saving, presence reports and stop.
    /// </summary>
    public sealed class ServerAccountsTests
    {
        private const string SettingsJson = "{\"auth_url\":\"http://127.0.0.1:8010\",\"guest_logins\":true,\"server_name\":\"Riftstorm\","
            + "\"save_interval_seconds\":120,\"presence_interval_seconds\":30,\"request_timeout_seconds\":10}";

        private FakeAccountService m_Service;
        private RecordedAccountLog m_Log;
        private FakePlayers m_Players;
        private ServerAccounts m_Accounts;
        private double m_Now;

        [SetUp]
        public void SetUp()
        {
            m_Service = new FakeAccountService();
            m_Log = new RecordedAccountLog();
            m_Players = new FakePlayers();
            m_Now = 500d;
            m_Accounts = Create(AccountSamples.ServerClient(m_Service));
        }

        private ServerAccounts Create(AccountServiceClient client)
        {
            AccountSettings settings = AccountSettings.FromJson(SettingsJson, null);
            return new ServerAccounts(settings, client, () => m_Now, m_Log.Log) { CharacterSource = m_Players };
        }

        /// <summary>Joins <paramref name="characterId"/> as <paramref name="clientId"/>; the service answers at once.</summary>
        private AccountJoinResult Join(ulong clientId, long characterId, string name = "Alva", string stateJson = null)
        {
            m_Service.JoinAnswer = new AccountHttpResponse(200, AccountSamples.Join(characterId, name, stateJson));
            return m_Accounts.JoinAsync(clientId, AccountSamples.Token, characterId, null).Result;
        }

        /// <summary>Joins and starts a character whose player can be captured.</summary>
        private void JoinAndStart(ulong clientId, long characterId, string name = "Alva", bool maySave = true)
        {
            Assert.IsTrue(Join(clientId, characterId, name).Approved);
            m_Players.Spawn(clientId, level: 5, mapName: "greenfields");
            m_Accounts.PlayerStarted(clientId, maySave);
        }

        private void Tick(double secondsLater = 0d)
        {
            m_Now += secondsLater;
            m_Accounts.Tick();
        }

        private static bool IsJoin(AccountHttpRequest request) => request.Url.EndsWith(FakeAccountService.JoinPath, StringComparison.Ordinal);

        // ---- Join ----

        [Test]
        public void Join_ApprovedOpensTheSession()
        {
            AccountJoinResult result = Join(11, 7);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual("Alva", result.Character.Name);
            Assert.IsTrue(m_Accounts.Sessions.TryGet(11, out AccountSession session));
            Assert.AreSame(session, result.Session);
            Assert.AreEqual(7, session.CharacterId);
            Assert.AreEqual(3, session.AccountId);
            Assert.AreEqual("Alva", session.CharacterName);
            Assert.AreEqual(4, session.Level);
            AccountHttpRequest request = m_Service.Requests[0];
            Assert.AreEqual("{\"token\":\"" + AccountSamples.Token + "\",\"character_id\":7,\"server_name\":\"Riftstorm\"}", request.Body);
        }

        [Test]
        public void Join_IsReportedToTheServiceWithTheNextTick()
        {
            Tick();
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.PresencePath));

            Join(11, 7);
            Tick(1d);

            Assert.AreEqual(2, m_Service.Count(FakeAccountService.PresencePath), "a report built before the join would take the character offline");
            StringAssert.Contains("{\"character_id\":7,\"name\":\"Alva\",\"level\":4,\"map\":\"\"}", m_Service.Last(FakeAccountService.PresencePath).Body);
        }

        [Test]
        public void Join_RefusalOfTheServiceOpensNoSessionAndSendsNoLeave()
        {
            m_Service.JoinAnswer = AccountSamples.Refusal(401, AccountErrorCodes.InvalidToken);

            AccountJoinResult result = m_Accounts.JoinAsync(11, "expired", 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.LoginExpired, result.Refusal);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.IsFalse(m_Accounts.Sessions.IsCharacterBusy(7));
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Join_WithAStateThatCannotBeLoadedTakesTheCharacterOfflineAgain()
        {
            m_Service.JoinAnswer = new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", "{\"version\":99}"));

            AccountJoinResult result = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.CannotLoad, result.Refusal);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath), "the service had marked it online");
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix), "the stored state is never overwritten");
            Assert.AreEqual(1, m_Log.Errors.Count);
        }

        [Test]
        public void Join_WithoutAnAnswerSendsALeaveInCaseTheServiceTookIt()
        {
            m_Service.JoinAnswer = AccountHttpResponse.NoAnswer;

            AccountJoinResult result = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.IsFalse(m_Accounts.Sessions.IsCharacterBusy(7));
        }

        [Test]
        public void Join_OfACharacterThatIsAlreadyHereIsRefusedWithoutAskingTheService()
        {
            Join(11, 7);
            int requestsBefore = m_Service.Requests.Count;

            AccountJoinResult result = m_Accounts.JoinAsync(12, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.AlreadyOnline, result.Refusal);
            Assert.AreEqual(requestsBefore, m_Service.Requests.Count);
            Assert.IsTrue(m_Accounts.Sessions.TryGet(11, out _), "the first client keeps its session");
        }

        [Test]
        public void Join_WhileTheLastStateIsStillOnItsWayIsRefusedAndRepeatsTheSave()
        {
            JoinAndStart(11, 7);
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Accounts.PlayerLeaving(11);
            m_Accounts.ClientDisconnected(11);
            int savesBefore = m_Service.Count(FakeAccountService.StateSuffix);
            int joinsBefore = m_Service.Count(FakeAccountService.JoinPath);

            AccountJoinResult refused = m_Accounts.JoinAsync(12, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.StillSaving, refused.Refusal);
            Assert.AreEqual(joinsBefore, m_Service.Count(FakeAccountService.JoinPath), "an old state must not be loaded");
            Assert.AreEqual(savesBefore + 1, m_Service.Count(FakeAccountService.StateSuffix), "the save is tried again at once");

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            m_Accounts.JoinAsync(12, AccountSamples.Token, 7, null).Wait();
            Assert.IsTrue(Join(12, 7).Approved, "stored now: the character may come back");
        }

        [Test]
        public void Join_WithoutServerKeyIsRefusedWithoutAnyRequest()
        {
            ServerAccounts accounts = Create(new AccountServiceClient(AccountSamples.BaseUrl, 10, m_Service, AccountSamples.ServerName, null));

            AccountJoinResult result = accounts.JoinAsync(11, AccountSamples.Token, 7, null).Result;
            accounts.Tick();

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
            Assert.IsEmpty(m_Service.Requests);
        }

        [Test]
        public void Join_ExceptionOfTheTransportDoesNotBlockTheCharacter()
        {
            m_Service.ThrowOnSend = new InvalidOperationException("boom");

            AccountJoinResult result = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
            Assert.IsFalse(m_Accounts.Sessions.IsJoining(11));
            Assert.IsFalse(m_Accounts.Sessions.IsCharacterBusy(7));
        }

        [Test]
        public void Join_PassesTheShorterTimeout()
        {
            m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null, timeoutSeconds: 6).Wait();

            Assert.AreEqual(6, m_Service.Requests[0].TimeoutSeconds);
        }

        // ---- Disconnect while the join runs ----

        [Test]
        public void Disconnect_DuringARunningJoinEndsAsClientGoneAndTakesTheCharacterOffline()
        {
            m_Service.HoldWhen = IsJoin;
            Task<AccountJoinResult> join = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null);
            Assert.IsFalse(join.IsCompleted);
            Assert.IsTrue(m_Accounts.Sessions.IsJoining(11));

            m_Accounts.ClientDisconnected(11);
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.LeavePath), "nothing is known yet");
            m_Service.ReleaseHeld(new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", AccountSamples.State)));

            Assert.IsTrue(join.IsCompleted);
            Assert.AreEqual(AccountJoinRefusal.ClientGone, join.Result.Refusal);
            Assert.IsNull(join.Result.Snapshot);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.IsFalse(m_Accounts.Sessions.IsCharacterBusy(7));
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix));
        }

        [Test]
        public void Disconnect_DuringAJoinTheServiceRefusesSendsNoLeave()
        {
            m_Service.HoldWhen = IsJoin;
            Task<AccountJoinResult> join = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null);

            m_Accounts.ClientDisconnected(11);
            m_Service.ReleaseHeld(AccountSamples.Refusal(409, AccountErrorCodes.AlreadyOnline));

            Assert.AreEqual(AccountJoinRefusal.ClientGone, join.Result.Refusal);
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.LeavePath), "it is online somewhere else, not here");
        }

        [Test]
        public void Disconnect_DuringAJoinLeavesNoNamelessEntryInThePresenceReport()
        {
            m_Service.HoldWhen = IsJoin;
            Task<AccountJoinResult> join = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null);
            m_Accounts.ClientDisconnected(11);
            m_Service.HoldWhen = null;
            m_Service.LeaveAnswer = AccountHttpResponse.NoAnswer;
            m_Service.ReleaseHeld(new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", null)));
            Assert.IsTrue(join.IsCompleted);

            Tick();

            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[]}", m_Service.Last(FakeAccountService.PresencePath).Body);
        }

        [Test]
        public void Disconnect_OfAClientThatNeverSpawnedSendsOnlyTheLeave()
        {
            Join(11, 7);

            m_Accounts.ClientDisconnected(11);

            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix));
        }

        [Test]
        public void Disconnect_OfAGuestDoesNothing()
        {
            m_Accounts.PlayerStarted(99, maySave: true);
            m_Accounts.PlayerLeaving(99);
            m_Accounts.ClientDisconnected(99);

            Assert.IsEmpty(m_Service.Requests);
        }

        // ---- Start, leave ----

        [Test]
        public void Leaving_SavesTheStateAndThenReportsTheLeave()
        {
            JoinAndStart(11, 7);
            m_Players.Set(11, "{\"version\":1,\"level\":6}", level: 6, mapName: "darkwood");
            m_Service.Requests.Clear();

            m_Accounts.PlayerLeaving(11);
            m_Accounts.ClientDisconnected(11);

            Assert.AreEqual(new List<string> { "/api/server/characters/7/state", FakeAccountService.LeavePath }, m_Service.Paths());
            Assert.AreEqual("{\"state\":{\"version\":1,\"level\":6},\"level\":6,\"map\":\"darkwood\"}", m_Service.Requests[0].Body);
            Assert.AreEqual("{\"character_id\":7,\"server_name\":\"Riftstorm\"}", m_Service.Requests[1].Body);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.IsFalse(m_Accounts.HasPendingWork);
        }

        [Test]
        public void Leaving_TwiceSavesOnce()
        {
            JoinAndStart(11, 7);
            m_Service.Requests.Clear();

            m_Accounts.PlayerLeaving(11);
            m_Accounts.PlayerLeaving(11);

            Assert.AreEqual(1, m_Service.Count(FakeAccountService.StateSuffix));
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Leaving_OfAPlayerThatStartedFreshOverASavedCharacterNeverSaves()
        {
            JoinAndStart(11, 7, maySave: false);
            Assert.AreEqual(1, m_Log.Errors.Count);
            m_Service.Requests.Clear();

            Assert.AreEqual(0, m_Accounts.SaveAll());
            Tick(200d);
            m_Accounts.PlayerLeaving(11);
            m_Accounts.ClientDisconnected(11);

            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix), "the stored character stays as it is");
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Leaving_BeforeTheStartFlowRanSavesNothing()
        {
            Join(11, 7);
            m_Players.Spawn(11, level: 1, mapName: "greenfields");

            m_Accounts.PlayerLeaving(11);

            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix));
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Leaving_CharacterStaysInThePresenceReportUntilItsStateIsStored()
        {
            JoinAndStart(11, 7);
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;
            m_Accounts.PlayerLeaving(11);
            m_Accounts.ClientDisconnected(11);

            Tick(30d);

            StringAssert.Contains("\"character_id\":7,\"name\":\"Alva\"", m_Service.Last(FakeAccountService.PresencePath).Body);
            Assert.IsTrue(m_Accounts.HasPendingWork);

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            Tick(30d);
            Tick(30d);

            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[]}", m_Service.Last(FakeAccountService.PresencePath).Body);
            Assert.IsFalse(m_Accounts.HasPendingWork);
        }

        // ---- Saving ----

        [Test]
        public void Autosave_SavesEachCharacterOncePerIntervalOnePerTick()
        {
            JoinAndStart(11, 7, "Alva");
            JoinAndStart(12, 8, "Bjorn");
            JoinAndStart(13, 9, "Cara");
            m_Service.Requests.Clear();

            Tick(119d);
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix), "not due yet");

            Tick(1d);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.StateSuffix));
            Tick();
            Assert.AreEqual(2, m_Service.Count(FakeAccountService.StateSuffix));
            Tick();
            Assert.AreEqual(3, m_Service.Count(FakeAccountService.StateSuffix));
            Tick();
            Tick(60d);
            Assert.AreEqual(3, m_Service.Count(FakeAccountService.StateSuffix), "everybody was saved in this interval");
            Assert.AreEqual(3, m_Players.CaptureCount);

            Tick(60d);
            Tick();
            Tick();
            Assert.AreEqual(6, m_Service.Count(FakeAccountService.StateSuffix), "second interval");
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.LeavePath));
        }

        [Test]
        public void Autosave_SkipsAPlayerThatCannotBeRead()
        {
            JoinAndStart(11, 7);
            m_Players.Despawn(11);
            m_Service.Requests.Clear();

            Tick(120d);

            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix));
        }

        [Test]
        public void SaveAll_MakesEveryStartedCharacterDueAndReturnsTheirNumber()
        {
            JoinAndStart(11, 7, "Alva");
            JoinAndStart(12, 8, "Bjorn");
            Join(13, 9, "Cara");
            m_Service.Requests.Clear();

            int count = m_Accounts.SaveAll();

            Assert.AreEqual(2, count, "the third has no player yet");
            Assert.AreEqual(0, m_Service.Count(FakeAccountService.StateSuffix), "the ticks do the work");
            Tick();
            Tick();
            Tick();
            Assert.AreEqual(2, m_Service.Count(FakeAccountService.StateSuffix));
            Tick(119d);
            Assert.AreEqual(2, m_Service.Count(FakeAccountService.StateSuffix), "the interval starts anew after the save");
            Tick(1d);
            Assert.AreEqual(3, m_Service.Count(FakeAccountService.StateSuffix));
        }

        [Test]
        public void SaveAll_WithoutCharactersReturnsZero()
        {
            Assert.AreEqual(0, m_Accounts.SaveAll());
        }

        // ---- Presence ----

        [Test]
        public void Presence_IsReportedAtOnceAndThenOncePerInterval()
        {
            Tick();
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.PresencePath), "the first report clears what a crashed run left online");
            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[]}", m_Service.Requests[0].Body);

            Tick(29d);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.PresencePath));
            Tick(1d);
            Assert.AreEqual(2, m_Service.Count(FakeAccountService.PresencePath));
            Tick(30d);
            Assert.AreEqual(3, m_Service.Count(FakeAccountService.PresencePath));
        }

        [Test]
        public void Presence_ShowsLevelAndMapOfTheSpawnedPlayers()
        {
            JoinAndStart(11, 7, "Alva");
            Join(12, 8, "Bjorn");
            m_Players.Set(11, AccountSamples.State, level: 9, mapName: "darkwood");

            Tick();

            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":["
                + "{\"character_id\":7,\"name\":\"Alva\",\"level\":9,\"map\":\"darkwood\"},"
                + "{\"character_id\":8,\"name\":\"Bjorn\",\"level\":4,\"map\":\"\"}]}", m_Service.Last(FakeAccountService.PresencePath).Body);
            Assert.AreEqual(0, m_Players.CaptureCount, "a report does not capture states");
        }

        [Test]
        public void Presence_OnlyOneReportIsUnderWay()
        {
            m_Service.HoldWhen = request => request.Url.EndsWith(FakeAccountService.PresencePath, StringComparison.Ordinal);
            Tick();
            Tick(30d);
            Tick(30d);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.PresencePath));
            Assert.IsTrue(m_Accounts.HasPendingWork);

            m_Service.HoldWhen = null;
            m_Service.ReleaseHeld(new AccountHttpResponse(204, string.Empty));
            Tick();

            Assert.AreEqual(2, m_Service.Count(FakeAccountService.PresencePath));
        }

        [Test]
        public void Presence_FailureIsLoggedOnceAndTheRecoveryToo()
        {
            m_Service.PresenceAnswer = AccountHttpResponse.NoAnswer;
            Tick();
            Tick(30d);
            Tick(30d);
            Assert.AreEqual(1, m_Log.Warnings.Count);

            m_Service.PresenceAnswer = new AccountHttpResponse(204, string.Empty);
            Tick(30d);
            Tick(30d);

            Assert.AreEqual(1, m_Log.Warnings.Count);
            Assert.AreEqual(1, m_Log.Infos.Count);
        }

        // ---- Stop ----

        [Test]
        public void Stop_SavesWhoIsStillHereAndEndsTheSessions()
        {
            JoinAndStart(11, 7, "Alva");
            Join(12, 8, "Bjorn");
            m_Service.Requests.Clear();

            m_Accounts.Stop();

            Assert.IsTrue(m_Accounts.IsStopped);
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
            Assert.AreEqual(new List<string>
            {
                "/api/server/characters/7/state", FakeAccountService.LeavePath, FakeAccountService.LeavePath, FakeAccountService.PresencePath,
            }, m_Service.Paths());
            Assert.AreEqual("{\"server_name\":\"Riftstorm\",\"players\":[]}", m_Service.Last(FakeAccountService.PresencePath).Body);
            Assert.IsFalse(m_Accounts.HasPendingWork);
        }

        [Test]
        public void Stop_AfterThePlayersLeftSendsOnlyTheLastReport()
        {
            JoinAndStart(11, 7);
            m_Accounts.PlayerLeaving(11);
            m_Service.Requests.Clear();

            m_Accounts.Stop();
            m_Accounts.Stop();

            Assert.AreEqual(new List<string> { FakeAccountService.PresencePath }, m_Service.Paths());
        }

        [Test]
        public void Stop_KeepsCharactersOnlineWhoseLastStateIsNotStoredYet()
        {
            JoinAndStart(11, 7);
            m_Service.StateAnswer = AccountHttpResponse.NoAnswer;

            m_Accounts.Stop();

            StringAssert.Contains("\"character_id\":7,\"name\":\"Alva\"", m_Service.Last(FakeAccountService.PresencePath).Body);
            Assert.IsTrue(m_Accounts.HasPendingWork);

            m_Service.StateAnswer = new AccountHttpResponse(204, string.Empty);
            int presenceBefore = m_Service.Count(FakeAccountService.PresencePath);
            Tick(5d);

            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath), "ticks finish the work after the stop");
            Assert.AreEqual(presenceBefore, m_Service.Count(FakeAccountService.PresencePath), "no report after the last one");
            Assert.IsFalse(m_Accounts.HasPendingWork);
        }

        [Test]
        public void Stop_RefusesLaterJoins()
        {
            m_Accounts.Stop();
            int requestsBefore = m_Service.Requests.Count;

            AccountJoinResult result = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null).Result;

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
            Assert.AreEqual(requestsBefore, m_Service.Requests.Count);
        }

        [Test]
        public void Stop_DuringARunningJoinEndsItAsClientGone()
        {
            m_Service.HoldWhen = IsJoin;
            Task<AccountJoinResult> join = m_Accounts.JoinAsync(11, AccountSamples.Token, 7, null);
            m_Service.HoldWhen = null;

            m_Accounts.Stop();
            m_Service.ReleaseHeld(new AccountHttpResponse(200, AccountSamples.Join(7, "Alva", null)));

            Assert.AreEqual(AccountJoinRefusal.ClientGone, join.Result.Refusal);
            Assert.AreEqual(1, m_Service.Count(FakeAccountService.LeavePath));
            Assert.AreEqual(0, m_Accounts.Sessions.Count);
        }

        /// <summary>The spawned players as the game would read them.</summary>
        private sealed class FakePlayers : IServerCharacterSource
        {
            private readonly Dictionary<ulong, CharacterStateCapture> m_Players = new();

            public int CaptureCount { get; private set; }

            public void Spawn(ulong clientId, int level, string mapName)
            {
                Set(clientId, "{\"version\":1,\"level\":" + level + "}", level, mapName);
            }

            public void Set(ulong clientId, string stateJson, int level, string mapName)
            {
                m_Players[clientId] = new CharacterStateCapture(stateJson, level, mapName);
            }

            public void Despawn(ulong clientId)
            {
                m_Players.Remove(clientId);
            }

            public bool TryCapture(ulong clientId, out CharacterStateCapture capture)
            {
                bool found = m_Players.TryGetValue(clientId, out capture);
                if (found)
                {
                    CaptureCount++;
                }
                return found;
            }

            public bool TryDescribe(ulong clientId, out int level, out string mapName)
            {
                bool found = m_Players.TryGetValue(clientId, out CharacterStateCapture capture);
                level = capture.Level;
                mapName = capture.MapName;
                return found;
            }
        }
    }
}
