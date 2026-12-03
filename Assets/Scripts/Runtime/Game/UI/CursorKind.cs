namespace Riftstorm.Game.UI
{
    /// <summary>Which hardware cursor the game shows.</summary>
    public enum CursorKind
    {
        /// <summary>Nothing special under the mouse.</summary>
        Default = 0,
        /// <summary>A unit the player may attack.</summary>
        Attack = 1,
        /// <summary>Something to interact with: a vendor, loot on the ground.</summary>
        Interact = 2,
    }

    /// <summary>Chooses the cursor from what lies under the mouse.</summary>
    public static class CursorRules
    {
        /// <summary>
        /// An attackable unit wins, then anything to interact with; otherwise the default cursor.
        /// </summary>
        /// <param name="hostileUnit">A unit the player may harm is under the mouse.</param>
        /// <param name="interactableNpc">A living friendly NPC that offers an interaction is under the mouse.</param>
        /// <param name="groundLoot">Loot on the ground is under the mouse.</param>
        public static CursorKind Choose(bool hostileUnit, bool interactableNpc, bool groundLoot)
        {
            if (hostileUnit)
            {
                return CursorKind.Attack;
            }
            return interactableNpc || groundLoot ? CursorKind.Interact : CursorKind.Default;
        }
    }
}
