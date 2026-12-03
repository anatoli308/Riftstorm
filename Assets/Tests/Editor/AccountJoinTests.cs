using System;
using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;

namespace Riftstorm.Tests
{
    /// <summary>Covers the decision about a join and the bookkeeping of the account sessions.</summary>
    public sealed class AccountJoinTests
    {
        private static readonly CharacterOptions s_Options = new(new[] { 3, 3 });

        private static AccountResult<JoinResponse> Answer(int status, string body)
        {
            return AccountResponses.Read<JoinResponse>(new AccountHttpResponse(status, body));
        }

        private static AccountJoinResult Decide(string stateJson, long requestedId = 7, string name = "Alva", int gmLevel = 0,
            int gender = 1, int head = 2, CharacterOptions options = null)
        {
            return AccountJoinRules.Decide(Answer(200, AccountSamples.Join(7, name, stateJson, gmLevel, gender, head)),
                requestedId, options ?? s_Options);
        }

        // ---- Decide ----

        [Test]
        public void Join_OfACharacterThatNeverPlayedIsApprovedWithoutSnapshot()
        {
            AccountJoinResult result = Decide(stateJson: null, gmLevel: 2);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual(AccountJoinRefusal.None, result.Refusal);
            Assert.IsNull(result.Snapshot, "no snapshot = fresh character");
            Assert.AreEqual(new CharacterChoice("Alva", 1, 2), result.Character);
            Assert.AreEqual(2, result.GmLevel);
            Assert.AreEqual(3, result.AccountId);
            Assert.AreEqual(4, result.Level);
            Assert.IsNull(result.Session, "the caller opens the session");
        }

        [Test]
        public void Join_WithASavedStateIsApprovedWithItsSnapshot()
        {
            AccountJoinResult result = Decide(AccountSamples.State);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual(4, result.Snapshot.Level);
            Assert.AreEqual(120, result.Snapshot.Experience);
            Assert.AreEqual(35, result.Snapshot.Gold);
        }

        [TestCase(401, AccountErrorCodes.InvalidToken, AccountJoinRefusal.LoginExpired)]
        [TestCase(409, AccountErrorCodes.AlreadyOnline, AccountJoinRefusal.AlreadyOnline)]
        [TestCase(403, AccountErrorCodes.CharacterNotOwned, AccountJoinRefusal.NotOwned)]
        [TestCase(401, AccountErrorCodes.InvalidServerKey, AccountJoinRefusal.ServiceUnavailable)]
        [TestCase(422, "invalid_request", AccountJoinRefusal.ServiceUnavailable)]
        [TestCase(500, "internal_error", AccountJoinRefusal.ServiceUnavailable)]
        public void Join_RefusalOfTheServiceBecomesItsReason(int status, string code, AccountJoinRefusal expected)
        {
            AccountJoinResult result = AccountJoinRules.Decide(Answer(status, AccountSamples.Error(code, "Refused.")), 7, s_Options);

            Assert.IsFalse(result.Approved);
            Assert.AreEqual(expected, result.Refusal);
            Assert.IsNull(result.Snapshot);
            StringAssert.Contains(code, result.Detail);
        }

        [Test]
        public void Join_WithoutAnAnswerIsRefusedAsUnavailable()
        {
            AccountJoinResult result = AccountJoinRules.Decide(AccountResponses.Read<JoinResponse>(AccountHttpResponse.NoAnswer), 7, s_Options);

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
        }

        [Test]
        public void Join_WithAnUnreadableAnswerIsRefusedAsUnavailable()
        {
            AccountJoinResult result = AccountJoinRules.Decide(Answer(200, "{\"ok\":true}"), 7, s_Options);

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
        }

        [Test]
        public void Join_AnsweredForAnotherCharacterIsRefused()
        {
            AccountJoinResult result = Decide(stateJson: null, requestedId: 8);

            Assert.AreEqual(AccountJoinRefusal.ServiceUnavailable, result.Refusal);
        }

        [TestCase("{\"version\":1,\"level\":\"four\"}")]
        [TestCase("{\"version\":1,\"inventory\":7}")]
        [TestCase("{\"level\":4}")]
        [TestCase("{\"version\":0,\"level\":4}")]
        [TestCase("{}")]
        public void Join_WithABrokenStateIsRefusedSoTheStateIsNeverOverwritten(string stateJson)
        {
            AccountJoinResult result = Decide(stateJson);

            Assert.IsFalse(result.Approved);
            Assert.AreEqual(AccountJoinRefusal.CannotLoad, result.Refusal);
            Assert.IsNotEmpty(result.Detail);
        }

