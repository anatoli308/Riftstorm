using Riftstorm.Game.Player;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI.Console;
using Riftstorm.Gameplay.Progression;
using Unity.Collections;
using Unity.Netcode;

namespace Riftstorm.Game.Progression
{
    /// <summary>Development commands the console sends to <see cref="PlayerProgression"/>.</summary>
    public enum ProgressionDevCommand : byte
    {
        /// <summary>Set the level to the value.</summary>
        SetLevel = 0,
        /// <summary>Add the value as experience.</summary>
        AddExperience = 1,
        /// <summary>Learn the spell with the value as entry, without cost.</summary>
        LearnSpell = 2,
        /// <summary>Learn every learnable class ability, without cost.</summary>
        LearnAll = 3,
        /// <summary>Add the value as stat points and as skill points.</summary>
        AddPoints = 4,
    }

    public sealed partial class PlayerProgression
    {
        private const int MaxDevAmount = 1_000_000;

        // ---- Checks for the HUD (server and owner) ----

        /// <summary>Whether a stat point can be spent on <paramref name="stat"/> right now.</summary>
        /// <param name="stat">Primary stat.</param>
        public ProgressionResult CheckSpendStatPoint(PrimaryStat stat)
        {
            return m_Progress != null ? m_Progress.CheckSpendStatPoint(stat) : ProgressionResult.NotReady;
        }

        /// <summary>Whether the ability <paramref name="spellEntry"/> can be learned right now.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public ProgressionResult CheckLearnSpell(int spellEntry)
        {
            return m_Progress != null
                ? m_Progress.CheckLearnSpell(spellEntry, SpellLearnRules.IsLearnable(SpellCatalogLoader.GetTemplateOrNull(spellEntry)))
                : ProgressionResult.NotReady;
        }

        /// <summary>Whether the rank of the ability <paramref name="spellEntry"/> can be raised right now.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public ProgressionResult CheckRaiseSpellRank(int spellEntry)
        {
            return m_Progress != null
                ? m_Progress.CheckRaiseSpellRank(spellEntry, SpellLearnRules.HasRanks(SpellCatalogLoader.GetTemplateOrNull(spellEntry)))
                : ProgressionResult.NotReady;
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

        /// <summary>Owner: asks the server to learn the ability <paramref name="spellEntry"/> for one skill point.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public void RequestLearnSpell(int spellEntry)
        {
            if (IsSpawned && IsOwner)
            {
                LearnSpellServerRpc(spellEntry);
            }
        }

        /// <summary>Owner: asks the server to raise the rank of the ability <paramref name="spellEntry"/> for one skill point.</summary>
        /// <param name="spellEntry">Entry of the spell.</param>
        public void RequestRaiseSpellRank(int spellEntry)
        {
            if (IsSpawned && IsOwner)
            {
                RaiseSpellRankServerRpc(spellEntry);
            }
        }

        /// <summary>Owner: sends a development command; the server runs it only in the editor or a development build.</summary>
        /// <param name="command">Command.</param>
        /// <param name="value">Level, amount or spell entry; unused for <see cref="ProgressionDevCommand.LearnAll"/>.</param>
        public void RequestDevCommand(ProgressionDevCommand command, int value)
        {
            if (IsSpawned && IsOwner)
            {
                DevCommandServerRpc((byte)command, value);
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
            bool isLearnable = SpellLearnRules.IsLearnable(SpellCatalogLoader.GetTemplateOrNull(spellEntry));
            ServerFinishRequest(m_Progress.LearnSpell(spellEntry, isLearnable), spellEntry);
        }

        [ServerRpc]
        private void RaiseSpellRankServerRpc(int spellEntry)
        {
            if (m_Progress == null)
            {
                return;
            }
            bool hasRanks = SpellLearnRules.HasRanks(SpellCatalogLoader.GetTemplateOrNull(spellEntry));
            ServerFinishRequest(m_Progress.RaiseSpellRank(spellEntry, hasRanks), spellEntry);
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

        // ---- Development commands ----

        [ServerRpc]
        private void DevCommandServerRpc(byte command, int value)
        {
            if (!DevCommandGate.IsAllowed)
            {
                DevReplyClientRpc(DevCommandGate.RefusedMessage, m_OwnerRpcParams);
                return;
            }
            if (m_Progress == null || value < 0 || value > MaxDevAmount)
            {
                DevReplyClientRpc("Invalid value.", m_OwnerRpcParams);
                return;
            }
            DevReplyClientRpc(ServerRunDevCommand((ProgressionDevCommand)command, value), m_OwnerRpcParams);
        }

        private FixedString128Bytes ServerRunDevCommand(ProgressionDevCommand command, int value)
        {
            switch (command)
            {
                case ProgressionDevCommand.SetLevel:
                    bool leveledUp = m_Progress.SetLevel(value) > 0;
                    ServerPublish();
                    if (leveledUp)
                    {
                        ServerAnnounceLevelUp();
                    }
                    return $"Level set to {m_Progress.Level}.";
                case ProgressionDevCommand.AddExperience:
                    ServerAddExperience(value);
                    return $"Added {value} experience (level {m_Progress.Level}, {m_Progress.Experience}/{m_Progress.ExperienceToNextLevel}).";
                case ProgressionDevCommand.LearnSpell:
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
                case ProgressionDevCommand.LearnAll:
                    return $"Learned {ServerLearnAllClassAbilities()} abilities.";
                case ProgressionDevCommand.AddPoints:
                    m_Progress.GrantPoints(value, value);
                    ServerPublish();
                    return $"Added {value} stat and {value} skill points.";
                default:
                    return "Unknown command.";
            }
        }

        private int ServerLearnAllClassAbilities()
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
        private void DevReplyClientRpc(FixedString128Bytes message, ClientRpcParams rpcParams = default)
        {
            if (IsOwner)
            {
                ConsoleLog.System(message.ToString());
            }
        }
    }
}
