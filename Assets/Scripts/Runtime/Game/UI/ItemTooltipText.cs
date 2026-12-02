using System;
using System.Globalization;
using System.Text;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>What an item tooltip needs to know about the viewer and the data behind the item.</summary>
    public sealed class ItemTooltipContext
    {
        /// <summary>Level of the viewing character; requirements above it are shown in red.</summary>
        public int PlayerLevel = int.MaxValue;

        /// <summary>Class id of the viewing character; 0 when unknown (no class is marked wrong).</summary>
        public int PlayerClassId;

        /// <summary>Resolves an affix id, as the stat aggregation does.</summary>
        public Func<int, ItemAffix> FindAffix = ItemAffixStats.FindInCatalog;

        /// <summary>Colour of a quality (1..6); white when unset.</summary>
        public Func<int, Color> QualityColor;

        /// <summary>Description of the spell an item casts when used; unset or empty hides the line.</summary>
        public Func<int, string> UseDescription;

        /// <summary>Damage line of a weapon template; unset or empty hides the line.</summary>
        public Func<ItemTemplate, string> WeaponLine;
    }

    /// <summary>The three text blocks of a tooltip (<see cref="TooltipPanel.Show"/>); lines carry rich-text colours.</summary>
    public readonly struct ItemTooltipContent
    {
        /// <summary>Item name with its affix names, in the quality colour.</summary>
        public readonly string Name;

        /// <summary>Quality label, slot and item level.</summary>
        public readonly string Meta;

        /// <summary>Stats, affix bonuses, requirements, use effect, stack and price, one per line.</summary>
        public readonly string Description;

        /// <summary>Creates the content from its three blocks.</summary>
        public ItemTooltipContent(string name, string meta, string description)
        {
            Name = name;
            Meta = meta;
            Description = description;
        }
    }

    /// <summary>
    /// Builds the tooltip of an item instance: the name with its rolled affixes in the quality
    /// colour, the template stats, each affix bonus as its own line (through
    /// <see cref="ItemAffixStats.Accumulate"/>, the code the stat aggregation uses), requirements,
    /// use effect, stack and price. Pure text; inventory, character window and loot share it.
    /// </summary>
    public static class ItemTooltipText
    {
        /// <summary>Rich-text colour of rolled affix bonuses.</summary>
        public const string BonusColor = "#1EFF00";

        /// <summary>Rich-text colour of a requirement the viewer does not meet.</summary>
        public const string UnmetColor = "#FF4040";

        /// <summary>Rich-text colour of the use effect.</summary>
        public const string UseColor = "#40D8FF";

        private const string Separator = " \u2022 ";
        private const string SingleNounArticle = "the ";

        /// <summary>Label of a quality: 1 Junk, 2 Common, 3 Uncommon, 4 Rare, 5 Epic, 6 Legendary.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public static string QualityLabel(int quality)
        {
            if (quality >= ItemQuality.Legendary) { return "Legendary"; }
            return quality switch
            {
                ItemQuality.Epic => "Epic",
                ItemQuality.Rare => "Rare",
                ItemQuality.Uncommon => "Uncommon",
                ItemQuality.Common => "Common",
                _ => "Junk",
            };
        }

        /// <summary>
        /// Name of an instance as the item data names it: the template name, then "of" and the
        /// names of its affixes. An affix flagged <c>name_single_noun</c> takes the article
        /// ("Chainmail of the Novice"), the others do not ("Chainmail of Burning Light").
        /// </summary>
        /// <param name="template">Template of the item.</param>
        /// <param name="instance">Rolled instance; an empty one gives the plain template name.</param>
        /// <param name="findAffix">Resolves an affix id; unknown ids are left out.</param>
        public static string DisplayName(ItemTemplate template, in ItemInstance instance, Func<int, ItemAffix> findAffix)
        {
            if (template == null)
            {
                return "?";
            }
            string baseName = string.IsNullOrWhiteSpace(template.Name) ? $"#{template.Entry}" : template.Name;
            if (instance.IsEmpty || findAffix == null)
            {
                return baseName;
            }
            StringBuilder name = null;
            for (int affixSlot = 0; affixSlot < RarityRules.MaxAffixSlots; affixSlot++)
            {
                (ushort affixId, byte _) = instance.GetAffix(affixSlot);
                ItemAffix affix = affixId != 0 ? findAffix(affixId) : null;
                if (affix == null || string.IsNullOrWhiteSpace(affix.Name))
                {
                    continue;
                }
                name = name == null ? new StringBuilder(baseName).Append(" of ") : name.Append(" and ");
                name.Append(affix.NameSingleNoun != 0 ? SingleNounArticle : string.Empty).Append(affix.Name);
            }
            return name != null ? name.ToString() : baseName;
        }

        /// <summary>Builds name, meta line and description of an item for <paramref name="context"/>.</summary>
        /// <param name="template">Template of the item; <c>null</c> gives an empty tooltip.</param>
        /// <param name="instance">Rolled instance (affixes); may be empty for a template-only view.</param>
        /// <param name="count">Pieces in the stack; values up to 1 hide the stack line.</param>
        /// <param name="context">Viewer and data access.</param>
        public static ItemTooltipContent Build(ItemTemplate template, in ItemInstance instance, int count, ItemTooltipContext context)
        {
            if (template == null || context == null)
            {
                return new ItemTooltipContent("?", string.Empty, string.Empty);
            }
            Color color = context.QualityColor != null ? context.QualityColor(template.Quality) : Color.white;
            string name = Colored(DisplayName(template, instance, context.FindAffix), "#" + ColorUtility.ToHtmlStringRGB(color));
            return new ItemTooltipContent(name, BuildMeta(template), BuildDescription(template, instance, count, context));
        }

        private static string BuildMeta(ItemTemplate template)
        {
            StringBuilder meta = new(48);
            meta.Append(QualityLabel(template.Quality));
            string slot = SlotLabel(template);
            if (slot.Length > 0)
            {
                meta.Append(Separator).Append(slot);
            }
            if (template.ItemLevel > 0)
            {
                meta.Append(Separator).Append("iLvl ").Append(template.ItemLevel);
            }
            return meta.ToString();
        }

        private static string BuildDescription(ItemTemplate template, in ItemInstance instance, int count, ItemTooltipContext context)
        {
            StringBuilder text = new(192);
            AppendLine(text, context.WeaponLine?.Invoke(template), null);
            AppendStat(text, template.StatType1, template.StatValue1, null);
            AppendStat(text, template.StatType2, template.StatValue2, null);
            AppendStat(text, template.StatType3, template.StatValue3, null);
            AppendStat(text, template.StatType4, template.StatValue4, null);
            if (context.FindAffix != null)
            {
                ItemAffixStats.Accumulate(instance, context.FindAffix, (statType, value) => AppendStat(text, statType, value, BonusColor));
            }
            AppendRequirements(text, template, context);
            if (template.HasUseEffect)
            {
                string use = context.UseDescription?.Invoke(template.Spell1);
                AppendLine(text, string.IsNullOrWhiteSpace(use) ? null : "Use: " + use, UseColor);
            }
            if (template.IsStackable && count > 1)
            {
                AppendLine(text, $"Stack: {count} / {template.StackCount}", null);
            }
            AppendLine(text, template.Description, null);
            if (template.SellPrice > 0f)
            {
                AppendLine(text, "Sell: " + template.SellPrice.ToString("0.##", CultureInfo.InvariantCulture) + " Gold", null);
            }
            return text.ToString();
        }

        private static void AppendRequirements(StringBuilder text, ItemTemplate template, ItemTooltipContext context)
        {
            if (template.RequiredLevel > 1)
            {
                bool unmet = context.PlayerLevel < template.RequiredLevel;
                AppendLine(text, ItemRequirementRules.Message(ItemRequirementResult.LevelTooLow, template), unmet ? UnmetColor : null);
            }
            if (template.RequiredClass > 0)
            {
                bool unmet = context.PlayerClassId > 0 && context.PlayerClassId != template.RequiredClass;
                AppendLine(text, ItemRequirementRules.Message(ItemRequirementResult.WrongClass, template), unmet ? UnmetColor : null);
            }
        }

        private static void AppendStat(StringBuilder text, int statType, int value, string color)
        {
            if (statType <= 0 || value == 0)
            {
                return;
            }
            string sign = value > 0 ? "+" : string.Empty;
            AppendLine(text, sign + value.ToString(CultureInfo.InvariantCulture) + " " + StatLabel(statType), color);
        }

        private static void AppendLine(StringBuilder text, string line, string color)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }
            if (text.Length > 0)
            {
                text.Append('\n');
            }
            text.Append(color != null ? Colored(line, color) : line);
        }

        private static string Colored(string text, string color) => $"<color={color}>{text}</color>";

        private static string SlotLabel(ItemTemplate template)
        {
            if (template.EquipType == EquipType.None)
            {
                return template.HasUseEffect ? "Consumable" : string.Empty;
            }
            EquipSlot slot = template.EquipType.ToEquipSlot();
            return slot switch
            {
                EquipSlot.Ring1 => "Ring",
                EquipSlot.MainHand => "Main Hand",
                EquipSlot.Offhand => "Off Hand",
                _ => Enum.IsDefined(typeof(EquipSlot), slot) ? slot.ToString() : $"Equip #{(int)template.EquipType}",
            };
        }

        /// <summary>Display name of a stat id of the item data (<see cref="StatId"/>).</summary>
        /// <param name="statType">Stat type of a template or affix.</param>
        public static string StatLabel(int statType) => (StatId)statType switch
        {
            StatId.Mana => "Mana",
            StatId.Health => "Health",
            StatId.ArmorValue => "Armor",
            StatId.Strength => "Strength",
            StatId.Agility => "Agility",
            StatId.Willpower => "Willpower",
            StatId.Intelligence => "Intelligence",
            StatId.Courage => "Courage",
            StatId.Regeneration => "Regeneration",
            StatId.Meditate => "Meditate",
            StatId.WeaponValue => "Weapon Damage",
            StatId.RangedWeaponValue => "Ranged Damage",
            StatId.MeleeCritical => "Melee Crit",
            StatId.RangedCritical => "Ranged Crit",
            StatId.SpellCritical => "Spell Crit",
            StatId.DodgeRating => "Dodge",
            StatId.BlockRating => "Block",
            StatId.ParryRating => "Parry",
            StatId.ResistFrost => "Frost Resist",
            StatId.ResistFire => "Fire Resist",
            StatId.ResistShadow => "Shadow Resist",
            StatId.ResistHoly => "Holy Resist",
            StatId.Fortitude => "Fortitude",
            StatId.StaffSkill => "Staff Skill",
            StatId.MaceSkill => "Mace Skill",
            StatId.AxesSkill => "Axe Skill",
            StatId.SwordSkill => "Sword Skill",
            StatId.RangedSkill => "Ranged Skill",
            StatId.DaggerSkill => "Dagger Skill",
            StatId.WandSkill => "Wand Skill",
            StatId.ShieldSkill => "Shield Skill",
            StatId.Bartering => "Bartering",
            StatId.Lockpicking => "Lockpicking",
            StatId.Perception => "Perception",
            _ => $"Stat #{statType}",
        };
    }
}
