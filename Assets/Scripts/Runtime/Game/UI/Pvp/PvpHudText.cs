using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Pvp;

namespace Riftstorm.Game.UI.Pvp
{
    /// <summary>How the name of a unit is toned for the local player.</summary>
    public enum PvpNameTone
    {
        /// <summary>The colour the name had before: NPCs, the own name, players who cannot be attacked.</summary>
        Default,
        /// <summary>A player the local player may attack.</summary>
        Attackable,
        /// <summary>A player in hardcore PvP; also used for the own name.</summary>
        Hardcore,
    }

    /// <summary>One line of the "Players nearby" list.</summary>
    public struct PvpNearbyEntry
    {
        /// <summary>Display name.</summary>
        public string Name;
        /// <summary>Character level.</summary>
        public int Level;
        /// <summary>What observers see of the player.</summary>
        public PvpMode Mode;
    }

    /// <summary>Texts and small decisions of the PvP HUD; pure, generated from <see cref="PvpSettings"/>.</summary>
    public static class PvpHudText
    {
        private const double SecondsPerMinute = 60.0;

        /// <summary>Remaining time as <c>m:ss</c>, rounded up so a running timer never shows 0:00.</summary>
        /// <param name="seconds">Remaining seconds; negative counts as 0.</param>
        public static string Countdown(double seconds)
        {
            int whole = seconds <= 0.0 ? 0 : (int)System.Math.Ceiling(seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", whole / 60, whole % 60);
        }

        /// <summary>Status line of the PvP switch: off, on, or flagged with the remaining time.</summary>
        /// <param name="pvpEnabled">The player switched PvP on.</param>
        /// <param name="flagged">Other players may attack the player.</param>
        /// <param name="flagEndsAt">Server time at which the flag ends by itself; 0 = no timer.</param>
        /// <param name="now">Server time.</param>
        public static string PvpStatus(bool pvpEnabled, bool flagged, double flagEndsAt, double now)
        {
            if (pvpEnabled)
            {
                return "PvP: on";
            }
            if (flagEndsAt > now)
            {
                return "PvP: flagged for " + Countdown(flagEndsAt - now);
            }
            return flagged ? "PvP: flagged" : "PvP: off";
        }

        /// <summary>Status line of hardcore: off, active, or the time until a requested switch-off takes effect.</summary>
        /// <param name="hardcoreEnabled">Hardcore is on.</param>
        /// <param name="hardcoreEndsAt">Server time at which it ends; 0 = no switch-off pending.</param>
        /// <param name="now">Server time.</param>
        public static string HardcoreStatus(bool hardcoreEnabled, double hardcoreEndsAt, double now)
        {
            if (!hardcoreEnabled)
            {
                return "Hardcore: off";
            }
            return hardcoreEndsAt > 0.0
                ? "Hardcore: ends in " + Countdown(hardcoreEndsAt - now)
                : "Hardcore: ACTIVE";
        }

        /// <summary>The question asked before hardcore is switched on, with its consequences.</summary>
        /// <param name="settings">PvP settings.</param>
        public static string HardcoreConfirmation(PvpSettings settings)
        {
            StringBuilder text = new("Enable Hardcore PvP?\n\n");
            string drops = DropList(settings);
            if (drops.Length == 0)
            {
                text.Append("You drop nothing when you die.");
            }
            else
            {
                text.Append(settings.DropOnAnyDeath ? "Whenever you die" : "When another player kills you");
                text.Append(", you drop ").Append(drops).Append(". ");
                text.Append(settings.LootReservedSeconds > 0f
                    ? "Your killer alone can loot it for " + Duration(settings.LootReservedSeconds) + "."
                    : "Anyone can loot it at once.");
            }
            text.Append("\nSwitching it off takes ").Append(Duration(settings.FlagSecondsAfterAction));
            text.Append(settings.CanDisableHardcoreInCombat ? "." : " and is not possible in combat.");
            if (settings.EndHardcoreOnDeath && drops.Length > 0)
            {
                text.Append("\nSuch a death switches hardcore off; you can switch it on again.");
            }
            return text.ToString();
        }

        /// <summary>The short rules text of the panel.</summary>
        /// <param name="settings">PvP settings.</param>
        public static string Rules(PvpSettings settings)
        {
            string duration = Duration(settings.FlagSecondsAfterAction);
            StringBuilder text = new("Players can only attack flagged players (PvP on, hardcore or a recent PvP action).\n");
            text.Append("Attacking a flagged player");
            if (settings.HelpFlagsHelper)
            {
                text.Append(" or helping one who is fighting");
            }
            text.Append(" flags you for ").Append(duration).Append(".\n");
            text.Append("After switching PvP off you stay flagged for ").Append(duration).Append(".\n");
            text.Append("Unflagged players are never harmed; any player can be healed.");
            return text.ToString();
        }

        /// <summary>Marker of a mode in lists: empty, "PvP" or "Hardcore".</summary>
        /// <param name="mode">Mode of the player.</param>
        public static string ModeMarker(PvpMode mode)
        {
            switch (mode)
            {
                case PvpMode.Hardcore: return "Hardcore";
                case PvpMode.Pvp: return "PvP";
                default: return string.Empty;
            }
        }

        /// <summary>One line of the nearby list: name, level and the mode marker.</summary>
        /// <param name="entry">Player to describe.</param>
        public static string NearbyLine(PvpNearbyEntry entry)
        {
            string marker = ModeMarker(entry.Mode);
            string line = entry.Name + "  -  Level " + entry.Level.ToString(CultureInfo.InvariantCulture);
            return marker.Length == 0 ? line : line + "  [" + marker + "]";
        }

        /// <summary>Orders the nearby list: hardcore, then PvP, then unflagged players; each group by name.</summary>
        /// <param name="entries">List to sort in place.</param>
        public static void SortNearby(List<PvpNearbyEntry> entries)
        {
            entries.Sort(CompareNearby);
        }

        /// <summary>Tone of a unit's name for the local player.</summary>
        /// <param name="isPlayer">The unit is a player.</param>
        /// <param name="isSelf">The unit is the local player.</param>
        /// <param name="mayHarm">The rules let the local player attack the unit.</param>
        /// <param name="hardcore">The unit is in hardcore PvP.</param>
        public static PvpNameTone NameTone(bool isPlayer, bool isSelf, bool mayHarm, bool hardcore)
        {
            if (!isPlayer)
            {
                return PvpNameTone.Default;
            }
            if (hardcore)
            {
                return PvpNameTone.Hardcore;
            }
            return !isSelf && mayHarm ? PvpNameTone.Attackable : PvpNameTone.Default;
        }

        /// <summary>Tone of <paramref name="unit"/>'s name as <paramref name="viewer"/> sees it; decided by <see cref="CombatRelations"/>.</summary>
        /// <param name="viewer">Unit of the local player; may be <c>null</c>.</param>
        /// <param name="unit">Unit whose name is shown.</param>
        /// <param name="mode">PvP mode of <paramref name="unit"/>.</param>
        public static PvpNameTone NameTone(ICombatUnit viewer, ICombatUnit unit, PvpMode mode)
        {
            if (unit == null || !unit.IsPlayer)
            {
                return PvpNameTone.Default;
            }
            bool isSelf = ReferenceEquals(viewer, unit);
            return NameTone(true, isSelf, CombatRelations.MayHarm(viewer, unit), mode == PvpMode.Hardcore);
        }

        private static int CompareNearby(PvpNearbyEntry a, PvpNearbyEntry b)
        {
            int byMode = ((int)b.Mode).CompareTo((int)a.Mode);
            return byMode != 0 ? byMode : string.Compare(a.Name, b.Name, System.StringComparison.OrdinalIgnoreCase);
        }

        private static string DropList(PvpSettings settings)
        {
            List<string> parts = new(3);
            if (settings.DropInventory)
            {
                parts.Add("your inventory");
            }
            if (settings.DropEquipment)
            {
                parts.Add("your equipment");
            }
            if (settings.DropGold)
            {
                parts.Add("your gold");
            }
            switch (parts.Count)
            {
                case 0: return string.Empty;
                case 1: return parts[0];
                case 2: return parts[0] + " and " + parts[1];
                default: return parts[0] + ", " + parts[1] + " and " + parts[2];
            }
        }

        private static string Duration(float seconds)
        {
            double minutes = seconds / SecondsPerMinute;
            if (seconds >= SecondsPerMinute && System.Math.Abs(minutes - System.Math.Round(minutes)) < 0.001)
            {
                int whole = (int)System.Math.Round(minutes);
                return whole == 1 ? "1 minute" : whole.ToString(CultureInfo.InvariantCulture) + " minutes";
            }
            int wholeSeconds = (int)System.Math.Round(seconds);
            return wholeSeconds == 1 ? "1 second" : wholeSeconds.ToString(CultureInfo.InvariantCulture) + " seconds";
        }
    }
}
