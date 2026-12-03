using System;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The confirmation of a character deletion inside the character list: the player has to
    /// type the name of the selected character. Pure view.
    /// </summary>
    public sealed class DeleteConfirmBox
    {
        /// <summary>Element name of the box.</summary>
        public const string BoxName = "characters-delete-confirm";

        /// <summary>Element name of the question.</summary>
        public const string QuestionName = "characters-delete-question";

        /// <summary>Element name of the field for the character name.</summary>
        public const string FieldName = "characters-delete-field";

        /// <summary>Element name of the button that deletes.</summary>
        public const string ConfirmButtonName = "characters-delete-confirm-button";

        /// <summary>Element name of the button that closes the box.</summary>
        public const string CancelButtonName = "characters-delete-cancel-button";

        private readonly Label m_Question;
        private readonly TextField m_Field;
        private readonly Label m_Error;
        private readonly Button m_ConfirmButton;
        private readonly Button m_CancelButton;
        private bool m_Open;

        /// <summary>Builds the hidden box.</summary>
        public DeleteConfirmBox()
        {
            Root = new VisualElement { name = BoxName };
            Root.AddToClassList("confirm-box");
            Root.AddToClassList(AccountWidgets.HiddenClass);

            m_Question = AccountWidgets.Line(QuestionName, "confirm-question");
            m_Field = AccountWidgets.TextInput(FieldName, AccountInputRules.MaxCharacterNameLength);
            AccountWidgets.OnEnter(m_Field, Confirm);
            m_Error = AccountWidgets.ErrorLabel(FieldName + "-error");
            m_ConfirmButton = AccountWidgets.Secondary(ConfirmButtonName, "DELETE FOR GOOD", Confirm);
            m_ConfirmButton.AddToClassList("danger-button");
            m_CancelButton = AccountWidgets.Secondary(CancelButtonName, "CANCEL", () => Cancelled?.Invoke());

            VisualElement buttons = new();
            buttons.AddToClassList("button-row");
            buttons.Add(m_ConfirmButton);
            buttons.Add(m_CancelButton);

            Root.Add(m_Question);
            Root.Add(m_Field);
            Root.Add(m_Error);
            Root.Add(buttons);
        }

        /// <summary>Raised with the typed name when the player confirms.</summary>
        public event Action<string> Confirmed;

        /// <summary>Raised when the player closes the box.</summary>
        public event Action Cancelled;

        /// <summary>The box.</summary>
        public VisualElement Root { get; }

        /// <summary>Opens, updates or closes the box for the state.</summary>
        /// <param name="state">State of the account screens.</param>
        public void Render(AccountFlowState state)
        {
            bool open = state.ConfirmingDelete && state.Roster.Selected != null;
            bool opened = open && !m_Open;
            m_Open = open;
            AccountWidgets.SetVisible(Root, open);
            if (!open)
            {
                return;
            }
            m_Question.text = CharacterListText.DeleteQuestion(state.Roster.Selected.Name);
            AccountWidgets.SetMessage(m_Error, state.Errors.Delete);
            bool usable = !state.Busy;
            m_Field.SetEnabled(usable);
            m_ConfirmButton.SetEnabled(usable);
            m_CancelButton.SetEnabled(usable);
            if (opened)
            {
                m_Field.SetValueWithoutNotify(string.Empty);
                m_Field.Focus();
            }
        }

        private void Confirm() => Confirmed?.Invoke(m_Field.value);
    }
}
