using System;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Reasons the server gives when it refuses a connection request. They travel to
    /// the client as the NetworkManager disconnect reason.
    /// </summary>
    public static class ConnectionRejection
    {
        /// <summary>The server has no free player slot.</summary>
        public const string ServerFull = "ServerFull";

        /// <summary>The connection request carried no readable payload.</summary>
        public const string InvalidRequest = "InvalidRequest";

        private const string VersionMismatchPrefix = "VersionMismatch:";

        /// <summary>Reason for a client whose build version differs from the server's.</summary>
        public static string VersionMismatch(string serverVersion)
        {
            return VersionMismatchPrefix + serverVersion;
        }

        /// <summary>
        /// Maps a disconnect reason received while connecting to the status shown to
        /// the player. <paramref name="detail"/> is the server version for a version
        /// mismatch, otherwise <c>null</c>.
        /// </summary>
        public static ConnectStatus ToStatus(string reason, out string detail)
        {
            detail = null;
            if (string.IsNullOrEmpty(reason))
            {
                return ConnectStatus.StartClientFailed;
            }
            if (reason.StartsWith(VersionMismatchPrefix, StringComparison.Ordinal))
            {
                detail = reason[VersionMismatchPrefix.Length..];
                return ConnectStatus.VersionMismatch;
            }
            // A client too old to send a version is outdated as well.
            if (reason == InvalidRequest)
            {
                return ConnectStatus.VersionMismatch;
            }
            return reason == ServerFull ? ConnectStatus.ServerFull : ConnectStatus.StartClientFailed;
        }
    }
}
