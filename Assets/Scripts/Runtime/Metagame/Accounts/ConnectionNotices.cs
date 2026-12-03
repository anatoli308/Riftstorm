using Tolik.Riftstorm.Runtime.ConnectionManagement;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>What the start screen tells the player about a connection status.</summary>
    public readonly struct ConnectionNotice
    {
        /// <summary>Creates the notice.</summary>
        public ConnectionNotice(FlowNotice notice, bool ended)
        {
            Notice = notice;
            Ended = ended;
        }

        /// <summary>The sentence and its colour.</summary>
        public FlowNotice Notice { get; }

        /// <summary>True when the attempt or the session is over and the form can be used again.</summary>
        public bool Ended { get; }
    }

    /// <summary>The sentences for the outcomes of a connection, shared by the guest form and the account screens.</summary>
    public static class ConnectionNotices
    {
        /// <summary>Fallback when the server refused a character without a sentence.</summary>
        public const string CharacterRefused = "The server refused this character.";

        /// <summary>Fallback when the server refused a login without a sentence.</summary>
        public const string LoginRefused = "The server refused this login.";

        /// <summary>Shown when the game server does not answer.</summary>
        public const string Unreachable = "Could not reach the server. Check address and port.";

        /// <summary>The notice for <paramref name="status"/>; false for a status the start screen does not show.</summary>
        /// <param name="status">Status of the connection event.</param>
        /// <param name="detail">Detail of the connection event; may be <c>null</c>.</param>
        /// <param name="clientVersion">Version of this build, for the version mismatch sentence.</param>
        /// <param name="notice">What to show.</param>
        public static bool TryFor(ConnectStatus status, string detail, string clientVersion, out ConnectionNotice notice)
        {
            switch (status)
            {
                case ConnectStatus.Success:
                    notice = new ConnectionNotice(FlowNotice.Success("Connected. Loading game..."), false);
                    return true;
                case ConnectStatus.Reconnecting:
                    notice = new ConnectionNotice(FlowNotice.Info("Reconnecting..."), false);
                    return true;
                case ConnectStatus.UserRequestedDisconnect:
                    notice = new ConnectionNotice(FlowNotice.Info("Disconnected."), true);
                    return true;
                case ConnectStatus.StartClientFailed:
                    notice = Failure(Unreachable);
                    return true;
                case ConnectStatus.ServerFull:
                    notice = Failure("Server is full.");
                    return true;
                case ConnectStatus.VersionMismatch:
                    string serverVersion = string.IsNullOrEmpty(detail) ? "newer" : detail;
                    notice = Failure($"Version mismatch: client {clientVersion}, server {serverVersion}. Reload the page to update.");
                    return true;
                case ConnectStatus.CharacterRejected:
                    notice = Failure(string.IsNullOrEmpty(detail) ? CharacterRefused : detail);
                    return true;
                case ConnectStatus.AccountRejected:
                    notice = Failure(string.IsNullOrEmpty(detail) ? LoginRefused : detail);
                    return true;
                case ConnectStatus.LoggedInAgain:
                    notice = Failure("Disconnected: logged in from another client.");
                    return true;
                case ConnectStatus.ServerEndedSession:
                    notice = Failure("Server ended the session.");
                    return true;
                case ConnectStatus.GenericDisconnect:
                    notice = Failure("Disconnected from server.");
                    return true;
                default:
                    notice = default;
                    return false;
            }
        }

        private static ConnectionNotice Failure(string text) => new(FlowNotice.Error(text), true);
    }
}
