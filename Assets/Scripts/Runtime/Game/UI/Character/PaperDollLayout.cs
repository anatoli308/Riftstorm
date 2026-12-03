using System;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.UI.Character
{
    /// <summary>
    /// Geometry of the paper doll of the character window: the preview in the middle, a column of
    /// slots on each side and the weapon row centred below. Positions are relative to the top-left
    /// corner of the doll area. Pure.
    /// </summary>
    public static class PaperDollLayout
    {
        private static readonly EquipSlot[] s_LeftColumn =
            { EquipSlot.Helm, EquipSlot.Amulet, EquipSlot.Chest, EquipSlot.Belt, EquipSlot.Legs };

        private static readonly EquipSlot[] s_RightColumn =
            { EquipSlot.Hands, EquipSlot.Ring1, EquipSlot.Ring2, EquipSlot.Boots };

        private static readonly EquipSlot[] s_BottomRow =
            { EquipSlot.MainHand, EquipSlot.Offhand, EquipSlot.Ranged };

        /// <summary>Slots of the left column, top to bottom.</summary>
        public static ReadOnlySpan<EquipSlot> LeftColumn => s_LeftColumn;

        /// <summary>Slots of the right column, top to bottom.</summary>
        public static ReadOnlySpan<EquipSlot> RightColumn => s_RightColumn;

        /// <summary>Slots of the weapon row, left to right.</summary>
        public static ReadOnlySpan<EquipSlot> BottomRow => s_BottomRow;

        /// <summary>Width of the doll area: both slot columns, the preview and the gaps between them.</summary>
        public static float Width(float slotSize, float columnGap, float previewWidth)
        {
            return 2f * (slotSize + columnGap) + previewWidth;
        }

        /// <summary>Height of the slot columns and of the preview between them.</summary>
        public static float ColumnHeight(float slotSize, float slotSpacing)
        {
            return s_LeftColumn.Length * slotSize + (s_LeftColumn.Length - 1) * slotSpacing;
        }

        /// <summary>Height of the doll area: the columns and the weapon row below them.</summary>
        public static float Height(float slotSize, float slotSpacing)
        {
            return ColumnHeight(slotSize, slotSpacing) + slotSpacing + slotSize;
        }

        /// <summary>Rectangle of the character preview between the two columns.</summary>
        public static Rect PreviewRect(float slotSize, float slotSpacing, float columnGap, float previewWidth)
        {
            return new Rect(slotSize + columnGap, 0f, previewWidth, ColumnHeight(slotSize, slotSpacing));
        }

        /// <summary>Top-left corner of <paramref name="slot"/>; false for a slot the doll does not show.</summary>
        public static bool TryGetSlotPosition(EquipSlot slot, float slotSize, float slotSpacing, float columnGap,
            float previewWidth, out Vector2 position)
        {
            float step = slotSize + slotSpacing;
            int index = Array.IndexOf(s_LeftColumn, slot);
            if (index >= 0)
            {
                position = new Vector2(0f, index * step);
                return true;
            }
            index = Array.IndexOf(s_RightColumn, slot);
            if (index >= 0)
            {
                position = new Vector2(slotSize + 2f * columnGap + previewWidth, index * step);
                return true;
            }
            index = Array.IndexOf(s_BottomRow, slot);
            if (index >= 0)
            {
                float rowWidth = s_BottomRow.Length * slotSize + (s_BottomRow.Length - 1) * slotSpacing;
                float left = (Width(slotSize, columnGap, previewWidth) - rowWidth) * 0.5f;
                position = new Vector2(left + index * step, ColumnHeight(slotSize, slotSpacing) + slotSpacing);
                return true;
            }
            position = default;
            return false;
        }

        /// <summary>Name an empty equipment slot shows.</summary>
        public static string SlotLabel(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Helm: return "Head";
                case EquipSlot.Amulet: return "Neck";
                case EquipSlot.Chest: return "Chest";
                case EquipSlot.Belt: return "Waist";
                case EquipSlot.Legs: return "Legs";
                case EquipSlot.Boots: return "Feet";
                case EquipSlot.Hands: return "Hands";
                case EquipSlot.Ring1:
                case EquipSlot.Ring2: return "Ring";
                case EquipSlot.MainHand: return "Main Hand";
                case EquipSlot.Offhand: return "Off Hand";
                case EquipSlot.Ranged: return "Ranged";
                default: return string.Empty;
            }
        }
    }
}
