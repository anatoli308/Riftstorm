using System;
using Riftstorm.Management.FontManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>An input field of an account screen with the message line below it.</summary>
    public sealed class FormField
    {
        /// <summary>Creates the pair.</summary>
        public FormField(TextField input, Label error)
        {
            Input = input;
            Error = error;
        }

        /// <summary>The text field.</summary>
        public TextField Input { get; }

        /// <summary>The message under the field; hidden while empty.</summary>
        public Label Error { get; }

        /// <summary>Text of the field.</summary>
        public string Value => Input.value ?? string.Empty;

        /// <summary>Empties the field without raising a change.</summary>
        public void Clear() => Input.SetValueWithoutNotify(string.Empty);
    }

    /// <summary>
    /// Builds the parts of the account screens with the USS classes of the Metagame screen
    /// (<c>Assets/UI/Metagame/ConnectScreen.uss</c>), so they look like the existing form.
    /// </summary>
    public static class AccountWidgets
    {
        /// <summary>USS class that removes an element from the layout.</summary>
        public const string HiddenClass = "hidden";

        private const string ErrorSuffix = "-error";
        private const string StatusErrorClass = "status-error";
        private const string StatusSuccessClass = "status-success";

        /// <summary>A hidden panel with the game title and a subtitle named <c>{name}-subtitle</c>.</summary>
        /// <param name="name">Element name of the panel.</param>
        /// <param name="title">Large headline.</param>
        /// <param name="subtitle">Line under the headline.</param>
        public static VisualElement Panel(string name, string title, string subtitle)
        {
            VisualElement panel = new() { name = name };
            panel.AddToClassList("panel");
            panel.AddToClassList(HiddenClass);

            Label titleLabel = new(title) { name = name + "-title" };
            titleLabel.AddToClassList("title");
            UIFonts.Apply(titleLabel, UIFonts.Title);
            panel.Add(titleLabel);

            Label subtitleLabel = new(subtitle) { name = name + "-subtitle" };
            subtitleLabel.AddToClassList("subtitle");
            UIFonts.Apply(subtitleLabel, UIFonts.Small);
            panel.Add(subtitleLabel);
            return panel;
        }

        /// <summary>A labelled row; the caller adds the control.</summary>
        /// <param name="parent">Element the row is added to.</param>
        /// <param name="label">Caption above the control.</param>
        public static VisualElement Row(VisualElement parent, string label)
        {
            VisualElement row = new();
            row.AddToClassList("field-row");
            Label caption = new(label);
            caption.AddToClassList("field-label");
            UIFonts.Apply(caption, UIFonts.Small);
            row.Add(caption);
            parent.Add(row);
            return row;
        }

        /// <summary>A labelled text field with a message line named <c>{name}-error</c>.</summary>
        /// <param name="parent">Element the row is added to.</param>
        /// <param name="label">Caption above the field.</param>
        /// <param name="name">Element name of the field.</param>
        /// <param name="maxLength">Most characters the field takes.</param>
        /// <param name="password">True masks the text.</param>
        public static FormField Field(VisualElement parent, string label, string name, int maxLength, bool password = false)
        {
            VisualElement row = Row(parent, label);
            TextField input = TextInput(name, maxLength);
            input.isPasswordField = password;
            row.Add(input);
            Label error = ErrorLabel(name + ErrorSuffix);
            row.Add(error);
            return new FormField(input, error);
        }

        /// <summary>A text field in the look of the form.</summary>
        public static TextField TextInput(string name, int maxLength)
        {
            TextField input = new() { name = name, maxLength = maxLength };
            input.AddToClassList("field-input");
            UIFonts.Apply(input, UIFonts.Body);
            return input;
        }

        /// <summary>A hidden message line for a field.</summary>
        public static Label ErrorLabel(string name)
        {
            Label error = new() { name = name };
            error.AddToClassList("field-error");
            error.AddToClassList(HiddenClass);
            UIFonts.Apply(error, UIFonts.Small);
            return error;
        }

        /// <summary>The main button of a screen.</summary>
        public static Button Primary(string name, string text, Action onClick)
        {
            Button button = new(onClick) { name = name, text = text };
            button.AddToClassList("primary-button");
            UIFonts.Apply(button, UIFonts.Heading);
            return button;
        }

        /// <summary>A less prominent button.</summary>
        public static Button Secondary(string name, string text, Action onClick)
        {
            Button button = new(onClick) { name = name, text = text };
            button.AddToClassList("secondary-button");
            UIFonts.Apply(button, UIFonts.Small);
            return button;
        }

        /// <summary>A small line of text with one USS class.</summary>
        public static Label Line(string name, string className)
        {
            Label label = new() { name = name };
            label.AddToClassList(className);
            UIFonts.Apply(label, UIFonts.Small);
            return label;
        }

        /// <summary>The status line at the bottom of a screen.</summary>
        public static Label Status(string name) => Line(name, "status-label");

        /// <summary>Shows <paramref name="message"/> in a message line; an empty one hides the line.</summary>
        public static void SetMessage(Label label, string message)
        {
            label.text = message ?? string.Empty;
            label.EnableInClassList(HiddenClass, string.IsNullOrEmpty(message));
        }

        /// <summary>Shows a notice in a status line with the colour of its kind.</summary>
        public static void SetStatus(Label label, FlowNotice notice)
        {
            label.text = notice.Text ?? string.Empty;
            label.EnableInClassList(StatusErrorClass, notice.Kind == NoticeKind.Error);
            label.EnableInClassList(StatusSuccessClass, notice.Kind == NoticeKind.Success);
        }

        /// <summary>Shows or removes an element.</summary>
        public static void SetVisible(VisualElement element, bool visible)
        {
            element.EnableInClassList(HiddenClass, !visible);
        }

        /// <summary>Makes Enter in <paramref name="field"/> run <paramref name="submit"/>.</summary>
        public static void OnEnter(TextField field, Action submit)
        {
            field.RegisterCallback<KeyDownEvent>(
                evt =>
                {
                    if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    {
                        evt.StopPropagation();
                        submit();
                    }
                },
                TrickleDown.TrickleDown);
        }
    }
}
