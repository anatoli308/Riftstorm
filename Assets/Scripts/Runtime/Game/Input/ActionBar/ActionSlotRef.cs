using System;

namespace Riftstorm.Game.Input
{
    /// <summary>The action bars of the HUD; the value is part of the stored loadout.</summary>
    public enum ActionBarId
    {
        /// <summary>Horizontal bar at the bottom: number row plus the mouse slot.</summary>
        Bottom = 0,
        /// <summary>Vertical bar at the right screen edge.</summary>
        Right = 1,
    }

    /// <summary>Address of one action bar slot: its bar and the 0-based index on that bar.</summary>
    public readonly struct ActionSlotRef : IEquatable<ActionSlotRef>
    {
        /// <summary>Bar the slot sits on.</summary>
        public readonly ActionBarId Bar;

        /// <summary>0-based index on the bar.</summary>
        public readonly int Index;

        /// <summary>Addresses the slot <paramref name="index"/> of <paramref name="bar"/>.</summary>
        public ActionSlotRef(ActionBarId bar, int index)
        {
            Bar = bar;
            Index = index;
        }

        /// <summary>Slot <paramref name="index"/> of the bottom bar.</summary>
        public static ActionSlotRef Bottom(int index) => new(ActionBarId.Bottom, index);

        /// <summary>Slot <paramref name="index"/> of the right bar.</summary>
        public static ActionSlotRef Right(int index) => new(ActionBarId.Right, index);

        /// <inheritdoc/>
        public bool Equals(ActionSlotRef other) => Bar == other.Bar && Index == other.Index;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ActionSlotRef other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((int)Bar * 397) ^ Index;

        /// <inheritdoc/>
        public override string ToString() => $"{Bar}[{Index}]";

        /// <summary>Same bar and index.</summary>
        public static bool operator ==(ActionSlotRef left, ActionSlotRef right) => left.Equals(right);

        /// <summary>Different bar or index.</summary>
        public static bool operator !=(ActionSlotRef left, ActionSlotRef right) => !left.Equals(right);
    }
}
