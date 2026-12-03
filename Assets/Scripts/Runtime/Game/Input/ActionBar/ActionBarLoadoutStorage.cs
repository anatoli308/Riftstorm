using System.Globalization;
using System.Text;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Text form of an <see cref="ActionBarLoadout"/> for the local settings.
    /// <para>
    /// Current format: <c>2|bar.slot.kind.id,...</c> with one entry per non-empty slot, e.g.
    /// <c>2|0.0.a.81,0.1.a.82,1.3.i.4021</c> (bar 0 = bottom, 1 = right; kind <c>a</c> = ability,
    /// <c>i</c> = item). The format before it was a comma list of spell entries of the bottom bar
    /// (<c>81,82,0,0,...</c>) and is still read.
    /// </para>
    /// </summary>
    public static class ActionBarLoadoutStorage
    {
        /// <summary>Version written by <see cref="Write"/>.</summary>
        public const int CurrentVersion = 2;

        private const char VersionSeparator = '|';
        private const char EntrySeparator = ',';
        private const char FieldSeparator = '.';
        private const char AbilityCode = 'a';
        private const char ItemCode = 'i';
        private const int FieldCount = 4;
        // Format 1 kannte nur die Zahlenreihe und den Maus-Slot.
        private const int SpellListSlotCount = 11;

        /// <summary>Writes <paramref name="loadout"/> in the current format.</summary>
        public static string Write(ActionBarLoadout loadout)
        {
            StringBuilder text = new(96);
            text.Append(CurrentVersion.ToString(CultureInfo.InvariantCulture)).Append(VersionSeparator);
            bool first = true;
            for (int bar = 0; bar < ActionBarLoadout.BarCount; bar++)
            {
                int count = ActionBarLoadout.SlotCount((ActionBarId)bar);
                for (int index = 0; index < count; index++)
                {
                    ActionSlotContent content = loadout.Get(new ActionSlotRef((ActionBarId)bar, index));
                    if (content.IsEmpty)
                    {
                        continue;
                    }
                    if (!first)
                    {
                        text.Append(EntrySeparator);
                    }
                    first = false;
                    text.Append(bar.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                        .Append(index.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                        .Append(content.IsItem ? ItemCode : AbilityCode).Append(FieldSeparator)
                        .Append(content.Id.ToString(CultureInfo.InvariantCulture));
                }
            }
            return text.ToString();
        }

        /// <summary>
        /// Reads a stored loadout into <paramref name="loadout"/>, which is emptied first.
        /// Entries that cannot be read or name a slot that does not exist are skipped.
        /// </summary>
        /// <returns>False when <paramref name="text"/> is empty or of an unknown version; the loadout is empty then.</returns>
        public static bool TryRead(string text, ActionBarLoadout loadout)
        {
            loadout.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            int versionEnd = text.IndexOf(VersionSeparator);
            if (versionEnd < 0)
            {
                ReadSpellList(text, loadout);
                return true;
            }
            if (!int.TryParse(text.Substring(0, versionEnd), NumberStyles.Integer, CultureInfo.InvariantCulture, out int version)
                || version != CurrentVersion)
            {
                return false;
            }
            string[] entries = text.Substring(versionEnd + 1).Split(EntrySeparator);
            for (int index = 0; index < entries.Length; index++)
            {
                ReadEntry(entries[index], loadout);
            }
            return true;
        }

        /// <summary>Format 1: the spell entries of the bottom bar in slot order.</summary>
        private static void ReadSpellList(string text, ActionBarLoadout loadout)
        {
            string[] parts = text.Split(EntrySeparator);
            for (int index = 0; index < parts.Length && index < SpellListSlotCount; index++)
            {
                if (int.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int entry))
                {
                    loadout.Set(ActionSlotRef.Bottom(index), ActionSlotContent.Ability(entry));
                }
            }
        }

        private static void ReadEntry(string entry, ActionBarLoadout loadout)
        {
            string[] fields = entry.Split(FieldSeparator);
            if (fields.Length != FieldCount || fields[2].Length != 1
                || !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bar)
                || !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot)
                || !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
            {
                return;
            }
            ActionSlotContent content;
            switch (fields[2][0])
            {
                case AbilityCode: content = ActionSlotContent.Ability(id); break;
                case ItemCode: content = ActionSlotContent.Item(id); break;
                default: return;
            }
            if (bar >= 0 && bar < ActionBarLoadout.BarCount)
            {
                loadout.Set(new ActionSlotRef((ActionBarId)bar, slot), content);
            }
        }
    }
}