        [Test]
        public void Join_WithAStateOfANewerFormatIsRefused()
        {
            string newer = "{\"version\":" + (CharacterSnapshot.CurrentVersion + 1) + ",\"level\":4}";

            AccountJoinResult result = Decide(newer);

            Assert.AreEqual(AccountJoinRefusal.CannotLoad, result.Refusal);
        }

        [TestCase("A")]
        [TestCase("Al_va")]
        [TestCase("Seventeen Letters")]
        public void Join_WithANameThisServerCannotShowIsRefused(string name)
        {
            AccountJoinResult result = Decide(stateJson: null, name: name);

            Assert.AreEqual(AccountJoinRefusal.CannotLoad, result.Refusal);
        }

        [Test]
        public void Join_TrimsTheStoredName()
        {
            AccountJoinResult result = Decide(stateJson: null, name: " Alva ");

            Assert.IsTrue(result.Approved);
            Assert.AreEqual("Alva", result.Character.Name);
        }

        [Test]
        public void Join_WithAGenderThatNoLongerExistsFallsBackToTheFirstBody()
        {
            AccountJoinResult result = Decide(stateJson: null, gender: 5, head: 2);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual(new CharacterChoice("Alva", 0, 0), result.Character);
        }

        [Test]
        public void Join_WithAHeadThatNoLongerExistsFallsBackToTheFirstHead()
        {
            AccountJoinResult result = Decide(stateJson: null, gender: 1, head: 9);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual(new CharacterChoice("Alva", 1, 0), result.Character);
        }

        [Test]
        public void Join_WithoutAppearanceDataStillApproves()
        {
            AccountJoinResult result = AccountJoinRules.Decide(Answer(200, AccountSamples.Join(7, "Alva", null)), 7, null);

            Assert.IsTrue(result.Approved);
            Assert.AreEqual(new CharacterChoice("Alva", 0, 0), result.Character);
        }

        [TestCase(-1, 0)]
        [TestCase(0, 0)]
        [TestCase(3, 3)]
        [TestCase(9, 3)]
        public void Join_KeepsTheAccessLevelInsideTheLevelsThatExist(int stored, int expected)
        {
            Assert.AreEqual(expected, Decide(stateJson: null, gmLevel: stored).GmLevel);
        }

        [Test]
        public void Join_OnlyARefusalProvesTheCharacterDidNotGoOnline()
        {
            Assert.IsFalse(AccountJoinRules.MayHaveGoneOnline(Answer(409, AccountSamples.Error("already_online", "x"))));
            Assert.IsTrue(AccountJoinRules.MayHaveGoneOnline(Answer(200, AccountSamples.Join(7, "Alva", null))));
            Assert.IsTrue(AccountJoinRules.MayHaveGoneOnline(Answer(200, "garbage")));
            Assert.IsTrue(AccountJoinRules.MayHaveGoneOnline(AccountResponses.Read<JoinResponse>(AccountHttpResponse.NoAnswer)));
        }

        [Test]
        public void Join_EveryRefusalHasASentenceForThePlayer()
        {
            foreach (AccountJoinRefusal refusal in Enum.GetValues(typeof(AccountJoinRefusal)))
            {
                string message = AccountJoinMessages.For(refusal);
                Assert.AreEqual(refusal == AccountJoinRefusal.None, message.Length == 0, refusal.ToString());
            }
            HashSet<string> distinct = new()
            {
                AccountJoinMessages.For(AccountJoinRefusal.LoginExpired),
                AccountJoinMessages.For(AccountJoinRefusal.AlreadyOnline),
                AccountJoinMessages.For(AccountJoinRefusal.StillSaving),
                AccountJoinMessages.For(AccountJoinRefusal.NotOwned),
                AccountJoinMessages.For(AccountJoinRefusal.CannotLoad),
                AccountJoinMessages.For(AccountJoinRefusal.ServiceUnavailable),
            };
            Assert.AreEqual(6, distinct.Count);
        }

        [Test]
        public void Join_RefusalResultCarriesNoCharacter()
        {
            AccountJoinResult result = AccountJoinResult.Refuse(AccountJoinRefusal.StillSaving, "detail");

            Assert.IsFalse(result.Approved);
            Assert.AreEqual("detail", result.Detail);
            Assert.IsNull(result.Snapshot);
            Assert.IsNull(result.Session);
        }

