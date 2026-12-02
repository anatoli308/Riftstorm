using System.Collections.Generic;

namespace Riftstorm.Game.Combat
{
    /// <summary>Block of the character window a stat belongs to.</summary>
    public enum StatGroup
    {
        /// <summary>The six spendable primary stats.</summary>
        Attributes = 0,
        /// <summary>Damage, healing, hit, crit and speed.</summary>
        Offense = 1,
        /// <summary>Armour, avoidance and resistances.</summary>
        Defense = 2,
        /// <summary>Health, mana and their regeneration.</summary>
        Resources = 3,
        /// <summary>Movement, loot and experience.</summary>
        Utility = 4,
    }

    /// <summary>Whether the character window lists a stat as its own line.</summary>
    public enum StatWindowRule
    {
        /// <summary>No own line: shown as part of a computed line, as an attribute row, or internal.</summary>
        Hidden = 0,
        /// <summary>Listed only while the effective value is not 0.</summary>
        WhenNonZero = 1,
        /// <summary>Always listed.</summary>
        Always = 2,
    }

    /// <summary>What a stat is: name, description and how it is displayed.</summary>
    public readonly struct StatInfo
    {
        /// <summary>Id of the stat, as in item and spell data.</summary>
        public StatId Id { get; }

        /// <summary>Display name, e.g. on items and in the character window.</summary>
        public string Name { get; }

        /// <summary>One sentence on what the stat does.</summary>
        public string Description { get; }

        /// <summary>True when the value is shown with a percent sign.</summary>
        public bool IsPercent { get; }

        /// <summary>Block of the character window.</summary>
        public StatGroup Group { get; }

        /// <summary>Whether the character window lists the stat as its own line.</summary>
        public StatWindowRule Window { get; }

        /// <summary>Creates the description of one stat.</summary>
        public StatInfo(StatId id, string name, string description, bool isPercent, StatGroup group, StatWindowRule window)
        {
            Id = id;
            Name = name;
            Description = description;
            IsPercent = isPercent;
            Group = group;
            Window = window;
        }
    }

    /// <summary>
    /// The one place that says what each <see cref="StatId"/> is. Character window and item tooltip
    /// take names, descriptions and display rules from here.
    /// </summary>
    public static class StatCatalog
    {
        private const string NoEffect = "Has no effect yet.";
        private const string WeaponSkill = "Raises the hit chance with this kind of weapon.";

        private static readonly StatInfo[] s_ById = new StatInfo[(int)StatId.NumStats];
        private static readonly List<StatInfo> s_All = new((int)StatId.NumStats);

