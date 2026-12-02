using Riftstorm.Game.UI.Console.Commands;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Access;
using Tolik.Riftstorm.Runtime.Core;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.States
{
    /// <summary>
    /// Aktiver State des <see cref="ConsoleManager"/>: der Chat-Input ist fokussiert,
    /// eingehende <see cref="ConsoleLog.CommandSubmitted"/>-Events werden geparst
    /// und an die registrierten <see cref="IConsoleCommand"/>-Handler dispatcht.
    /// </summary>
    /// <remarks>
    /// Parser-Regeln (KISS):
    /// <list type="bullet">
    ///   <item>Eingaben ohne fuehrenden <c>/</c> gehen an den aktiven Chatkanal.</item>
    ///   <item>Erstes Token (nach dem Slash) ist der case-insensitive Command-Name.</item>
    ///   <item>Weitere Tokens werden durch Whitespace gesplittet und als Argumente uebergeben.</item>
    /// </list>
    /// <c>/help</c> und die Kanal-Commands <c>/1</c>, <c>/2</c> registriert der State selbst, weil
    /// sie seine Registry bzw. seinen aktiven Kanal brauchen.
    /// </remarks>
    public sealed class ConsoleActiveState : State<ConsoleManager>
    {
        private const string WorldChannelName = "World";
        private const string RegionChannelName = "Falkenfurt";

        private static readonly char[] k_TokenSeparators = new[] { ' ', '\t' };

        private readonly ConsoleCommandRegistry m_Registry = new();
        private ChatChannel m_ChatChannel = ChatChannel.World;

        /// <summary>Erzeugt den State mit <c>/help</c> und den Kanal-Commands.</summary>
        public ConsoleActiveState()
        {
            m_Registry.Register(new HelpCommand(m_Registry));
            m_Registry.Register(new ChatChannelCommand(ChatChannel.World, WorldChannelName, SelectChannel));
            m_Registry.Register(new ChatChannelCommand(ChatChannel.Region, RegionChannelName, SelectChannel));
        }

        /// <summary>Registry aller Commands dieser Konsole.</summary>
        public ConsoleCommandRegistry Registry => m_Registry;

        /// <inheritdoc/>
        public override void Enter()
        {
            // No-Op: Registry wird einmalig vom Manager befuellt.
        }

        /// <inheritdoc/>
        public override void Exit()
        {
            // No-Op: Registry bleibt erhalten, der State wird wiederverwendet.
        }

        /// <summary>
        /// Parst und dispatcht einen vom <see cref="ConsoleHUD"/> abgeschickten Submit.
        /// Unbekannte Commands erzeugen eine Error-Zeile im Backlog; ein Command oberhalb der
        /// eigenen Zugriffsstufe wird abgelehnt (der Server prueft unabhaengig davon).
        /// </summary>
        public void HandleCommand(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return;
            }
            string trimmed = raw.Trim();
            if (trimmed[0] != '/')
            {
                SendChat(trimmed);
                return;
            }
            string body = trimmed.Substring(1);
            if (string.IsNullOrWhiteSpace(body))
            {
                ConsoleLog.Add("Empty command.", ConsoleChannel.Error);
                return;
            }

            string[] tokens = body.Split(k_TokenSeparators, System.StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return;
            }

            string name = tokens[0].ToLowerInvariant();
            if (!m_Registry.TryGet(name, out IConsoleCommand command))
            {
                ConsoleLog.Add($"Unknown command: /{name}", ConsoleChannel.Error);
                return;
            }
            if (command.MinimumLevel > LocalPlayerAccess.Level)
            {
                ConsoleLog.Warning(CommandAccessRules.RefusedMessage);
                return;
            }

            string[] args = tokens.Length > 1 ? new string[tokens.Length - 1] : System.Array.Empty<string>();
            for (int i = 1; i < tokens.Length; i++)
            {
                args[i - 1] = tokens[i];
            }
            command.Execute(args);
        }

        private void SelectChannel(ChatChannel channel, string message)
        {
            m_ChatChannel = channel;
            string channelName = channel == ChatChannel.World ? WorldChannelName : RegionChannelName;
            ConsoleLog.System($"Active channel: [{(int)channel}. {channelName}]");
            if (message.Length > 0)
            {
                SendChat(message);
            }
        }

        private void SendChat(string message)
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.IsConnectedClient
                ? manager.LocalClient?.PlayerObject : null;
            if (player == null || !player.TryGetComponent<PlayerIdentity>(out PlayerIdentity identity))
            {
                ConsoleLog.Error("Chat requires a connected local player.");
                return;
            }
            identity.SendChat(m_ChatChannel, message);
        }
    }
}
