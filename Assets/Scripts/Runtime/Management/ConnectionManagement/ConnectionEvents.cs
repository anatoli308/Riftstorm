namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Reasons / outcomes of a connection transition.
    /// </summary>
    public enum ConnectStatus
    {
        Undefined,
        Success,
        ServerFull,
        LoggedInAgain,
        UserRequestedDisconnect,
        GenericDisconnect,
        ServerEndedSession,
        StartServerFailed,
        StartClientFailed,
        Reconnecting,
        VersionMismatch,
        /// <summary>The server refused the character (invalid choice or name in use); the detail is the message.</summary>
        CharacterRejected,
        /// <summary>The server refused the account login, or it requires an account and got a guest; the detail is the message.</summary>
        AccountRejected,
    }

    /// <summary>
    /// Broadcast on the ConnectionManager.EventManager whenever a connection state transitions
    /// to a notable outcome (server up, client connected, disconnected, ...).
    /// </summary>
    public class ConnectionEvent : AppEvent
    {
        public ConnectStatus status;

        /// <summary>Extra information for the status: the server version on a version mismatch, the message for a refused character or account login.</summary>
        public string detail;

        public ConnectionEvent(ConnectStatus status, string detail = null)
        {
            this.status = status;
            this.detail = detail;
        }
    }
}
