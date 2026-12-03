using NUnit.Framework;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Covers the character list and the character creation against the in-memory account
    /// service, and the whole way from the account creation into the world and back.
    /// </summary>
    public sealed class AccountFlowCharacterTests : AccountFlowFixture
    {
        // ---- The whole way ----

        [Test]
        public void EndToEnd_RegisterCreateEnterRefusedPlayLeaveAndLogout()
        {
            Flow.ShowRegister();
            LoginFlowHarness.Run(Flow.RegisterAsync("new_player", Password, Password));
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen, "register -> login -> empty list -> creation");

            LoginFlowHarness.Run(Flow.Characters.CreateAsync(" alva ", 1, 0));
            Assert.AreEqual(AccountScreen.Characters, State.Screen, "creation -> list");
            Assert.AreEqual(1, State.Roster.Characters.Count);
            long characterId = State.Roster.SelectedId;
            Assert.AreEqual("Alva", State.Roster.Selected.Name);
            string token = State.Session.Token;

            Flow.EnterWorld(Address, Port);
            Assert.AreEqual(1, Harness.Entered.Count);
            Assert.AreEqual(Address + ":" + Port + ":" + token + ":" + characterId, Harness.Entered[0]);
            Assert.IsTrue(State.Busy);
            Assert.AreEqual("Connecting to 127.0.0.1:7777...", State.Notice.Text);

            Flow.ConnectionChanged(ConnectStatus.AccountRejected, "That character is already online.");
            Assert.AreEqual(AccountScreen.Characters, State.Screen, "refusal -> back to the list");
            Assert.AreEqual("That character is already online.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
            Assert.IsFalse(State.Busy);
            Assert.IsTrue(State.Session.IsLoggedIn);

            Flow.EnterWorld(Address, Port);
            Flow.ConnectionChanged(ConnectStatus.Success, null);
            Assert.AreEqual(2, Harness.Entered.Count);
            Assert.IsTrue(State.Busy, "in the game the screens stay locked");
            Assert.AreEqual(NoticeKind.Success, State.Notice.Kind);

            Service.SetProgress(characterId, 5, "darkwood");
            Flow.ConnectionChanged(ConnectStatus.UserRequestedDisconnect, null);
            LoginFlowHarness.Run(Flow.ResumeAsync());
            Assert.AreEqual(AccountScreen.Characters, State.Screen, "leave game -> list, still logged in");
            Assert.AreEqual(5, State.Roster.Selected.Level, "the list was loaded again");
            Assert.AreEqual("Level 5 - Darkwood", CharacterListText.Details(State.Roster.Selected));
            Assert.AreEqual("Disconnected.", State.Notice.Text);
            Assert.IsFalse(State.Busy);

            LoginFlowHarness.Run(Flow.LogoutAsync());
            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.AreEqual(0, Service.TokenCount);
        }

        // ---- Creation ----

        [Test]
        public void Create_InvalidNameOrBody_ShowsTheMessagesAndSendsNothing()
        {
            Harness.LogInWith();
            int requestsBefore = Service.Requests.Count;

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("Al", 1, 3));

            Assert.AreEqual(AccountInputRules.CharacterNameMessage, State.Errors.CharacterName);
            Assert.AreEqual(CharacterChoiceRules.Message(CharacterChoiceError.UnknownHead), State.Errors.Appearance);
            Assert.AreEqual(requestsBefore, Service.Requests.Count);
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);
        }

        [Test]
        public void Create_SendsTheCapitalisedNameAndSelectsTheNewCharacter()
        {
            long[] ids = Harness.LogInWith("Alva");
            Flow.Characters.ShowCreate();
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("bJORN", 0, 1));

            Assert.AreEqual("{\"name\":\"Bjorn\",\"gender\":0,\"head\":1}", Service.Last.Body);
            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual(2, State.Roster.Characters.Count);
            Assert.AreEqual("Bjorn", State.Roster.Selected.Name);
            Assert.AreNotEqual(ids[0], State.Roster.SelectedId);
            Assert.AreEqual("Bjorn is ready.", State.Notice.Text);
            Assert.AreEqual(NoticeKind.Success, State.Notice.Kind);
            Assert.AreEqual(State.Roster.SelectedId.ToString(), Harness.Stored[AccountMemory.CharacterKey("alva_acc")]);
        }

        [Test]
        public void Create_NameTakenByAnotherAccount_ShowsTheSentenceUnderTheName()
        {
            Service.Seed("other_acc", Password, "Bjorn");
            Harness.LogInWith();

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("Bjorn", 0, 0));

            Assert.AreEqual("This character name is already taken.", State.Errors.CharacterName);
            Assert.IsTrue(State.Notice.IsEmpty);
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);
            Assert.IsEmpty(State.Roster.Characters);
        }

        [Test]
        public void Create_AtTheLimit_IsNotOfferedAndSaysWhy()
        {
            Service.MaxCharacters = 2;
            Harness.LogInWith("Alva", "Bjorn");

            Assert.IsFalse(State.Roster.CanCreate);
            Flow.Characters.ShowCreate();

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual(CharacterListText.LimitReached(2), State.Notice.Text);
            Assert.AreEqual(NoticeKind.Error, State.Notice.Kind);
        }

        [Test]
        public void Create_LimitReachedAtTheService_ShowsItsSentence()
        {
            Harness.LogInWith("Alva");
            Flow.Characters.ShowCreate();
            Service.MaxCharacters = 1;

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("Bjorn", 0, 0));

            Assert.AreEqual("An account can have at most 1 characters.", State.Notice.Text);
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);
            Assert.AreEqual(1, State.Roster.Characters.Count);
        }

        [Test]
        public void Create_BackReturnsToTheListOnlyWhenThereIsOne()
        {
            Harness.LogInWith();
            Flow.Characters.ShowList();
            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen, "an account without characters has no list to show");

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("Alva", 0, 0));
            Flow.Characters.ShowCreate();
            Flow.Characters.ShowList();

            Assert.AreEqual(AccountScreen.Characters, State.Screen);
        }

        [Test]
        public void Create_WithAnExpiredLogin_LeadsToTheLoginScreen()
        {
            Harness.LogInWith();
            Service.ExpireTokens();

            LoginFlowHarness.Run(Flow.Characters.CreateAsync("Alva", 0, 0));

            Assert.AreEqual(AccountScreen.Login, State.Screen);
            Assert.AreEqual("Login expired. Please log in again.", State.Notice.Text);
            Assert.IsFalse(State.Session.IsLoggedIn);
            Assert.IsNull(State.Session.Token);
        }

        // ---- Selection ----

        [Test]
        public void Select_RemembersTheCharacterForTheAccount()
        {
            long[] ids = Harness.LogInWith("Alva", "Bjorn");
            int changesBefore = Harness.Changes;

            Flow.Characters.Select(ids[1]);

            Assert.AreEqual(ids[1], State.Roster.SelectedId);
            Assert.AreEqual(ids[1].ToString(), Harness.Stored[AccountMemory.CharacterKey("alva_acc")]);
            Assert.AreEqual(changesBefore + 1, Harness.Changes);

            Flow.Characters.Select(ids[1]);
            Flow.Characters.Select(987654);

            Assert.AreEqual(ids[1], State.Roster.SelectedId, "an unknown id is ignored");
            Assert.AreEqual(changesBefore + 1, Harness.Changes, "selecting the selected row changes nothing");
        }

        // ---- Deletion ----

        [Test]
        public void Delete_NeedsTheTypedNameOfTheCharacter()
        {
            Harness.LogInWith("Alva", "Bjorn");
            int requestsBefore = Service.Requests.Count;

            LoginFlowHarness.Run(Flow.Characters.DeleteSelectedAsync("Alva"));
            Assert.AreEqual(requestsBefore, Service.Requests.Count, "without the confirmation open nothing is deleted");

            Flow.Characters.AskDelete();
            Assert.IsTrue(State.ConfirmingDelete);
            LoginFlowHarness.Run(Flow.Characters.DeleteSelectedAsync("Bjorn"));

            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, State.Errors.Delete);
            Assert.IsTrue(State.ConfirmingDelete);
            Assert.AreEqual(requestsBefore, Service.Requests.Count);
            Assert.AreEqual(2, State.Roster.Characters.Count);
        }

        [Test]
        public void Delete_RemovesTheCharacterAndSelectsTheNext()
        {
            long[] ids = Harness.LogInWith("Alva", "Bjorn");
            Flow.Characters.AskDelete();

            LoginFlowHarness.Run(Flow.Characters.DeleteSelectedAsync("alva"));

            Assert.AreEqual("DELETE", Service.Last.Method);
            Assert.AreEqual(FakePlayerService.CharactersPath + "/" + ids[0], FakePlayerService.PathOf(Service.Last));
            Assert.IsFalse(State.ConfirmingDelete);
            Assert.AreEqual(1, State.Roster.Characters.Count);
            Assert.AreEqual(ids[1], State.Roster.SelectedId);
            Assert.AreEqual("Alva was deleted.", State.Notice.Text);
            Assert.AreEqual(AccountScreen.Characters, State.Screen);
            Assert.AreEqual(ids[1].ToString(), Harness.Stored[AccountMemory.CharacterKey("alva_acc")]);
        }

        [Test]
        public void Delete_TheLastCharacter_LeadsToTheCreation()
        {
            Harness.LogInWith("Alva");
            Flow.Characters.AskDelete();

            LoginFlowHarness.Run(Flow.Characters.DeleteSelectedAsync("Alva"));

            Assert.AreEqual(AccountScreen.CreateCharacter, State.Screen);
            Assert.AreEqual(AccountFlowTexts.FirstCharacterHint, State.Notice.Text);
            Assert.AreEqual(0, State.Roster.SelectedId);
            Assert.AreEqual(string.Empty, Harness.Stored[AccountMemory.CharacterKey("alva_acc")]);
        }

        [Test]
        public void Delete_OfACharacterInTheGame_ShowsTheSentenceAndKeepsIt()
        {
            long[] ids = Harness.LogInWith("Alva");
            Service.OnlineCharacters.Add(ids[0]);
            Flow.Characters.AskDelete();

            LoginFlowHarness.Run(Flow.Characters.DeleteSelectedAsync("Alva"));

            Assert.AreEqual("This character is in the game. Log it out first.", State.Notice.Text);
            Assert.AreEqual(1, State.Roster.Characters.Count);
            Assert.IsFalse(State.ConfirmingDelete);
            Assert.AreEqual(AccountScreen.Characters, State.Screen);
        }

        [Test]
        public void Delete_CancelAndSelectingAnotherRowCloseTheConfirmation()
        {
            long[] ids = Harness.LogInWith("Alva", "Bjorn");

            Flow.Characters.AskDelete();
            Flow.Characters.CancelDelete();
            Assert.IsFalse(State.ConfirmingDelete);

            Flow.Characters.AskDelete();
            Flow.Characters.Select(ids[1]);
            Assert.IsFalse(State.ConfirmingDelete, "the name to type would belong to another character");
        }
    }
}
