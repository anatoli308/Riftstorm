using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private float m_NextRegenerationTime;

        /// <summary>
        /// Einziger Einstieg fuer die Basiswerte eines Spielers aus Klasse, Level und verteilten
        /// Punkten (<see cref="Riftstorm.Game.Progression.PlayerProgression"/>). Ersetzt die
        /// serialisierten Werte auf jedem Peer; Ausruestung und Auren kommen wie bisher obendrauf.
        /// Der Server klammert Leben und Mana auf die neuen Maxima.
        /// </summary>
        /// <param name="level">Level des Spielers.</param>
        /// <param name="values">Basiswerte dieses Levels.</param>
        public void ApplyPlayerBaseValues(int level, in PlayerBaseValues values)
        {
            m_Level = Mathf.Max(1, level);
            m_MaxHp = Mathf.Max(1, values.MaxHealth);
            m_MaxMana = Mathf.Max(0, values.MaxMana);
            m_Strength = Mathf.Max(0, values.Strength);
            m_Agility = Mathf.Max(0, values.Agility);
            m_Willpower = Mathf.Max(0, values.Willpower);
            m_Intelligence = Mathf.Max(0, values.Intelligence);
            m_Courage = Mathf.Max(0, values.Courage);
            if (!IsSpawned)
            {
                return;
            }
            // PlayerStats meldet die Aenderung an HUDs und an die Cap-Klammerung dieser Klasse.
            if (m_PlayerStats != null)
            {
                m_PlayerStats.NotifyBaseStatsChanged();
            }
            else if (IsServer)
            {
                ServerOnStatsChanged();
            }
            else
            {
                ClientOnStatsChanged();
            }
        }

        /// <summary>Setzt nur das Level eines Spielers, wenn seine Klasse keine Basiswerte liefert.</summary>
        /// <param name="level">Level des Spielers.</param>
        public void ApplyPlayerLevel(int level)
        {
            m_Level = Mathf.Max(1, level);
        }

        /// <summary>
        /// Server-Tick: regeneriert alle <see cref="ProgressionRules.RegenerationTickSeconds"/> Leben
        /// und Mana eines lebenden Spielers bzw. das Mana eines kaempfenden NPCs
        /// (<see cref="RegenerationRules"/>). Ohne Floating-Text.
        /// </summary>
        /// <param name="now">Aktuelle <see cref="Time.time"/>.</param>
        private void ServerTickRegeneration(float now)
        {
            if (now < m_NextRegenerationTime)
            {
                return;
            }
            ProgressionRules rules = ProgressionRules.Current;
            m_NextRegenerationTime = now + rules.RegenerationTickSeconds;
            if (IsDead)
            {
                return;
            }
            bool inCombat = IsInCombat;
            if (m_NpcController != null)
            {
                ServerRegenerateMana(RegenerationRules.NpcManaPerTick(rules, inCombat, MaxMana));
                return;
            }
            if (!m_IsPlayer)
            {
                return;
            }
            int health = RegenerationRules.PlayerHealthPerTick(rules, inCombat, MaxHp, GetEffectiveStat(StatId.Regeneration));
            if (health > 0 && m_CurrentHp.Value < MaxHp)
            {
                m_CurrentHp.Value = Mathf.Min(MaxHp, m_CurrentHp.Value + health);
            }
            ServerRegenerateMana(RegenerationRules.PlayerManaPerTick(rules, inCombat, MaxMana, GetEffectiveStat(StatId.Meditate)));
        }

        private void ServerRegenerateMana(int amount)
        {
            if (amount <= 0 || !HasMana)
            {
                return;
            }
            int maxMana = MaxMana;
            if (m_CurrentMana.Value < maxMana)
            {
                m_CurrentMana.Value = Mathf.Min(maxMana, m_CurrentMana.Value + amount);
            }
        }
    }
}
