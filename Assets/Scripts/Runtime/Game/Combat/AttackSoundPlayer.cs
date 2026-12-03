using Riftstorm.Gameplay.Combat;
using Riftstorm.Management.SoundManagement;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Client: plays the sounds of melee auto-attacks from <see cref="AttackSounds"/>: the swing at
    /// the attacker, the impact at the victim. Abilities and ranged attacks get their sounds from
    /// the spell visual kits.
    /// </summary>
    internal static class AttackSoundPlayer
    {
        /// <summary>Plays one swing sound of <paramref name="weaponType"/> at <paramref name="position"/>.</summary>
        public static void PlaySwing(WeaponType weaponType, Vector3 position)
        {
            Play(AttackSounds.Current.Swing(weaponType, Random.Range(0, int.MaxValue)), position);
        }

        /// <summary>Plays one impact sound when <paramref name="result"/> of a melee hit removed health.</summary>
        /// <param name="kind">Kind of the hit; only melee hits sound.</param>
        /// <param name="result">Outcome of the hit.</param>
        /// <param name="amount">Health the hit removed.</param>
        /// <param name="position">Position of the victim.</param>
        public static void PlayImpact(DamageKind kind, HitResult result, int amount, Vector3 position)
        {
            if (kind != DamageKind.Melee || amount <= 0 || !Lands(result))
            {
                return;
            }
            Play(AttackSounds.Current.Impact(Random.Range(0, int.MaxValue)), position);
        }

        private static bool Lands(HitResult result)
        {
            return result is HitResult.Hit or HitResult.Crit or HitResult.Block or HitResult.GlancingBlow;
        }

        private static void Play(string fileName, Vector3 position)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return;
            }
            SoundManager sounds = ServiceLocator.Get<SoundManager>();
            sounds?.PlayAtPoint(fileName, position);
        }
    }
}
