using System.Collections.Generic;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.UI.Inventory
{
    /// <summary>One block of the inventory grid: the backpack or an equipped bag.</summary>
    public readonly struct InventorySection
    {
        /// <summary><see cref="BagLayout.Backpack"/> or the bag slot of the bag.</summary>
        public int Container { get; }

        /// <summary>First inventory slot of the block.</summary>
        public int Start { get; }

        /// <summary>Number of slots of the block.</summary>
        public int Length { get; }

        /// <summary>Creates the block.</summary>
        public InventorySection(int container, int start, int length)
        {
            Container = container;
            Start = start;
            Length = length;
        }
    }

    /// <summary>
    /// Geometry of the inventory grid: a fixed number of columns, the sections in slot-list order
    /// (backpack, then every equipped bag), each starting on a new row below a caption. Pure.
    /// </summary>
    public static class InventoryGridLayout
    {
        private const string CaptionSeparator = " \u2014 ";

        /// <summary>The sections of an inventory in display order; bag slots without a bag are left out.</summary>
        /// <param name="backpackSlots">Slots of the backpack.</param>
        /// <param name="bagSizes">Slots of the bag in each bag slot; 0 = no bag.</param>
        /// <param name="sections">Receives the sections; cleared first.</param>
        public static void CollectSections(int backpackSlots, int[] bagSizes, List<InventorySection> sections)
        {
            sections.Clear();
            if (backpackSlots > 0)
            {
                sections.Add(new InventorySection(BagLayout.Backpack, 0, backpackSlots));
            }
            for (int bagSlot = 0; bagSlot < bagSizes.Length; bagSlot++)
            {
                BagSection section = BagLayout.Section(backpackSlots, bagSizes, bagSlot);
                if (section.Length > 0)
                {
                    sections.Add(new InventorySection(bagSlot, section.Start, section.Length));
                }
            }
        }

        /// <summary>Rows <paramref name="slots"/> slots need with <paramref name="columns"/> columns.</summary>
        public static int Rows(int slots, int columns)
        {
            return slots <= 0 || columns <= 0 ? 0 : (slots + columns - 1) / columns;
        }

        /// <summary>Row and column of the slot at <paramref name="offset"/> inside its section.</summary>
        public static void CellOf(int offset, int columns, out int row, out int column)
        {
            row = offset / columns;
            column = offset % columns;
        }

        /// <summary>Position inside its section of the slot in <paramref name="row"/> and <paramref name="column"/>.</summary>
        public static int OffsetOf(int row, int column, int columns) => row * columns + column;

        /// <summary>Pixels <paramref name="cells"/> slots in a line take, spacing between them included.</summary>
        public static float Extent(int cells, float slotSize, float spacing)
        {
            return cells <= 0 ? 0f : cells * slotSize + (cells - 1) * spacing;
        }

        /// <summary>Top-left corner of a slot relative to the slot area of its section.</summary>
        public static Vector2 SlotPosition(int offset, int columns, float slotSize, float spacing)
        {
            CellOf(offset, columns, out int row, out int column);
            return new Vector2(column * (slotSize + spacing), row * (slotSize + spacing));
        }

        /// <summary>Height of the whole grid: per section a caption and its rows, with <paramref name="sectionSpacing"/> between sections.</summary>
        public static float ContentHeight(IReadOnlyList<InventorySection> sections, int columns, float slotSize,
            float spacing, float captionHeight, float sectionSpacing)
        {
            float height = 0f;
            for (int index = 0; index < sections.Count; index++)
            {
                height += captionHeight + Extent(Rows(sections[index].Length, columns), slotSize, spacing);
            }
            return height + Mathf.Max(0, sections.Count - 1) * sectionSpacing;
        }

        /// <summary>Caption of a section, e.g. "Backpack — 20".</summary>
        public static string Caption(string containerName, int slots) => containerName + CaptionSeparator + slots;
    }
}
