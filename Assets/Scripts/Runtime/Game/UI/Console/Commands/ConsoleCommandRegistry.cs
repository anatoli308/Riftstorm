using System.Collections.Generic;
using System.Text;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Access;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// The console commands by name, in the order they were registered. <c>/help</c> lists this
    /// registry, so a registered command appears there without further work.
    /// </summary>
    public sealed class ConsoleCommandRegistry
    {
        private readonly Dictionary<string, IConsoleCommand> m_ByName = new();
        private readonly List<IConsoleCommand> m_Commands = new();

        /// <summary>All commands in registration order.</summary>
        public IReadOnlyList<IConsoleCommand> Commands => m_Commands;

        /// <summary>
        /// Registers <paramref name="command"/> under its name (letter case is ignored). A command
        /// of the same name is replaced in place.
        /// </summary>
        /// <param name="command">Command; <c>null</c> or a command without name is ignored.</param>
        public void Register(IConsoleCommand command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.Name))
            {
                return;
            }
            string key = command.Name.ToLowerInvariant();
            if (m_ByName.TryGetValue(key, out IConsoleCommand previous))
            {
                m_Commands[m_Commands.IndexOf(previous)] = command;
            }
            else
            {
                m_Commands.Add(command);
            }
            m_ByName[key] = command;
        }

        /// <summary>Finds the command <paramref name="name"/> (without slash, letter case is ignored).</summary>
        public bool TryGet(string name, out IConsoleCommand command)
        {
            command = null;
            return name != null && m_ByName.TryGetValue(name.ToLowerInvariant(), out command);
        }
    }

    /// <summary>Texts of <c>/help</c>, generated from the registered commands.</summary>
    public static class CommandHelpText
    {
        private const string Separator = "  -  ";
        private const string Indent = "\n  ";

        /// <summary>One line per command a player of <paramref name="level"/> may use: usage and description.</summary>
        /// <param name="commands">Registered commands.</param>
        /// <param name="level">Access level of the player.</param>
        public static string List(IReadOnlyList<IConsoleCommand> commands, GmLevel level)
        {
            StringBuilder text = new("Commands (/help <command> explains one):");
            for (int index = 0; index < commands.Count; index++)
            {
                IConsoleCommand command = commands[index];
                if (command.MinimumLevel <= level)
                {
                    text.Append(Indent).Append(command.Usage).Append(Separator).Append(command.Description);
                }
            }
            return text.ToString();
        }

        /// <summary>
        /// Usage, description and needed access level of the command <paramref name="name"/>; the
        /// refusal when <paramref name="level"/> is too low; a hint when no such command exists.
        /// </summary>
        /// <param name="registry">Registered commands.</param>
        /// <param name="name">Command name, with or without the slash.</param>
        /// <param name="level">Access level of the player.</param>
        public static string Explain(ConsoleCommandRegistry registry, string name, GmLevel level)
        {
            string key = (name ?? string.Empty).Trim().TrimStart('/');
            if (!registry.TryGet(key, out IConsoleCommand command))
            {
                return $"Unknown command: /{key}";
            }
            if (command.MinimumLevel > level)
            {
                return CommandAccessRules.RefusedMessage;
            }
            StringBuilder text = new(command.Usage);
            text.Append(Indent).Append(command.Description);
            if (command.MinimumLevel > GmLevel.Player)
            {
                text.Append(Indent).Append("Needs access level ").Append((int)command.MinimumLevel)
                    .Append(" (").Append(GmLevels.DisplayName(command.MinimumLevel)).Append(").");
            }
            return text.ToString();
        }
    }

    /// <summary><c>/help [command]</c> lists the commands the player may use or explains one.</summary>
    public sealed class HelpCommand : IConsoleCommand
    {
        private readonly ConsoleCommandRegistry m_Registry;

        /// <summary>Creates the command for <paramref name="registry"/>.</summary>
        /// <param name="registry">Registry the help is generated from.</param>
        public HelpCommand(ConsoleCommandRegistry registry)
        {
            m_Registry = registry;
        }

        /// <inheritdoc/>
        public string Name => "help";

        /// <inheritdoc/>
        public string Usage => "/help [command]";

        /// <inheritdoc/>
        public string Description => "List the commands you may use, or explain one command.";

        /// <inheritdoc/>
        public GmLevel MinimumLevel => GmLevel.Player;

        /// <inheritdoc/>
        public void Execute(string[] args)
        {
            GmLevel level = LocalPlayerAccess.Level;
            string text = args != null && args.Length > 0
                ? CommandHelpText.Explain(m_Registry, args[0], level)
                : CommandHelpText.List(m_Registry.Commands, level);
            ConsoleLog.Add(text, ConsoleChannel.System);
        }
    }

    /// <summary>
    /// <c>/1 [message]</c>, <c>/2 [message]</c>: makes a chat channel the active one and sends the
    /// message, if any, to it.
    /// </summary>
    public sealed class ChatChannelCommand : IConsoleCommand
    {
        private readonly ChatChannel m_Channel;
        private readonly string m_ChannelName;
        private readonly System.Action<ChatChannel, string> m_Select;

        /// <summary>Creates the command of one channel.</summary>
        /// <param name="channel">Channel; its number is the command name.</param>
        /// <param name="channelName">Display name of the channel.</param>
        /// <param name="select">Makes the channel active and sends the message (may be empty).</param>
        public ChatChannelCommand(ChatChannel channel, string channelName, System.Action<ChatChannel, string> select)
        {
            m_Channel = channel;
            m_ChannelName = channelName;
            m_Select = select;
            Name = ((int)channel).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public string Usage => $"/{Name} [message]";

        /// <inheritdoc/>
        public string Description => $"Talk in the {m_ChannelName} channel from now on; with a message, send it there.";

        /// <inheritdoc/>
        public GmLevel MinimumLevel => GmLevel.Player;

        /// <inheritdoc/>
        public void Execute(string[] args)
        {
            m_Select(m_Channel, args != null && args.Length > 0 ? string.Join(" ", args) : string.Empty);
        }
    }

    /// <summary>Access level of the local player as the server replicated it to this client.</summary>
    public static class LocalPlayerAccess
    {
        /// <summary>Level of the local player; <see cref="GmLevel.Player"/> while no player object exists.</summary>
        public static GmLevel Level
        {
            get
            {
                NetworkManager manager = NetworkManager.Singleton;
                NetworkObject player = manager != null && manager.IsClient && manager.LocalClient != null
                    ? manager.LocalClient.PlayerObject
                    : null;
                return player != null && player.TryGetComponent(out PlayerIdentity identity)
                    ? identity.AccessLevel
                    : GmLevel.Player;
            }
        }
    }

    /// <summary>The commands every console has besides <c>/help</c> and the chat channels.</summary>
    public static class BuiltInConsoleCommands
    {
        /// <summary>Registers them in <paramref name="registry"/>; a new command is added here.</summary>
        /// <param name="registry">Registry of the console.</param>
        public static void RegisterAll(ConsoleCommandRegistry registry)
        {
            registry.Register(new InventoryCommand());
            registry.Register(new EquipCommand());
            registry.Register(new UnequipCommand());
            registry.Register(new GiveCommand());
            registry.Register(new WeaponCommand());
            registry.Register(new OffhandCommand());
            registry.Register(new LevelCommand());
            registry.Register(new ExperienceCommand());
            registry.Register(new LearnCommand());
            registry.Register(new PointsCommand());
            registry.Register(new PvpCommand());
            registry.Register(new WhoCommand());
            registry.Register(new SaveAllCommand());
        }
    }
}
