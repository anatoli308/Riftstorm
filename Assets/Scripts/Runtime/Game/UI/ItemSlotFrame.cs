using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// The one slot visual of the HUD windows (inventory grid, bag slots, equipment): a dark inset
    /// square with a thin border that lights up under the pointer. <see cref="ItemSlotView"/>
    /// draws the item into it.
    /// </summary>
    internal static class ItemSlotFrame
    {
        private const float BorderWidth = 1f;

        /// <summary>Builds an empty slot of <paramref name="size"/> pixels.</summary>
        /// <param name="name">Element name of the slot.</param>
        /// <param name="size">Edge length in pixels.</param>
        /// <param name="style">Look of the window the slot belongs to.</param>
        public static VisualElement Build(string name, float size, HudWindowStyle style)
        {
            VisualElement slot = new() { name = name };
            slot.style.width = size;
            slot.style.height = size;
            slot.style.flexShrink = 0f;
            slot.style.backgroundColor = new StyleColor(style.Slot);
            HudStyle.ApplyBorder(slot, style.SlotBorder, BorderWidth);
            slot.RegisterCallback<PointerEnterEvent>(_ =>
            {
                slot.style.backgroundColor = new StyleColor(style.SlotHover);
                HudStyle.ApplyBorder(slot, style.Accent, BorderWidth);
            });
            slot.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                slot.style.backgroundColor = new StyleColor(style.Slot);
                HudStyle.ApplyBorder(slot, style.SlotBorder, BorderWidth);
            });
            return slot;
        }
    }
}
