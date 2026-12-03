using System;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The account creation: account name, password, repeated password. Pure view: it raises
    /// what the player asks for and renders the <see cref="AccountFlowState"/>.
    /// </summary>
    public sealed class RegisterScreen
    {
        /// <summary>Element name of the panel.</summary>
        public const string PanelName = "register-panel";

        /// <summary>Element name of the account name field.</summary>
        public const string UsernameFieldName = "register-username-field";

        /// <summary>Element name of the password field.</summary>
        public const string PasswordFieldName = "register-password-field";

        /// <summary>Element name of the repeated password field.</summary>
        public const string RepeatFieldName = "register-repeat-field";

        /// <summary>Element name of the "Create account" button.</summary>
        public const string CreateButtonName = "register-button";

        /// <summary>Element name of the "Back" button.</summary>
        public const string BackButtonName = "register-back-button";

        /// <summary>Element name of the status line.</summary>
        public const string StatusName = "register-status";

        private readonly FormField m_Username;
        private readonly FormField m_Password;
        private readonly FormField m_Repeat;
        private readonly Button m_CreateButton;
        private readonly Button m_BackButton;
        private readonly Label m_Status;

        /// <summary>Builds the screen.</summary>
        public RegisterScreen()
        {
            Root = AccountWidgets.Panel(PanelName, "RIFTSTORM", "Create an account");
            m_Username = AccountWidgets.Field(Root, "Account name (3-16 letters, digits or _)", UsernameFieldName,
                AccountInputRules.MaxUsernameLength);
            m_Password = AccountWidgets.Field(Root, "Password (at least 8 characters)", PasswordFieldName,
                AccountInputRules.MaxPasswordLength, true);
            m_Repeat = AccountWidgets.Field(Root, "Repeat password", RepeatFieldName, AccountInputRules.MaxPasswordLength, true);
            AccountWidgets.OnEnter(m_Repeat.Input, Submit);

            m_CreateButton = AccountWidgets.Primary(CreateButtonName, "CREATE ACCOUNT", Submit);
            m_BackButton = AccountWidgets.Secondary(BackButtonName, "BACK", () => BackRequested?.Invoke());
            m_Status = AccountWidgets.Status(StatusName);
            Root.Add(m_CreateButton);
            Root.Add(m_BackButton);
            Root.Add(m_Status);
        }

        /// <summary>Raised with account name, password and repeated password when the player creates the account.</summary>
        public event Action<string, string, string> RegisterRequested;

        /// <summary>Raised by "Back".</summary>
        public event Action BackRequested;

        /// <summary>The panel of the screen.</summary>
        public VisualElement Root { get; }

        /// <summary>Shows the state.</summary>
        /// <param name="state">State of the account screens.</param>
        /// <param name="entered">True when the screen just became the visible one.</param>
        public void Render(AccountFlowState state, bool entered)
        {
            if (entered)
            {
                ClearSecrets();
                m_Username.Input.Focus();
            }
            AccountWidgets.SetMessage(m_Username.Error, state.Errors.Username);
            AccountWidgets.SetMessage(m_Password.Error, state.Errors.Password);
            AccountWidgets.SetMessage(m_Repeat.Error, state.Errors.Repeat);
            AccountWidgets.SetStatus(m_Status, state.Notice);

            bool usable = !state.Busy;
            m_Username.Input.SetEnabled(usable);
            m_Password.Input.SetEnabled(usable);
            m_Repeat.Input.SetEnabled(usable);
            m_CreateButton.SetEnabled(usable);
            m_BackButton.SetEnabled(usable);
        }

        /// <summary>Empties both password fields; called whenever the screen is left.</summary>
        public void ClearSecrets()
        {
            m_Password.Clear();
            m_Repeat.Clear();
        }

        private void Submit() => RegisterRequested?.Invoke(m_Username.Value, m_Password.Value, m_Repeat.Value);
    }
}
