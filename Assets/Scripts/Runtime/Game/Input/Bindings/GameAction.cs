namespace Riftstorm.Game.Input
{
    /// <summary>Group of an action in the key bindings list, in display order.</summary>
    public enum InputCategory
    {
        /// <summary>Walking.</summary>
        Movement = 0,
        /// <summary>Fighting apart from the action bar.</summary>
        Combat = 1,
        /// <summary>Slots of the bottom action bar.</summary>
        ActionBar = 2,
        /// <summary>Slots of the right action bar.</summary>
        ActionBarRight = 3,
        /// <summary>Choosing a target.</summary>
        Targeting = 4,
        /// <summary>Windows and the game menu.</summary>
        Interface = 5,
        /// <summary>Chat.</summary>
        Chat = 6,
        /// <summary>Camera and everything else.</summary>
        Misc = 7,
    }

    /// <summary>
    /// Group of actions that compete for a combination: inside one context a combination belongs
    /// to one action only, across contexts the same combination may be bound twice.
    /// </summary>
    public enum InputContext
    {
        /// <summary>The keys of the game.</summary>
        Gameplay = 0,
        /// <summary>The move/attack command at the cursor; may share its button with an action bar slot.</summary>
        PointerCommand = 1,
    }

    /// <summary>How an action reads its combination.</summary>
    public enum InputActionKind
    {
        /// <summary>Acts once when the combination is pressed.</summary>
        Press = 0,
        /// <summary>Acts for as long as the key stays down.</summary>
        Hold = 1,
    }

    /// <summary>Which bindings of an action the player may change.</summary>
    public enum RebindRule
    {
        /// <summary>Both bindings can be changed.</summary>
        Free = 0,
        /// <summary>The primary binding is fixed, the secondary one can be changed.</summary>
        PrimaryFixed = 1,
        /// <summary>Neither binding can be changed.</summary>
        Fixed = 2,
    }

    /// <summary>Primary or secondary binding of an action.</summary>
    public enum BindingSlot
    {
        /// <summary>First binding; the one the action bar shows.</summary>
        Primary = 0,
        /// <summary>Second binding.</summary>
        Secondary = 1,
    }

    /// <summary>
    /// Definition of one player-facing input action. All of them are listed in
    /// <see cref="GameActions"/>; nothing else in the game reads a key.
    /// </summary>
    public sealed class GameAction
    {
        /// <summary>Stable id used in the stored bindings, e.g. <c>actionbar.slot1</c>.</summary>
        public string Id { get; }

        /// <summary>Name in the key bindings list.</summary>
        public string DisplayName { get; }

        /// <summary>Group in the key bindings list.</summary>
        public InputCategory Category { get; }

        /// <summary>Group of actions this one competes with for a combination.</summary>
        public InputContext Context { get; }

        /// <summary>Press or hold.</summary>
        public InputActionKind Kind { get; }

        /// <summary>Primary binding of a player who changed nothing.</summary>
        public InputChord DefaultPrimary { get; }

        /// <summary>Secondary binding of a player who changed nothing.</summary>
        public InputChord DefaultSecondary { get; }

        /// <summary>Which bindings the player may change.</summary>
        public RebindRule Rebind { get; }

        /// <summary>True when the action also fires while a text field has the keyboard.</summary>
        public bool WorksWhileTyping { get; }

        /// <summary>True when the action also fires while the game menu is open.</summary>
        public bool WorksInMenu { get; }

        /// <summary>Position in <see cref="GameActions.All"/>.</summary>
        public int Index { get; internal set; }

        /// <summary>Creates a definition; only <see cref="GameActions"/> does.</summary>
        internal GameAction(string id, string displayName, InputCategory category, InputChord defaultPrimary,
            InputChord defaultSecondary = default, InputActionKind kind = InputActionKind.Press,
            InputContext context = InputContext.Gameplay, RebindRule rebind = RebindRule.Free,
            bool worksWhileTyping = false, bool worksInMenu = false)
        {
            Id = id;
            DisplayName = displayName;
            Category = category;
            Context = context;
            Kind = kind;
            DefaultPrimary = defaultPrimary;
            DefaultSecondary = defaultSecondary;
            Rebind = rebind;
            WorksWhileTyping = worksWhileTyping;
            WorksInMenu = worksInMenu;
        }

        /// <summary>The default binding of <paramref name="slot"/>.</summary>
        /// <param name="slot">Primary or secondary.</param>
        public InputChord Default(BindingSlot slot) => slot == BindingSlot.Primary ? DefaultPrimary : DefaultSecondary;

        /// <summary>True when the player may change the binding in <paramref name="slot"/>.</summary>
        /// <param name="slot">Primary or secondary.</param>
        public bool CanRebind(BindingSlot slot)
        {
            return Rebind == RebindRule.Free || (Rebind == RebindRule.PrimaryFixed && slot == BindingSlot.Secondary);
        }
    }
}
