using System.Threading.Tasks;
using NUnit.Framework;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers entering the world and the way back after a refusal, a failed connection and a
    /// finished game session.
    /// </summary>
    public sealed class AccountFlowWorldTests : AccountFlowFixture
    {
        // ---- Entering the world ----

        [Test]
        public void Enter_WithABadServerField_ShowsTheProblemAndDoesNotConnect()
        {
            Harness.LogInWith("Alva");

            Flow.EnterWorld(" ", Port);
            Assert.AreEqual(AccountInputRules.AddressMissingMessage, State.Notice.Text);
            Flow.EnterWorld(Address, "99999");
            Assert.AreEqual(AccountInputRules.PortMessage, State.Notice.Text);

            Assert.IsEmpty(Harness.Entered);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Enter_WithATokenThatExpiredHere_LeadsToTheLoginScreenWithoutConnecting()
        {
            Harness.LogInWith("Alva");
            Harness.Now += 43200d;

            Flow.EnterWorld(Address, Port);

            Assert.IsEmpty(Harness.Entered);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Login expired. Please log in again.", State.Notice.Text);
            Assert.IsFalse(State.Session.IsLoggedIn);
        }

        [Test]
        public void Enter_RefusedBecauseTheLoginExpired_LeadsToTheLoginScreen()
        {
            Harness.LogInWith("Alva");
            Flow.EnterWorld(Address, Port);

            Flow.ConnectionChanged(ConnectStatus.AccountRejected, "Login expired. Please log in again.");

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Login expired. Please log in again.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Enter_ServerNotReachable_ReturnsToTheListAndTheMessageSurvivesTheReload()
        {
            Harness.LogInWith("Alva");
            Flow.EnterWorld(Address, Port);

            Flow.ConnectionChanged(ConnectStatus.StartClientFailed, null);
            int listRequests = Service.Count("GET", FakePlayerService.CharactersPath);
            LoginFlowHarness.Run(Flow.ResumeAsync());

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual("Could not reach the server. Check address and port.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
            Assert.AreEqual(listRequests + 1, Service.Count("GET", FakePlayerService.CharactersPath), "the reloaded screen refreshes the list");
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Enter_IgnoresClicksWhileConnectingAndEventsWithoutAnAttempt()
        {
            Harness.LogInWith("Alva");

            Flow.ConnectionChanged(ConnectStatus.GenericDisconnect, null);
            Assert.IsTrue(State.Notice.IsEmpty, "no attempt was started");

            Flow.EnterWorld(Address, Port);
            Flow.EnterWorld(Address, Port);
            Flow.Characters.AskDelete();
            Task logout = Flow.LogoutAsync();

            Assert.AreEqual(1, Harness.Entered.Count);
            Assert.IsFalse(State.ConfirmingDelete);
            Assert.IsTrue(logout.IsCompleted);
            Assert.IsTrue(State.Session.IsLoggedIn, "logging out while connecting is not possible");
        }

        // ---- Coming back ----

        [Test]
        public void Resume_AfterAGameWithoutAReportedEnd_ShowsTheRefreshedListWithoutTheOldLine()
        {
            long[] ids = Harness.LogInWith("Alva", "Bjorn");
            Flow.Characters.Select(ids[1]);
            Flow.EnterWorld(Address, Port);
            Flow.ConnectionChanged(ConnectStatus.Success, null);
            Service.SetProgress(ids[1], 3, "greenfields");

            LoginFlowHarness.Run(Flow.ResumeAsync());

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.IsFalse(State.Busy);
            Assert.IsTrue(State.Notice.IsEmpty);
            Assert.AreEqual(ids[1], State.Roster.SelectedId, "the played character stays selected");
            Assert.AreEqual(3, State.Roster.Selected.Level);
        }

        [Test]
        public void Resume_WithATokenTheServiceNoLongerAccepts_LeadsToTheLoginScreen()
        {
            Harness.LogInWith("Alva");
            Service.ExpireTokens();

            LoginFlowHarness.Run(Flow.ResumeAsync());

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Login expired. Please log in again.", State.Notice.Text);
            Assert.IsFalse(State.Session.IsLoggedIn);
        }

        [Test]
        public void Resume_WithATokenThatExpiredHere_LeadsToTheLoginScreenWithoutARequest()
        {
            Harness.LogInWith("Alva");
            int requestsBefore = Service.Requests.Count;
            Harness.Now += 43200d;

            LoginFlowHarness.Run(Flow.ResumeAsync());

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Login expired. Please log in again.", State.Notice.Text);
            Assert.AreEqual(requestsBefore, Service.Requests.Count);
        }

        [Test]
        public void Refresh_ServiceDown_KeepsTheListAndShowsUnavailable()
        {
            Harness.LogInWith("Alva");
            Service.Unreachable = true;

            LoginFlowHarness.Run(Flow.Characters.RefreshAsync());

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual(1, State.Roster.Characters.Count);
            Assert.AreEqual("Account service unavailable. Try again.", State.Notice.Text);
            Assert.IsTrue(State.Session.IsLoggedIn);
        }

        [Test]
        public void Refresh_AnswerAfterTheLoginEnded_IsIgnored()
        {
            Harness.LogInWith("Alva");
            Service.HoldWhen = request => request.Method == "GET";
            Task refresh = Flow.Characters.RefreshAsync();
            Assert.IsTrue(State.Busy);

            Harness.Now += 43200d;
            LoginFlowHarness.Run(Flow.ResumeAsync());
            Service.ReleaseHeld();

            Assert.IsTrue(refresh.IsCompleted);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsEmpty(State.Roster.Characters, "the stale list must not come back after the login ended");
            Assert.IsFalse(State.Roster.Loaded);
        }
    }
}
