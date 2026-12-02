using UnityEngine;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Passage to another map. The server moves a player whose feet enter the cell this object
    /// stands on; see <see cref="MapTransitions"/>.
    /// </summary>
    public sealed class MapPortal : MonoBehaviour
    {
        [Tooltip("Id of the map this passage leads to.")]
        [SerializeField] private int m_TargetMapId;

        [Tooltip("Arrival position on the target map, in its cell coordinates.")]
        [SerializeField] private Vector2 m_TargetCell;

        [Tooltip("Item template a player must carry to pass; 0 for none.")]
        [SerializeField] private int m_RequiredItem;

        [Tooltip("Cells around the portal's own cell that also trigger it. 1 for a passage inside a wall, which nobody can stand on.")]
        [SerializeField, Min(0)] private int m_Reach;

        /// <summary>Id of the map this passage leads to.</summary>
        public int TargetMapId => m_TargetMapId;

        /// <summary>Arrival position on the target map, in its cell coordinates.</summary>
        public Vector2 TargetCell => m_TargetCell;

        /// <summary>Item template a player must carry to pass; 0 for none.</summary>
        public int RequiredItem => m_RequiredItem;

        /// <summary>Cells around the portal's own cell that also trigger it.</summary>
        public int Reach => m_Reach;
    }
}
