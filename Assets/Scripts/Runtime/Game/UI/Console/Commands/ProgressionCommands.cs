using System.Globalization;
using Riftstorm.Game.Progression;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// Shared part of the progression development commands: parses one whole number and sends
    /// it to the local player's <see cref="PlayerProgression"/>. The server answers in the console
    /// and runs the command only in the editor or a development build.
    /// </summary>
    public abstract class ProgressionDevConsoleCommand : IConsoleCommand
    {
        /// <inheritdoc/>
        public abstract string Name { get; }

        /// <inheritdoc/>
        public abstract string Usage { get; }

        /// <inheritdoc/>
        public abstract void Execute(string[] args);

        /// <summary>Sends <paramref name="command"/> with the number in the first argument; prints the usage when it is no number.</summary>
        protected void SendNumber(string[] args, ProgressionDevCommand command)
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
        protected void Send(ProgressionDevCommand command, int value)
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
            progression.RequestDevCommand(command, value);
        }
    }

    /// <summary><c>/level N</c> sets the level of the own character.</summary>
    public sealed class LevelCommand : ProgressionDevConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => "level";

        /// <inheritdoc/>
        public override string Usage => "/level <level>  (development: set the character level)";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionDevCommand.SetLevel);
    }

    /// <summary><c>/xp N</c> adds experience to the own character.</summary>
    public sealed class ExperienceCommand : ProgressionDevConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => "xp";

        /// <inheritdoc/>
        public override string Usage => "/xp <amount>  (development: add experience)";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionDevCommand.AddExperience);
    }

    /// <summary><c>/learn all</c> or <c>/learn &lt;entry&gt;</c> teaches abilities without cost.</summary>
    public sealed class LearnCommand : ProgressionDevConsoleCommand
    {
        private const string AllKeyword = "all";

        /// <inheritdoc/>
        public override string Name => "learn";

        /// <inheritdoc/>
        public override string Usage => "/learn all | /learn <spell entry>  (development: learn abilities)";

        /// <inheritdoc/>
        public override void Execute(string[] args)
        {
            if (args != null && args.Length > 0
                && string.Equals(args[0].Trim(), AllKeyword, System.StringComparison.OrdinalIgnoreCase))
            {
                Send(ProgressionDevCommand.LearnAll, 0);
                return;
            }
            SendNumber(args, ProgressionDevCommand.LearnSpell);
        }
    }

    /// <summary><c>/points N</c> adds stat and skill points to the own character.</summary>
    public sealed class PointsCommand : ProgressionDevConsoleCommand
    {
        /// <inheritdoc/>
        public override string Name => "points";

        /// <inheritdoc/>
        public override string Usage => "/points <amount>  (development: add stat and skill points)";

        /// <inheritdoc/>
        public override void Execute(string[] args) => SendNumber(args, ProgressionDevCommand.AddPoints);
    }
}
