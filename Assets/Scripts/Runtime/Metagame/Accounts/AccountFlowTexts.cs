using Riftstorm.Core.Accounts;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>How a message on the start screen is coloured.</summary>
    public enum NoticeKind
    {
        /// <summary>Neutral information.</summary>
        Info = 0,
        /// <summary>Something worked.</summary>
        Success,
        /// <summary>Something failed.</summary>
        Error,
    }

    /// <summary>One line for the status label of a screen.</summary>
    public readonly struct FlowNotice
    {
        /// <summary>Creates a notice.</summary>
        public FlowNotice(string text, NoticeKind kind)
        {
            Text = text ?? string.Empty;
            Kind = kind;
        }

        /// <summary>No message.</summary>
        public static FlowNotice None => new(string.Empty, NoticeKind.Info);

        /// <summary>The sentence; empty for no message.</summary>
        public string Text { get; }

        /// <summary>Colour of the sentence.</summary>
        public NoticeKind Kind { get; }

        /// <summary>True when there is nothing to show.</summary>
        public bool IsEmpty => string.IsNullOrEmpty(Text);

        /// <summary>Neutral notice.</summary>
        public static FlowNotice Info(string text) => new(text, NoticeKind.Info);

        /// <summary>Notice of a success.</summary>
        public static FlowNotice Success(string text) => new(text, NoticeKind.Success);

        /// <summary>Notice of a failure.</summary>
        public static FlowNotice Error(string text) => new(text, NoticeKind.Error);
    }

    /// <summary>Sentences of the login, character list and character creation screens.</summary>
    public static class AccountFlowTexts
    {
        /// <summary>Shown while a request to the account service runs.</summary>
        public const string PleaseWait = "Please wait...";

        /// <summary>Shown when a request got no answer.</summary>
        public const string ServiceUnavailable = "Account service unavailable. Try again.";

        /// <summary>Status line when the account service does not answer.</summary>
        public const string ServiceUnavailableStatus = "Account service unavailable";

        /// <summary>Shown when the answer of the account service cannot be read.</summary>
        public const string UnreadableAnswer = "The account service sent an answer that cannot be read. Try again.";

        /// <summary>Shown when the login token is no longer accepted.</summary>
        public static readonly string LoginExpired = AccountJoinMessages.For(AccountJoinRefusal.LoginExpired);

        /// <summary>Shown after "Log out".</summary>
        public const string LoggedOut = "Logged out.";

        /// <summary>Hint on the creation screen of an account without characters.</summary>
        public const string FirstCharacterHint = "You have no characters yet. Create your first one.";

        /// <summary>Shown when "Enter world" or "Delete" is pressed without a selected character.</summary>
        public const string SelectCharacter = "Select a character first.";

        /// <summary>Fallback for a refusal without a sentence.</summary>
        public const string Refused = "The account service refused the request.";

        /// <summary>Prefix of the message when the account exists but the login right after it failed.</summary>
        public const string AccountCreated = "Account created.";

        /// <summary>Status line of a reachable account service.</summary>
        /// <param name="online">Account characters online on all game servers.</param>
        public static string PlayersOnline(int online)
        {
            return online == 1 ? "1 player online" : $"{online} players online";
        }

        /// <summary>Shown while the client connects to the game server.</summary>
        public static string Connecting(string address, ushort port) => $"Connecting to {address}:{port}...";

        /// <summary>Shown on the list after a character was created.</summary>
        public static string CharacterCreated(string name) => $"{name} is ready.";

        /// <summary>Shown on the list after a character was deleted.</summary>
        public static string CharacterDeleted(string name) => $"{name} was deleted.";
    }
}
