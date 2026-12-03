using NUnit.Framework;
using Riftstorm.Core.Characters;
using Riftstorm.Gameplay.Progression;
using Tolik.Riftstorm.Runtime.ConnectionManagement;
using Tolik.Riftstorm.Runtime.Metagame.Accounts;
using UnityEngine.UIElements;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Builds the account screens without a panel and checks that every named element exists and
    /// that rendering the flow state shows, hides, fills, enables and disables the right ones.
    /// Clicks and key presses need a panel and are not covered here.
    /// </summary>
    public sealed class AccountScreensTests
    {
        private const string Password = "secret-123";
        private const string Hidden = AccountWidgets.HiddenClass;

        private CharacterOptions m_OptionsBefore;
        private CharacterAppearance m_AppearanceBefore;
        private LoginFlowHarness m_Harness;
        private AccountScreens m_Screens;

        private AccountFlowState State => m_Harness.State;

        private VisualElement Root => m_Screens.Root;

        [SetUp]
        public void SetUp()
        {
            m_OptionsBefore = CharacterOptions.Current;
            CharacterOptions.Current = new CharacterOptions(new[] { 2, 1 });
            m_AppearanceBefore = CharacterAppearance.Current;
            CharacterAppearance.Current = CharacterAppearance.Default;
            m_Harness = new LoginFlowHarness();
            m_Screens = new AccountScreens(LoginFlowHarness.Version);
            State.Changed += () => m_Screens.Render(State);
            m_Screens.Render(State);
        }

        [TearDown]
        public void TearDown()
        {
            CharacterOptions.Current = m_OptionsBefore;
            CharacterAppearance.Current = m_AppearanceBefore;
        }

        private T Find<T>(string name) where T : VisualElement
        {
            T element = Root.Q<T>(name);
            Assert.IsNotNull(element, $"element '{name}' of type {typeof(T).Name} is missing");
            return element;
        }

        private bool IsHidden(string name) => Find<VisualElement>(name).ClassListContains(Hidden);

        // ---- Trees ----

        [Test]
        public void Tree_HasTheFourPanelsInOneContainer()
        {
            Assert.AreEqual(AccountScreens.ContainerName, Root.name);
            Assert.AreEqual(4, Root.childCount);
            Assert.AreSame(m_Screens.Login.Root, Find<VisualElement>(LoginScreen.PanelName));
            Assert.AreSame(m_Screens.Register.Root, Find<VisualElement>(RegisterScreen.PanelName));
            Assert.AreSame(m_Screens.List.Root, Find<VisualElement>(CharacterListScreen.PanelName));
            Assert.AreSame(m_Screens.Create.Root, Find<VisualElement>(CharacterCreateScreen.PanelName));
            Assert.IsNull(m_Screens.PanelOf(AccountScreen.Guest));
            Assert.AreSame(m_Screens.List.Root, m_Screens.PanelOf(AccountScreen.Characters));
        }

        [Test]
        public void Tree_LoginScreenHasItsElements()
        {
            Assert.IsFalse(Find<TextField>(LoginScreen.UsernameFieldName).isPasswordField);
            Assert.IsTrue(Find<TextField>(LoginScreen.PasswordFieldName).isPasswordField, "the password is masked");
            Find<Label>(LoginScreen.UsernameFieldName + "-error");
            Find<Label>(LoginScreen.PasswordFieldName + "-error");
            Assert.AreEqual("LOG IN", Find<Button>(LoginScreen.LoginButtonName).text);
            Assert.AreEqual("CREATE ACCOUNT", Find<Button>(LoginScreen.RegisterButtonName).text);
            Assert.AreEqual("PLAY AS GUEST", Find<Button>(LoginScreen.GuestButtonName).text);
            Assert.IsTrue(Find<Button>(LoginScreen.GuestButtonName).ClassListContains("secondary-button"), "the guest button is secondary");
            Find<Button>(LoginScreen.SettingsButtonName);
            Find<Label>(LoginScreen.ServiceStatusName);
            Find<Label>(LoginScreen.StatusName);
            Assert.AreEqual("Version " + LoginFlowHarness.Version, Find<Label>(LoginScreen.VersionName).text);
        }

        [Test]
        public void Tree_RegisterScreenHasItsElements()
        {
            Find<TextField>(RegisterScreen.UsernameFieldName);
            Assert.IsTrue(Find<TextField>(RegisterScreen.PasswordFieldName).isPasswordField);
            Assert.IsTrue(Find<TextField>(RegisterScreen.RepeatFieldName).isPasswordField);
            Find<Label>(RegisterScreen.UsernameFieldName + "-error");
            Find<Label>(RegisterScreen.PasswordFieldName + "-error");
            Find<Label>(RegisterScreen.RepeatFieldName + "-error");
            Find<Button>(RegisterScreen.CreateButtonName);
            Find<Button>(RegisterScreen.BackButtonName);
            Find<Label>(RegisterScreen.StatusName);
        }

        [Test]
        public void Tree_CharacterListHasItsElements()
        {
            Find<ScrollView>(CharacterListScreen.ListName);
            Find<Label>(CharacterListScreen.CountName);
            Find<TextField>(CharacterListScreen.AddressFieldName);
            Find<TextField>(CharacterListScreen.PortFieldName);
            Assert.AreEqual("ENTER WORLD", Find<Button>(CharacterListScreen.EnterButtonName).text);
            Assert.AreEqual("NEW CHARACTER", Find<Button>(CharacterListScreen.NewButtonName).text);
            Assert.AreEqual("DELETE", Find<Button>(CharacterListScreen.DeleteButtonName).text);
            Find<Button>(CharacterListScreen.RefreshButtonName);
            Assert.AreEqual("LOG OUT", Find<Button>(CharacterListScreen.LogoutButtonName).text);
            Find<Button>(CharacterListScreen.SettingsButtonName);
            Find<Label>(CharacterListScreen.StatusName);
            Find<VisualElement>(DeleteConfirmBox.BoxName);
            Find<Label>(DeleteConfirmBox.QuestionName);
            Find<TextField>(DeleteConfirmBox.FieldName);
            Find<Label>(DeleteConfirmBox.FieldName + "-error");
            Find<Button>(DeleteConfirmBox.ConfirmButtonName);
            Find<Button>(DeleteConfirmBox.CancelButtonName);
        }

        [Test]
        public void Tree_CharacterCreationHasItsElements()
        {
            Assert.AreEqual(AccountInputRules.MaxCharacterNameLength, Find<TextField>(CharacterCreateScreen.NameFieldName).maxLength);
            Find<Label>(CharacterCreateScreen.NameFieldName + "-error");
            Assert.AreEqual(2, Find<VisualElement>(CharacterCreateScreen.GenderOptionsName).childCount, "one button per body of the appearance data");
            Find<VisualElement>(CharacterCreateScreen.HeadSectionName);
            Assert.AreEqual(2, Find<VisualElement>(CharacterCreateScreen.HeadOptionsName).childCount, "the heads of the first body");
            StringAssert.StartsWith("Every character starts with", Find<Label>(CharacterCreateScreen.StartSummaryName).text);
            Find<Label>(CharacterCreateScreen.ChoiceErrorName);
            Find<Button>(CharacterCreateScreen.CreateButtonName);
            Find<Button>(CharacterCreateScreen.BackButtonName);
            Find<Button>(CharacterCreateScreen.LogoutButtonName);
            Find<Label>(CharacterCreateScreen.StatusName);
            Assert.AreEqual(0, m_Screens.Create.Gender);
            Assert.AreEqual(0, m_Screens.Create.Head);
        }

        // ---- Rendering ----

        [Test]
        public void Render_ShowsOnlyThePanelOfTheScreen()
        {
            Assert.IsFalse(IsHidden(LoginScreen.PanelName));
            Assert.IsTrue(IsHidden(RegisterScreen.PanelName));
            Assert.IsTrue(IsHidden(CharacterListScreen.PanelName));
            Assert.IsTrue(IsHidden(CharacterCreateScreen.PanelName));

            m_Harness.Flow.ShowRegister();

            Assert.IsTrue(IsHidden(LoginScreen.PanelName));
            Assert.IsFalse(IsHidden(RegisterScreen.PanelName));

            m_Harness.Flow.ShowLogin();
            m_Harness.Flow.ShowGuest();

            Assert.IsTrue(IsHidden(LoginScreen.PanelName), "the guest form is not one of these panels");
            Assert.IsTrue(IsHidden(RegisterScreen.PanelName));
        }

        [Test]
        public void Render_LoginOffersTheRememberedNameAndTheStatusLines()
        {
            m_Harness.Stored[AccountMemory.UsernameKey] = "alva_acc";
            m_Harness.Flow.ShowRegister();
            m_Harness.Flow.ShowLogin();
            LoginFlowHarness.Run(m_Harness.Flow.RefreshStatusAsync());

            Assert.AreEqual("alva_acc", Find<TextField>(LoginScreen.UsernameFieldName).value);
            Assert.AreEqual("3 players online", Find<Label>(LoginScreen.ServiceStatusName).text);
            Assert.IsFalse(IsHidden(LoginScreen.GuestButtonName));
        }

        [Test]
        public void Render_GuestButtonIsHiddenWhenTheServerRequiresAnAccount()
        {
            LoginFlowHarness strict = new(false);

            m_Screens.Render(strict.State);

            Assert.IsTrue(IsHidden(LoginScreen.GuestButtonName));
        }

        [Test]
        public void Render_FieldMessagesAppearUnderTheirFields()
        {
            LoginFlowHarness.Run(m_Harness.Flow.LoginAsync(string.Empty, string.Empty));

            Label nameError = Find<Label>(LoginScreen.UsernameFieldName + "-error");
            Assert.AreEqual(AccountInputRules.UsernameMissingMessage, nameError.text);
            Assert.IsFalse(nameError.ClassListContains(Hidden));
            Assert.IsFalse(IsHidden(LoginScreen.PasswordFieldName + "-error"));

            m_Harness.Service.Seed("alva_acc", Password);
            LoginFlowHarness.Run(m_Harness.Flow.LoginAsync("alva_acc", "wrong-password"));

            Assert.IsTrue(nameError.ClassListContains(Hidden), "a new attempt clears the old messages");
            Label status = Find<Label>(LoginScreen.StatusName);
            Assert.AreEqual("Wrong account name or password.", status.text);
            Assert.IsTrue(status.ClassListContains("status-error"));
        }

        [Test]
        public void Render_WhileARequestRuns_DisablesTheFormAndSaysPleaseWait()
        {
            m_Harness.Service.Seed("alva_acc", Password, "Alva");
            m_Harness.Service.HoldWhen = request => true;

            _ = m_Harness.Flow.LoginAsync("alva_acc", Password);

            Assert.IsFalse(Find<Button>(LoginScreen.LoginButtonName).enabledSelf);
            Assert.IsFalse(Find<Button>(LoginScreen.RegisterButtonName).enabledSelf);
            Assert.IsFalse(Find<Button>(LoginScreen.GuestButtonName).enabledSelf);
            Assert.IsFalse(Find<TextField>(LoginScreen.PasswordFieldName).enabledSelf);
            Assert.AreEqual("Please wait...", Find<Label>(LoginScreen.StatusName).text);

            m_Harness.Service.ReleaseHeld();
            m_Harness.Service.ReleaseHeld();

            Assert.IsFalse(IsHidden(CharacterListScreen.PanelName));
            Assert.IsTrue(Find<Button>(CharacterListScreen.EnterButtonName).enabledSelf);
        }

        [Test]
        public void Render_PasswordsAreClearedWhenTheirScreenIsLeft()
        {
            Find<TextField>(LoginScreen.PasswordFieldName).SetValueWithoutNotify(Password);
            m_Harness.Flow.ShowRegister();
            Find<TextField>(RegisterScreen.PasswordFieldName).SetValueWithoutNotify(Password);
            Find<TextField>(RegisterScreen.RepeatFieldName).SetValueWithoutNotify(Password);

            Assert.AreEqual(string.Empty, Find<TextField>(LoginScreen.PasswordFieldName).value);

            m_Harness.Flow.ShowLogin();

            Assert.AreEqual(string.Empty, Find<TextField>(RegisterScreen.PasswordFieldName).value);
            Assert.AreEqual(string.Empty, Find<TextField>(RegisterScreen.RepeatFieldName).value);
        }

        [Test]
        public void Render_ListShowsARowPerCharacterWithLevelAndMap()
        {
            long[] ids = m_Harness.Service.Seed("alva_acc", Password, "Alva", "Bjorn");
            m_Harness.Service.SetProgress(ids[1], 9, "darkwood");
            LoginFlowHarness.Run(m_Harness.Flow.LoginAsync("alva_acc", Password));

            VisualElement first = Find<VisualElement>(CharacterListScreen.RowName(ids[0]));
            VisualElement second = Find<VisualElement>(CharacterListScreen.RowName(ids[1]));
            Assert.AreEqual("Alva", first.Q<Label>(className: "character-name").text);
            Assert.AreEqual("Level 1", first.Q<Label>(className: "character-details").text);
            Assert.AreEqual("Level 9 - Darkwood", second.Q<Label>(className: "character-details").text);
            Assert.IsTrue(first.ClassListContains("selected"));
            Assert.IsFalse(second.ClassListContains("selected"));
            Assert.AreEqual("2 of 8 characters", Find<Label>(CharacterListScreen.CountName).text);
            Assert.AreEqual("Logged in as alva_acc", Find<Label>(CharacterListScreen.PanelName + "-subtitle").text);

            m_Harness.Flow.Characters.Select(ids[1]);

            Assert.IsFalse(first.ClassListContains("selected"));
            Assert.IsTrue(second.ClassListContains("selected"));
            Assert.AreSame(second, Find<VisualElement>(CharacterListScreen.RowName(ids[1])), "rows survive a selection, so a double click works");
        }

        [Test]
        public void Render_ListAtTheLimit_DisablesNewCharacterAndSaysWhy()
        {
            m_Harness.Service.MaxCharacters = 2;
            m_Harness.LogInWith("Alva", "Bjorn");

            Assert.IsFalse(Find<Button>(CharacterListScreen.NewButtonName).enabledSelf);
            Assert.AreEqual(CharacterListText.LimitReached(2), Find<Label>(CharacterListScreen.CountName).text);
            Assert.IsTrue(Find<Button>(CharacterListScreen.EnterButtonName).enabledSelf);
        }

        [Test]
        public void Render_DeleteConfirmationOpensWithTheNameToType()
        {
            m_Harness.LogInWith("Alva");
            Assert.IsTrue(IsHidden(DeleteConfirmBox.BoxName));

            m_Harness.Flow.Characters.AskDelete();

            Assert.IsFalse(IsHidden(DeleteConfirmBox.BoxName));
            StringAssert.Contains("Type Alva", Find<Label>(DeleteConfirmBox.QuestionName).text);
            Assert.IsFalse(Find<Button>(CharacterListScreen.DeleteButtonName).enabledSelf);

            LoginFlowHarness.Run(m_Harness.Flow.Characters.DeleteSelectedAsync("nope"));
            Assert.AreEqual(AccountInputRules.DeleteMismatchMessage, Find<Label>(DeleteConfirmBox.FieldName + "-error").text);

            m_Harness.Flow.Characters.CancelDelete();
            Assert.IsTrue(IsHidden(DeleteConfirmBox.BoxName));
        }

        [Test]
        public void Render_ListIsLockedWhileConnecting()
        {
            m_Harness.LogInWith("Alva");
            m_Screens.List.SetServer("play.example.org", 7777);
            Assert.AreEqual("play.example.org", Find<TextField>(CharacterListScreen.AddressFieldName).value);
            Assert.AreEqual("7777", Find<TextField>(CharacterListScreen.PortFieldName).value);

            m_Harness.Flow.EnterWorld("play.example.org", "7777");

            Assert.IsFalse(Find<Button>(CharacterListScreen.EnterButtonName).enabledSelf);
            Assert.IsFalse(Find<Button>(CharacterListScreen.LogoutButtonName).enabledSelf);
            Assert.IsFalse(Find<ScrollView>(CharacterListScreen.ListName).enabledSelf);
            Assert.AreEqual("Connecting to play.example.org:7777...", Find<Label>(CharacterListScreen.StatusName).text);

            m_Harness.Flow.ConnectionChanged(ConnectStatus.AccountRejected, "That character is already online.");

            Assert.IsTrue(Find<Button>(CharacterListScreen.EnterButtonName).enabledSelf);
            Assert.AreEqual("That character is already online.", Find<Label>(CharacterListScreen.StatusName).text);
            Assert.IsTrue(Find<Label>(CharacterListScreen.StatusName).ClassListContains("status-error"));
        }

        [Test]
        public void Render_CreationOfTheFirstCharacter_OffersLogOutInsteadOfBack()
        {
            m_Harness.LogInWith();

            Assert.IsFalse(IsHidden(CharacterCreateScreen.PanelName));
            Assert.IsTrue(IsHidden(CharacterCreateScreen.BackButtonName));
            Assert.IsFalse(IsHidden(CharacterCreateScreen.LogoutButtonName));
            Assert.AreEqual(AccountFlowTexts.FirstCharacterHint, Find<Label>(CharacterCreateScreen.StatusName).text);

            LoginFlowHarness.Run(m_Harness.Flow.Characters.CreateAsync("Al", 0, 0));
            Assert.AreEqual(AccountInputRules.CharacterNameMessage, Find<Label>(CharacterCreateScreen.NameFieldName + "-error").text);

            Find<TextField>(CharacterCreateScreen.NameFieldName).SetValueWithoutNotify("Alva");
            LoginFlowHarness.Run(m_Harness.Flow.Characters.CreateAsync("Alva", 0, 0));
            m_Harness.Flow.Characters.ShowCreate();

            Assert.IsFalse(IsHidden(CharacterCreateScreen.BackButtonName));
            Assert.IsTrue(IsHidden(CharacterCreateScreen.LogoutButtonName));
            Assert.AreEqual(string.Empty, Find<TextField>(CharacterCreateScreen.NameFieldName).value, "the name field starts empty");
        }
    }
}
