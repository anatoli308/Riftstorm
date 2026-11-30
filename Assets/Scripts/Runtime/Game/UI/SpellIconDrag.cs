using System;
using Riftstorm.Game.Spells;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Zieht ein Spell-Icon mit gedrueckter linker Maustaste aus einem Slot heraus:
    /// ein Geister-Icon folgt dem Zeiger, beim Loslassen erhaelt der Besitzer
    /// Spell und Zeigerposition. Ein Klick ohne Bewegung loest nichts aus.
    /// </summary>
    internal sealed class SpellIconDrag
    {
        private const float StartDistancePixels = 6f;
        private const float GhostOpacity = 0.85f;

        private readonly VisualElement m_Ghost;
        private readonly float m_IconSize;

        private VisualElement m_Source;
        private Action<int, Vector2> m_OnDropped;
        private Vector2 m_PressPosition;
        private int m_SpellEntry;
        private int m_PointerId = -1;
        private bool m_Dragging;

        /// <summary>
        /// Erzeugt den Zieh-Helfer. Das Geister-Icon haengt an <paramref name="overlayRoot"/>,
        /// das den ganzen Bildschirm abdecken muss, damit Zeigerkoordinaten direkt gelten.
        /// </summary>
        public SpellIconDrag(VisualElement overlayRoot, float iconSize)
        {
            m_IconSize = iconSize;
            m_Ghost = new VisualElement { name = "spell-drag-ghost" };
            m_Ghost.style.position = Position.Absolute;
            m_Ghost.style.width = iconSize;
            m_Ghost.style.height = iconSize;
            m_Ghost.style.opacity = GhostOpacity;
            m_Ghost.style.display = DisplayStyle.None;
            m_Ghost.pickingMode = PickingMode.Ignore;
            overlayRoot.Add(m_Ghost);
        }

        /// <summary>
        /// Macht <paramref name="source"/> ziehbar. <paramref name="getSpellEntry"/> wird beim
        /// Druecken ausgewertet (&lt;= 0 = nichts zu ziehen); <paramref name="onDropped"/>
        /// erhaelt Spell-Entry und Panel-Position des Loslassens.
        /// </summary>
        public void Register(VisualElement source, Func<int> getSpellEntry, Action<int, Vector2> onDropped)
        {
            source.RegisterCallback<PointerDownEvent>(evt => OnPointerDown(evt, source, getSpellEntry, onDropped));
            source.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            source.RegisterCallback<PointerUpEvent>(OnPointerUp);
            source.RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
        }

        private void OnPointerDown(PointerDownEvent evt, VisualElement source, Func<int> getSpellEntry, Action<int, Vector2> onDropped)
        {
            if (evt.button != 0 || m_PointerId >= 0)
            {
                return;
            }
            int spellEntry = getSpellEntry();
            if (spellEntry <= 0)
            {
                return;
            }

            m_Source = source;
            m_OnDropped = onDropped;
            m_SpellEntry = spellEntry;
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
                m_Dragging = true;
                Texture2D icon = SpellIcons.LoadOrNull(SpellCatalogLoader.GetTemplateOrNull(m_SpellEntry));
                m_Ghost.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.Null);
                m_Ghost.style.backgroundColor = icon != null ? new StyleColor(StyleKeyword.Initial) : new StyleColor(HudStyle.SlotBackground);
                m_Ghost.style.display = DisplayStyle.Flex;
                m_Ghost.BringToFront();
            }
            m_Ghost.style.left = position.x - m_IconSize * 0.5f;
            m_Ghost.style.top = position.y - m_IconSize * 0.5f;
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != m_PointerId)
            {
                return;
            }
            bool dropped = m_Dragging;
            int spellEntry = m_SpellEntry;
            Action<int, Vector2> onDropped = m_OnDropped;
            Vector2 position = evt.position;

            Cancel();
            if (dropped)
            {
                onDropped?.Invoke(spellEntry, position);
            }
        }

        private void Cancel()
        {
            if (m_PointerId < 0)
            {
                return;
            }
            int pointerId = m_PointerId;
            VisualElement source = m_Source;

            m_PointerId = -1;
            m_Source = null;
            m_OnDropped = null;
            m_Dragging = false;
            m_Ghost.style.display = DisplayStyle.None;

            if (source != null && source.HasPointerCapture(pointerId))
            {
                source.ReleasePointer(pointerId);
            }
        }
    }
}
