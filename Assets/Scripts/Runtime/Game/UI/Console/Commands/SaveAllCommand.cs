using Riftstorm.Game.Persistence;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Access;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// <c>/saveall</c>: asks the server to save every account character now instead of at its
    /// next automatic save. The server checks the access level and answers with the number of
    /// characters (<see cref="PlayerIdentity.RequestSaveAll"/>).
    /// </summary>
    public sealed class SaveAllCommand : IConsoleCommand
    {
        /// <inheritdoc/>
        public string Name => CommandAccessRules.SaveAll;

        /// <inheritdoc/>
        public string Usage => "/saveall";

        /// <inheritdoc/>
        public string Description => "Save every account character on the server now.";

        /// <inheritdoc/>
        public GmLevel MinimumLevel => CommandAccessRules.MinimumLevel(Name);

        /// <inheritdoc/>
        public void Execute(string[] args)
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.IsClient && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject
                : null;
            if (player == null || !player.TryGetComponent(out PlayerIdentity identity))
            {
                ConsoleLog.Add("/saveall: local player not spawned yet.", ConsoleChannel.Error);
                return;
            }
            identity.RequestSaveAll();
        }

        /// <summary>Answer of the server for the console.</summary>
        /// <param name="savedCharacters">Result of <see cref="ServerAccountHost.ServerSaveAll"/>.</param>
        public static string ResultText(int savedCharacters)
        {
            if (savedCharacters == ServerAccountHost.NoAccountConnection)
            {
                return "/saveall: this server has no account connection.";
            }
            return savedCharacters == 1
                ? "/saveall: saving 1 account character."
                : $"/saveall: saving {savedCharacters} account characters.";
        }
    }
}
