using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>
    /// Decides whether the server runs development commands of a client (give items, set level,
    /// add experience ...): only in the editor or a development build.
    /// </summary>
    public static class DevCommandGate
    {
        /// <summary>Message a client gets when the server refuses a development command.</summary>
        public const string RefusedMessage = "Development commands are disabled on this server.";

        /// <summary>True when this process may execute development commands.</summary>
        public static bool IsAllowed => Application.isEditor || Debug.isDebugBuild;
    }
}
