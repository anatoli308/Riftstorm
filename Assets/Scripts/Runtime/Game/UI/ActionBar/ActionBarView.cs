using Riftstorm.Game.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>Geometry of one action bar, taken from <see cref="HudConfig"/>.</summary>
    internal struct ActionBarLayout
    {
        /// <summary>Which bar this is.</summary>
        public ActionBarId Bar;
        /// <summary>True for a column at the right screen edge, false for a row at the bottom.</summary>
        public bool Vertical;
        /// <summary>Width of the bar on screen.</summary>
        public float Width;
        /// <summary>Height of the bar on screen.</summary>
        public float Height;
        /// <summary>Distance to the screen edge the bar sits on.</summary>
        public float EdgeMargin;
        /// <summary>Edge length of a slot.</summary>
        public float SlotSize;
        /// <summary>Gap between two slots.</summary>
        public float SlotGap;
        /// <summary>Number of slots that are centred on the bar; further slots follow behind them.</summary>
        public int CenteredSlots;
        /// <summary>Number of slots at the end of the index order that are drawn in front of the centred run.</summary>
        public int LeadingSlots;
        /// <summary>Fine offset of the slot run along the bar.</summary>
        public float RunOffset;
        /// <summary>Distance of the slots to the top of a row; a column centres them.</summary>
        public float CrossInset;
        /// <summary>Correction per slot along the bar; may be shorter than the slot count.</summary>
        public float[] SlotOffsets;
        /// <summary>Rotation of the base texture of a column.</summary>
        public float BaseRotationDegrees;

        /// <summary>The bottom bar: number row centred, the mouse slot behind it, the last slot in front of it.</summary>
        public static ActionBarLayout Bottom(HudConfig config)
        {
            return new ActionBarLayout
            {
                Bar = ActionBarId.Bottom,
                Vertical = false,
                Width = config.actionBarBottomWidth,
                Height = config.actionBarBottomHeight,
                EdgeMargin = config.actionBarBottomMargin,
                SlotSize = config.actionBarBottomSlotSize,
                SlotGap = config.actionBarBottomSlotGap,
                CenteredSlots = PlayerInputController.SpellSlotCount,
                LeadingSlots = ActionBarSlotPlacement.BottomLeadingSlots,
                RunOffset = config.actionBarBottomSlotsRowOffsetX,
                CrossInset = config.actionBarBottomSlotInsetY,
                SlotOffsets = config.actionBarBottomSlotOffsetsX,
            };
        }

        /// <summary>The right bar: a centred column.</summary>
        public static ActionBarLayout Right(HudConfig config)
        {
            return new ActionBarLayout
            {
                Bar = ActionBarId.Right,
                Vertical = true,
                Width = config.actionBarRightWidth,
                Height = config.actionBarRightHeight,
                EdgeMargin = config.actionBarRightMargin,
                SlotSize = config.actionBarRightSlotSize,
                SlotGap = config.actionBarRightSlotGap,
                CenteredSlots = GameActions.ActionBarRightSlotCount,
                RunOffset = config.actionBarRightSlotsColOffsetY,
                SlotOffsets = config.actionBarRightSlotOffsetsY,
                BaseRotationDegrees = config.actionBarRightRotationDegrees,
            };
        }
    }

    /// <summary>Where a slot index sits along its bar; stored indices never move when a slot is added in front.</summary>
    public static class ActionBarSlotPlacement
    {
        /// <summary>Slots of the bottom bar drawn in front of the number row.</summary>
        public const int BottomLeadingSlots = 1;

        /// <summary>
        /// Position of a slot in slot pitches from the start of the centred run: the index itself,
        /// except for the last <paramref name="leadingSlots"/> indices, which count backwards (-1 = directly in front).
        /// </summary>
        /// <param name="index">Slot index on the bar.</param>
        /// <param name="slotCount">Number of slots of the bar.</param>
        /// <param name="leadingSlots">Number of slots drawn in front of the run.</param>
        public static int VisualPosition(int index, int slotCount, int leadingSlots)
        {
            return index >= slotCount - leadingSlots ? index - slotCount : index;
        }
    }

    /// <summary>Textures shared by the action bars; each may be <c>null</c>.</summary>
    internal struct ActionBarTextures
    {
        /// <summary>Painted base with the slot wells, drawn horizontally.</summary>
        public Texture2D Base;
        /// <summary>Slot frame.</summary>
        public Texture2D SlotIdle;
        /// <summary>Slot frame under the pointer.</summary>
        public Texture2D SlotHover;
        /// <summary>Slot frame while pressed.</summary>
        public Texture2D SlotPress;
    }

    /// <summary>
    /// One action bar: the painted base and a row or column of <see cref="ActionSlotView"/>s, placed
    /// at the bottom centre or at the right edge of the screen. Slots are positioned one by one on
    /// whole pixels so rounding errors do not add up over the wells of the base texture.
    /// </summary>
    internal sealed class ActionBarView
    {
        private const float Half = 0.5f;
        private const float CenterPercent = 50f;

        private bool m_Visible = true;

        /// <summary>Which bar this is.</summary>
        public ActionBarId Bar { get; }

        /// <summary>Element of the whole bar; children such as the experience bar attach here.</summary>
        public VisualElement Root { get; }

        /// <summary>Element that carries the slots; its origin is the first slot.</summary>
        public VisualElement SlotRun { get; }

        /// <summary>The slots in index order.</summary>
        public ActionSlotView[] Slots { get; }

        /// <summary>Builds the bar and adds it to <paramref name="parent"/>.</summary>
        /// <param name="parent">Full-screen root of the HUD document.</param>
        /// <param name="layout">Geometry of the bar.</param>
        /// <param name="textures">Base and slot frames.</param>
        /// <param name="itemIconKeyPrefix">Texture key prefix of item icons.</param>
        /// <param name="countFontSize">Font size of item counts.</param>
        public ActionBarView(VisualElement parent, ActionBarLayout layout, ActionBarTextures textures,
            string itemIconKeyPrefix, float countFontSize)
        {
            Bar = layout.Bar;
            string name = layout.Vertical ? "action-bar-right" : "action-bar-bottom";
            Root = new VisualElement { name = name };
            Root.style.position = Position.Absolute;
            Root.style.width = layout.Width;
            Root.style.height = layout.Height;
            // The rotated base of a column is wider than the column; there only the slot run blocks clicks.
            Root.pickingMode = layout.Vertical ? PickingMode.Ignore : PickingMode.Position;
            Anchor(layout);
            AddBase(layout, textures.Base);

            int slotCount = ActionBarLoadout.SlotCount(layout.Bar);
            float pitch = layout.SlotSize + layout.SlotGap;
            float runLength = layout.CenteredSlots * layout.SlotSize + (layout.CenteredSlots - 1) * layout.SlotGap;
            float barLength = layout.Vertical ? layout.Height : layout.Width;
            float runStart = Mathf.Round((barLength - runLength) * Half + layout.RunOffset);
            float cross = layout.Vertical ? Mathf.Round((layout.Width - layout.SlotSize) * Half) : layout.CrossInset;

            VisualElement run = new() { name = name + "-slots" };
            run.style.position = Position.Absolute;
            run.style.left = layout.Vertical ? cross : runStart;
            run.style.top = layout.Vertical ? runStart : cross;
            run.style.width = layout.Vertical ? layout.SlotSize : runLength;
            run.style.height = layout.Vertical ? runLength : layout.SlotSize;

            Slots = new ActionSlotView[slotCount];
            for (int index = 0; index < slotCount; index++)
            {
                VisualElement slot = textures.Base != null
                    ? HudStyle.BuildTexturedActionSlot(layout.SlotSize, string.Empty, textures.SlotIdle, textures.SlotHover, textures.SlotPress)
                    : HudStyle.BuildActionSlot((int)layout.SlotSize, string.Empty);
                float offset = layout.SlotOffsets != null && index < layout.SlotOffsets.Length ? layout.SlotOffsets[index] : 0f;
                float along = Mathf.Round(ActionBarSlotPlacement.VisualPosition(index, slotCount, layout.LeadingSlots) * pitch + offset);
                slot.style.position = Position.Absolute;
                slot.style.left = layout.Vertical ? 0f : along;
                slot.style.top = layout.Vertical ? along : 0f;
                Slots[index] = new ActionSlotView(new ActionSlotRef(layout.Bar, index), slot, itemIconKeyPrefix, countFontSize);
                run.Add(slot);
            }
            Root.Add(run);
            SlotRun = run;
            parent.Add(Root);
        }

        /// <summary>Shows or hides the whole bar; a hidden bar takes no drops.</summary>
        /// <param name="visible">True to show it.</param>
        public void SetVisible(bool visible)
        {
            if (visible == m_Visible)
            {
                return;
            }
            m_Visible = visible;
            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Finds the slot under a panel position, e.g. the end of a drag.</summary>
        /// <param name="panelPosition">Position in panel coordinates.</param>
        /// <param name="slot">The slot view, or <c>null</c>.</param>
        public bool TryGetSlotAt(Vector2 panelPosition, out ActionSlotView slot)
        {
            if (m_Visible)
            {
                for (int index = 0; index < Slots.Length; index++)
                {
                    if (Slots[index].Root.worldBound.Contains(panelPosition))
                    {
                        slot = Slots[index];
                        return true;
                    }
                }
            }
            slot = null;
            return false;
        }

        /// <summary>A row sits centred on the bottom edge, a column centred on the right edge.</summary>
        private void Anchor(ActionBarLayout layout)
        {
            Length center = new(CenterPercent, LengthUnit.Percent);
            Length back = new(-CenterPercent, LengthUnit.Percent);
            if (layout.Vertical)
            {
                Root.style.right = layout.EdgeMargin;
                Root.style.top = new StyleLength(center);
                Root.style.translate = new StyleTranslate(new Translate(0f, back, 0f));
            }
            else
            {
                Root.style.bottom = layout.EdgeMargin;
                Root.style.left = new StyleLength(center);
                Root.style.translate = new StyleTranslate(new Translate(back, 0f, 0f));
            }
        }

        /// <summary>The base texture is painted horizontally; a column shows it rotated around its centre.</summary>
        private void AddBase(ActionBarLayout layout, Texture2D texture)
        {
            if (texture == null)
            {
                return;
            }
            if (!layout.Vertical)
            {
                Root.style.backgroundImage = new StyleBackground(texture);
                return;
            }
            VisualElement background = new() { name = "action-bar-right-bg" };
            background.style.position = Position.Absolute;
            background.style.width = layout.Height;
            background.style.height = layout.Width;
            background.style.left = (layout.Width - layout.Height) * Half;
            background.style.top = (layout.Height - layout.Width) * Half;
            background.style.backgroundImage = new StyleBackground(texture);
            background.style.rotate = new StyleRotate(new Rotate(new Angle(layout.BaseRotationDegrees, AngleUnit.Degree)));
            background.pickingMode = PickingMode.Ignore;
            Root.Add(background);
        }
    }
}
