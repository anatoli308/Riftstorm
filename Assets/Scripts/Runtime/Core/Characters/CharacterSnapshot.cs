using System.Collections.Generic;
using Newtonsoft.Json;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// Everything a character owns, as the account service stores it (one JSON object per character).
    /// Plain data: name, gender and head are identity of the account service and not part of it.
    /// Written and read by <see cref="CharacterSnapshotCodec"/>; lists are never <c>null</c> after reading.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class CharacterSnapshot
    {
        /// <summary>Format version this code writes and the newest it reads.</summary>
        public const int CurrentVersion = 1;

        /// <summary>Value of <see cref="Health"/> and <see cref="Mana"/> for "full".</summary>
        public const int FullVital = -1;

        /// <summary>Format version of this snapshot.</summary>
        [JsonProperty("version")]
        public int Version { get; set; } = CurrentVersion;

        /// <summary>Character level.</summary>
        [JsonProperty("level")]
        public int Level { get; set; } = 1;

        /// <summary>Experience within the level.</summary>
        [JsonProperty("experience")]
        public int Experience { get; set; }

        /// <summary>Unspent stat points.</summary>
        [JsonProperty("stat_points")]
        public int StatPoints { get; set; }

        /// <summary>Unspent skill points.</summary>
        [JsonProperty("skill_points")]
        public int SkillPoints { get; set; }

        /// <summary>Unspent talent points.</summary>
        [JsonProperty("talent_points")]
        public int TalentPoints { get; set; }

        /// <summary>Stat points spent per primary stat, by the stat's data key (e.g. <c>strength</c>).</summary>
        [JsonProperty("spent_stats")]
        public Dictionary<string, int> SpentStats { get; set; } = new();

        /// <summary>Known abilities with their rank.</summary>
        [JsonProperty("spells")]
        public List<SnapshotSpell> Spells { get; set; } = new();

        /// <summary>Gold balance.</summary>
        [JsonProperty("gold")]
        public int Gold { get; set; }

        /// <summary>Current health; <see cref="FullVital"/> = full, 0 = the character was dead.</summary>
        [JsonProperty("health")]
        public int Health { get; set; } = FullVital;

        /// <summary>Current mana; <see cref="FullVital"/> = full.</summary>
        [JsonProperty("mana")]
        public int Mana { get; set; } = FullVital;

        /// <summary>Equipped bags by bag slot.</summary>
        [JsonProperty("bags")]
        public List<SnapshotSlotItem> Bags { get; set; } = new();

        /// <summary>Filled inventory slots, addressed relative to their container.</summary>
        [JsonProperty("inventory")]
        public List<SnapshotStack> Inventory { get; set; } = new();

        /// <summary>Equipped items by equipment slot number.</summary>
        [JsonProperty("equipment")]
        public List<SnapshotSlotItem> Equipment { get; set; } = new();

        /// <summary>Where the character stands; <c>null</c> = the start position.</summary>
        [JsonProperty("position")]
        public SnapshotPosition Position { get; set; }

        /// <summary>The player switched PvP on.</summary>
        [JsonProperty("pvp_enabled")]
        public bool PvpEnabled { get; set; }

        /// <summary>Hardcore PvP is on.</summary>
        [JsonProperty("hardcore_enabled")]
        public bool HardcoreEnabled { get; set; }
    }

    /// <summary>A known ability of a <see cref="CharacterSnapshot"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotSpell
    {
        /// <summary>Entry of the spell.</summary>
        [JsonProperty("entry")]
        public int Entry { get; set; }

        /// <summary>Rank of the ability.</summary>
        [JsonProperty("rank")]
        public int Rank { get; set; } = 1;
    }

    /// <summary>One affix of a <see cref="SnapshotItem"/>.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotAffix
    {
        /// <summary>Affix slot of the instance: 0..2 prefixes, 3..5 suffixes.</summary>
        [JsonProperty("slot")]
        public int Slot { get; set; }

        /// <summary>Entry of the affix.</summary>
        [JsonProperty("id")]
        public int Id { get; set; }

        /// <summary>Roll of the affix, 0..100.</summary>
        [JsonProperty("score")]
        public int Score { get; set; }
    }

    /// <summary>An item instance of a <see cref="CharacterSnapshot"/>: template plus its rolls.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotItem
    {
        /// <summary>Entry of the item template.</summary>
        [JsonProperty("template")]
        public int Template { get; set; }

        /// <summary>Rarity of the instance (numeric value of the game's rarity).</summary>
        [JsonProperty("rarity", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Rarity { get; set; }

        /// <summary>Affixes of the instance; <c>null</c> or empty without any.</summary>
        [JsonProperty("affixes")]
        public List<SnapshotAffix> Affixes { get; set; }

        /// <summary>Gem of each socket, 0 = empty; <c>null</c> without any gem.</summary>
        [JsonProperty("gems")]
        public int[] Gems { get; set; }

        /// <summary>Enchant level.</summary>
        [JsonProperty("enchant", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public int Enchant { get; set; }
    }

    /// <summary>An item in a numbered slot: an equipped item (equipment slot) or an equipped bag (bag slot).</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotSlotItem
    {
        /// <summary>Equipment slot number or bag slot.</summary>
        [JsonProperty("slot")]
        public int Slot { get; set; }

        /// <summary>The item.</summary>
        [JsonProperty("item")]
        public SnapshotItem Item { get; set; }
    }

    /// <summary>
    /// A filled inventory slot. Slots are addressed by container, so the content of a bag stays
    /// in that bag when another bag is missing at restore time.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotStack
    {
        /// <summary>Value of <see cref="Bag"/> for the backpack.</summary>
        public const int Backpack = -1;

        /// <summary>Container of the slot: <see cref="Backpack"/> or the bag slot of an equipped bag.</summary>
        [JsonProperty("bag")]
        public int Bag { get; set; } = Backpack;

        /// <summary>Position inside the container.</summary>
        [JsonProperty("slot")]
        public int Slot { get; set; }

        /// <summary>Number of pieces.</summary>
        [JsonProperty("count")]
        public int Count { get; set; } = 1;

        /// <summary>The item.</summary>
        [JsonProperty("item")]
        public SnapshotItem Item { get; set; }
    }

    /// <summary>Position of a character: a map and a map position in cells.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SnapshotPosition
    {
        /// <summary>Id of the map.</summary>
        [JsonProperty("map")]
        public int Map { get; set; }

        /// <summary>Map position along x in cells.</summary>
        [JsonProperty("x")]
        public float X { get; set; }

        /// <summary>Map position along y in cells.</summary>
        [JsonProperty("y")]
        public float Y { get; set; }
    }
}
