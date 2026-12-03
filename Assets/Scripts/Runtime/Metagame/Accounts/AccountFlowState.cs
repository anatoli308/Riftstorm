using System;
using Riftstorm.Core.Accounts;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// What the account screens show: the screen, the busy flag, the messages, the login and the
    /// character list. <see cref="AccountFlow"/> and <see cref="CharacterActions"/> change it;
    /// the views render it after every <see cref="Changed"/>.
    /// </summary>
    public sealed class AccountFlowState
    {
        private readonly AccountMemory m_Memory;
        private readonly RequestGuard m_Guard = new();

        /// <summary>Creates the state of a client that is not logged in, on the login screen.</summary>
        /// <param name="memory">Remembered account name and characters.</param>
        /// <param name="guestsAllowed">The guest rule of the account settings.</param>
        public AccountFlowState(AccountMemory memory, bool guestsAllowed)
        {
            m_Memory = memory ?? throw new ArgumentNullException(nameof(memory));
            Roster = new CharacterRoster(memory);
            GuestsAllowed = guestsAllowed;
        }

        /// <summary>Raised after every change.</summary>
        public event Action Changed;

        /// <summary>The screen to show.</summary>
        public AccountScreen Screen { get; internal set; } = AccountScreen.Login;

        /// <summary>True while a request runs or the client connects: the buttons are disabled.</summary>
        public bool Busy { get; internal set; }

        /// <summary>Message of the status line.</summary>
        public FlowNotice Notice { get; private set; } = FlowNotice.None;

        /// <summary>Messages under the input fields.</summary>
        public AccountFormErrors Errors { get; } = new();

        /// <summary>Line about the account service: players online or unavailable; empty until asked.</summary>
        public string ServiceStatus { get; internal set; } = string.Empty;

        /// <summary>True when the login screen offers "Play as guest".</summary>
        public bool GuestsAllowed { get; }

        /// <summary>The login of this client.</summary>
        public LoginSession Session { get; } = new();

        /// <summary>The characters of the account and the selected one.</summary>
        public CharacterRoster Roster { get; }

        /// <summary>True while the list asks for the name that confirms the deletion.</summary>
        public bool ConfirmingDelete { get; internal set; }

        /// <summary>Account name of the last login, for the login field.</summary>
        public string RememberedUsername
        {
            get => m_Memory.LastUsername;
            internal set => m_Memory.LastUsername = value;
        }

        /// <summary>True from "Enter world" until the connection attempt or the game session ended.</summary>
        internal bool Entering { get; set; }

        /// <summary>Sets the status line and reports the change.</summary>
        internal void Show(FlowNotice notice)
        {
            Notice = notice;
            Notify();
        }

        /// <summary>Reports a change.</summary>
        internal void Notify() => Changed?.Invoke();

        /// <summary>Switches the screen unless a request runs or <paramref name="allowed"/> is false.</summary>
        internal void Go(AccountScreen screen, bool allowed)
        {
            if (Busy || !allowed)
            {
                return;
            }
            m_Guard.Invalidate();
            Screen = screen;
            ConfirmingDelete = false;
            Errors.Clear();
            Show(FlowNotice.None);
        }

        /// <summary>Marks the start of a request: busy, "Please wait...". Returns the number for <see cref="EndCall"/>.</summary>
        internal int BeginCall()
        {
            Busy = true;
            Show(FlowNotice.Info(AccountFlowTexts.PleaseWait));
            return m_Guard.Begin();
        }

        /// <summary>
        /// Marks the end of a request. False when the answer is stale: the screen moved on
        /// meanwhile and whoever moved it owns the state.
        /// </summary>
        internal bool EndCall(int ticket)
        {
            if (!m_Guard.IsCurrent(ticket))
            {
                return false;
            }
            Busy = false;
            return true;
        }

        /// <summary>Makes the answers of all running requests stale.</summary>
        internal void InvalidateCalls() => m_Guard.Invalidate();

        /// <summary>Shows why a request failed: under its field, in the status line, or on the login screen for an expired login.</summary>
        internal void Fail(AccountResult failure)
        {
            if (Session.IsLoggedIn && AccountFlowRules.EndsSession(failure))
            {
                EndSession(AccountFlowTexts.LoginExpired);
                return;
            }
            string message = AccountFlowRules.MessageFor(failure);
            switch (AccountFlowRules.FieldOf(failure))
            {
                case AccountField.Username:
                    Errors.Username = message;
                    break;
                case AccountField.Password:
                    Errors.Password = message;
                    break;
                case AccountField.CharacterName:
                    Errors.CharacterName = message;
                    break;
                default:
                    Show(FlowNotice.Error(message));
                    return;
            }
            Show(FlowNotice.None);
        }

        /// <summary>Forgets the login and shows the login screen with <paramref name="message"/>.</summary>
        internal void EndSession(string message)
        {
            m_Guard.Invalidate();
            ForgetLogin();
            Entering = false;
            Busy = false;
            Errors.Clear();
            Screen = AccountScreen.Login;
            Show(FlowNotice.Error(message));
        }

        /// <summary>Clears the token and the character list.</summary>
        internal void ForgetLogin()
        {
            Session.Clear();
            Roster.Clear();
            ConfirmingDelete = false;
        }

        /// <summary>Shows the list, or the creation with a hint for an account without characters.</summary>
        internal void ShowListOrCreation(FlowNotice notice)
        {
            Screen = AccountFlowRules.AfterCharacterList(Roster.Characters.Count);
            bool hint = Screen == AccountScreen.CreateCharacter && notice.Kind != NoticeKind.Error;
            Show(hint ? FlowNotice.Info(AccountFlowTexts.FirstCharacterHint) : notice);
        }
    }
}
