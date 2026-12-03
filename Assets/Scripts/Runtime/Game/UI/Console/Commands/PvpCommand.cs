using System;
using Riftstorm.Game.Pvp;
using Riftstorm.Gameplay.Access;
using Riftstorm.Gameplay.Pvp;
using Unity.Netcode;

namespace Riftstorm.Game.UI.Console.Commands
{
    /// <summary>
    /// <c>/pvp on|off|hardcore [on|off]|status</c>: sends the same requests as the PvP UI
    /// (<see cref="PlayerPvp.RequestSetPvp"/>, <see cref="PlayerPvp.RequestSetHardcore"/>) or prints
    /// the state the server replicated to this client.
    /// </summary>
    public sealed class PvpCommand : IConsoleCommand
    {
        private const string On = "on";
        private const string Off = "off";

        /// <inheritdoc/>
        public string Name => "pvp";

        /// <inheritdoc/>
        public string Usage => "/pvp <on|off|hardcore [on|off]|status>";

        /// <inheritdoc/>
        public string Description => "Switch PvP or hardcore PvP (lose everything on death) on or off, or show your PvP state.";

        /// <inheritdoc/>
        public GmLevel MinimumLevel => CommandAccessRules.MinimumLevel(Name);

        /// <inheritdoc/>
        public void Execute(string[] args)
        {
            PlayerPvp pvp = ResolveLocalPvp();
            if (pvp == null)
            {
                ConsoleLog.Add("/pvp: local player not spawned yet.", ConsoleChannel.Error);
                return;
            }
            string action = args != null && args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;
            switch (action)
            {
                case On:
                case Off:
                    pvp.RequestSetPvp(action == On);
                    ConsoleLog.Add($"PvP {action} requested.", ConsoleChannel.System);
                    break;
                case "hardcore":
                    bool enable = args.Length > 1 ? IsOn(args[1]) : !(pvp.IsHardcoreEnabled && pvp.HardcoreEndsAt <= 0.0);
                    pvp.RequestSetHardcore(enable);
                    ConsoleLog.Add($"Hardcore PvP {(enable ? On : Off)} requested.", ConsoleChannel.System);
                    break;
                case "status":
                    ConsoleLog.Add(Status(pvp), ConsoleChannel.System);
                    break;
                default:
                    ConsoleLog.Add(Usage, ConsoleChannel.System);
                    break;
            }
        }

        private static bool IsOn(string argument)
        {
            return string.Equals(argument.Trim(), On, StringComparison.OrdinalIgnoreCase);
        }

        private static string Status(PlayerPvp pvp)
        {
            double now = pvp.ServerTime;
            string text = $"PvP: {pvp.Mode} (switch {(pvp.IsPvpEnabled ? On : Off)}, hardcore {(pvp.IsHardcoreEnabled ? On : Off)})";
            if (pvp.HardcoreEndsAt > now)
            {
                text += $", hardcore ends in {Math.Ceiling(pvp.HardcoreEndsAt - now):0} s";
            }
            if (pvp.FlagEndsAt > now)
            {
                text += $", flag ends in {Math.Ceiling(pvp.FlagEndsAt - now):0} s";
            }
            return text + ".";
        }

        private static PlayerPvp ResolveLocalPvp()
        {
            NetworkManager manager = NetworkManager.Singleton;
            NetworkObject player = manager != null && manager.IsClient && manager.LocalClient != null
                ? manager.LocalClient.PlayerObject
                : null;
            return player != null && player.TryGetComponent(out PlayerPvp pvp) ? pvp : null;
        }
    }
}
