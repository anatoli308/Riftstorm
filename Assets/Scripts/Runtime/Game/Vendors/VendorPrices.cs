using System;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Prices of the vendor trade. The buy rule is the original one (sell price x the item's
    /// <c>buy_cost_ratio</c>); the sell value grows with the rolled modifiers of an item. Pure.
    /// </summary>
    public static class VendorPrices
    {
        private const double PercentToFactor = 0.01;
        private const int LowestPrice = 1;
        // Stellen, auf die vor dem Runden auf Gold geglaettet wird (59.6 x 5 soll 298 bleiben).
        private const int RoundingDigits = 3;

        /// <summary>
        /// Value of one piece: the template's <c>sell_price</c>, or for items without one the
        /// fallback per item level and quality, raised by the share per rolled modifier. 0 = worthless.
        /// </summary>
        /// <param name="template">Item template; may be <c>null</c>.</param>
        /// <param name="instance">Instance with its modifiers.</param>
        /// <param name="settings">Vendor settings.</param>
        public static double UnitValue(ItemTemplate template, in ItemInstance instance, VendorSettings settings)
        {
            if (template == null)
            {
                return 0.0;
            }
            double value = template.SellPrice > 0f
                ? Math.Round(template.SellPrice, RoundingDigits)
                : settings.UnpricedValuePerLevel * ItemBaseStatRules.ItemLevel(template) * Math.Max(1, template.Quality);
            return value * (1.0 + (settings.AffixValuePercent * PercentToFactor * instance.AffixCount));
        }

        /// <summary>
        /// Gold a vendor pays for <paramref name="count"/> pieces: value x sell factor, rounded down,
        /// at least 1 for anything of value. 0 = the item cannot be sold.
        /// </summary>
        /// <param name="template">Item template; may be <c>null</c>.</param>
        /// <param name="instance">Instance with its modifiers.</param>
        /// <param name="count">Pieces sold.</param>
        /// <param name="settings">Vendor settings.</param>
        public static int SellPrice(ItemTemplate template, in ItemInstance instance, int count, VendorSettings settings)
        {
            double value = UnitValue(template, instance, settings) * settings.SellPriceFactor;
            if (value <= 0.0 || count <= 0)
            {
                return 0;
            }
            return ToGold(Math.Floor(Math.Round(value * count, RoundingDigits)));
        }

        /// <summary>
        /// Gold a vendor asks for <paramref name="count"/> pieces: value x the item's buy cost
        /// ratio (or the multiplier of the settings) x <paramref name="priceFactor"/>, rounded up,
        /// at least 1.
        /// </summary>
        /// <param name="template">Item template; may be <c>null</c>.</param>
        /// <param name="instance">Instance with its modifiers.</param>
        /// <param name="count">Pieces bought.</param>
        /// <param name="priceFactor">Factor of the random row; 1 for fixed goods.</param>
        /// <param name="settings">Vendor settings.</param>
        public static int BuyPrice(ItemTemplate template, in ItemInstance instance, int count, float priceFactor, VendorSettings settings)
        {
            if (template == null || count <= 0)
            {
                return 0;
            }
            double ratio = settings.UseItemBuyCostRatio && template.BuyCostRatio > 0 ? template.BuyCostRatio : settings.BuyPriceMultiplier;
            double factor = priceFactor > 0f ? priceFactor : 1.0;
            return ToGold(Math.Ceiling(Math.Round(UnitValue(template, instance, settings) * ratio * factor * count, RoundingDigits)));
        }

        /// <summary>
        /// Gold a vendor asks for <paramref name="count"/> pieces of a fixed good: the price of its
        /// row when it names one, else <see cref="BuyPrice"/> without rolled modifiers.
        /// </summary>
        /// <param name="template">Item template; may be <c>null</c>.</param>
        /// <param name="rowPrice">Gold for one piece from the vendor row; 0 or less = none.</param>
        /// <param name="count">Pieces bought.</param>
        /// <param name="settings">Vendor settings.</param>
        public static int FixedBuyPrice(ItemTemplate template, int rowPrice, int count, VendorSettings settings)
        {
            if (template == null || count <= 0)
            {
                return 0;
            }
            return rowPrice > 0
                ? ToGold((double)rowPrice * count)
                : BuyPrice(template, ItemInstance.FromTemplate(template.Entry), count, 1f, settings);
        }

        private static int ToGold(double amount)
        {
            return (int)Math.Clamp(amount, LowestPrice, GoldRules.MaxGold);
        }
    }
}
