using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.Metagame
{
    /// <summary>
    /// Holds metagame-scoped state: the character the player is creating and the server it
    /// will connect to. Accounts and saved characters come later.
    /// </summary>
    public class MetagameModel : Model<MetagameApplication>
    {
        /// <summary>Address of the server to connect to.</summary>
        public string ServerAddress = "127.0.0.1";

        /// <summary>Port of the server to connect to.</summary>
        public ushort ServerPort = 7777;

        /// <summary>Character being created; the name is whatever the field holds, validated on Play.</summary>
        public CharacterChoice Character = new(string.Empty, 0, 1, 0);
    }
}
