using Riftstorm.Core.Characters;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Access;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>
    /// Server: finishes a freshly spawned player object: its access level from the server's GM
    /// list, the starting items of a new character and full health and mana. The level 1
    /// progression itself is started by the progression component. Nothing is persisted, so every
    /// connection starts this way.
    /// </summary>
    public static class FreshCharacterSetup
    {
        /// <summary>
        /// Applies <paramref name="character"/> to <paramref name="player"/>. Must run after every
        /// network behaviour of the player has spawned.
        /// </summary>
        /// <param name="player">Spawned player object.</param>
        /// <param name="character">Choice the connection approval validated.</param>
        public static void ServerApply(GameObject player, in CharacterChoice character)
        {
            if (player.TryGetComponent(out PlayerIdentity identity))
            {
                identity.ServerSetAccessLevel(ServerGmAccess.Current.LevelOf(character.Name));
            }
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
