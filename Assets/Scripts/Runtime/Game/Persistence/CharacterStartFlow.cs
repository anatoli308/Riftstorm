using System;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Access;
using UnityEngine;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Server: the one place that decides how a freshly spawned player starts, as a fresh level 1
    /// character or from a saved snapshot, and that announces a player before it despawns so its
    /// state can be captured.
    /// </summary>
    public static class CharacterStartFlow
    {
        /// <summary>
        /// Server: a player finished its start. Second argument: the result of applying its
        /// snapshot, or <c>null</c> for a character that started fresh without one. A result that
        /// is not <see cref="SnapshotApplyResult.Applied"/> means the player started fresh although
        /// a saved character exists; that saved character must not be overwritten.
        /// </summary>
        public static event Action<GameObject, SnapshotApplyResult> ServerPlayerStarted;

        /// <summary>
        /// Server: a player object is about to despawn (disconnect, shutdown). Every component
        /// still holds its state, so <see cref="CharacterPersistence.Capture"/> works here; after
        /// this call it no longer does.
        /// </summary>
        public static event Action<GameObject> ServerPlayerLeaving;

        /// <summary>
        /// Starts the character of <paramref name="player"/>: its access level (the higher of the
        /// server's GM list and its account), then the snapshot when there is one, else the fresh
        /// start. Must run after every network behaviour of the player has spawned.
        /// </summary>
        /// <param name="player">Spawned player object.</param>
        /// <param name="character">Choice the connection approval validated.</param>
        /// <param name="snapshot">Saved character, or <c>null</c> for a fresh one.</param>
        /// <param name="accountLevel">Access level of the player's account; <see cref="GmLevel.Player"/> for a guest.</param>
        /// <returns>The result of applying <paramref name="snapshot"/>; <c>null</c> without one.</returns>
        public static SnapshotApplyResult ServerStart(GameObject player, in CharacterChoice character, CharacterSnapshot snapshot,
            GmLevel accountLevel = GmLevel.Player)
        {
            if (player.TryGetComponent(out PlayerIdentity identity))
            {
                identity.ServerSetAccessLevel(ServerGmAccess.Current.LevelOf(character.Name, accountLevel));
            }
            SnapshotApplyResult result = snapshot != null ? CharacterPersistence.Apply(player, snapshot) : null;
            if (result == null || !result.Applied)
            {
                FreshCharacterSetup.ServerApply(player);
            }
            LogResult(character.Name, result);
            ServerPlayerStarted?.Invoke(player, result);
            return result;
        }

        /// <summary>Raises <see cref="ServerPlayerLeaving"/>; called by the player object before it despawns.</summary>
        /// <param name="player">Player object that is still spawned.</param>
        public static void ServerNotifyLeaving(GameObject player)
        {
            ServerPlayerLeaving?.Invoke(player);
        }

        private static void LogResult(string characterName, SnapshotApplyResult result)
        {
            if (result == null)
            {
                return;
            }
            if (!result.Applied)
            {
                Debug.LogError($"[CharacterStartFlow] Saved character of '{characterName}' was not applied, it starts fresh: {result.Error}");
                return;
            }
            for (int index = 0; index < result.Warnings.Count; index++)
            {
                Debug.LogWarning($"[CharacterStartFlow] '{characterName}': {result.Warnings[index]}");
            }
        }
    }
}
