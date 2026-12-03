using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// How a client wants to enter the game: as a guest with the character of the creation form,
    /// or with a character of its account, proven by the login token of the account service.
    /// </summary>
    public readonly struct ConnectionLogin
    {
        private ConnectionLogin(bool isAccount, in CharacterChoice character, string token, long characterId)
        {
            IsAccount = isAccount;
            Character = character;
            Token = token;
            CharacterId = characterId;
        }

        /// <summary>True for an account login; false for a guest.</summary>
        public bool IsAccount { get; }

        /// <summary>Guest: the character the player made up. Unused for an account login.</summary>
        public CharacterChoice Character { get; }

        /// <summary>Account login: the login token; <c>null</c> for a guest. Never log it.</summary>
        public string Token { get; }

        /// <summary>Account login: id of the character at the account service; 0 for a guest.</summary>
        public long CharacterId { get; }

        /// <summary>Login of a guest.</summary>
        /// <param name="character">Character from the creation form.</param>
        public static ConnectionLogin Guest(in CharacterChoice character)
        {
            return new ConnectionLogin(false, character, null, 0L);
        }

        /// <summary>Login with an account character.</summary>
        /// <param name="token">Token of <c>POST /api/login</c>.</param>
        /// <param name="characterId">Id of the chosen character.</param>
        public static ConnectionLogin Account(string token, long characterId)
        {
            return new ConnectionLogin(true, default, token, characterId);
        }
    }
}
