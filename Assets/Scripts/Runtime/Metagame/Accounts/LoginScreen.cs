using System;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The login screen: account name, password, "Log in", "Create account", the guest button
    /// when the server allows guests, and the line about the account service. Pure view: it
    /// raises what the player asks for and renders the <see cref="AccountFlowState"/>.
    /// </summary>
    public sealed class LoginScreen
    {
        /// <summary>Element name of the panel.</summary>
        public const string PanelName = "login-panel";

        /// <summary>Element name of the account name field.</summary>
        public const string UsernameFieldName = "login-username-field";

        /// <summary>Element name of the password field.</summary>
        public const string PasswordFieldName = "login-password-field";

        /// <summary>Element name of the "Log in" button.</summary>
        public const string LoginButtonName = "login-button";

        /// <summary>Element name of the "Create account" button.</summary>
        public const string RegisterButtonName = "login-register-button";

        /// <summary>Element name of the "Play as guest" button.</summary>
        public const string GuestButtonName = "login-guest-button";

        /// <summary>Element name of the "Settings" button.</summary>
        public const string SettingsButtonName = "login-settings-button";

        /// <summary>Element name of the line about the account service.</summary>
        public const string ServiceStatusName = "login-service-status";

        /// <summary>Element name of the version line.</summary>
        public const string VersionName = "login-version";

        /// <summary>Element name of the status line.</summary>
        public const string StatusName = "login-status";

        private readonly FormField m_Username;
        private readonly FormField m_Password;
        private readonly Button m_LoginButton;
        private readonly Button m_RegisterButton;
        private readonly Button m_GuestButton;
        private readonly Button m_SettingsButton;
        private readonly Label m_ServiceStatus;
        private readonly Label m_Status;

        /// <summary>Builds the screen.</summary>
        /// <param name="clientVersion">Version of this build for the version line.</param>
        public LoginScreen(string clientVersion)
        {
            Root = AccountWidgets.Panel(PanelName, "RIFTSTORM", "Log in to your account");
            m_Username = AccountWidgets.Field(Root, "Account name", UsernameFieldName, AccountInputRules.MaxUsernameLength);
            m_Password = AccountWidgets.Field(Root, "Password", PasswordFieldName, AccountInputRules.MaxPasswordLength, true);
            AccountWidgets.OnEnter(m_Password.Input, Submit);

            m_LoginButton = AccountWidgets.Primary(LoginButtonName, "LOG IN", Submit);
            m_RegisterButton = AccountWidgets.Secondary(RegisterButtonName, "CREATE ACCOUNT", () => RegisterRequested?.Invoke());
            m_GuestButton = AccountWidgets.Secondary(GuestButtonName, "PLAY AS GUEST", () => GuestRequested?.Invoke());
            m_SettingsButton = AccountWidgets.Secondary(SettingsButtonName, "SETTINGS", () => SettingsRequested?.Invoke());
            m_ServiceStatus = AccountWidgets.Line(ServiceStatusName, "service-status");
            Label version = AccountWidgets.Line(VersionName, "service-status");
            version.text = $"Version {clientVersion}";
            m_Status = AccountWidgets.Status(StatusName);

            Root.Add(m_LoginButton);
            Root.Add(m_RegisterButton);
            Root.Add(m_GuestButton);
            Root.Add(m_SettingsButton);
            Root.Add(m_Status);
            Root.Add(m_ServiceStatus);
            Root.Add(version);
        }

        /// <summary>Raised with account name and password when the player logs in.</summary>
        public event Action<string, string> LoginRequested;

        /// <summary>Raised by "Create account".</summary>
        public event Action RegisterRequested;

        /// <summary>Raised by "Play as guest".</summary>
        public event Action GuestRequested;

        /// <summary>Raised by "Settings".</summary>
        public event Action SettingsRequested;

        /// <summary>The panel of the screen.</summary>
        public VisualElement Root { get; }

        /// <summary>Shows the state.</summary>
        /// <param name="state">State of the account screens.</param>
        /// <param name="entered">True when the screen just became the visible one.</param>
        public void Render(AccountFlowState state, bool entered)
        {
            if (entered)
            {
                Enter(state.RememberedUsername);
            }
            AccountWidgets.SetMessage(m_Username.Error, state.Errors.Username);
            AccountWidgets.SetMessage(m_Password.Error, state.Errors.Password);
            AccountWidgets.SetVisible(m_GuestButton, state.GuestsAllowed);
            m_ServiceStatus.text = state.ServiceStatus ?? string.Empty;
            AccountWidgets.SetStatus(m_Status, state.Notice);

            bool usable = !state.Busy;
            m_Username.Input.SetEnabled(usable);
            m_Password.Input.SetEnabled(usable);
            m_LoginButton.SetEnabled(usable);
            m_RegisterButton.SetEnabled(usable);
            m_GuestButton.SetEnabled(usable);
            m_SettingsButton.SetEnabled(usable);
        }

        /// <summary>Empties the password field; called whenever the screen is left.</summary>
        public void ClearSecrets() => m_Password.Clear();

        private void Enter(string rememberedUsername)
        {
            m_Password.Clear();
            if (m_Username.Value.Length == 0)
            {
                m_Username.Input.SetValueWithoutNotify(rememberedUsername ?? string.Empty);
            }
            if (m_Username.Value.Length == 0)
            {
                m_Username.Input.Focus();
            }
            else
            {
                m_Password.Input.Focus();
            }
        }

        private void Submit() => LoginRequested?.Invoke(m_Username.Value, m_Password.Value);
    }
}
