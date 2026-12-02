using System;

namespace Riftstorm.Game.Input
{
    /// <summary>What an action bar slot holds.</summary>
    public enum ActionSlotKind
    {
        /// <summary>Nothing.</summary>
        Empty = 0,
        /// <summary>An ability; the id is its spell entry.</summary>
        Ability = 1,
        /// <summary>A usable item; the id is its item template.</summary>
        Item = 2,
    }

    /// <summary>Content of an action bar slot: an ability, a usable item or nothing.</summary>
    public readonly struct ActionSlotContent : IEquatable<ActionSlotContent>
    {
        /// <summary>The empty slot.</summary>
        public static readonly ActionSlotContent Empty = default;

        /// <summary>Ability, item or nothing.</summary>
        public readonly ActionSlotKind Kind;

        /// <summary>Spell entry of an ability or template id of an item; 0 when empty.</summary>
        public readonly int Id;

        private ActionSlotContent(ActionSlotKind kind, int id)
        {
            Kind = kind;
            Id = id;
        }

        /// <summary>True when the slot holds nothing.</summary>
        public bool IsEmpty => Kind == ActionSlotKind.Empty;

        /// <summary>True when the slot holds an ability.</summary>
        public bool IsAbility => Kind == ActionSlotKind.Ability;

        /// <summary>True when the slot holds an item.</summary>
        public bool IsItem => Kind == ActionSlotKind.Item;

        /// <summary>The ability <paramref name="spellEntry"/>; empty for an entry of 0 or less.</summary>
        public static ActionSlotContent Ability(int spellEntry)
        {
            return spellEntry > 0 ? new ActionSlotContent(ActionSlotKind.Ability, spellEntry) : Empty;
        }

        /// <summary>The item <paramref name="templateId"/>; empty for an id of 0 or less.</summary>
        public static ActionSlotContent Item(int templateId)
        {
            return templateId > 0 ? new ActionSlotContent(ActionSlotKind.Item, templateId) : Empty;
        }

        /// <inheritdoc/>
        public bool Equals(ActionSlotContent other) => Kind == other.Kind && Id == other.Id;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ActionSlotContent other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((int)Kind * 397) ^ Id;

        /// <inheritdoc/>
        public override string ToString() => IsEmpty ? "<empty>" : $"{Kind} {Id}";
    }
}
