using Riftstorm.Game.Player;
using Riftstorm.Game.Social;
using Riftstorm.Game.UI.Social;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Access;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// <c>/who</c>: prints how many players are online on this server and the first of them. A
    /// roster that just arrived is printed at once; else the server is asked
    /// (<see cref="PlayerIdentity.RequestRoster"/>) and its answer is printed.
    /// </summary>
    public sealed class WhoCommand : IConsoleCommand
    {
        /// <summary>Most players <c>/who</c> names.</summary>
        public const int MaxNames = 20;

        /// <summary>Answer of the server to a request that came too soon after the last one.</summary>
        public const string TooSoonMessage = "Please wait a moment before asking who is online again.";

        // Aelter darf eine vorhandene Antwort nicht sein, damit /who sie ohne neue Anfrage zeigt.
        private const double FreshRosterSeconds = 2.0;

        /// <inheritdoc/>
        public string Name => "who";

        /// <inheritdoc/>
        public string Usage => "/who";

        /// <inheritdoc/>
        public string Description => "Show how many players are online on this server and who they are.";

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
                ConsoleLog.Add("/who: local player not spawned yet.", ConsoleChannel.Error);
                return;
            }
            if (identity.TryGetRecentRoster(FreshRosterSeconds, out RosterMessage roster))
            {
                ConsoleLog.Add(Text(roster), ConsoleChannel.System);
                return;
            }
            identity.RequestRoster(printToConsole: true);
        }

        /// <summary>The console text of a roster, with the map names of the map list.</summary>
        /// <param name="roster">Roster the server sent.</param>
        public static string Text(in RosterMessage roster) => SocialHudText.Who(roster, MapNames.Find, MaxNames);
    }
}
