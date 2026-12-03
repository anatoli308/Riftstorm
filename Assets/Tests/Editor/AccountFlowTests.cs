using System;
using System.Threading.Tasks;
using NUnit.Framework;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the start of the account flow and the login against the in-memory account service:
    /// the four outcomes of a request, the busy state and the guard against stale answers.
    /// </summary>
    public sealed class AccountFlowTests : AccountFlowFixture
    {
        // ---- Start ----

        [Test]
        public void Start_ShowsTheLoginScreenWithoutARequest()
        {
            LoginFlowHarness.Run(Flow.ResumeAsync());

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Busy);
            Assert.IsTrue(State.Notice.IsEmpty);
            Assert.IsEmpty(Service.Requests);
            Assert.AreEqual(1, Harness.Changes);
        }

        [Test]
        public void Start_OffersTheNameOfTheLastLogin()
        {
            Assert.AreEqual(string.Empty, State.RememberedUsername);
            Harness.LogInWith("Alva");

            LoginFlowHarness second = new();
            second.Stored[AccountMemory.UsernameKey] = Harness.Stored[AccountMemory.UsernameKey];

            Assert.AreEqual("alva_acc", second.State.RememberedUsername);
        }

        [Test]
        public void Status_ShowsThePlayersOnline()
        {
            Service.Online = 5;

            LoginFlowHarness.Run(Flow.RefreshStatusAsync());

            Assert.AreEqual("5 players online", State.ServiceStatus);
            Assert.IsFalse(State.Busy, "the status line never blocks the form");
        }

        [Test]
        public void Status_ShowsThatTheServiceIsDown()
        {
            Service.Unreachable = true;

            LoginFlowHarness.Run(Flow.RefreshStatusAsync());

            Assert.AreEqual("Account service unavailable", State.ServiceStatus);
        }

        [Test]
        public void Status_OnlyTheNewestAnswerCounts()
        {
            Service.HoldWhen = request => true;
            Task first = Flow.RefreshStatusAsync();
            Service.Online = 9;
            Task second = Flow.RefreshStatusAsync();

            Service.ReleaseHeld();
            Assert.AreEqual(string.Empty, State.ServiceStatus, "the first answer is stale");
            Service.ReleaseHeld();

            Assert.AreEqual("9 players online", State.ServiceStatus);
            Assert.IsTrue(first.IsCompleted && second.IsCompleted);
        }

        // ---- Login ----

        [Test]
        public void Login_EmptyFields_ShowBothMessagesAndSendNothing()
        {
            LoginFlowHarness.Run(Flow.LoginAsync("  ", string.Empty));

            Assert.AreEqual(AccountInputRules.UsernameMissingMessage, State.Errors.Username);
            Assert.AreEqual(AccountInputRules.PasswordMissingMessage, State.Errors.Password);
            Assert.IsEmpty(Service.Requests);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
        }

        [Test]
        public void Login_WithCharacters_ShowsTheListAndRemembersTheName()
        {
            Service.Seed("alva_acc", Password, "Alva", "Bjorn");

            LoginFlowHarness.Run(Flow.LoginAsync(" alva_acc ", Password));

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.IsTrue(State.Session.IsLoggedIn);
            Assert.AreEqual("alva_acc", State.Session.Username);
            Assert.AreEqual(2, State.Roster.Characters.Count);
            Assert.AreEqual(8, State.Roster.MaxCharacters);
            Assert.AreEqual("Alva", State.Roster.Selected.Name, "without a remembered character the first is selected");
            Assert.IsFalse(State.Busy);
            Assert.IsTrue(State.Notice.IsEmpty);
            Assert.AreEqual("alva_acc", Harness.Stored[AccountMemory.UsernameKey]);
            Assert.AreEqual("{\"username\":\"alva_acc\",\"password\":\"secret-123\"}", Service.Requests[0].Body, "the name is sent trimmed");
        }

        [Test]
        public void Login_WithoutCharacters_GoesStraightToTheCreationWithAHint()
        {
            Harness.LogInWith();

            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);
            Assert.AreEqual(AccountFlowTexts.FirstCharacterHint, State.Notice.Text);
            Assert.AreEqual(NoticeKind.Info, State.Notice.Kind);
        }

        [Test]
        public void Login_SelectsTheCharacterRememberedForTheAccount()
        {
            long[] ids = Service.Seed("alva_acc", Password, "Alva", "Bjorn", "Cora");
            Harness.Stored[AccountMemory.CharacterKey("alva_acc")] = ids[2].ToString();

            LoginFlowHarness.Run(Flow.LoginAsync("alva_acc", Password));

            Assert.AreEqual(ids[2], State.Roster.SelectedId);
        }

        [Test]
        public void Login_Refused_ShowsTheSentenceOfTheServiceAndStays()
        {
            Service.Seed("alva_acc", Password);

            LoginFlowHarness.Run(Flow.LoginAsync("alva_acc", "wrong-password"));

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Wrong account name or password.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.IsFalse(State.Busy);
            Assert.IsFalse(Harness.Stored.ContainsKey(AccountMemory.UsernameKey), "a failed login remembers nothing");
        }

        [Test]
        public void Login_Unreachable_ShowsUnavailable()
        {
            Service.Unreachable = true;

            LoginFlowHarness.Run(Flow.LoginAsync("alva_acc", Password));

            Assert.AreEqual("Account service unavailable. Try again.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Login_UnreadableAnswer_ShowsThatItCannotBeRead()
        {
            Service.Seed("alva_acc", Password);
            Service.GarbageFor = FakePlayerService.LoginPath;

            LoginFlowHarness.Run(Flow.LoginAsync("alva_acc", Password));

            Assert.AreEqual(AccountFlowTexts.UnreadableAnswer, State.Notice.Text);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Login_TransportThrows_EndsAsUnavailableWithoutAnException()
        {
            Service.ThrowOnSend = new InvalidOperationException("boom");

            Task call = Flow.LoginAsync("alva_acc", Password);

            Assert.IsTrue(call.IsCompleted);
            Assert.IsFalse(call.IsFaulted);
            Assert.AreEqual(AccountFlowTexts.ServiceUnavailable, State.Notice.Text);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Login_ListUnreachableAfterTheLogin_StaysLoggedInOnTheListWithTheError()
        {
            Service.Seed("alva_acc", Password, "Alva");
            Service.GarbageFor = FakePlayerService.CharactersPath;

            LoginFlowHarness.Run(Flow.LoginAsync("alva_acc", Password));

            Assert.IsTrue(State.Session.IsLoggedIn);
            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual(AccountFlowTexts.UnreadableAnswer, State.Notice.Text);
            Assert.IsFalse(State.Roster.Loaded);
            Assert.IsFalse(State.Roster.CanCreate, "without a loaded list nothing can be created");

            Service.GarbageFor = null;
            LoginFlowHarness.Run(Flow.Characters.RefreshAsync());

            Assert.IsTrue(State.Roster.Loaded);
            Assert.AreEqual(1, State.Roster.Characters.Count);
            Assert.IsTrue(State.Notice.IsEmpty);
        }

        [Test]
        public void Login_WhileTheRequestRuns_IsBusyWithPleaseWait()
        {
            Service.Seed("alva_acc", Password, "Alva");
            Service.HoldWhen = request => true;

            Task call = Flow.LoginAsync("alva_acc", Password);

            Assert.IsFalse(call.IsCompleted);
            Assert.IsTrue(State.Busy);
            Assert.AreEqual("Please wait...", State.Notice.Text);

            Task second = Flow.LoginAsync("alva_acc", Password);
            Flow.ShowRegister();
            Flow.ShowGuest();

            Assert.IsTrue(second.IsCompleted, "a second click does nothing");
            Assert.AreEqual(1, Service.Requests.Count);
            Assert.AreEqual(AccountScreen.Login, State.Screen, "the screen cannot be left while a request runs");

            Service.ReleaseHeld();
            Assert.IsTrue(State.Busy, "the list request follows");
            Service.ReleaseHeld();

            Assert.IsTrue(call.IsCompleted);
            Assert.IsFalse(State.Busy);
            Assert.AreEqual(AccountScreen.Characters, State.Screen);
        }

        [Test]
        public void Login_AnswerAfterTheScreenWasReloaded_IsIgnored()
        {
            Service.Seed("alva_acc", Password, "Alva");
            Service.HoldWhen = request => true;
            Task call = Flow.LoginAsync("alva_acc", Password);

            LoginFlowHarness.Run(Flow.ResumeAsync());
            Assert.IsFalse(State.Busy);
            Assert.IsTrue(State.Notice.IsEmpty, "the 'please wait' of the cut-off request is gone");
            int changesBefore = Harness.Changes;
            Service.ReleaseHeld();

            Assert.IsTrue(call.IsCompleted);
            Assert.IsFalse(State.Session.IsLoggedIn, "the stale answer must not log the player in");
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Busy);
            Assert.AreEqual(changesBefore, Harness.Changes, "a stale answer changes nothing");
            Assert.AreEqual(1, Service.Requests.Count, "no list request follows a stale login");
        }
    }
}
