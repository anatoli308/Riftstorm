using System.Collections.Generic;
using Riftstorm.Game.UI.Console.Commands;
using Riftstorm.Game.Player;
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
    /// </remarks>
    public sealed class ConsoleActiveState : State<ConsoleManager>
    {
        private static readonly char[] k_TokenSeparators = new[] { ' ', '\t' };

        private readonly Dictionary<string, IConsoleCommand> m_Commands = new();
        private ChatChannel m_ChatChannel = ChatChannel.World;

        /// <inheritdoc/>
        public override void Enter()
        {
            // No-Op: Registry wird einmalig vom Manager via RegisterCommand befuellt.
        }

        /// <inheritdoc/>
        public override void Exit()
        {
            // No-Op: Registry bleibt erhalten, der State wird wiederverwendet.
        }

        /// <summary>
        /// Registriert einen Handler unter seinem <see cref="IConsoleCommand.Name"/>
        /// (case-insensitive). Doppelregistrierung ueberschreibt den vorherigen
        /// Eintrag — letzter Aufruf gewinnt (Mod-Hook-Reihenfolge).
        /// </summary>
        public void RegisterCommand(IConsoleCommand command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.Name))
            {
                return;
            }
            m_Commands[command.Name.ToLowerInvariant()] = command;
        }

        /// <summary>
        /// Parst und dispatcht einen vom <see cref="ConsoleHUD"/> abgeschickten Submit.
        /// Unbekannte Commands erzeugen eine Error-Zeile im Backlog.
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
            if (name == "1" || name == "2")
            {
                m_ChatChannel = name == "1" ? ChatChannel.World : ChatChannel.Region;
                ConsoleLog.System(m_ChatChannel == ChatChannel.World
                    ? "Active channel: [1. World]" : "Active channel: [2. Falkenfurt]");
                int messageStart = body.IndexOfAny(k_TokenSeparators);
                if (messageStart >= 0)
                {
                    string message = body.Substring(messageStart).Trim();
                    if (message.Length > 0) { SendChat(message); }
                }
                return;
            }
            if (!m_Commands.TryGetValue(name, out IConsoleCommand command))
            {
                ConsoleLog.Add($"Unknown command: /{name}", ConsoleChannel.Error);
                return;
            }

            string[] args = tokens.Length > 1 ? new string[tokens.Length - 1] : System.Array.Empty<string>();
            for (int i = 1; i < tokens.Length; i++)
            {
                args[i - 1] = tokens[i];
            }
            command.Execute(args);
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
