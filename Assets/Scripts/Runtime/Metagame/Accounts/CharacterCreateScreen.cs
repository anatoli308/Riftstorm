using System;
using System.Collections.Generic;
using Riftstorm.Gameplay.Progression;
using UnityEngine.UIElements;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The creation of an account character: name, body and head, built from the same parts as
    /// the guest form (<see cref="OptionButtonGroup"/>, the appearance data, the start summary).
    /// Pure view: it keeps the chosen body, raises what the player asks for and renders the
    /// <see cref="AccountFlowState"/>.
    /// </summary>
    public sealed class CharacterCreateScreen
    {
        /// <summary>Element name of the panel.</summary>
        public const string PanelName = "create-panel";

        /// <summary>Element name of the name field.</summary>
        public const string NameFieldName = "create-name-field";

        /// <summary>Element name of the row of body buttons.</summary>
        public const string GenderOptionsName = "create-gender-options";

        /// <summary>Element name of the head row with its caption.</summary>
        public const string HeadSectionName = "create-head-section";

        /// <summary>Element name of the row of head buttons.</summary>
        public const string HeadOptionsName = "create-head-options";

        /// <summary>Element name of the line that tells what a new character starts with.</summary>
        public const string StartSummaryName = "create-start-summary";

        /// <summary>Element name of the message under the body controls.</summary>
        public const string ChoiceErrorName = "create-choice-error";

        /// <summary>Element name of the "Create character" button.</summary>
        public const string CreateButtonName = "create-button";

        /// <summary>Element name of the "Back" button.</summary>
        public const string BackButtonName = "create-back-button";

        /// <summary>Element name of the "Log out" button.</summary>
        public const string LogoutButtonName = "create-logout-button";

        /// <summary>Element name of the status line.</summary>
        public const string StatusName = "create-status";

        private readonly FormField m_Name;
        private readonly VisualElement m_GenderRow;
        private readonly VisualElement m_HeadSection;
        private readonly OptionButtonGroup m_Genders;
        private readonly OptionButtonGroup m_Heads;
        private readonly Label m_ChoiceError;
        private readonly Button m_CreateButton;
        private readonly Button m_BackButton;
        private readonly Button m_LogoutButton;
        private readonly Label m_Status;
        private int m_Gender;
        private int m_Head;

        /// <summary>Builds the screen from the current appearance data.</summary>
        public CharacterCreateScreen()
        {
            Root = AccountWidgets.Panel(PanelName, "RIFTSTORM", "Create a character");
            m_Name = AccountWidgets.Field(Root, "Name (3-16 letters)", NameFieldName, AccountInputRules.MaxCharacterNameLength);
            AccountWidgets.OnEnter(m_Name.Input, Submit);

            m_GenderRow = AccountWidgets.Row(Root, "Body");
            m_Genders = new OptionButtonGroup(OptionRow(m_GenderRow, GenderOptionsName));
            m_HeadSection = AccountWidgets.Row(Root, "Head");
            m_HeadSection.name = HeadSectionName;
            m_Heads = new OptionButtonGroup(OptionRow(m_HeadSection, HeadOptionsName));
            m_Genders.Selected += ChooseGender;
            m_Heads.Selected += ChooseHead;

            Label summary = AccountWidgets.Line(StartSummaryName, "option-hint");
            summary.text = $"Every character starts with {CharacterStart.Current.SummaryLine()}.";
            Root.Add(summary);
            m_ChoiceError = AccountWidgets.ErrorLabel(ChoiceErrorName);
            Root.Add(m_ChoiceError);

            m_CreateButton = AccountWidgets.Primary(CreateButtonName, "CREATE CHARACTER", Submit);
            m_BackButton = AccountWidgets.Secondary(BackButtonName, "BACK", () => BackRequested?.Invoke());
            m_LogoutButton = AccountWidgets.Secondary(LogoutButtonName, "LOG OUT", () => LogoutRequested?.Invoke());
            m_Status = AccountWidgets.Status(StatusName);
            Root.Add(m_CreateButton);
            Root.Add(m_BackButton);
            Root.Add(m_LogoutButton);
            Root.Add(m_Status);

            m_Genders.SetOptions(AppearanceLabels.Genders(CharacterAppearance.Current));
            ChooseGender(0);
        }

        /// <summary>Raised with name, gender and head when the player creates the character.</summary>
        public event Action<string, int, int> CreateRequested;

        /// <summary>Raised by "Back".</summary>
        public event Action BackRequested;

        /// <summary>Raised by "Log out".</summary>
        public event Action LogoutRequested;

        /// <summary>The panel of the screen.</summary>
        public VisualElement Root { get; }

        /// <summary>Index of the chosen gender.</summary>
        public int Gender => m_Gender;

        /// <summary>Index of the chosen head.</summary>
        public int Head => m_Head;

        /// <summary>Shows the state.</summary>
        /// <param name="state">State of the account screens.</param>
        /// <param name="entered">True when the screen just became the visible one.</param>
        public void Render(AccountFlowState state, bool entered)
        {
            if (entered)
            {
                m_Name.Clear();
                m_Name.Input.Focus();
            }
            AccountWidgets.SetMessage(m_Name.Error, state.Errors.CharacterName);
            AccountWidgets.SetMessage(m_ChoiceError, state.Errors.Appearance);
            AccountWidgets.SetStatus(m_Status, state.Notice);

            // An account without characters has no list to go back to.
            bool hasCharacters = state.Roster.Characters.Count > 0;
            AccountWidgets.SetVisible(m_BackButton, hasCharacters);
            AccountWidgets.SetVisible(m_LogoutButton, !hasCharacters);

            bool usable = !state.Busy;
            m_Name.Input.SetEnabled(usable);
            m_GenderRow.SetEnabled(usable);
            m_HeadSection.SetEnabled(usable);
            m_CreateButton.SetEnabled(usable);
            m_BackButton.SetEnabled(usable);
            m_LogoutButton.SetEnabled(usable);
        }

        private void ChooseGender(int gender)
        {
            m_Gender = gender;
            m_Genders.Select(gender);
            List<string> heads = AppearanceLabels.Heads(CharacterAppearance.Current, gender);
            m_Heads.SetOptions(heads);
            AccountWidgets.SetVisible(m_HeadSection, heads.Count > 1);
            ChooseHead(0);
        }

        private void ChooseHead(int head)
        {
            m_Head = head;
            m_Heads.Select(head);
        }

        private void Submit() => CreateRequested?.Invoke(m_Name.Value, m_Gender, m_Head);

        private static VisualElement OptionRow(VisualElement parent, string name)
        {
            VisualElement row = new() { name = name };
            row.AddToClassList("option-row");
            parent.Add(row);
            return row;
        }
    }
}
