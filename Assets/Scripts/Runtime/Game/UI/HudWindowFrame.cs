using System;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// The drawn frame every HUD window shares: dark panel, thin gold border, title bar with the
    /// title and a close button, and a padded content area. The window grows with its content.
    /// </summary>
    internal sealed class HudWindowFrame
    {
        private const float ScrollerWidth = 10f;
        private const float ScrollerGap = 4f;
        private const float DraggerOpacity = 0.75f;
        private const string TrackerClass = "unity-base-slider__tracker";
        private const string DraggerClass = "unity-base-slider__dragger";
        private const string DraggerBorderClass = "unity-base-slider__dragger-border";

        private readonly Label m_Title;

        /// <summary>The window element; the caller positions it (left / right / top).</summary>
        public VisualElement Root { get; }

        /// <summary>Padded area below the title bar; the caller adds its views here.</summary>
        public VisualElement Content { get; }

        /// <summary>True while the window is shown.</summary>
        public bool Visible { get; private set; }

        /// <summary>Builds the hidden window as a child of <paramref name="parent"/>.</summary>
        /// <param name="parent">Full-screen root of the HUD document.</param>
        /// <param name="name">Element name of the window, e.g. <c>inventory-panel</c>.</param>
        /// <param name="title">Text of the title bar.</param>
        /// <param name="style">Look of the window.</param>
        /// <param name="onClose">Runs when the close button is clicked.</param>
        public HudWindowFrame(VisualElement parent, string name, string title, HudWindowStyle style, Action onClose)
        {
            Root = new VisualElement { name = name };
            Root.style.position = Position.Absolute;
            Root.style.backgroundColor = new StyleColor(style.Panel);
            HudStyle.ApplyBorder(Root, style.Accent, style.borderWidth);
            Root.style.display = DisplayStyle.None;
            parent.Add(Root);

            VisualElement bar = new() { name = name + "-titlebar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.height = style.titleBarHeight;
            bar.style.flexShrink = 0f;
            bar.style.paddingLeft = style.padding;
            bar.style.paddingRight = (style.titleBarHeight - style.closeButtonSize) * 0.5f;
            bar.style.backgroundColor = new StyleColor(style.TitleBar);
            bar.style.borderBottomColor = style.Accent;
            bar.style.borderBottomWidth = style.borderWidth;
            Root.Add(bar);

            m_Title = new Label(title) { name = name + "-title" };
            m_Title.style.flexGrow = 1f;
            m_Title.style.marginLeft = 0f;
            m_Title.style.paddingLeft = 0f;
            m_Title.style.fontSize = style.titleFontSize;
            m_Title.style.color = new StyleColor(style.Accent);
            m_Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            m_Title.style.unityTextAlign = TextAnchor.MiddleLeft;
            m_Title.pickingMode = PickingMode.Ignore;
            UIFonts.Apply(m_Title, UIFonts.Heading);
            bar.Add(m_Title);

            Label close = HudStyle.BuildSmallButton("X", style.closeButtonSize, style.closeButtonSize, style.captionFontSize);
            close.name = name + "-close";
            close.RegisterCallback<ClickEvent>(_ => onClose?.Invoke());
            bar.Add(close);

            Content = new VisualElement { name = name + "-content" };
            Content.style.paddingLeft = style.padding;
            Content.style.paddingRight = style.padding;
            Content.style.paddingTop = style.padding;
            Content.style.paddingBottom = style.padding;
            Root.Add(Content);
        }

        /// <summary>Replaces the text of the title bar.</summary>
        /// <param name="title">New title.</param>
        public void SetTitle(string title)
        {
            m_Title.text = title;
        }

        /// <summary>Shows or hides the window.</summary>
        /// <param name="visible">True to show it.</param>
        public void SetVisible(bool visible)
        {
            Visible = visible;
            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>A caption line inside a window: accent colour, small bold text.</summary>
        /// <param name="text">Text of the caption.</param>
        /// <param name="style">Look of the window.</param>
        public static Label BuildCaption(string text, HudWindowStyle style)
        {
            Label caption = BuildText(text, style.captionFontSize, style.Accent);
            caption.style.unityFontStyleAndWeight = FontStyle.Bold;
            return caption;
        }

        /// <summary>A text line inside a window without margins, so stacked lines keep an even rhythm.</summary>
        /// <param name="text">Text of the line.</param>
        /// <param name="fontSize">Font size.</param>
        /// <param name="color">Text colour.</param>
        public static Label BuildText(string text, float fontSize, Color color)
        {
            Label label = new(text) { enableRichText = true };
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.pickingMode = PickingMode.Ignore;
            UIFonts.Apply(label, UIFonts.Body);
            return label;
        }

        /// <summary>A vertical scroll view with a slim dark scroller and an accent-coloured handle instead of the grey default.</summary>
        /// <param name="name">Element name of the scroll view.</param>
        /// <param name="style">Look of the window.</param>
        public static ScrollView BuildScrollView(string name, HudWindowStyle style)
        {
            ScrollView scroll = new(ScrollViewMode.Vertical) { name = name };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            Scroller scroller = scroll.verticalScroller;
            scroller.style.width = ScrollerWidth;
            scroller.style.minWidth = ScrollerWidth;
            HudStyle.ApplyBorder(scroller, Color.clear, 0f);
            scroller.lowButton.style.display = DisplayStyle.None;
            scroller.highButton.style.display = DisplayStyle.None;
            scroller.slider.style.marginTop = 0f;
            scroller.slider.style.marginBottom = 0f;
            scroller.slider.style.width = ScrollerWidth;
            scroller.slider.style.minWidth = ScrollerWidth;

            VisualElement tracker = scroller.slider.Q(null, TrackerClass);
            if (tracker != null)
            {
                tracker.style.backgroundColor = new StyleColor(style.Slot);
                HudStyle.ApplyBorder(tracker, style.SlotBorder, 1f);
            }
            VisualElement dragger = scroller.slider.Q(null, DraggerClass);
            if (dragger != null)
            {
                dragger.style.left = 0f;
                dragger.style.width = ScrollerWidth;
                dragger.style.backgroundColor = new StyleColor(style.Accent);
                dragger.style.opacity = DraggerOpacity;
                HudStyle.ApplyBorder(dragger, Color.clear, 0f);
            }
            VisualElement draggerBorder = scroller.slider.Q(null, DraggerBorderClass);
            if (draggerBorder != null)
            {
                draggerBorder.style.display = DisplayStyle.None;
            }
            return scroll;
        }

        /// <summary>Width a scroll view of <see cref="BuildScrollView"/> reserves for its scroller.</summary>
        public static float ScrollerReserve => ScrollerWidth + ScrollerGap;
    }
}
