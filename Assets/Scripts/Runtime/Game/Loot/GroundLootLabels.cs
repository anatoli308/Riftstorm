using System.Collections.Generic;
using Riftstorm.Game.UI;
using Riftstorm.Management.FontManagement;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// Draws the name labels of the loot lying on the ground: one IMGUI pass for all labels, the
    /// same technique as the unit name tags (<c>UnitNameTag</c>, scaled with <see cref="HudScale"/>).
    /// The rectangles of the last frame are kept on the visuals for the pickup input.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GroundLootLabels : MonoBehaviour
    {
        private const int InitialCapacity = 32;

        private GroundLootView m_View;
        private GroundLootPickupInput m_Input;
        private GUIStyle m_Style;
        private Camera m_Camera;
        private Rect[] m_Rects = new Rect[InitialCapacity];
        private int[] m_Order = new int[InitialCapacity];
        private GroundLootVisual[] m_Shown = new GroundLootVisual[InitialCapacity];

        /// <summary>Connects the labels with the view they describe and the input that knows the hovered entry.</summary>
        /// <param name="view">View with the visible loot.</param>
        /// <param name="input">Pickup input of the same object.</param>
        internal void Bind(GroundLootView view, GroundLootPickupInput input)
        {
            m_View = view;
            m_Input = input;
        }

        private void Awake()
        {
            // OnGUI only draws at fixed rects; without this IMGUI runs it a second time per frame for layout.
            useGUILayout = false;
        }

        private void OnGUI()
        {
            // IMGUI liegt ueber den UI-Toolkit-Panels und wuerde das Spielmenue ueberdecken.
            if (Event.current.type != EventType.Repaint || m_View == null || Riftstorm.Game.Input.GameInput.MenuOpen)
            {
                return;
            }
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
                if (m_Camera == null)
                {
                    return;
                }
            }
            LootConfig config = m_View.Config;
            float scale = HudScale.Factor;
            EnsureStyle(config, scale);
            int count = CollectLabels(config, scale);
            GroundLootLabelRules.ResolveOverlaps(m_Rects, count, config.labelSpacing * scale, m_Order);
            DrawLabels(config, count);
        }

        private void EnsureStyle(LootConfig config, float scale)
        {
            if (m_Style == null)
            {
                // Ohne GUI.skin.label als Vorlage: dessen Hover-Zustaende wuerden Farbe und Schnitt wechseln.
                m_Style = new GUIStyle { alignment = TextAnchor.MiddleCenter };
                m_Style.normal.textColor = Color.white;
                m_Style.hover = m_Style.normal;
                m_Style.active = m_Style.normal;
                m_Style.focused = m_Style.normal;
                Font font = UIFonts.Small;
                if (font != null)
                {
                    m_Style.font = font;
                }
            }
            m_Style.fontSize = Mathf.Max(1, Mathf.RoundToInt(config.labelFontSize * scale));
        }

        /// <summary>Fills the buffers with the labels of the resting loot on screen; returns their number.</summary>
        private int CollectLabels(LootConfig config, float scale)
        {
            IReadOnlyList<GroundLootVisual> visible = m_View.Visible;
            EnsureCapacity(visible.Count);
            float margin = config.labelMargin * scale;
            float paddingX = config.labelPaddingX * scale;
            float paddingY = config.labelPaddingY * scale;
            int count = 0;
            for (int index = 0; index < visible.Count; index++)
            {
                GroundLootVisual visual = visible[index];
                visual.LabelShown = false;
                if (!visual.IsResting)
                {
                    continue;
                }
                Vector3 screen = m_Camera.WorldToScreenPoint(visual.Transform.position);
                if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width || screen.y < 0f || screen.y > Screen.height)
                {
                    continue;
                }
                if (visual.LabelSizeScale != scale)
                {
                    visual.LabelTextSize = m_Style.CalcSize(visual.Label);
                    visual.LabelSizeScale = scale;
                }
                Vector2 anchor = new(screen.x, Screen.height - screen.y);
                m_Rects[count] = GroundLootLabelRules.Place(anchor, visual.LabelTextSize, margin, paddingX, paddingY);
                m_Shown[count] = visual;
                count++;
            }
            return count;
        }

        private void DrawLabels(LootConfig config, int count)
        {
            GroundLoot loot = m_View.Loot;
            double serverTime = loot.ServerTime;
            NetworkManager network = NetworkManager.Singleton;
            ulong localClientId = network != null ? network.LocalClientId : GroundLootEntry.NoOwner;
            uint hoveredId = m_Input != null ? m_Input.HoveredId : 0u;
            Color previousColor = GUI.color;
            Color previousContent = GUI.contentColor;
            for (int index = 0; index < count; index++)
            {
                GroundLootVisual visual = m_Shown[index];
                m_Shown[index] = null;
                Rect rect = m_Rects[index];
                visual.LabelRect = rect;
                visual.LabelShown = true;
                bool reservedForOther = !GroundLootRules.MayPickUp(visual.Entry, localClientId, serverTime);
                float alpha = reservedForOther ? Mathf.Clamp01(config.reservedLabelAlpha) : 1f;
                Color background = visual.Id == hoveredId ? config.LabelHoverBackgroundColor : config.LabelBackgroundColor;
                background.a *= alpha;
                GUI.color = background;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                Color text = visual.LabelColor;
                text.a *= alpha;
                GUI.color = Color.white;
                GUI.contentColor = text;
                GUI.Label(rect, visual.Label, m_Style);
            }
            GUI.color = previousColor;
            GUI.contentColor = previousContent;
        }

        private void EnsureCapacity(int needed)
        {
            if (needed <= m_Rects.Length)
            {
                return;
            }
            int capacity = Mathf.NextPowerOfTwo(needed);
            m_Rects = new Rect[capacity];
            m_Order = new int[capacity];
            m_Shown = new GroundLootVisual[capacity];
        }
    }
}
