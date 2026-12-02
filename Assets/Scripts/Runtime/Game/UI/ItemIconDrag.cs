using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Pointer handling of an item slot, the approach of <see cref="SpellIconDrag"/>: the slot
    /// captures the pointer on a left press; moving past a small distance drags a ghost icon and
    /// the release reports the drop position, a release without that movement is a click.
    /// A right click is reported on release inside the slot.
    /// </summary>
    internal sealed class ItemIconDrag
    {
        private const float StartDistancePixels = 6f;
        private const float GhostOpacity = 0.85f;
        private const int LeftButton = 0;
        private const int RightButton = 1;

        private readonly VisualElement m_Ghost;
        private readonly float m_IconSize;

        private VisualElement m_Source;
        private Func<Texture2D> m_GetIcon;
        private Action m_OnClicked;
        private Action<Vector2, bool> m_OnDropped;
        private Func<bool, bool> m_CanDrag;
        private Vector2 m_PressPosition;
        private int m_PointerId = -1;
        private bool m_Dragging;

        /// <summary>
        /// Creates the helper. The ghost icon hangs on <paramref name="overlayRoot"/>, which must
        /// cover the whole screen so pointer coordinates apply directly.
        /// </summary>
        /// <param name="overlayRoot">Full-screen element of the HUD document.</param>
        /// <param name="iconSize">Edge length of the ghost icon.</param>
        public ItemIconDrag(VisualElement overlayRoot, float iconSize)
        {
            m_IconSize = iconSize;
            m_Ghost = new VisualElement { name = "item-drag-ghost" };
            m_Ghost.style.position = Position.Absolute;
            m_Ghost.style.width = iconSize;
            m_Ghost.style.height = iconSize;
            m_Ghost.style.opacity = GhostOpacity;
            m_Ghost.style.display = DisplayStyle.None;
            m_Ghost.pickingMode = PickingMode.Ignore;
            overlayRoot.Add(m_Ghost);
        }

        /// <summary>True while a ghost icon follows the pointer.</summary>
        public bool IsDragging => m_Dragging;

        /// <summary>Makes <paramref name="source"/> an item slot.</summary>
        /// <param name="source">Slot element.</param>
        /// <param name="hasItem">Evaluated on press; false = the slot reacts to nothing.</param>
        /// <param name="getIcon">Icon of the item for the ghost; may return <c>null</c>.</param>
        /// <param name="onClicked">Left click without dragging.</param>
        /// <param name="onRightClicked">Right click; may be <c>null</c>.</param>
        /// <param name="onDropped">End of a drag: panel position of the release and whether Shift was held.</param>
        /// <param name="canDrag">Asked when a drag would start, with whether Shift is held; false keeps the press a click. <c>null</c> = always.</param>
        public void Register(VisualElement source, Func<bool> hasItem, Func<Texture2D> getIcon, Action onClicked,
            Action onRightClicked, Action<Vector2, bool> onDropped, Func<bool, bool> canDrag = null)
        {
            source.RegisterCallback<PointerDownEvent>(evt => OnPointerDown(evt, source, hasItem, getIcon, onClicked, onDropped, canDrag));
            source.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            source.RegisterCallback<PointerUpEvent>(evt => OnPointerUp(evt, source, hasItem, onRightClicked));
            source.RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
        }

        private void OnPointerDown(PointerDownEvent evt, VisualElement source, Func<bool> hasItem, Func<Texture2D> getIcon,
            Action onClicked, Action<Vector2, bool> onDropped, Func<bool, bool> canDrag)
        {
            if (evt.button != LeftButton || m_PointerId >= 0 || !hasItem())
            {
                return;
            }
            m_Source = source;
            m_GetIcon = getIcon;
            m_OnClicked = onClicked;
            m_OnDropped = onDropped;
            m_CanDrag = canDrag;
            m_PressPosition = evt.position;
            m_PointerId = evt.pointerId;
            source.CapturePointer(evt.pointerId);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != m_PointerId)
            {
                return;
            }
            Vector2 position = evt.position;
            if (!m_Dragging)
            {
                if ((position - m_PressPosition).sqrMagnitude < StartDistancePixels * StartDistancePixels)
                {
                    return;
                }
                if (m_CanDrag != null && !m_CanDrag(evt.shiftKey))
                {
                    return;
                }
                m_Dragging = true;
                Texture2D icon = m_GetIcon?.Invoke();
                m_Ghost.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.Null);
                m_Ghost.style.backgroundColor = icon != null ? new StyleColor(StyleKeyword.Initial) : new StyleColor(HudStyle.SlotBackground);
                m_Ghost.style.display = DisplayStyle.Flex;
                m_Ghost.BringToFront();
            }
            m_Ghost.style.left = position.x - m_IconSize * 0.5f;
            m_Ghost.style.top = position.y - m_IconSize * 0.5f;
        }

        private void OnPointerUp(PointerUpEvent evt, VisualElement source, Func<bool> hasItem, Action onRightClicked)
        {
            if (evt.button == RightButton && m_PointerId < 0)
            {
                if (onRightClicked != null && hasItem() && source.worldBound.Contains(evt.position))
                {
                    onRightClicked();
                }
                return;
            }
            if (evt.pointerId != m_PointerId || evt.button != LeftButton)
            {
                return;
            }
            bool dropped = m_Dragging;
            Action onClicked = m_OnClicked;
            Action<Vector2, bool> onDropped = m_OnDropped;
            Vector2 position = evt.position;
            bool shift = evt.shiftKey;

            Cancel();
            if (dropped)
            {
                onDropped?.Invoke(position, shift);
            }
            else
            {
                onClicked?.Invoke();
            }
        }

        /// <summary>Ends a press or drag without reporting a click or a drop, e.g. when the window closes.</summary>
        public void Cancel()
        {
            if (m_PointerId < 0)
            {
                return;
            }
            int pointerId = m_PointerId;
            VisualElement source = m_Source;

            m_PointerId = -1;
            m_Source = null;
            m_GetIcon = null;
            m_OnClicked = null;
            m_OnDropped = null;
            m_CanDrag = null;
            m_Dragging = false;
            m_Ghost.style.display = DisplayStyle.None;

            if (source != null && source.HasPointerCapture(pointerId))
            {
                source.ReleasePointer(pointerId);
            }
        }
    }
}
