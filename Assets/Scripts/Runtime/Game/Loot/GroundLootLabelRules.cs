using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>Pure rules of the name labels above loot: text, placement and overlap avoidance.</summary>
    public static class GroundLootLabelRules
    {
        /// <summary>Unit shown behind an amount of gold.</summary>
        public const string GoldUnit = "Gold";

        /// <summary>Name shown for an item whose template is unknown.</summary>
        public const string UnknownItemName = "Item";

        /// <summary>Label text: "37 Gold" for gold, "Name (3)" for a stack, else the item name.</summary>
        /// <param name="itemName">Name of the item template; ignored for gold.</param>
        /// <param name="count">Number of items.</param>
        /// <param name="gold">Amount of gold; above 0 the entry is gold.</param>
        public static string Text(string itemName, int count, int gold)
        {
            if (gold > 0)
            {
                return gold.ToString() + " " + GoldUnit;
            }
            string name = string.IsNullOrEmpty(itemName) ? UnknownItemName : itemName;
            return count > 1 ? name + " (" + count.ToString() + ")" : name;
        }

        /// <summary>
        /// Label rectangle in GUI coordinates (Y grows downward): centred on the item, its bottom
        /// edge <paramref name="margin"/> above the item's ground position.
        /// </summary>
        /// <param name="anchor">Ground position of the item in GUI coordinates.</param>
        /// <param name="textSize">Size of the text.</param>
        /// <param name="margin">Distance between the anchor and the bottom edge.</param>
        /// <param name="paddingX">Horizontal padding around the text.</param>
        /// <param name="paddingY">Vertical padding around the text.</param>
        public static Rect Place(Vector2 anchor, Vector2 textSize, float margin, float paddingX, float paddingY)
        {
            float width = textSize.x + paddingX * 2f;
            float height = textSize.y + paddingY * 2f;
            return new Rect(anchor.x - width * 0.5f, anchor.y - margin - height, width, height);
        }

        /// <summary>
        /// Pushes overlapping labels upward. The label lowest on the screen keeps its place; each
        /// further one moves above every label it would cover. Equal positions keep their index order.
        /// </summary>
        /// <param name="rects">Label rectangles in GUI coordinates; changed in place.</param>
        /// <param name="count">Number of used entries of <paramref name="rects"/>.</param>
        /// <param name="spacing">Gap left between two pushed labels.</param>
        /// <param name="order">Scratch buffer with at least <paramref name="count"/> entries.</param>
        public static void ResolveOverlaps(Rect[] rects, int count, float spacing, int[] order)
        {
            SortLowestFirst(rects, count, order);
            for (int placed = 1; placed < count; placed++)
            {
                int current = order[placed];
                // Jeder Schub geht nach oben; mehr als placed Durchgaenge kann es nicht brauchen.
                for (int pass = 0; pass < placed && PushAbovePlaced(rects, order, placed, current, spacing); pass++)
                {
                }
            }
        }

        private static bool PushAbovePlaced(Rect[] rects, int[] order, int placed, int current, float spacing)
        {
            bool moved = false;
            for (int index = 0; index < placed; index++)
            {
                Rect other = rects[order[index]];
                if (rects[current].Overlaps(other))
                {
                    rects[current].y = other.y - spacing - rects[current].height;
                    moved = true;
                }
            }
            return moved;
        }

        private static void SortLowestFirst(Rect[] rects, int count, int[] order)
        {
            for (int index = 0; index < count; index++)
            {
                int position = index;
                while (position > 0 && rects[order[position - 1]].yMax < rects[index].yMax)
                {
                    order[position] = order[position - 1];
                    position--;
                }
                order[position] = index;
            }
        }
    }
}
