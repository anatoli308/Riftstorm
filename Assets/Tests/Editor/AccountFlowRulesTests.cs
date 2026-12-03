using System.Collections.Generic;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the pure decisions of the account screens: which screen follows which answer, the
    /// sentences for failures and connection results, the stale-answer guard, the login session,
    /// the remembered names and the texts of the character list.
    /// </summary>
    public sealed class AccountFlowRulesTests
    {
        private static AccountResult Refused(string code, string message = "Refused for the test.")
        {
            return AccountResult.Failed(AccountResultStatus.Refused, 409, code, message);
        }

        private static AccountCharacter Character(long id, string name, int level = 1, string map = "")
        {
            return new AccountCharacter { Id = id, Name = name, Level = level, Map = map };
        }

        // ---- Screen decisions ----

        [Test]
        public void AfterTheList_AnAccountWithoutCharactersStartsWithTheCreation()
        {
            Assert.AreEqual(AccountScreen.CreateCharacter, AccountFlowRules.AfterCharacterList(0));
            Assert.AreEqual(AccountScreen.Characters, AccountFlowRules.AfterCharacterList(1));
            Assert.AreEqual(AccountScreen.Characters, AccountFlowRules.AfterCharacterList(8));
        }

        [Test]
        public void Failure_OnlyAnInvalidTokenEndsTheSession()
        {
            Assert.IsTrue(AccountFlowRules.EndsSession(Refused(AccountErrorCodes.InvalidToken)));
            Assert.IsFalse(AccountFlowRules.EndsSession(Refused(AccountErrorCodes.InvalidCredentials)));
            Assert.IsFalse(AccountFlowRules.EndsSession(AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, "x")));
            Assert.IsFalse(AccountFlowRules.EndsSession(AccountResult.Failed(AccountResultStatus.Malformed, 200, null, "x")));
        }

        [Test]
        public void Failure_MessageOfARefusalIsTheSentenceOfTheService()
        {
            Assert.AreEqual("This account name is already taken.",
                AccountFlowRules.MessageFor(Refused(AccountErrorCodes.UsernameTaken, "This account name is already taken.")));
            Assert.AreEqual(AccountFlowTexts.Refused, AccountFlowRules.MessageFor(Refused("some_code", " ")));
        }

        [Test]
        public void Failure_MessageOfAnInvalidTokenIsLoginExpired()
        {
            Assert.AreEqual("Login expired. Please log in again.",
                AccountFlowRules.MessageFor(Refused(AccountErrorCodes.InvalidToken, "The login session is invalid or has expired.")));
        }

        [Test]
        public void Failure_MessageWithoutAnAnswerOrWithAnUnreadableOne()
        {
            Assert.AreEqual("Account service unavailable. Try again.",
                AccountFlowRules.MessageFor(AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage)));
            Assert.AreEqual(AccountFlowTexts.UnreadableAnswer,
                AccountFlowRules.MessageFor(AccountResult.Failed(AccountResultStatus.Malformed, 200, null, AccountResult.MalformedMessage)));
        }

        [TestCase(AccountErrorCodes.InvalidUsername, AccountField.Username)]
        [TestCase(AccountErrorCodes.UsernameTaken, AccountField.Username)]
        [TestCase(AccountErrorCodes.InvalidPassword, AccountField.Password)]
        [TestCase(AccountErrorCodes.InvalidCharacterName, AccountField.CharacterName)]
        [TestCase(AccountErrorCodes.CharacterNameTaken, AccountField.CharacterName)]
        [TestCase(AccountErrorCodes.InvalidCredentials, AccountField.None)]
        [TestCase(AccountErrorCodes.CharacterLimitReached, AccountField.None)]
        [TestCase(AccountErrorCodes.TooManyAttempts, AccountField.None)]
        public void Failure_RefusalBelongsToItsField(string code, AccountField expected)
        {
            Assert.AreEqual(expected, AccountFlowRules.FieldOf(Refused(code)));
        }

        [Test]
        public void Failure_WithoutARefusalBelongsToNoField()
        {
            Assert.AreEqual(AccountField.None,
                AccountFlowRules.FieldOf(AccountResult.Failed(AccountResultStatus.Unreachable, 0, AccountErrorCodes.UsernameTaken, "x")));
        }

        [Test]
        public void ServiceStatus_ShowsThePlayersOrThatTheServiceIsDown()
        {
            Assert.AreEqual("0 players online", AccountFlowRules.ServiceStatus(AccountResult<StatusResponse>.Ok(200, new StatusResponse { Online = 0 })));
            Assert.AreEqual("1 player online", AccountFlowRules.ServiceStatus(AccountResult<StatusResponse>.Ok(200, new StatusResponse { Online = 1 })));
            Assert.AreEqual("12 players online", AccountFlowRules.ServiceStatus(AccountResult<StatusResponse>.Ok(200, new StatusResponse { Online = 12 })));
            Assert.AreEqual("Account service unavailable", AccountFlowRules.ServiceStatus(
                AccountResult<StatusResponse>.From(AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, "x"))));
        }

        // ---- Connection results ----

        [Test]
        public void Connection_ExpiredLoginLeadsToTheLoginScreen()
        {
            string expired = AccountJoinMessages.For(AccountJoinRefusal.LoginExpired);

            ConnectionStep step = AccountFlowRules.ForConnection(ConnectStatus.AccountRejected, expired, "1.0", out FlowNotice notice);

            Assert.AreEqual(ConnectionStep.BackToLogin, step);
            Assert.AreEqual("Login expired. Please log in again.", notice.Text);
            Assert.AreEqual(NoticeKind.Error, notice.Kind);
        }

        [TestCase(AccountJoinRefusal.AlreadyOnline, "That character is already online.")]
        [TestCase(AccountJoinRefusal.StillSaving, "That character is still being saved. Try again in a moment.")]
        [TestCase(AccountJoinRefusal.NotOwned, "That character does not belong to your account.")]
        [TestCase(AccountJoinRefusal.CannotLoad, "That character cannot be loaded. Please contact the server operator.")]
        [TestCase(AccountJoinRefusal.ServiceUnavailable, "Account service unavailable.")]
        public void Connection_OtherAccountRefusalsLeadToTheListWithTheSentence(AccountJoinRefusal refusal, string sentence)
        {
            ConnectionStep step = AccountFlowRules.ForConnection(
                ConnectStatus.AccountRejected, AccountJoinMessages.For(refusal), "1.0", out FlowNotice notice);

            Assert.AreEqual(ConnectionStep.BackToCharacters, step);
            Assert.AreEqual(sentence, notice.Text);
            Assert.AreEqual(NoticeKind.Error, notice.Kind);
        }

        [TestCase(ConnectStatus.StartClientFailed, "Could not reach the server. Check address and port.")]
        [TestCase(ConnectStatus.ServerFull, "Server is full.")]
        [TestCase(ConnectStatus.GenericDisconnect, "Disconnected from server.")]
        [TestCase(ConnectStatus.ServerEndedSession, "Server ended the session.")]
        [TestCase(ConnectStatus.LoggedInAgain, "Disconnected: logged in from another client.")]
        [TestCase(ConnectStatus.UserRequestedDisconnect, "Disconnected.")]
        public void Connection_EndsLeadToTheList(ConnectStatus status, string sentence)
        {
            ConnectionStep step = AccountFlowRules.ForConnection(status, null, "1.0", out FlowNotice notice);

            Assert.AreEqual(ConnectionStep.BackToCharacters, step);
            Assert.AreEqual(sentence, notice.Text);
        }

        [Test]
        public void Connection_SuccessAndReconnectKeepTheScreen()
        {
            Assert.AreEqual(ConnectionStep.Entered, AccountFlowRules.ForConnection(ConnectStatus.Success, null, "1.0", out FlowNotice entered));
            Assert.AreEqual(NoticeKind.Success, entered.Kind);
            Assert.AreEqual(ConnectionStep.Progress, AccountFlowRules.ForConnection(ConnectStatus.Reconnecting, null, "1.0", out _));
            Assert.AreEqual(ConnectionStep.Ignore, AccountFlowRules.ForConnection(ConnectStatus.StartServerFailed, null, "1.0", out _));
            Assert.AreEqual(ConnectionStep.Ignore, AccountFlowRules.ForConnection(ConnectStatus.Undefined, null, "1.0", out _));
        }

        [Test]
        public void ConnectionNotice_VersionMismatchNamesBothVersions()
        {
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.VersionMismatch, "0.8", "0.9", out ConnectionNotice shown));
            Assert.AreEqual("Version mismatch: client 0.9, server 0.8. Reload the page to update.", shown.Notice.Text);
            Assert.IsTrue(shown.Ended);

            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.VersionMismatch, null, "0.9", out shown));
            StringAssert.Contains("server newer", shown.Notice.Text);
        }

        [Test]
        public void ConnectionNotice_RefusalsFallBackWhenTheServerGaveNoSentence()
        {
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.CharacterRejected, null, "1", out ConnectionNotice character));
            Assert.AreEqual(ConnectionNotices.CharacterRefused, character.Notice.Text);
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.AccountRejected, string.Empty, "1", out ConnectionNotice account));
            Assert.AreEqual(ConnectionNotices.LoginRefused, account.Notice.Text);
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.CharacterRejected, "That name is in use.", "1", out character));
            Assert.AreEqual("That name is in use.", character.Notice.Text);
        }

        [Test]
        public void ConnectionNotice_OnlySuccessAndReconnectLeaveTheFormLocked()
        {
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.Success, null, "1", out ConnectionNotice success));
            Assert.IsFalse(success.Ended);
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.Reconnecting, null, "1", out ConnectionNotice reconnecting));
            Assert.IsFalse(reconnecting.Ended);
            Assert.IsTrue(ConnectionNotices.TryFor(ConnectStatus.UserRequestedDisconnect, null, "1", out ConnectionNotice left));
            Assert.IsTrue(left.Ended);
            Assert.AreEqual(NoticeKind.Info, left.Notice.Kind);
        }

        // ---- Selection ----

        [Test]
        public void Pick_PrefersTheWantedThenTheRememberedThenTheFirst()
        {
            List<AccountCharacter> characters = new() { Character(4, "Alva"), Character(7, "Bjorn"), Character(9, "Cora") };

            Assert.AreEqual(9, AccountFlowRules.PickCharacter(characters, 9, 7));
            Assert.AreEqual(7, AccountFlowRules.PickCharacter(characters, 0, 7));
            Assert.AreEqual(7, AccountFlowRules.PickCharacter(characters, 5, 7));
            Assert.AreEqual(4, AccountFlowRules.PickCharacter(characters, 5, 6));
            Assert.AreEqual(4, AccountFlowRules.PickCharacter(characters, 0, 0));
            Assert.AreEqual(0, AccountFlowRules.PickCharacter(new List<AccountCharacter>(), 9, 7));
            Assert.AreEqual(0, AccountFlowRules.PickCharacter(null, 9, 7));
        }

        // ---- Stale answers ----

        [Test]
        public void Guard_OnlyTheNewestRequestIsCurrent()
        {
            RequestGuard guard = new();

            int first = guard.Begin();
            Assert.IsTrue(guard.IsCurrent(first));
            int second = guard.Begin();

            Assert.IsFalse(guard.IsCurrent(first));
            Assert.IsTrue(guard.IsCurrent(second));
        }

        [Test]
        public void Guard_InvalidateMakesTheRunningRequestStale()
        {
            RequestGuard guard = new();
            int ticket = guard.Begin();

            guard.Invalidate();

            Assert.IsFalse(guard.IsCurrent(ticket));
            Assert.IsTrue(guard.IsCurrent(guard.Begin()));
        }

        // ---- Session ----

        [Test]
        public void Session_HoldsTheLoginUntilItIsCleared()
        {
            LoginSession session = new();
            Assert.IsFalse(session.IsLoggedIn);

            session.Start(new LoginResponse { AccountId = 3, Username = "alva_acc", Token = AccountSamples.Token, ExpiresInSeconds = 43200 }, 100d);

            Assert.IsTrue(session.IsLoggedIn);
            Assert.AreEqual(3, session.AccountId);
            Assert.AreEqual("alva_acc", session.Username);
            Assert.AreEqual(AccountSamples.Token, session.Token);

            session.Clear();

            Assert.IsFalse(session.IsLoggedIn);
            Assert.IsNull(session.Token);
            Assert.AreEqual(0, session.AccountId);
            Assert.AreEqual(string.Empty, session.Username);
        }

        [Test]
        public void Session_ExpiresShortlyBeforeTheTokenDoes()
        {
            LoginSession session = new();
            session.Start(new LoginResponse { AccountId = 3, Username = "alva_acc", Token = AccountSamples.Token, ExpiresInSeconds = 600 }, 100d);

            Assert.IsFalse(session.IsExpired(100d));
            Assert.IsFalse(session.IsExpired(100d + 600d - LoginSession.ExpiryMarginSeconds - 1d));
            Assert.IsTrue(session.IsExpired(100d + 600d - LoginSession.ExpiryMarginSeconds));
            Assert.IsTrue(session.IsExpired(100d + 600d));
        }

        [Test]
        public void Session_NobodyLoggedInIsNotExpired()
        {
            Assert.IsFalse(new LoginSession().IsExpired(1e9));
        }

        [Test]
        public void Session_TextNeverHoldsTheToken()
        {
            LoginSession session = new();
            Assert.AreEqual("not logged in", session.ToString());

            session.Start(new LoginResponse { AccountId = 3, Username = "alva_acc", Token = AccountSamples.Token, ExpiresInSeconds = 600 }, 0d);

            Assert.AreEqual("account 3 (alva_acc)", session.ToString());
            StringAssert.DoesNotContain(AccountSamples.Token, session.ToString());
        }

        // ---- Memory ----

        [Test]
        public void Memory_KeysAreStable()
        {
            Assert.AreEqual("Riftstorm.Account.Name", AccountMemory.UsernameKey);
            Assert.AreEqual("Riftstorm.Account.Character.alva_acc", AccountMemory.CharacterKey("Alva_Acc"));
            Assert.AreEqual("Riftstorm.Account.Character.alva_acc", AccountMemory.CharacterKey(" alva_acc "));
            Assert.AreEqual("Riftstorm.Account.Character.", AccountMemory.CharacterKey(null));
        }

        [Test]
        public void Memory_RemembersTheNameAndTheCharacterPerAccount()
        {
            Dictionary<string, string> stored = new();
            AccountMemory memory = new(key => stored.TryGetValue(key, out string value) ? value : null, (key, value) => stored[key] = value);

            Assert.AreEqual(string.Empty, memory.LastUsername);
            Assert.AreEqual(0, memory.LastCharacterId("alva_acc"));

            memory.LastUsername = "alva_acc";
            memory.RememberCharacter("Alva_Acc", 7);
            memory.RememberCharacter("other", 9);

            Assert.AreEqual("alva_acc", memory.LastUsername);
            Assert.AreEqual(7, memory.LastCharacterId("alva_acc"));
            Assert.AreEqual(9, memory.LastCharacterId("OTHER"));
            Assert.AreEqual("7", stored["Riftstorm.Account.Character.alva_acc"]);

            memory.RememberCharacter("alva_acc", 0);

            Assert.AreEqual(0, memory.LastCharacterId("alva_acc"));
            Assert.AreEqual(2 + 1, stored.Count, "only the name and one key per account are stored");
        }

        [Test]
        public void Memory_IgnoresBrokenValuesAndAnEmptyAccount()
        {
            Dictionary<string, string> stored = new() { ["Riftstorm.Account.Character.alva_acc"] = "-4x" };
            AccountMemory memory = new(key => stored.TryGetValue(key, out string value) ? value : null, (key, value) => stored[key] = value);

            Assert.AreEqual(0, memory.LastCharacterId("alva_acc"));

            memory.RememberCharacter(string.Empty, 5);

            Assert.AreEqual(1, stored.Count);
        }

        // ---- Character list texts ----

        [Test]
        public void ListText_RowShowsLevelAndTheMapIfAny()
        {
            Assert.AreEqual("Level 1", CharacterListText.Details(Character(7, "Alva")));
            Assert.AreEqual("Level 9 - Darkwood", CharacterListText.Details(Character(7, "Alva", 9, "darkwood")));
            Assert.AreEqual("Level 1", CharacterListText.Details(Character(7, "Alva", 0, null)));
            Assert.AreEqual("Level 4", CharacterListText.Details(Character(7, "Alva", 4, "  ")));
        }

        [Test]
        public void ListText_CountAndLimit()
        {
            Assert.AreEqual("3 of 8 characters", CharacterListText.Count(3, 8));
            Assert.AreEqual("Max characters reached (8 of 8). Delete one to create a new character.", CharacterListText.Count(8, 8));
            Assert.AreEqual("1 character", CharacterListText.Count(1, 0));
            Assert.AreEqual("2 characters", CharacterListText.Count(2, 0));
        }

        [Test]
        public void ListText_ANewCharacterNeedsAFreeSlot()
        {
            Assert.IsTrue(CharacterListText.CanCreate(0, 8));
            Assert.IsTrue(CharacterListText.CanCreate(7, 8));
            Assert.IsFalse(CharacterListText.CanCreate(8, 8));
            Assert.IsFalse(CharacterListText.CanCreate(9, 8));
            Assert.IsTrue(CharacterListText.CanCreate(50, 0), "an unknown limit leaves the decision to the service");
        }

        [Test]
        public void ListText_DeleteQuestionNamesTheCharacter()
        {
            StringAssert.Contains("Type Alva to delete", CharacterListText.DeleteQuestion("Alva"));
            Assert.AreEqual("Logged in as alva_acc", CharacterListText.LoggedInAs("alva_acc"));
        }
    }
}
