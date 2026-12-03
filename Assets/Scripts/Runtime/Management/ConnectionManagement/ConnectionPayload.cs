using System.Globalization;
using System.Text;
using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Data a client sends with its connection request: the version of its build and how it
    /// wants to enter the game. The server reads it during connection approval.
    /// <para>
    /// Format: UTF-8 text, fields separated by a line feed, at most <see cref="MaxBytes"/> bytes.
    /// Guest: <c>version, "char2", name, gender, head</c>. Account character:
    /// <c>version, "acct1", token, character id</c>. A payload of another layout (such as the
    /// older <c>char1</c> with a class id) is refused as malformed.
    /// </para>
    /// </summary>
    public static class ConnectionPayload
    {
        /// <summary>Largest payload the server accepts, in bytes.</summary>
        public const int MaxBytes = 256;

        /// <summary>Marks the layout of a guest: name, gender, head.</summary>
        public const string CharacterFormat = "char2";

        /// <summary>Marks the layout of an account login: token, character id.</summary>
        public const string AccountFormat = "acct1";

        /// <summary>Longest login token the server reads; the account service issues 43 characters.</summary>
        public const int MaxTokenLength = 128;

        private const char Separator = '\n';
        private const int CharacterFieldCount = 5;
        private const int AccountFieldCount = 4;
        private const int MaxFieldValue = byte.MaxValue;
        private const char FirstTokenCharacter = '!';
        private const char LastTokenCharacter = '~';

        private static readonly UTF8Encoding s_StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        /// <summary>Builds the payload of a guest.</summary>
        /// <param name="version">Version of the client build.</param>
        /// <param name="character">Character the player chose.</param>
        public static byte[] Encode(string version, in CharacterChoice character)
        {
            StringBuilder text = new();
            text.Append(version).Append(Separator)
                .Append(CharacterFormat).Append(Separator)
                .Append(character.Name).Append(Separator)
                .Append(character.Gender.ToString(CultureInfo.InvariantCulture)).Append(Separator)
                .Append(character.Head.ToString(CultureInfo.InvariantCulture));
            return s_StrictUtf8.GetBytes(text.ToString());
        }

        /// <summary>Builds the payload of an account login.</summary>
        /// <param name="version">Version of the client build.</param>
        /// <param name="token">Login token of the account service.</param>
        /// <param name="characterId">Id of the character the player chose.</param>
        public static byte[] EncodeAccount(string version, string token, long characterId)
        {
            StringBuilder text = new();
            text.Append(version).Append(Separator)
                .Append(AccountFormat).Append(Separator)
                .Append(token).Append(Separator)
                .Append(characterId.ToString(CultureInfo.InvariantCulture));
            return s_StrictUtf8.GetBytes(text.ToString());
        }

        /// <summary>Builds the payload of <paramref name="login"/>, guest or account.</summary>
        /// <param name="version">Version of the client build.</param>
        /// <param name="login">How the client wants to enter the game.</param>
        public static byte[] Encode(string version, in ConnectionLogin login)
        {
            return login.IsAccount
                ? EncodeAccount(version, login.Token, login.CharacterId)
                : Encode(version, login.Character);
        }

        /// <summary>
        /// Reads a payload of either layout. Returns <c>false</c> for a missing, oversized or
        /// malformed payload. <paramref name="version"/> is set whenever the first field is
        /// readable, so an outdated client still learns which version the server runs. The login
        /// is only decoded here: the character of a guest is not validated and the token of an
        /// account login is not checked.
        /// </summary>
        /// <param name="payload">Bytes of the connection request.</param>
        /// <param name="version">Version of the client build, or <c>null</c>.</param>
        /// <param name="login">The decoded login on success.</param>
        public static bool TryDecodeLogin(byte[] payload, out string version, out ConnectionLogin login)
        {
            login = default;
            if (!TrySplit(payload, out string[] fields))
            {
                version = null;
                return false;
            }
            version = fields[0];
            switch (fields[1])
            {
                case CharacterFormat:
                    return TryReadCharacter(fields, out login);
                case AccountFormat:
                    return TryReadAccount(fields, out login);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Reads the payload of a guest written by <see cref="Encode(string, in CharacterChoice)"/>.
        /// Returns <c>false</c> for anything else, also for an account login;
        /// <paramref name="version"/> is set as in <see cref="TryDecodeLogin"/>.
        /// </summary>
        public static bool TryDecode(byte[] payload, out string version, out CharacterChoice character)
        {
            bool decoded = TryDecodeLogin(payload, out version, out ConnectionLogin login) && !login.IsAccount;
            character = decoded ? login.Character : default;
            return decoded;
        }

        /// <summary>Splits the payload into its fields; false unless a version and a format field exist.</summary>
        private static bool TrySplit(byte[] payload, out string[] fields)
        {
            fields = null;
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

            fields = text.Split(Separator);
            return fields.Length >= 2 && fields[0].Length > 0;
        }

        private static bool TryReadCharacter(string[] fields, out ConnectionLogin login)
        {
            login = default;
            if (fields.Length != CharacterFieldCount
                || !TryField(fields[3], out int gender)
                || !TryField(fields[4], out int head))
            {
                return false;
            }
            login = ConnectionLogin.Guest(new CharacterChoice(fields[2], gender, head));
            return true;
        }

        private static bool TryReadAccount(string[] fields, out ConnectionLogin login)
        {
            login = default;
            if (fields.Length != AccountFieldCount
                || !IsToken(fields[2])
                || !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out long characterId)
                || characterId < 1)
            {
                return false;
            }
            login = ConnectionLogin.Account(fields[2], characterId);
            return true;
        }

        /// <summary>True for 1..<see cref="MaxTokenLength"/> visible ASCII characters.</summary>
        private static bool IsToken(string text)
        {
            if (text.Length == 0 || text.Length > MaxTokenLength)
            {
                return false;
            }
            for (int index = 0; index < text.Length; index++)
            {
                if (text[index] < FirstTokenCharacter || text[index] > LastTokenCharacter)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TryField(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= MaxFieldValue;
        }
    }
}
