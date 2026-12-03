using System.Threading.Tasks;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers account creation, logout, the guest rule and the handling of the login token
    /// against the in-memory account service.
    /// </summary>
    public sealed class AccountFlowSessionTests : AccountFlowFixture
    {
        // ---- Account creation ----

        [Test]
        public void Register_InvalidInput_ShowsEveryMessageAndSendsNothing()
        {
            Flow.ShowRegister();

            LoginFlowHarness.Run(Flow.RegisterAsync("al", "short", "other"));

            Assert.AreEqual(AccountScreen.Register, State.Screen);
            Assert.AreEqual(AccountInputRules.UsernameMessage, State.Errors.Username);
            Assert.AreEqual(AccountInputRules.PasswordMessage, State.Errors.Password);
            Assert.AreEqual(AccountInputRules.RepeatMessage, State.Errors.Repeat);
            Assert.IsEmpty(Service.Requests);
        }

        [Test]
        public void Register_CreatesTheAccountAndLogsInDirectly()
        {
            Flow.ShowRegister();

            LoginFlowHarness.Run(Flow.RegisterAsync("new_player", Password, Password));

            Assert.IsTrue(State.Session.IsLoggedIn);
            Assert.AreEqual("new_player", State.Session.Username);
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen, "a new account has no characters");
            Assert.AreEqual(AccountFlowTexts.FirstCharacterHint, State.Notice.Text);
            Assert.AreEqual(1, Service.Count("POST", FakePlayerService.RegisterPath));
            Assert.AreEqual(1, Service.Count("POST", FakePlayerService.LoginPath));
            Assert.AreEqual(1, Service.Count("GET", FakePlayerService.CharactersPath));
            Assert.AreEqual("new_player", Harness.Stored[AccountMemory.UsernameKey]);
        }

        [Test]
        public void Register_TakenName_ShowsTheSentenceUnderTheName()
        {
            Service.Seed("alva_acc", Password);
            Flow.ShowRegister();

            LoginFlowHarness.Run(Flow.RegisterAsync("Alva_Acc", Password, Password));

            Assert.AreEqual(AccountScreen.Register, State.Screen);
            Assert.AreEqual("This account name is already taken.", State.Errors.Username);
            Assert.IsTrue(State.Notice.IsEmpty);
            Assert.IsFalse(State.Busy);
            Assert.AreEqual(0, Service.Count("POST", FakePlayerService.LoginPath));
        }

        [Test]
        public void Register_LoginFailsRightAfterwards_LeadsToTheLoginScreenBecauseTheAccountExists()
        {
            Flow.ShowRegister();
            Service.HoldWhen = request => FakePlayerService.PathOf(request) == FakePlayerService.LoginPath;
            Task call = Flow.RegisterAsync("new_player", Password, Password);
            Service.Unreachable = true;

            Service.ReleaseHeld();

            Assert.IsTrue(call.IsCompleted);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Account created. Account service unavailable. Try again.", State.Notice.Text);
            Assert.AreEqual("new_player", State.RememberedUsername);
            Assert.IsFalse(State.Session.IsLoggedIn);
        }

        [Test]
        public void Register_BackReturnsToTheLoginAndClearsTheMessages()
        {
            Flow.ShowRegister();
            LoginFlowHarness.Run(Flow.RegisterAsync("al", Password, Password));

            Flow.ShowLogin();

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Errors.Any);
        }

        // ---- Logout ----

        [Test]
        public void Logout_EndsTheLoginAtTheServiceAndForgetsTheToken()
        {
            Harness.LogInWith("Alva");
            string token = State.Session.Token;
            Assert.AreEqual(1, Service.TokenCount);

            LoginFlowHarness.Run(Flow.LogoutAsync());

            Assert.AreEqual(FakePlayerService.LogoutPath, FakePlayerService.PathOf(Service.Last));
            Assert.AreEqual(token, Service.Last.BearerToken);
            Assert.AreEqual(0, Service.TokenCount);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.IsNull(State.Session.Token);
            Assert.IsEmpty(State.Roster.Characters);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual(AccountFlowTexts.LoggedOut, State.Notice.Text);
            Assert.AreEqual("alva_acc", State.RememberedUsername, "the name stays for the next login");
        }

        [Test]
        public void Logout_WithoutTheService_StillLogsOutHere()
        {
            Harness.LogInWith("Alva");
            Service.Unreachable = true;

            LoginFlowHarness.Run(Flow.LogoutAsync());

            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Busy);
        }

        [Test]
        public void Logout_TheTokenIsGoneWhileTheRequestStillRuns()
        {
            Harness.LogInWith("Alva");
            Service.HoldWhen = request => true;

            Task call = Flow.LogoutAsync();

            Assert.IsNull(State.Session.Token);
            Assert.IsTrue(State.Busy);
            Service.ReleaseHeld();
            Assert.IsTrue(call.IsCompleted);
            Assert.AreEqual(AccountScreen.Login, State.Screen);
        }

        // ---- Guests ----

        [Test]
        public void Guest_FormIsReachableWhenTheServerAllowsGuests()
        {
            Assert.IsTrue(State.GuestsAllowed);

            Flow.ShowGuest();

            Assert.AreEqual(AccountScreen.Guest, State.Screen);

            LoginFlowHarness.Run(Flow.ResumeAsync());
            Assert.AreEqual(AccountScreen.Guest, State.Screen, "a guest whose connection ended returns to the guest form");

            Flow.ShowLogin();
            Assert.AreEqual(AccountScreen.Login, State.Screen);
        }

        [Test]
        public void Guest_FormIsNotReachableWhenTheServerRequiresAnAccount()
        {
            LoginFlowHarness strict = new(false);

            strict.Flow.ShowGuest();

            Assert.IsFalse(strict.State.GuestsAllowed);
            Assert.AreEqual(AccountScreen.Login, strict.State.Screen);
        }

        [Test]
        public void Guest_ConnectionEventsDoNotTouchTheAccountScreens()
        {
            Flow.ShowGuest();
            int changesBefore = Harness.Changes;

            Flow.ConnectionChanged(ConnectStatus.StartClientFailed, null);
            Flow.ConnectionChanged(ConnectStatus.AccountRejected, "This server requires an account.");

            Assert.AreEqual(AccountScreen.Guest, State.Screen);
            Assert.AreEqual(changesBefore, Harness.Changes);
        }

        // ---- Secrets ----

        [Test]
        public void Secrets_TheTokenTravelsOnlyAsBearerHeader()
        {
            Harness.LogInWith("Alva");
            string token = State.Session.Token;

            LoginFlowHarness.Run(Flow.Characters.RefreshAsync());

            AccountHttpRequest request = Service.Last;
            Assert.AreEqual(token, request.BearerToken);
            StringAssert.DoesNotContain(token, request.Url);
            Assert.IsNull(request.Body);
            Assert.IsNull(request.ServerKey);
            foreach (string value in Harness.Stored.Values)
            {
                StringAssert.DoesNotContain(token, value);
                StringAssert.DoesNotContain(Password, value);
            }
            StringAssert.DoesNotContain(token, State.Session.ToString());
        }
    }
}
