using System.Globalization;
using System.Text;
using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Data a client sends with its connection request: the version of its build and the
    /// character it wants to play. The server reads it during connection approval.
    /// <para>
    /// Format: UTF-8 text, six fields separated by a line feed:
    /// <c>version, "char1", name, gender, class id, head</c>; at most <see cref="MaxBytes"/> bytes.
    /// </para>
    /// </summary>
    public static class ConnectionPayload
    {
        /// <summary>Largest payload the server accepts, in bytes.</summary>
        public const int MaxBytes = 256;

        /// <summary>Marks the layout of the fields after the version.</summary>
        public const string CharacterFormat = "char1";

        private const char Separator = '\n';
        private const int FieldCount = 6;
        private const int MaxFieldValue = byte.MaxValue;

        private static readonly UTF8Encoding s_StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        /// <summary>Builds the payload for a connection request.</summary>
        /// <param name="version">Version of the client build.</param>
        /// <param name="character">Character the player chose.</param>
        public static byte[] Encode(string version, in CharacterChoice character)
        {
            StringBuilder text = new();
            text.Append(version).Append(Separator)
                .Append(CharacterFormat).Append(Separator)
                .Append(character.Name).Append(Separator)
                .Append(character.Gender.ToString(CultureInfo.InvariantCulture)).Append(Separator)
                .Append(character.ClassId.ToString(CultureInfo.InvariantCulture)).Append(Separator)
                .Append(character.Head.ToString(CultureInfo.InvariantCulture));
            return s_StrictUtf8.GetBytes(text.ToString());
        }

        /// <summary>
        /// Reads a payload written by <see cref="Encode"/>. Returns <c>false</c> for a missing,
        /// oversized or malformed payload. <paramref name="version"/> is set whenever the first
        /// field is readable, so an outdated client still learns which version the server runs.
        /// The character is only decoded here, not validated.
        /// </summary>
        public static bool TryDecode(byte[] payload, out string version, out CharacterChoice character)
        {
            version = null;
            character = default;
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

            string[] fields = text.Split(Separator);
            if (fields.Length < 2 || fields[0].Length == 0)
            {
                return false;
            }
            version = fields[0];
            if (fields.Length != FieldCount || fields[1] != CharacterFormat
                || !TryField(fields[3], out int gender)
                || !TryField(fields[4], out int classId)
                || !TryField(fields[5], out int head))
            {
                return false;
            }
            character = new CharacterChoice(fields[2], gender, classId, head);
            return true;
        }

        private static bool TryField(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxFieldValue;
        }
    }
}
