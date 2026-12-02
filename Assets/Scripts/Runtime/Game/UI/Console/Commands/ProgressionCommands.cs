using System.Globalization;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Access;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// Shared part of the progression game master commands: parses one whole number and sends
    /// it to the local player's <see cref="PlayerProgression"/>. The server answers in the console
    /// and runs the command only for a sufficient access level.
    /// </summary>
    public abstract class ProgressionGmConsoleCommand : IConsoleCommand
    {
        /// <inheritdoc/>
        public abstract string Name { get; }

        /// <inheritdoc/>
        public abstract string Usage { get; }

        /// <inheritdoc/>
        public abstract string Description { get; }

        /// <inheritdoc/>
        public GmLevel MinimumLevel => CommandAccessRules.MinimumLevel(Name);

        /// <inheritdoc/>
        public abstract void Execute(string[] args);

        /// <summary>Sends <paramref name="command"/> with the number in the first argument; prints the usage when it is no number.</summary>
        protected void SendNumber(string[] args, ProgressionGmCommand command)
        {
            if (args == null || args.Length == 0
                || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                || value < 0)
            {
                ConsoleLog.Add(Usage, ConsoleChannel.System);
                return;
            }
            Send(command, value);
        }

        /// <summary>Sends <paramref name="command"/> to the server through the local player.</summary>
        protected void Send(ProgressionGmCommand command, int value)
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            NetworkObject player = networkManager != null && networkManager.IsClient && networkManager.LocalClient != null
                ? networkManager.LocalClient.PlayerObject
                : null;
            if (player == null || !player.TryGetComponent(out PlayerProgression progression))
            {
                ConsoleLog.Add($"/{Name}: local player not spawned yet (or PlayerProgression is missing on the prefab).", ConsoleChannel.Error);
                return;
            }
            progression.RequestGmCommand(command, value);
        }
    }

    /// <summary><c>/level N</c> sets the level of the own character.</summary>
    public sealed class LevelCommand : ProgressionGmConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => CommandAccessRules.Level;

        /// <inheritdoc/>
        public override string Usage => "/level <level>";

        /// <inheritdoc/>
        public override string Description => "Set the level of your character.";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionGmCommand.SetLevel);
    }

    /// <summary><c>/xp N</c> adds experience to the own character.</summary>
    public sealed class ExperienceCommand : ProgressionGmConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => CommandAccessRules.Experience;

        /// <inheritdoc/>
        public override string Usage => "/xp <amount>";

        /// <inheritdoc/>
        public override string Description => "Give your character experience.";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionGmCommand.AddExperience);
    }

    /// <summary><c>/learn all</c> or <c>/learn &lt;entry&gt;</c> teaches abilities without cost.</summary>
    public sealed class LearnCommand : ProgressionGmConsoleCommand
    {
        private const string AllKeyword = "all";

        /// <inheritdoc/>
        public override string Name => CommandAccessRules.Learn;

        /// <inheritdoc/>
        public override string Usage => "/learn <all|spell entry>";

        /// <inheritdoc/>
        public override string Description => "Learn one ability or every learnable ability without cost.";

        /// <inheritdoc/>
        public override void Execute(string[] args)
        {
            if (args != null && args.Length > 0
                && string.Equals(args[0].Trim(), AllKeyword, System.StringComparison.OrdinalIgnoreCase))
            {
                Send(ProgressionGmCommand.LearnAll, 0);
                return;
            }
            SendNumber(args, ProgressionGmCommand.LearnSpell);
        }
    }

    /// <summary><c>/points N</c> adds stat and skill points to the own character.</summary>
    public sealed class PointsCommand : ProgressionGmConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => CommandAccessRules.Points;

        /// <inheritdoc/>
        public override string Usage => "/points <amount>";

        /// <inheritdoc/>
        public override string Description => "Give your character stat points and skill points.";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionGmCommand.AddPoints);
    }
}
