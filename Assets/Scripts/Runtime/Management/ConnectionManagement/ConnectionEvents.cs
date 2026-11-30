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
    }

    /// <summary>
    /// Broadcast on the ConnectionManager.EventManager whenever a connection state transitions
    /// to a notable outcome (server up, client connected, disconnected, ...).
    /// </summary>
    public class ConnectionEvent : AppEvent
    {
        public ConnectStatus status;

        /// <summary>Extra information for the status, e.g. the server version on a version mismatch.</summary>
        public string detail;

        public ConnectionEvent(ConnectStatus status, string detail = null)
        {
            this.status = status;
            this.detail = detail;
        }
    }
}
