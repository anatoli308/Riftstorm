using Riftstorm.Core.Configuration;

namespace Riftstorm.Gameplay.Pvp
{
    /// <summary>
    /// Settings of open-world PvP. Immutable; the defaults in code are the values
    /// <c>StreamingAssets/combat/pvp.json</c> ships.
    /// </summary>
    public sealed class PvpSettings
    {
        private const string HardcoreGroup = "hardcore";

        private static PvpSettings s_Current;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static PvpSettings Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>
        /// Settings the PvP code reads. The loader assigns the file once at startup; tests assign
        /// their own and restore <see cref="Default"/>. <c>null</c> selects the defaults.
        /// </summary>
        public static PvpSettings Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Seconds a temporary flag lasts after a PvP action; also the delay of switching PvP or hardcore off.</summary>
        public float FlagSecondsAfterAction { get; }

        /// <summary>True when helping a flagged player who is in combat is a PvP action.</summary>
        public bool HelpFlagsHelper { get; }

        /// <summary>Hardcore death drops every inventory stack.</summary>
        public bool DropInventory { get; }

        /// <summary>Hardcore death drops every equipped item.</summary>
        public bool DropEquipment { get; }

        /// <summary>Hardcore death drops all gold.</summary>
        public bool DropGold { get; }

        /// <summary>True: every hardcore death drops; false: only a death caused by another player.</summary>
        public bool DropOnAnyDeath { get; }

        /// <summary>Lifetime in seconds of the dropped belongings.</summary>
        public float LootLifetimeSeconds { get; }

        /// <summary>Seconds the dropped belongings are reserved for the killing player; 0 = for nobody.</summary>
        public float LootReservedSeconds { get; }

        /// <summary>Radius in map cells around the corpse in which the belongings land.</summary>
        public float ScatterCells { get; }

        /// <summary>True when hardcore may be switched off while in combat.</summary>
        public bool CanDisableHardcoreInCombat { get; }

        /// <summary>True when a death that drops the belongings also switches hardcore off.</summary>
        public bool EndHardcoreOnDeath { get; }

        /// <summary>
        /// Reads the settings from <paramref name="json"/>, reports missing, invalid and unknown
        /// keys through <paramref name="warn"/> and keeps the default for each of them.
        /// </summary>
        /// <param name="json">Text of <c>combat/pvp.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static PvpSettings FromJson(string json, System.Action<string> warn)
        {
            TuningJson source = TuningJson.Parse(json, warn);
            if (source == null)
            {
                return Default;
            }
            PvpSettings settings = new(source);
            source.WarnUnknownKeys();
            return settings;
        }

        private PvpSettings(TuningJson source)
        {
            FlagSecondsAfterAction = source.Float(TuningJson.RootGroup, "flag_seconds_after_action", 300f, 0f);
            HelpFlagsHelper = source.Bool(TuningJson.RootGroup, "help_flags_helper", true);
            DropInventory = source.Bool(HardcoreGroup, "drop_inventory", true);
            DropEquipment = source.Bool(HardcoreGroup, "drop_equipment", true);
            DropGold = source.Bool(HardcoreGroup, "drop_gold", true);
            DropOnAnyDeath = source.Bool(HardcoreGroup, "drop_on_any_death", true);
            LootLifetimeSeconds = source.PositiveFloat(HardcoreGroup, "loot_lifetime_seconds", 600f);
            LootReservedSeconds = source.Float(HardcoreGroup, "loot_reserved_seconds", 0f, 0f);
            ScatterCells = source.Float(HardcoreGroup, "scatter_cells", 2.5f, 0f);
            CanDisableHardcoreInCombat = source.Bool(HardcoreGroup, "can_disable_in_combat", false);
            EndHardcoreOnDeath = source.Bool(HardcoreGroup, "end_on_death", true);
        }
    }
}
