using System.Globalization;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Loot;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Vendors;
using Riftstorm.Game.Vendors;
using Riftstorm.Gameplay.Combat;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Feeds <see cref="ItemTooltipText"/> with the local player and the loaded catalogs and shows
    /// the result in a <see cref="TooltipPanel"/>. One instance per HUD that shows items.
    /// </summary>
    internal sealed class ItemTooltipSource
    {
        private readonly ItemTooltipContext m_Context = new();
        private PlayerProgression m_Progression;
        private UnitStats m_Caster;
        private PlayerVendor m_Vendor;

        /// <summary>Creates the source with the shipped colour table and catalogs.</summary>
        public ItemTooltipSource()
        {
            m_Context.QualityColor = QualityColor;
            m_Context.UseDescription = UseDescription;
            m_Context.WeaponLine = WeaponLine;
            m_Context.BaseArmor = ItemBaseStats.ArmorOf;
        }

        /// <summary>Colour of an item quality: the one table of <see cref="LootConfig.QualityColor"/>.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public static Color QualityColor(int quality) => LootConfigLoader.Load().QualityColor(quality);

        /// <summary>Takes level, class, spell numbers and the vendor trade from <paramref name="player"/>.</summary>
        /// <param name="player">Local player object; <c>null</c> unbinds.</param>
        public void Bind(NetworkObject player)
        {
            m_Progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            m_Caster = player != null ? player.GetComponent<UnitStats>() : null;
            m_Vendor = player != null ? player.GetComponent<PlayerVendor>() : null;
        }

        /// <summary>
        /// Shows the tooltip of <paramref name="instance"/> next to <paramref name="anchor"/>; hides it for an unknown item.
        /// While the player trades with a vendor the last line is what the vendor pays for the stack.
        /// </summary>
        /// <param name="panel">Tooltip overlay of the HUD.</param>
        /// <param name="instance">Item instance to describe.</param>
        /// <param name="count">Pieces in the stack.</param>
        /// <param name="anchor">World bound of the hovered element.</param>
        /// <param name="priceLine">Last line instead of the sell value, e.g. the price of a vendor's offer; <c>null</c> for an item the player owns.</param>
        public void Show(TooltipPanel panel, in ItemInstance instance, int count, Rect anchor, string priceLine = null)
        {
            if (panel == null)
            {
                return;
            }
            ItemTemplate template = instance.IsEmpty ? null : ItemCatalogLoader.GetTemplateOrNull(instance.TemplateId);
            if (template == null)
            {
                panel.Hide();
                return;
            }
            m_Context.PlayerLevel = m_Progression != null ? m_Progression.Level : int.MaxValue;
            m_Context.PriceLine = priceLine ?? SellLineOrNull(template, instance, count);
            ItemTooltipContent content = ItemTooltipText.Build(template, instance, count, m_Context);
            panel.Show(content.Name, content.Meta, content.Description, anchor, TooltipPlacement.Above);
        }

        private string SellLineOrNull(ItemTemplate template, in ItemInstance instance, int count)
        {
            if (m_Vendor == null || !m_Vendor.Session.IsOpen)
            {
                return null;
            }
            return VendorHudText.SellLine(VendorPrices.SellPrice(template, instance, Mathf.Max(1, count), VendorSettings.Current));
        }

        private string UseDescription(int spellEntry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            if (spell == null)
            {
                return null;
            }
            string description = TooltipPanel.GetSpellDescription(spell, m_Caster);
            return string.IsNullOrWhiteSpace(description) ? spell.Name : description;
        }

        /// <summary>Base damage of the item (model damage scaled by item level and quality), interval and damage per second; an item in a tooltip need not be equipped.</summary>
        private static string WeaponLine(ItemTemplate template)
        {
            if (template.WeaponType <= 0 || string.IsNullOrEmpty(template.Model))
            {
                return null;
            }
            WeaponCatalog catalog = ServiceLocator.Get<WeaponCatalogLoader>()?.GetCached();
            if (catalog == null || !catalog.TryGet(template.Model, out WeaponDefinition weapon) || weapon == null)
            {
                return null;
            }
            float interval = SwingTimerRules.WeaponIntervalSeconds(weapon);
            string seconds = interval.ToString("0.00", CultureInfo.InvariantCulture);
            int damage = ItemBaseStats.WeaponDamageOf(template, weapon.BaseDamage);
            string perSecond = (damage / interval).ToString("0.0", CultureInfo.InvariantCulture);
            return $"Damage {damage}  ({seconds}s)  {perSecond} DPS";
        }
    }
}
