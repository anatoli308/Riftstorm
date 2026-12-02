using System.Globalization;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Spells;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>
    /// Visuals and shown state of one action bar slot: icon of its ability or item, binding label
    /// (top right, part of the slot element), item count (bottom right), cooldown sweep with the
    /// remaining seconds, the state tint of the icon, the highlight frame and the pressed flash.
    /// The frame (idle / hover / press) belongs to the element this view decorates.
    /// </summary>
    internal sealed class ActionSlotView
    {
        private const float FlashSeconds = 0.14f;
        private const float HighlightWidth = 2f;
        private const float CountInset = 2f;
        private const float CooldownFontSize = 16f;
        private const int TenthsShownBelowMs = 10000;
        private const int NoCooldownShown = int.MinValue;

        private static readonly Color s_SweepColor = new(0f, 0f, 0f, 0.55f);
        private static readonly Color s_FlashColor = new(1f, 1f, 1f, 0.35f);
        private static readonly Color s_MissingIconColor = new(0.15f, 0.15f, 0.15f, 0.75f);
        private static readonly Color s_TextShadowColor = new(0f, 0f, 0f, 0.9f);
        private static readonly Color s_ReadyTint = Color.white;
        private static readonly Color s_NoManaTint = new(0.40f, 0.50f, 1f, 1f);
        private static readonly Color s_NoTargetTint = new(1f, 0.32f, 0.32f, 1f);
        private static readonly Color s_UnusableTint = new(0.35f, 0.35f, 0.35f, 1f);
        private static readonly string[] s_TenthsText = new string[TenthsShownBelowMs / 100 + 1];

        private readonly VisualElement m_Icon;
        private readonly VisualElement m_Sweep;
        private readonly VisualElement m_Highlight;
        private readonly VisualElement m_Flash;
        private readonly Label m_Cooldown;
        private readonly Label m_Count;
        private readonly Label m_Binding;
        private readonly string m_ItemIconKeyPrefix;

        private int m_ShownCooldownKey = NoCooldownShown;
        private int m_ShownCount = -1;
        private float m_FlashUntil;
        private bool m_Highlighted;

        /// <summary>Bar and index of the slot.</summary>
        public ActionSlotRef Slot { get; }

        /// <summary>The slot element; pointer handlers attach here.</summary>
        public VisualElement Root { get; }

        /// <summary>What the slot holds.</summary>
        public ActionSlotContent Content { get; private set; }

        /// <summary>The ability, or the use spell of the item; <c>null</c> for an empty slot.</summary>
        public SpellTemplate Spell { get; private set; }

        /// <summary>Icon of the content, or <c>null</c>.</summary>
        public Texture2D Icon { get; private set; }

        /// <summary>True for auto-attack slots: they show the swing timer instead of the global cooldown.</summary>
        public bool UsesSwingTimer { get; private set; }

        /// <summary>State last given to <see cref="SetState"/>.</summary>
        public ActionSlotState State { get; private set; }

        /// <summary>Pieces of the slot's item in the inventory; 0 for abilities.</summary>
        public int ItemCount { get; private set; }

        /// <summary>Remaining time of the shown cooldown in milliseconds.</summary>
        public int CooldownRemainingMs { get; private set; }

        /// <summary>True while the pressed flash is visible.</summary>
        public bool IsFlashing => m_FlashUntil > 0f;

        /// <summary>Adds the layers of a slot to <paramref name="root"/>, below its binding label.</summary>
        /// <param name="slot">Bar and index of the slot.</param>
        /// <param name="root">Slot element with the frame (from <see cref="HudStyle"/>).</param>
        /// <param name="itemIconKeyPrefix">Texture key prefix of item icons.</param>
        /// <param name="countFontSize">Font size of the item count.</param>
        public ActionSlotView(ActionSlotRef slot, VisualElement root, string itemIconKeyPrefix, float countFontSize)
        {
            Slot = slot;
            Root = root;
            m_ItemIconKeyPrefix = itemIconKeyPrefix;
            m_Binding = root.Q<Label>("action-slot-bind");
            if (m_Binding != null)
            {
                m_Binding.pickingMode = PickingMode.Ignore;
            }

            int layer = 0;
            m_Icon = BuildLayer("action-slot-icon");
            m_Icon.style.display = DisplayStyle.None;
            root.Insert(layer++, m_Icon);

            m_Sweep = BuildLayer("action-slot-sweep");
            m_Sweep.style.bottom = StyleKeyword.Auto;
            m_Sweep.style.height = new StyleLength(new Length(0f, LengthUnit.Percent));
            m_Sweep.style.backgroundColor = s_SweepColor;
            root.Insert(layer++, m_Sweep);

            m_Flash = BuildLayer("action-slot-flash");
            m_Flash.style.backgroundColor = s_FlashColor;
            m_Flash.style.display = DisplayStyle.None;
            root.Insert(layer++, m_Flash);

            m_Highlight = BuildLayer("action-slot-highlight");
            HudStyle.ApplyBorder(m_Highlight, HudStyle.AccentGold, HighlightWidth);
            m_Highlight.style.display = DisplayStyle.None;
            root.Insert(layer++, m_Highlight);

            m_Cooldown = BuildText("action-slot-cd", CooldownFontSize, TextAnchor.MiddleCenter);
            m_Cooldown.style.left = 0f;
            m_Cooldown.style.right = 0f;
            m_Cooldown.style.top = 0f;
            m_Cooldown.style.bottom = 0f;
            root.Insert(layer++, m_Cooldown);

            m_Count = BuildText("action-slot-count", countFontSize, TextAnchor.LowerRight);
            m_Count.style.right = CountInset;
            m_Count.style.bottom = CountInset;
            m_Count.style.display = DisplayStyle.None;
            root.Insert(layer, m_Count);
        }

        /// <summary>Shows <paramref name="content"/>: icon and spell of the ability or the item; empty clears the slot.</summary>
        /// <param name="content">New content of the slot.</param>
        public void SetContent(ActionSlotContent content)
        {
            Content = content;
            Spell = null;
            Icon = null;
            if (content.IsItem)
            {
                ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(content.Id);
                Spell = item != null ? SpellCatalogLoader.GetTemplateOrNull(item.Spell1) : null;
                Icon = item != null
                    ? ConfigTextureResolver.LoadItemIconOrNull(nameof(ActionSlotView), item.Icon, m_ItemIconKeyPrefix)
                    : null;
            }
            else if (content.IsAbility)
            {
                Spell = SpellCatalogLoader.GetTemplateOrNull(content.Id);
                Icon = SpellIcons.LoadOrNull(Spell);
            }
            UsesSwingTimer = content.IsAbility && Spell != null && SpellMechanicRules.IsAutoAttack(Spell);

            m_Icon.style.display = content.IsEmpty ? DisplayStyle.None : DisplayStyle.Flex;
            m_Icon.style.backgroundImage = Icon != null ? new StyleBackground(Icon) : new StyleBackground(StyleKeyword.Null);
            m_Icon.style.backgroundColor = Icon != null || content.IsEmpty
                ? new StyleColor(StyleKeyword.Initial)
                : new StyleColor(s_MissingIconColor);
            if (content.IsEmpty)
            {
                SetCooldown(0, 0);
                SetHighlighted(false);
            }
            SetItemCount(0);
            SetState(content.IsEmpty ? ActionSlotState.Empty : ActionSlotState.Ready);
        }

        /// <summary>Writes the short form of the slot's key, e.g. "1", "S-1", "RMB"; empty when unbound.</summary>
        /// <param name="text">Short label of the binding.</param>
        public void SetBindingLabel(string text)
        {
            if (m_Binding != null)
            {
                m_Binding.text = text;
            }
        }

        /// <summary>Shows how many pieces of the slot's item the inventory holds; hidden for abilities.</summary>
        /// <param name="count">Pieces in the inventory.</param>
        public void SetItemCount(int count)
        {
            ItemCount = Content.IsItem ? count : 0;
            int shown = Content.IsItem ? count : -1;
            if (shown == m_ShownCount)
            {
                return;
            }
            m_ShownCount = shown;
            m_Count.style.display = shown >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (shown >= 0)
            {
                m_Count.text = shown.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Shows the cooldown sweep (full height when fresh) and the remaining seconds.</summary>
        /// <param name="remainingMs">Remaining time; 0 hides the sweep.</param>
        /// <param name="totalMs">Full length of the timer.</param>
        public void SetCooldown(int remainingMs, int totalMs)
        {
            bool running = remainingMs > 0 && totalMs > 0;
            CooldownRemainingMs = running ? remainingMs : 0;
            float percent = running ? Mathf.Clamp01((float)remainingMs / totalMs) * 100f : 0f;
            m_Sweep.style.height = new StyleLength(new Length(percent, LengthUnit.Percent));

            int key = !running ? NoCooldownShown
                : remainingMs < TenthsShownBelowMs ? remainingMs / 100
                : -Mathf.CeilToInt(remainingMs / 1000f);
            if (key == m_ShownCooldownKey)
            {
                return;
            }
            m_ShownCooldownKey = key;
            m_Cooldown.text = !running ? string.Empty : key >= 0 ? TenthsText(key) : (-key).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Tints the icon for <paramref name="state"/>: blue without mana, red without a target in range, grey when unusable.</summary>
        /// <param name="state">Result of <see cref="ActionSlotStateRules"/>.</param>
        public void SetState(ActionSlotState state)
        {
            if (state == State)
            {
                return;
            }
            State = state;
            m_Icon.style.unityBackgroundImageTintColor = TintOf(state);
        }

        /// <summary>Shows or hides the frame of an ability that is being cast or is the running auto-attack.</summary>
        /// <param name="highlighted">True to show the frame.</param>
        public void SetHighlighted(bool highlighted)
        {
            if (highlighted == m_Highlighted)
            {
                return;
            }
            m_Highlighted = highlighted;
            m_Highlight.style.display = highlighted ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Starts the short flash of a slot that was triggered by its key or a click.</summary>
        /// <param name="now">Current unscaled time.</param>
        public void Flash(float now)
        {
            m_FlashUntil = now + FlashSeconds;
            m_Flash.style.display = DisplayStyle.Flex;
        }

        /// <summary>Ends the flash once its time is over.</summary>
        /// <param name="now">Current unscaled time.</param>
        public void TickFlash(float now)
        {
            if (m_FlashUntil > 0f && now >= m_FlashUntil)
            {
                m_FlashUntil = 0f;
                m_Flash.style.display = DisplayStyle.None;
            }
        }

        private static Color TintOf(ActionSlotState state)
        {
            switch (state)
            {
                case ActionSlotState.NoMana: return s_NoManaTint;
                case ActionSlotState.OutOfRange:
                case ActionSlotState.TooClose:
                case ActionSlotState.NoTarget: return s_NoTargetTint;
                case ActionSlotState.Unusable: return s_UnusableTint;
                default: return s_ReadyTint;
            }
        }

        private static string TenthsText(int tenths)
        {
            return s_TenthsText[tenths] ??= (tenths / 10f).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static VisualElement BuildLayer(string name)
        {
            VisualElement layer = new() { name = name };
            layer.style.position = Position.Absolute;
            layer.style.left = 0f;
            layer.style.right = 0f;
            layer.style.top = 0f;
            layer.style.bottom = 0f;
            layer.pickingMode = PickingMode.Ignore;
            return layer;
        }

        private static Label BuildText(string name, float fontSize, TextAnchor anchor)
        {
            Label label = new() { name = name, text = string.Empty };
            label.style.position = Position.Absolute;
            label.style.unityTextAlign = anchor;
            label.style.color = Color.white;
            label.style.fontSize = fontSize;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.style.textShadow = new TextShadow { offset = Vector2.one, blurRadius = 1f, color = s_TextShadowColor };
            UIFonts.Apply(label, UIFonts.Numeric);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }
    }
}
