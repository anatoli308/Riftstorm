using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Berechnet das Intervall zwischen zwei Auto-Attacks eines Spielers (Swing-Timer).
    /// </summary>
    /// <remarks>
    /// Lesart der Daten:
    /// <list type="bullet">
    /// <item><description>
    /// Basis ist <see cref="WeaponDefinition.AttackCooldown"/> der gefuehrten Waffe.
    /// </description></item>
    /// <item><description>
    /// Die Stats MeleeCooldown (12) und RangedCooldown (14) sind das Intervall selbst in
    /// Millisekunden: ein flacher Wert (Item, Affix, <c>ModifyStat</c>-Aura) wird addiert,
    /// negativ = schneller. Kein Item und kein Affix traegt die Stats heute.
    /// </description></item>
    /// <item><description>
    /// <c>ModifyStatPct</c> auf diese Stats aendert das Intervall prozentual: Arrow Flurry
    /// (42) traegt -50 mit dem Text "Reduces the cooldown on Ranged Attack by 50 %".
    /// </description></item>
    /// <item><description>
    /// <c>ModifyMeleeSpeedPct</c> / <c>ModifyRangedSpeedPct</c> aendern das Angriffstempo
    /// prozentual, das Intervall also umgekehrt: Wisdom of Lazarus -30 ("Resting") und
    /// Drunk -25 verlangsamen, -30 % Tempo ergibt Intervall / 0,7.
    /// </description></item>
    /// </list>
    /// </remarks>
    public static class SwingTimerRules
    {
        /// <summary>Intervall ohne aufloesbare Waffe der passenden Art, in Millisekunden.</summary>
        public static int FallbackIntervalMs => CombatTuning.Current.SwingFallbackIntervalMs;

        /// <summary>Untergrenze des Intervalls in Millisekunden.</summary>
        public static int MinIntervalMs => CombatTuning.Current.SwingMinIntervalMs;

        /// <summary>Kleinster Tempo-Faktor; begrenzt das Intervall bei Tempo-Auren von -100 % und weniger.</summary>
        public static float MinSpeedFactor => CombatTuning.Current.SwingMinSpeedFactor;

        private const float MillisecondsPerSecond = 1000f;
        private const float PercentToFactor = 0.01f;

        /// <summary>
        /// Angriffsintervall, das <paramref name="weapon"/> selbst vorgibt, in Millisekunden;
        /// <see cref="FallbackIntervalMs"/> ohne Waffe oder ohne gueltigen Wert.
        /// </summary>
        public static int BaseIntervalMs(WeaponDefinition weapon)
        {
            if (weapon == null || weapon.AttackCooldown <= 0f)
            {
                return FallbackIntervalMs;
            }
            return Mathf.RoundToInt(weapon.AttackCooldown * MillisecondsPerSecond);
        }

        /// <summary>
        /// Intervall, mit dem <paramref name="weapon"/> ohne Stats und Auren zuschlaegt, in
        /// Sekunden. Fuer die Anzeige einer nicht ausgeruesteten Waffe.
        /// </summary>
        public static float WeaponIntervalSeconds(WeaponDefinition weapon)
        {
            return ComputeIntervalMs(BaseIntervalMs(weapon), 0, 0, 0) / MillisecondsPerSecond;
        }

        /// <summary>
        /// Effektives Intervall in Millisekunden:
        /// <c>(Waffe + flach) * (1 + cooldownPct/100) / (1 + speedPct/100)</c>, mindestens
        /// <see cref="MinIntervalMs"/>.
        /// </summary>
        /// <param name="weaponIntervalMs">Intervall der Waffe (<see cref="BaseIntervalMs"/>).</param>
        /// <param name="cooldownFlatMs">Flacher Wert des Cooldown-Stats in Millisekunden; negativ = schneller.</param>
        /// <param name="cooldownPct">Prozentuale Aenderung des Intervalls; negativ = schneller.</param>
        /// <param name="speedPct">Prozentuale Aenderung des Angriffstempos; negativ = langsamer.</param>
        public static int ComputeIntervalMs(int weaponIntervalMs, int cooldownFlatMs, int cooldownPct, int speedPct)
        {
            float interval = weaponIntervalMs + cooldownFlatMs;
            interval *= 1f + (cooldownPct * PercentToFactor);
            interval /= Mathf.Max(MinSpeedFactor, 1f + (speedPct * PercentToFactor));
            return Mathf.Max(MinIntervalMs, Mathf.RoundToInt(interval));
        }
    }
}
