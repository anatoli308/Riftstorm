using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>
    /// Server: finishes a freshly spawned player object that has no saved character: the starting
    /// items of a new character and full health and mana. The level 1 progression itself is
    /// started by the progression component. Called by
    /// <see cref="Riftstorm.Game.Persistence.CharacterStartFlow"/>.
    /// </summary>
    public static class FreshCharacterSetup
    {
        /// <summary>
        /// Hands <paramref name="player"/> the starting items and fills health and mana. Must run
        /// after every network behaviour of the player has spawned.
        /// </summary>
        /// <param name="player">Spawned player object.</param>
        public static void ServerApply(GameObject player)
        {
            if (player.TryGetComponent(out PlayerItemActions itemActions))
            {
                itemActions.ServerGiveStartingItems(CharacterStart.Current.StartingItems);
            }

            // Ausruestung kann Maximalwerte heben: erst danach auffuellen.
            if (player.TryGetComponent(out UnitStats stats) && !stats.IsDead)
            {
                stats.ServerResetHp();
                stats.ServerResetMana();
            }
        }
    }
}
