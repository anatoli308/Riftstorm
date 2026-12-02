using Riftstorm.Game.UI;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Says who owns the mouse instead of the world: something under it that is not a unit (loot
    /// on the ground) can claim the left click, and the HUD owns every press on one of its
    /// elements. While the pointer is claimed, <see cref="PlayerInputController"/> does not report
    /// the click as a world click, so it neither selects nor deselects a target.
    /// </summary>
    public static class WorldPointerClaim
    {
        private static object s_Owner;

        /// <summary>True while someone claims the pointer or the mouse is over the HUD.</summary>
        public static bool IsClaimed => s_Owner != null || IsOverHud;

        /// <summary>True while the mouse is over a HUD element that takes pointer input (<see cref="HudPointerProbe"/>).</summary>
        public static bool IsOverHud => HudPointerProbe.IsPointerOverHud();

        /// <summary>Claims the pointer for <paramref name="owner"/>, or releases the claim of that owner.</summary>
        /// <param name="owner">The claiming object; it must release its claim when it is disabled.</param>
        /// <param name="claimed">True to claim, false to release.</param>
        public static void Set(object owner, bool claimed)
        {
            if (claimed)
            {
                s_Owner = owner;
            }
            else if (ReferenceEquals(s_Owner, owner))
            {
                s_Owner = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Owner = null;
        }
    }
}
