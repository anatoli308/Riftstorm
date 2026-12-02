using Riftstorm.Core.Characters;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Player
{
    /// <summary>
    /// Server: turns a freshly spawned player object into a level 1 character of the chosen class
    /// with the class's starting items and full health and mana. Nothing is persisted, so every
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
            if (!player.TryGetComponent(out PlayerProgression progression))
            {
                return;
            }
            progression.ServerInitialise(character.ClassId);

            ClassArchetype archetype = ProgressionTables.Current.FindClass(progression.ClassId);
            if (archetype != null && player.TryGetComponent(out PlayerItemActions itemActions))
            {
                itemActions.ServerGiveStartingItems(archetype.StartingItems);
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
