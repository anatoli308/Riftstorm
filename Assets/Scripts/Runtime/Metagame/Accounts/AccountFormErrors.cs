namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>Starts the connection to the game server with a character of the logged-in account.</summary>
    /// <param name="address">Address of the game server.</param>
    /// <param name="port">Port of the game server.</param>
    /// <param name="token">Login token.</param>
    /// <param name="characterId">Id of the chosen character.</param>
    public delegate void EnterWorldAction(string address, ushort port, string token, long characterId);

    /// <summary>The messages under the input fields of the account screens; <c>null</c> means no message.</summary>
    public sealed class AccountFormErrors
    {
        /// <summary>Under the account name.</summary>
        public string Username { get; set; }

        /// <summary>Under the password.</summary>
        public string Password { get; set; }

        /// <summary>Under the repeated password.</summary>
        public string Repeat { get; set; }

        /// <summary>Under the character name.</summary>
        public string CharacterName { get; set; }

        /// <summary>Under the body controls.</summary>
        public string Appearance { get; set; }

        /// <summary>Under the field that confirms a deletion.</summary>
        public string Delete { get; set; }

        /// <summary>True when at least one field has a message.</summary>
        public bool Any => Username != null || Password != null || Repeat != null
            || CharacterName != null || Appearance != null || Delete != null;

        /// <summary>Removes every message.</summary>
        public void Clear()
        {
            Username = null;
            Password = null;
            Repeat = null;
            CharacterName = null;
            Appearance = null;
            Delete = null;
        }
    }
}
