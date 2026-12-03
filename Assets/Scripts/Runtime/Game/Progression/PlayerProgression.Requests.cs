using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Console;
using Riftstorm.Gameplay.Access;
using Riftstorm.Gameplay.Progression;
using Unity.Collections;
using Unity.Netcode;

namespace Riftstorm.Game.Progression
{
    /// <summary>Game master commands the console sends to <see cref="PlayerProgression"/>.</summary>
    public enum ProgressionGmCommand : byte
    {
        /// <summary>Set the level to the value.</summary>
        SetLevel = 0,
        /// <summary>Add the value as experience.</summary>
        AddExperience = 1,
        /// <summary>Learn the spell with the value as entry, without cost.</summary>
        LearnSpell = 2,
        /// <summary>Learn every learnable ability, without cost.</summary>
        LearnAll = 3,
        /// <summary>Add the value as stat points, as skill points and as talent points.</summary>
        AddPoints = 4,
    }

    /// <summary>Links <see cref="ProgressionGmCommand"/> to the console commands of <see cref="CommandAccessRules"/>.</summary>
    public static class ProgressionGmCommands
    {
        /// <summary>Console command name of <paramref name="command"/>; <c>null</c> for an unknown value.</summary>
        /// <param name="command">Command.</param>
        public static string ConsoleName(ProgressionGmCommand command) => command switch
        {
            ProgressionGmCommand.SetLevel => CommandAccessRules.Level,
            ProgressionGmCommand.AddExperience => CommandAccessRules.Experience,
            ProgressionGmCommand.LearnSpell => CommandAccessRules.Learn,
            ProgressionGmCommand.LearnAll => CommandAccessRules.Learn,
            ProgressionGmCommand.AddPoints => CommandAccessRules.Points,
            _ => null,
        };
    }

    public sealed partial class PlayerProgression
    {
        private const int MaxGmAmount = 1_000_000;

        // ---- Checks for the HUD (server and owner) ----

        /// <summary>Whether a stat point can be spent on <paramref name="stat"/> right now.</summary>
        /// <param name="stat">Primary stat.</param>
        public ProgressionResult CheckSpendStatPoint(PrimaryStat stat)
        {
            return m_Progress != null ? m_Progress.CheckSpendStatPoint(stat) : ProgressionResult.NotReady;
        }

