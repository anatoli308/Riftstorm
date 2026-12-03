using System.Globalization;

namespace Riftstorm.Game.UI.Vendors
{
    /// <summary>Texts of the vendor window and of the price lines in item tooltips. Pure.</summary>
    public static class VendorHudText
    {
        /// <summary>Title of the window for a vendor without a name.</summary>
        public const string DefaultTitle = "Vendor";

        /// <summary>Shown instead of the goods when the vendor has nothing to sell.</summary>
        public const string EmptyStock = "This vendor has nothing to sell right now.";

        /// <summary>Tooltip line of an item a vendor does not pay for.</summary>
        public const string CannotBeSold = "Cannot be sold";

        /// <summary>Line below the goods that explains the mouse.</summary>
        public static readonly string Hint = "Click: buy \u2022 Shift+click: buy "
            + VendorWindowRules.BulkBuyCount.ToString(CultureInfo.InvariantCulture) + " \u2022 Right-click an inventory item: sell";

        private const string CaptionSeparator = " \u2014 ";
        private const string GoldUnit = " gold";
        private const int SecondsPerMinute = 60;

        /// <summary>Title of the window: the vendor's name.</summary>
        /// <param name="name">Name of the NPC template; may be empty.</param>
        public static string Title(string name)
        {
            return string.IsNullOrWhiteSpace(name) ? DefaultTitle : name.Trim();
        }

        /// <summary>Line below the title: the vendor's subname, e.g. "Alchemist"; empty when it has none.</summary>
        /// <param name="subname">Subname of the NPC template; may be <c>null</c>.</param>
        public static string Subtitle(string subname)
        {
            return string.IsNullOrWhiteSpace(subname) ? string.Empty : subname.Trim();
        }

        /// <summary>Name of a block of the window.</summary>
        /// <param name="section">Block.</param>
        public static string SectionName(VendorSection section) => section switch
        {
            VendorSection.Goods => "Goods",
            VendorSection.Rolled => "Rolled items",
            VendorSection.Buyback => "Buy back",
            _ => string.Empty,
        };

        /// <summary>Caption of a block, e.g. "Goods — 12".</summary>
        /// <param name="section">Block.</param>
        /// <param name="count">Offers in the block.</param>
        public static string SectionCaption(VendorSection section, int count)
        {
            return SectionName(section) + CaptionSeparator + count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Caption of the rolled items with the time until they are replaced, e.g. "Rolled items — 8 (new stock in 9:41)".</summary>
        /// <param name="count">Rolled items still for sale.</param>
        /// <param name="secondsUntilRestock">Seconds until the restock; 0 or less leaves the time out.</param>
        public static string RolledCaption(int count, float secondsUntilRestock)
        {
            string caption = SectionCaption(VendorSection.Rolled, count);
            return secondsUntilRestock > 0f ? caption + " (new stock in " + Duration(secondsUntilRestock) + ")" : caption;
        }

        /// <summary>Time as minutes and seconds, e.g. "9:41"; started seconds count whole.</summary>
        /// <param name="seconds">Seconds; negative values count as 0.</param>
        public static string Duration(float seconds)
        {
            int whole = seconds > 0f ? (int)System.Math.Ceiling(seconds) : 0;
            return (whole / SecondsPerMinute).ToString(CultureInfo.InvariantCulture) + ":"
                + (whole % SecondsPerMinute).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Price below a slot: the plain number.</summary>
        /// <param name="price">Gold asked.</param>
        public static string Price(int price) => price.ToString(CultureInfo.InvariantCulture);

        /// <summary>The player's gold in the header of the window.</summary>
        /// <param name="gold">Gold of the player.</param>
        public static string Gold(int gold) => gold.ToString(CultureInfo.InvariantCulture);

        /// <summary>Tooltip line of something the vendor sells, e.g. "Price: 15 gold"; red when the player cannot pay it.</summary>
        /// <param name="price">Gold asked.</param>
        /// <param name="affordable">The player's gold pays the price.</param>
        public static string PriceLine(int price, bool affordable)
        {
            string line = "Price: " + Price(price) + GoldUnit;
            return affordable ? line : "<color=" + ItemTooltipText.UnmetColor + ">" + line + "</color>";
        }

        /// <summary>Tooltip line of an inventory item while trading, e.g. "Sell: 25 gold" for the stack.</summary>
        /// <param name="price">Gold the vendor pays for the stack; 0 = he does not buy it.</param>
        public static string SellLine(int price)
        {
            return price > 0 ? "Sell: " + Price(price) + GoldUnit : CannotBeSold;
        }
    }
}
