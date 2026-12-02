using UnityEngine;

namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>
    /// Action bar preferences of this machine, kept in <see cref="PlayerPrefs"/>: whether slots are
    /// locked against dragging (Shift still drags).
    /// </summary>
    internal static class ActionBarSettings
    {
        /// <summary>PlayerPrefs key of the lock; 1 = locked.</summary>
        public const string LockedKey = "Riftstorm.ActionBar.Locked";

        /// <summary>Whether slots are locked; unlocked unless the player chose otherwise. Setting it stores the choice.</summary>
        public static bool Locked
        {
            get => PlayerPrefs.GetInt(LockedKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(LockedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }

    /// <summary>When a slot of an action bar may be dragged off its place.</summary>
    public static class ActionBarDragRules
    {
        /// <summary>Always while the bars are unlocked, with Shift while they are locked.</summary>
        /// <param name="locked">The lock toggle.</param>
        /// <param name="shiftHeld">Whether Shift is held when the drag would start.</param>
        public static bool CanDrag(bool locked, bool shiftHeld) => !locked || shiftHeld;
    }
}