        /// <summary>
        /// Whether the ability or talent <paramref name="spellEntry"/> can be learned right now. A talent
        /// costs a talent point (<see cref="ProgressionResult.NoTalentPoints"/>), an ability a skill point.
        /// </summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public ProgressionResult CheckLearnSpell(int spellEntry)
        {
            if (m_Progress == null)
            {
                return ProgressionResult.NotReady;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            return m_Progress.CheckLearnSpell(spellEntry, SpellLearnRules.IsLearnable(spell), SpellLearnRules.PoolOf(spell));
        }

        /// <summary>
        /// Whether the rank of <paramref name="spellEntry"/> can be raised right now, paid from the pool
        /// of the spell and limited by its <c>max_rank</c> and the character level.
        /// </summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public ProgressionResult CheckRaiseSpellRank(int spellEntry)
        {
            if (m_Progress == null)
            {
                return ProgressionResult.NotReady;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            return m_Progress.CheckRaiseSpellRank(
                spellEntry, SpellLearnRules.HasRanks(spell), SpellLearnRules.PoolOf(spell), SpellLearnRules.MaxRankOf(spell));
        }

        /// <summary>
        /// Highest rank the ability or talent <paramref name="spellEntry"/> can reach: its own <c>max_rank</c>,
        /// else the maximum of the progression rules; <see cref="SpellRankRules.DefaultRank"/> for a spell
        /// whose rank cannot be raised.
        /// </summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public int GetMaxSpellRank(int spellEntry)
        {
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            if (!SpellLearnRules.HasRanks(spell))
            {
                return SpellRankRules.DefaultRank;
            }
            int maxRank = SpellLearnRules.MaxRankOf(spell);
            return m_Progress != null ? m_Progress.HighestRank(maxRank) : ProgressionRules.Current.HighestRank(maxRank);
        }

        // ---- Owner requests ----

        /// <summary>Owner: asks the server to spend one stat point on <paramref name="stat"/>.</summary>
        /// <param name="stat">Primary stat.</param>
        public void RequestSpendStatPoint(PrimaryStat stat)
        {
            if (IsSpawned && IsOwner)
            {
                SpendStatPointServerRpc((byte)stat);
            }
        }

        /// <summary>Owner: asks the server to learn <paramref name="spellEntry"/> for one skill point (ability) or talent point (talent).</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public void RequestLearnSpell(int spellEntry)
        {
            if (IsSpawned && IsOwner)
            {
                LearnSpellServerRpc(spellEntry);
            }
        }

        /// <summary>Owner: asks the server to raise the rank of <paramref name="spellEntry"/> for one skill point (ability) or talent point (talent).</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public void RequestRaiseSpellRank(int spellEntry)
        {
            if (IsSpawned && IsOwner)
            {
                RaiseSpellRankServerRpc(spellEntry);
            }
        }

        /// <summary>Owner: sends a game master command; the server runs it only for a sufficient access level.</summary>
        /// <param name="command">Command.</param>
        /// <param name="value">Level, amount or spell entry; unused for <see cref="ProgressionGmCommand.LearnAll"/>.</param>
        public void RequestGmCommand(ProgressionGmCommand command, int value)
        {
            if (IsSpawned && IsOwner)
            {
                GmCommandServerRpc((byte)command, value);
            }
        }

        [ServerRpc]
        private void SpendStatPointServerRpc(byte stat)
        {
            if (m_Progress == null)
            {
                return;
            }
            ProgressionResult result = PrimaryStats.IsDefined(stat)
                ? m_Progress.SpendStatPoint((PrimaryStat)stat)
                : ProgressionResult.StatNotSpendable;
            ServerFinishRequest(result, changedSpell: 0);
        }

        [ServerRpc]
        private void LearnSpellServerRpc(int spellEntry)
        {
            if (m_Progress == null)
            {
                return;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            ProgressionResult result = m_Progress.LearnSpell(
                spellEntry, SpellLearnRules.IsLearnable(spell), SpellLearnRules.PoolOf(spell));
            ServerFinishRequest(result, spellEntry);
        }

        [ServerRpc]
        private void RaiseSpellRankServerRpc(int spellEntry)
        {
            if (m_Progress == null)
            {
                return;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            ProgressionResult result = m_Progress.RaiseSpellRank(
                spellEntry, SpellLearnRules.HasRanks(spell), SpellLearnRules.PoolOf(spell), SpellLearnRules.MaxRankOf(spell));
            ServerFinishRequest(result, spellEntry);
        }

        private void ServerFinishRequest(ProgressionResult result, int changedSpell)
        {
            if (result != ProgressionResult.Ok)
            {
                RequestRefusedClientRpc((byte)result, m_OwnerRpcParams);
                return;
            }
            if (changedSpell > 0)
            {
                ServerPublishSpell(changedSpell);
            }
            ServerPublish();
        }

        [ClientRpc]
        private void RequestRefusedClientRpc(byte result, ClientRpcParams rpcParams = default)
        {
            if (IsOwner)
            {
                RequestRefused?.Invoke((ProgressionResult)result);
            }
        }

        // ---- Game master commands ----

        [ServerRpc]
        private void GmCommandServerRpc(byte command, int value)
        {
            string commandName = ProgressionGmCommands.ConsoleName((ProgressionGmCommand)command);
            if (commandName == null)
            {
                GmReplyClientRpc("Unknown command.", m_OwnerRpcParams);
                return;
            }
            if (m_Identity == null || !m_Identity.ServerAuthorize(commandName))
            {
                return;
            }
            if (m_Progress == null || value < 0 || value > MaxGmAmount)
            {
                GmReplyClientRpc("Invalid value.", m_OwnerRpcParams);
                return;
            }
            GmReplyClientRpc(ServerRunGmCommand((ProgressionGmCommand)command, value), m_OwnerRpcParams);
        }

        private FixedString128Bytes ServerRunGmCommand(ProgressionGmCommand command, int value)
        {
            switch (command)
            {
                case ProgressionGmCommand.SetLevel:
                    bool leveledUp = m_Progress.SetLevel(value) > 0;
                    ServerPublish();
                    if (leveledUp)
                    {
                        ServerAnnounceLevelUp();
                    }
                    return $"Level set to {m_Progress.Level}.";
                case ProgressionGmCommand.AddExperience:
                    ServerAddExperience(value);
                    return $"Added {value} experience (level {m_Progress.Level}, {m_Progress.Experience}/{m_Progress.ExperienceToNextLevel}).";
                case ProgressionGmCommand.LearnSpell:
                    if (SpellCatalogLoader.GetTemplateOrNull(value) == null)
                    {
                        return $"Unknown spell {value}.";
                    }
                    if (!m_Progress.GrantSpell(value))
                    {
                        return $"Spell {value} is already known.";
                    }
                    ServerPublishSpell(value);
                    return $"Learned spell {value}.";
                case ProgressionGmCommand.LearnAll:
                    return $"Learned {ServerLearnAllAbilities()} abilities.";
                case ProgressionGmCommand.AddPoints:
                    m_Progress.GrantPoints(value, value, value);
                    ServerPublish();
                    return $"Added {value} stat, skill and talent points.";
                default:
                    return "Unknown command.";
            }
        }

        private int ServerLearnAllAbilities()
        {
            int learned = 0;
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (SpellLearnRules.IsLearnable(spell) && m_Progress.GrantSpell(spell.Entry))
                {
                    ServerPublishSpell(spell.Entry);
                    learned++;
                }
            }
            return learned;
        }

        [ClientRpc]
        private void GmReplyClientRpc(FixedString128Bytes message, ClientRpcParams rpcParams = default)
        {
            if (IsOwner)
            {
                ConsoleLog.System(message.ToString());
            }
        }
    }
}