        static StatCatalog()
        {
            const StatGroup attributes = StatGroup.Attributes;
            const StatGroup offense = StatGroup.Offense;
            const StatGroup defense = StatGroup.Defense;
            const StatGroup resources = StatGroup.Resources;
            const StatGroup utility = StatGroup.Utility;
            const StatWindowRule hidden = StatWindowRule.Hidden;
            const StatWindowRule nonZero = StatWindowRule.WhenNonZero;
            const StatWindowRule always = StatWindowRule.Always;

            Add(StatId.Mana, "Mana", "Maximum mana.", false, resources, hidden);
            Add(StatId.Health, "Health", "Maximum health.", false, resources, hidden);
            Add(StatId.ArmorValue, "Armor", "Reduces physical damage taken.", false, defense, hidden);
            Add(StatId.Strength, "Strength", "Gives attack power and melee critical chance.", false, attributes, hidden);
            Add(StatId.Agility, "Agility", "Gives ranged power, dodge and ranged critical chance.", false, attributes, hidden);
            Add(StatId.Willpower, "Willpower", "Gives healing power, heal critical chance, mana and mana regeneration.", false, attributes, hidden);
            Add(StatId.Intelligence, "Intelligence", "Gives spell power, healing power and spell critical chance.", false, attributes, hidden);
            Add(StatId.Courage, "Courage", "Gives parry, resistance to crowd control and to all magic schools.", false, attributes, hidden);
            Add(StatId.Regeneration, "Regeneration", "Health regained per regeneration tick.", false, resources, always);
            Add(StatId.Meditate, "Meditate", "Mana regained per regeneration tick.", false, resources, always);
            Add(StatId.WeaponValue, "Weapon Damage", "Added to the damage of melee weapon hits and physical abilities.", false, offense, hidden);
            Add(StatId.MeleeCooldown, "Melee Attack Interval", "Milliseconds added to the melee attack interval; negative is faster.", false, offense, nonZero);
            Add(StatId.RangedWeaponValue, "Ranged Damage", "Added to the damage of ranged weapon hits.", false, offense, hidden);
            Add(StatId.RangedCooldown, "Ranged Attack Interval", "Milliseconds added to the ranged attack interval; negative is faster.", false, offense, nonZero);
            Add(StatId.MeleeCritical, "Melee Crit", "Critical chance of melee hits.", true, offense, hidden);
            Add(StatId.RangedCritical, "Ranged Crit", "Critical chance of ranged hits.", true, offense, hidden);
            Add(StatId.SpellCritical, "Spell Crit", "Critical chance of spells and heals.", true, offense, hidden);
            Add(StatId.DodgeRating, "Dodge", "Chance to dodge a physical hit.", true, defense, hidden);
            Add(StatId.BlockRating, "Block", "Chance to block a physical hit with a shield.", true, defense, hidden);
            Add(StatId.ParryRating, "Parry", "Chance to parry a physical hit.", true, defense, hidden);
            Add(StatId.ResistFrost, "Frost Resist", "Reduces frost damage taken.", false, defense, hidden);
            Add(StatId.ResistFire, "Fire Resist", "Reduces fire damage taken.", false, defense, hidden);
            Add(StatId.ResistShadow, "Shadow Resist", "Reduces shadow damage taken.", false, defense, hidden);
            Add(StatId.ResistHoly, "Holy Resist", "Reduces holy damage taken.", false, defense, hidden);
            Add(StatId.Bartering, "Bartering", NoEffect, false, utility, nonZero);
            Add(StatId.Lockpicking, "Lockpicking", NoEffect, false, utility, nonZero);
            Add(StatId.Perception, "Perception", NoEffect, false, utility, nonZero);
            Add(StatId.StaffSkill, "Staff Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.MaceSkill, "Mace Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.AxesSkill, "Axe Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.SwordSkill, "Sword Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.RangedSkill, "Ranged Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.DaggerSkill, "Dagger Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.WandSkill, "Wand Skill", WeaponSkill, false, offense, nonZero);
            Add(StatId.ShieldSkill, "Shield Skill", "Raises the block chance with a shield.", false, defense, nonZero);
            Add(StatId.NpcMeleeSkill, "NPC Melee Skill", "Melee hit chance of an NPC.", false, offense, hidden);
            Add(StatId.NpcRangedSkill, "NPC Ranged Skill", "Ranged hit chance of an NPC.", false, offense, hidden);
            Add(StatId.ParryChanceBonus, "Parry Chance", "Chance to parry a physical hit.", true, defense, hidden);
            Add(StatId.BlockChanceBonus, "Block Chance", "Chance to block a physical hit with a shield.", true, defense, hidden);
            Add(StatId.DodgeChanceBonus, "Dodge Chance", "Chance to dodge a physical hit.", true, defense, hidden);
            Add(StatId.Fortitude, "Fortitude", "Gives health, health regeneration and block chance.", false, attributes, hidden);
            Add(StatId.AttackPower, "Attack Power", "Raises the damage of physical hits.", false, offense, always);
            Add(StatId.RangedPower, "Ranged Power", "Raises the damage of hits with a ranged weapon.", false, offense, always);
            Add(StatId.SpellPower, "Spell Power", "Raises magic damage.", false, offense, always);
            Add(StatId.HealingPower, "Healing Power", "Raises healing done.", false, offense, always);
            Add(StatId.CriticalDamage, "Critical Damage", "Raises the damage and healing of critical hits.", true, offense, hidden);
            Add(StatId.HitRating, "Hit Chance", "Raises the chance to hit with attacks and spells.", true, offense, hidden);
            Add(StatId.AttackSpeed, "Attack Speed", "Faster auto-attacks.", true, offense, nonZero);
            Add(StatId.CastSpeed, "Cast Speed", "Shorter cast times.", true, offense, nonZero);
            Add(StatId.CooldownReduction, "Cooldown Reduction", "Shorter ability cooldowns.", true, offense, nonZero);
            Add(StatId.LifeSteal, "Life Steal", "Returns part of direct physical damage dealt as health.", true, offense, nonZero);
            Add(StatId.ManaSteal, "Mana Steal", "Returns part of direct physical damage dealt as mana.", true, offense, nonZero);
            Add(StatId.Thorns, "Thorns", "Damages melee attackers that hit you.", false, defense, nonZero);
            Add(StatId.MoveSpeed, "Movement Speed", "Faster movement.", true, utility, always);
            Add(StatId.MagicFind, "Magic Find", "Raises the chance that dropped gear is of higher quality.", true, utility, always);
            Add(StatId.GoldFind, "Gold Find", "More gold from your kills.", true, utility, always);
            Add(StatId.ExperienceBonus, "Experience Gain", "More experience from kills.", true, utility, always);
            Add(StatId.ResistAll, "All Resistances", "Reduces damage taken from every magic school.", false, defense, hidden);
            Add(StatId.HealthPercent, "Maximum Health", "Raises maximum health by a percentage.", true, resources, nonZero);
            Add(StatId.ManaPercent, "Maximum Mana", "Raises maximum mana by a percentage.", true, resources, nonZero);
        }

        /// <summary>Every stat in id order.</summary>
        public static IReadOnlyList<StatInfo> All => s_All;

        /// <summary>Description of <paramref name="stat"/>; <c>false</c> for ids without an entry.</summary>
        public static bool TryGet(StatId stat, out StatInfo info)
        {
            int index = (int)stat;
            if (index > 0 && index < s_ById.Length && s_ById[index].Name != null)
            {
                info = s_ById[index];
                return true;
            }
            info = default;
            return false;
        }

        /// <summary>Display name of a stat id of the item data; <c>"Stat #n"</c> for an unknown id.</summary>
        /// <param name="statType">Stat type of a template or affix.</param>
        public static string Name(int statType)
        {
            return TryGet((StatId)statType, out StatInfo info) ? info.Name : $"Stat #{statType}";
        }

        /// <summary>True when values of the stat are shown with a percent sign.</summary>
        /// <param name="statType">Stat type of a template or affix.</param>
        public static bool IsPercent(int statType)
        {
            return TryGet((StatId)statType, out StatInfo info) && info.IsPercent;
        }

        private static void Add(StatId id, string name, string description, bool isPercent, StatGroup group, StatWindowRule window)
        {
            StatInfo info = new(id, name, description, isPercent, group, window);
            s_ById[(int)id] = info;
            s_All.Add(info);
        }
    }
}
