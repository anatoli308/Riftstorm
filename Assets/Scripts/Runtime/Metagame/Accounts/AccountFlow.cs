using System;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;
using Tolik.Riftstorm.Runtime.ConnectionManagement;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// Flow of the account screens: login, account creation, logout and entering the world;
    /// <see cref="Characters"/> does the character list. It owns the <see cref="LoginSession"/>
    /// (inside <see cref="State"/>), talks to the account service and decides which screen is
    /// shown; the views only render the state and forward clicks. It outlives the Metagame
    /// scene, so a player who leaves the game is still logged in. No method throws for a failed
    /// request, and an answer that arrives after the screen moved on is ignored.
    /// </summary>
    public sealed class AccountFlow
    {
        private readonly AccountServiceClient m_Service;
        private readonly Func<double> m_Clock;
        private readonly EnterWorldAction m_EnterWorld;
        private readonly string m_ClientVersion;
        private readonly RequestGuard m_StatusGuard = new();

        /// <summary>Creates the flow on the login screen.</summary>
        /// <param name="service">Client of the account service.</param>
        /// <param name="memory">Remembered account name and characters.</param>
        /// <param name="clock">Seconds of a clock that never runs backwards.</param>
        /// <param name="enterWorld">Connects to the game server.</param>
        /// <param name="guestsAllowed">The guest rule of the account settings.</param>
        /// <param name="clientVersion">Version of this build.</param>
        public AccountFlow(AccountServiceClient service, AccountMemory memory, Func<double> clock,
            EnterWorldAction enterWorld, bool guestsAllowed, string clientVersion)
        {
            m_Service = service ?? throw new ArgumentNullException(nameof(service));
            m_Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_EnterWorld = enterWorld ?? throw new ArgumentNullException(nameof(enterWorld));
            m_ClientVersion = clientVersion ?? string.Empty;
            State = new AccountFlowState(memory, guestsAllowed);
            Characters = new CharacterActions(State, service);
        }

        /// <summary>What the screens show.</summary>
        public AccountFlowState State { get; }

        /// <summary>The actions of the character list and the character creation.</summary>
        public CharacterActions Characters { get; }

        // ---- Screen appears ----

        /// <summary>
        /// Called when the start screen appears (first start, after leaving the game, after a
        /// failed connection): a valid login returns to the refreshed character list, everything
        /// else to the login screen. A message that is waiting stays visible.
        /// </summary>
        public async Task ResumeAsync()
        {
            // Busy means a request or the game session was cut off: its "please wait" line is out of date.
            FlowNotice waiting = State.Busy ? FlowNotice.None : State.Notice;
            State.InvalidateCalls();
            State.Entering = false;
            State.Busy = false;
            State.ConfirmingDelete = false;
            State.Errors.Clear();
            if (State.Screen == AccountScreen.Guest)
            {
                State.Notify();
                return;
            }
            if (!State.Session.IsLoggedIn)
            {
                State.Screen = AccountScreen.Login;
                State.Show(waiting);
                return;
            }
            if (State.Session.IsExpired(m_Clock()))
            {
                State.EndSession(AccountFlowTexts.LoginExpired);
                return;
            }
            State.Screen = AccountScreen.Characters;
            await Characters.LoadAsync(waiting, State.Roster.SelectedId);
        }

        /// <summary>Asks the account service how many players are online and updates the service status line.</summary>
        public async Task RefreshStatusAsync()
        {
            int ticket = m_StatusGuard.Begin();
            AccountResult<StatusResponse> result = await AccountCalls.SendAsync(() => m_Service.StatusAsync());
            if (!m_StatusGuard.IsCurrent(ticket))
            {
                return;
            }
            State.ServiceStatus = AccountFlowRules.ServiceStatus(result);
            State.Notify();
        }

        // ---- Login and account ----

        /// <summary>Shows the login screen (from the account creation or the guest form).</summary>
        public void ShowLogin() => State.Go(AccountScreen.Login, !State.Session.IsLoggedIn);

        /// <summary>Shows the account creation.</summary>
        public void ShowRegister() => State.Go(AccountScreen.Register, !State.Session.IsLoggedIn);

        /// <summary>Shows the guest form when the server allows guests.</summary>
        public void ShowGuest() => State.Go(AccountScreen.Guest, State.GuestsAllowed && !State.Session.IsLoggedIn);

        /// <summary>Logs in and shows the character list, or the creation for an account without characters.</summary>
        /// <param name="username">Text of the account name field.</param>
        /// <param name="password">Text of the password field.</param>
        public async Task LoginAsync(string username, string password)
        {
            if (State.Busy || State.Session.IsLoggedIn)
            {
                return;
            }
            string name = AccountInputRules.NormalizeUsername(username);
            AccountFormErrors errors = State.Errors;
            errors.Clear();
            errors.Username = AccountInputRules.LoginUsernameProblem(name);
            errors.Password = AccountInputRules.LoginPasswordProblem(password);
            if (errors.Any)
            {
                State.Show(FlowNotice.None);
                return;
            }
            await SignInAsync(name, password);
        }

        /// <summary>Creates an account and logs in with it.</summary>
        /// <param name="username">Text of the account name field.</param>
        /// <param name="password">Text of the password field.</param>
        /// <param name="repeat">Text of the repeated password.</param>
        public async Task RegisterAsync(string username, string password, string repeat)
        {
            if (State.Busy || State.Session.IsLoggedIn)
            {
                return;
            }
            string name = AccountInputRules.NormalizeUsername(username);
            AccountFormErrors errors = State.Errors;
            errors.Clear();
            errors.Username = AccountInputRules.UsernameProblem(name);
            errors.Password = AccountInputRules.PasswordProblem(password);
            errors.Repeat = AccountInputRules.RepeatProblem(password, repeat);
            if (errors.Any)
            {
                State.Show(FlowNotice.None);
                return;
            }
            int ticket = State.BeginCall();
            AccountResult<RegisterResponse> result = await AccountCalls.SendAsync(() => m_Service.RegisterAsync(name, password));
            if (!State.EndCall(ticket))
            {
                return;
            }
            if (!result.IsOk)
            {
                State.Fail(result);
                return;
            }
            await SignInAsync(name, password);
        }

        /// <summary>Forgets the login, ends it at the account service and returns to the login screen.</summary>
        public async Task LogoutAsync()
        {
            if (State.Busy || !State.Session.IsLoggedIn)
            {
                return;
            }
            string token = State.Session.Token;
            State.ForgetLogin();
            int ticket = State.BeginCall();
            await AccountCalls.SendPlainAsync(() => m_Service.LogoutAsync(token));
            if (!State.EndCall(ticket))
            {
                return;
            }
            State.Screen = AccountScreen.Login;
            State.Show(FlowNotice.Info(AccountFlowTexts.LoggedOut));
        }

        private async Task SignInAsync(string name, string password)
        {
            bool afterRegistration = State.Screen == AccountScreen.Register;
            int ticket = State.BeginCall();
            AccountResult<LoginResponse> result = await AccountCalls.SendAsync(() => m_Service.LoginAsync(name, password));
            if (!State.EndCall(ticket))
            {
                return;
            }
            if (result.IsOk && string.IsNullOrEmpty(result.Value.Token))
            {
                result = AccountResult<LoginResponse>.From(
                    AccountResult.Failed(AccountResultStatus.Malformed, result.HttpStatus, null, AccountResult.MalformedMessage));
            }
            if (!result.IsOk)
            {
                ShowFailedSignIn(result, name, afterRegistration);
                return;
            }
            State.Session.Start(result.Value, m_Clock());
            State.RememberedUsername = State.Session.Username;
            State.Screen = AccountScreen.Characters;
            await Characters.LoadAsync(FlowNotice.None, 0);
        }

        /// <summary>A login that fails right after the account was created leads to the login screen: the account exists.</summary>
        private void ShowFailedSignIn(AccountResult failure, string name, bool afterRegistration)
        {
            if (!afterRegistration)
            {
                State.Fail(failure);
                return;
            }
            State.RememberedUsername = name;
            State.Screen = AccountScreen.Login;
            State.Show(FlowNotice.Error(AccountFlowTexts.AccountCreated + " " + AccountFlowRules.MessageFor(failure)));
        }

        // ---- World ----

        /// <summary>Connects to the game server with the selected character.</summary>
        /// <param name="addressText">Text of the server address field.</param>
        /// <param name="portText">Text of the server port field.</param>
        public void EnterWorld(string addressText, string portText)
        {
            if (State.Busy || State.Screen != AccountScreen.Characters || !State.Session.IsLoggedIn)
            {
                return;
            }
            AccountCharacter character = State.Roster.Selected;
            if (character == null)
            {
                State.Show(FlowNotice.Error(AccountFlowTexts.SelectCharacter));
                return;
            }
            string problem = AccountInputRules.ServerProblem(addressText, portText, out string address, out ushort port);
            if (problem != null)
            {
                State.Show(FlowNotice.Error(problem));
                return;
            }
            if (State.Session.IsExpired(m_Clock()))
            {
                State.EndSession(AccountFlowTexts.LoginExpired);
                return;
            }
            State.InvalidateCalls();
            State.Entering = true;
            State.Busy = true;
            State.ConfirmingDelete = false;
            State.Show(FlowNotice.Info(AccountFlowTexts.Connecting(address, port)));
            m_EnterWorld(address, port, State.Session.Token, character.Id);
        }

        /// <summary>
        /// Takes a connection event of an attempt started by <see cref="EnterWorld"/>, or of the
        /// game session that followed: an end returns to the character list with its message, an
        /// expired login to the login screen.
        /// </summary>
        /// <param name="status">Status of the connection event.</param>
        /// <param name="detail">Detail of the connection event; may be <c>null</c>.</param>
        public void ConnectionChanged(ConnectStatus status, string detail)
        {
            if (!State.Entering)
            {
                return;
            }
            switch (AccountFlowRules.ForConnection(status, detail, m_ClientVersion, out FlowNotice notice))
            {
                case ConnectionStep.Progress:
                case ConnectionStep.Entered:
                    State.Show(notice);
                    break;
                case ConnectionStep.BackToCharacters:
                    State.Entering = false;
                    State.Busy = false;
                    State.Screen = AccountScreen.Characters;
                    State.Show(notice);
                    break;
                case ConnectionStep.BackToLogin:
                    State.EndSession(notice.Text);
                    break;
            }
        }
    }
}
