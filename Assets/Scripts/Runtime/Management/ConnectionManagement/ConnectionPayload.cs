using System.Text;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Data a client sends with its connection request: the version of its build and
    /// the player's display name. The server reads it during connection approval.
    /// </summary>
    public static class ConnectionPayload
    {
        /// <summary>Largest payload the server accepts, in bytes.</summary>
        public const int MaxBytes = 256;

        private const char Separator = '\n';

        private static readonly UTF8Encoding s_StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        /// <summary>Builds the payload for a connection request.</summary>
        public static byte[] Encode(string version, string playerName)
        {
            return s_StrictUtf8.GetBytes(version + Separator + playerName);
        }

        /// <summary>
        /// Reads a payload written by <see cref="Encode"/>. Returns <c>false</c> for a
        /// missing, oversized or malformed payload, e.g. from a client that predates
        /// the version handshake.
        /// </summary>
        public static bool TryDecode(byte[] payload, out string version, out string playerName)
        {
            version = null;
            playerName = null;
            if (payload == null || payload.Length == 0 || payload.Length > MaxBytes)
            {
                return false;
            }

            string text;
            try
            {
                text = s_StrictUtf8.GetString(payload);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }

            int separator = text.IndexOf(Separator);
            if (separator <= 0)
            {
                return false;
            }
            version = text[..separator];
            playerName = text[(separator + 1)..];
            return true;
        }
    }
}
