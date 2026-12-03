using System;
using System.Globalization;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// What the login screens remember between runs: the last account name and, per account, the
    /// character that was selected last. Never a password or a token.
    /// </summary>
    public sealed class AccountMemory
    {
        /// <summary>Key of the last account name.</summary>
        public const string UsernameKey = "Riftstorm.Account.Name";

        /// <summary>Start of the key of an account's last character; the lower-case account name follows.</summary>
        public const string CharacterKeyPrefix = "Riftstorm.Account.Character.";

        private readonly Func<string, string> m_Read;
        private readonly Action<string, string> m_Write;

        /// <summary>Creates the memory over a text store.</summary>
        /// <param name="read">Returns the text of a key; <c>null</c> or empty when there is none.</param>
        /// <param name="write">Stores the text of a key.</param>
        public AccountMemory(Func<string, string> read, Action<string, string> write)
        {
            m_Read = read ?? throw new ArgumentNullException(nameof(read));
            m_Write = write ?? throw new ArgumentNullException(nameof(write));
        }

        /// <summary>Memory in the local PlayerPrefs (works in the browser as well).</summary>
        public static AccountMemory InPlayerPrefs()
        {
            return new AccountMemory(
                key => PlayerPrefs.GetString(key, string.Empty),
                (key, value) =>
                {
                    PlayerPrefs.SetString(key, value);
                    PlayerPrefs.Save();
                });
        }

        /// <summary>Key of the last character of <paramref name="username"/>; account names differ only by more than letter case.</summary>
        public static string CharacterKey(string username)
        {
            return CharacterKeyPrefix + (username ?? string.Empty).Trim().ToLowerInvariant();
        }

        /// <summary>The account name of the last login; empty when there was none.</summary>
        public string LastUsername
        {
            get => m_Read(UsernameKey) ?? string.Empty;
            set => m_Write(UsernameKey, value ?? string.Empty);
        }

        /// <summary>Id of the character <paramref name="username"/> selected last; 0 when unknown.</summary>
        public long LastCharacterId(string username)
        {
            string text = m_Read(CharacterKey(username));
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0 ? id : 0;
        }

        /// <summary>Remembers the selected character of <paramref name="username"/>; 0 forgets it.</summary>
        public void RememberCharacter(string username, long characterId)
        {
            if (string.IsNullOrEmpty(username))
            {
                return;
            }
            string text = characterId > 0 ? characterId.ToString(CultureInfo.InvariantCulture) : string.Empty;
            m_Write(CharacterKey(username), text);
        }
    }
}