        // ---- Sessions ----

        private static AccountSession Session(ulong clientId, long characterId)
        {
            return new AccountSession(clientId, 3, characterId, "Alva", 0, 4);
        }

        [Test]
        public void Sessions_JoinBecomesASession()
        {
            AccountSessions sessions = new();

            Assert.IsTrue(sessions.TryBeginJoin(11, 7));
            Assert.IsTrue(sessions.IsJoining(11));
            Assert.AreEqual(0, sessions.Count);
            Assert.IsFalse(sessions.TryGet(11, out _));

            AccountSession session = Session(11, 7);
            Assert.IsTrue(sessions.TryCompleteJoin(session));

            Assert.IsFalse(sessions.IsJoining(11));
            Assert.AreEqual(1, sessions.Count);
            Assert.IsTrue(sessions.TryGet(11, out AccountSession stored));
            Assert.AreSame(session, stored);
            Assert.IsFalse(stored.HasStarted);
            Assert.IsFalse(stored.MaySave, "nothing is saved before the player started");
            Assert.AreEqual(string.Empty, stored.MapName);
        }

        [Test]
        public void Sessions_ACharacterThatIsJoiningCannotJoinTwice()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);

            Assert.IsTrue(sessions.IsCharacterBusy(7));
            Assert.IsFalse(sessions.TryBeginJoin(12, 7), "another client, same character");
            Assert.IsFalse(sessions.TryBeginJoin(11, 8), "same client, second join");
            Assert.IsTrue(sessions.TryBeginJoin(12, 8));
        }

        [Test]
        public void Sessions_ACharacterThatIsHereCannotJoinAgain()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);
            sessions.TryCompleteJoin(Session(11, 7));

            Assert.IsTrue(sessions.IsCharacterBusy(7));
            Assert.IsFalse(sessions.TryBeginJoin(12, 7));
            Assert.IsFalse(sessions.TryBeginJoin(11, 8), "the client already has a session");
        }

        [Test]
        public void Sessions_CompletingNeedsTheWaitingJoinOfThatCharacter()
        {
            AccountSessions sessions = new();

            Assert.IsFalse(sessions.TryCompleteJoin(Session(11, 7)), "no join waits");

            sessions.TryBeginJoin(11, 7);
            Assert.IsFalse(sessions.TryCompleteJoin(Session(11, 8)), "another character");
            Assert.IsTrue(sessions.IsJoining(11));
            Assert.AreEqual(0, sessions.Count);
        }

        [Test]
        public void Sessions_CancelledJoinFreesTheCharacter()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);

            sessions.CancelJoin(11);

            Assert.IsFalse(sessions.IsJoining(11));
            Assert.IsFalse(sessions.IsCharacterBusy(7));
            Assert.IsFalse(sessions.TryCompleteJoin(Session(11, 7)));
            Assert.IsTrue(sessions.TryBeginJoin(12, 7));
        }

        [Test]
        public void Sessions_RemovingAClientEndsItsSessionAndFreesTheCharacter()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);
            AccountSession session = Session(11, 7);
            sessions.TryCompleteJoin(session);

            Assert.IsTrue(sessions.Remove(11, out AccountSession removed));

            Assert.AreSame(session, removed);
            Assert.AreEqual(0, sessions.Count);
            Assert.IsFalse(sessions.IsCharacterBusy(7));
            Assert.IsFalse(sessions.Remove(11, out AccountSession again));
            Assert.IsNull(again);
        }

        [Test]
        public void Sessions_RemovingAClientWhoseJoinStillWaitsCancelsTheJoin()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);

            Assert.IsFalse(sessions.Remove(11, out AccountSession removed), "there was no session yet");

            Assert.IsNull(removed);
            Assert.IsFalse(sessions.IsJoining(11));
            Assert.IsFalse(sessions.IsCharacterBusy(7));
        }

        [Test]
        public void Sessions_ClearForgetsSessionsAndWaitingJoins()
        {
            AccountSessions sessions = new();
            sessions.TryBeginJoin(11, 7);
            sessions.TryCompleteJoin(Session(11, 7));
            sessions.TryBeginJoin(12, 8);

            sessions.Clear();

            Assert.AreEqual(0, sessions.Count);
            Assert.IsFalse(sessions.IsJoining(12));
            Assert.IsFalse(sessions.IsCharacterBusy(7));
            Assert.IsFalse(sessions.IsCharacterBusy(8));
            Assert.IsEmpty(sessions.All);
        }
    }
}
