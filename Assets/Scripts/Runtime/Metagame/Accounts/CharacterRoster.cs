using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The characters of the logged-in account as last loaded, with the selected one. The
    /// selection is remembered per account in the <see cref="AccountMemory"/>.
    /// </summary>
    public sealed class CharacterRoster
    {
        private readonly AccountMemory m_Memory;
        private readonly List<AccountCharacter> m_Characters = new();
        private string m_Username = string.Empty;

        /// <summary>Creates an empty roster.</summary>
        /// <param name="memory">Remembers the selected character per account.</param>
        public CharacterRoster(AccountMemory memory)
        {
            m_Memory = memory ?? throw new ArgumentNullException(nameof(memory));
        }

        /// <summary>The characters in the order of the service (oldest first).</summary>
        public IReadOnlyList<AccountCharacter> Characters => m_Characters;

        /// <summary>Most characters the account may have; 0 until the list was loaded.</summary>
        public int MaxCharacters { get; private set; }

        /// <summary>True once the list was loaded for this login.</summary>
        public bool Loaded { get; private set; }

        /// <summary>Id of the selected character; 0 for none.</summary>
        public long SelectedId { get; private set; }

        /// <summary>True when the account may get another character.</summary>
        public bool CanCreate => Loaded && CharacterListText.CanCreate(m_Characters.Count, MaxCharacters);

        /// <summary>The selected character; <c>null</c> for none.</summary>
        public AccountCharacter Selected => Find(SelectedId);

        /// <summary>
        /// Takes over a loaded list and selects <paramref name="wantedId"/> when it still exists,
        /// else the character remembered for the account, else the first.
        /// </summary>
        /// <param name="username">Account the list belongs to.</param>
        /// <param name="list">Answer of the account service.</param>
        /// <param name="wantedId">Character to keep selected; 0 for none.</param>
        public void Replace(string username, CharacterListResponse list, long wantedId)
        {
            m_Username = username ?? string.Empty;
            m_Characters.Clear();
            List<AccountCharacter> loaded = list.Characters;
            for (int index = 0; loaded != null && index < loaded.Count; index++)
            {
                if (loaded[index] != null)
                {
                    m_Characters.Add(loaded[index]);
                }
            }
            MaxCharacters = list.MaxCharacters;
            Loaded = true;
            Choose(AccountFlowRules.PickCharacter(m_Characters, wantedId, m_Memory.LastCharacterId(m_Username)));
        }

        /// <summary>Appends a character the service just created and selects it.</summary>
        public void Add(AccountCharacter created)
        {
            m_Characters.Add(created);
            Choose(created.Id);
        }

        /// <summary>Removes a deleted character and selects the first that is left.</summary>
        /// <param name="characterId">Id of the deleted character.</param>
        public void Remove(long characterId)
        {
            AccountCharacter character = Find(characterId);
            if (character == null)
            {
                return;
            }
            m_Characters.Remove(character);
            m_Memory.RememberCharacter(m_Username, 0);
            Choose(AccountFlowRules.PickCharacter(m_Characters, 0, 0));
        }

        /// <summary>Selects a character of the list; false when it is not in the list or already selected.</summary>
        /// <param name="characterId">Id of the character.</param>
        public bool Select(long characterId)
        {
            if (characterId == SelectedId || Find(characterId) == null)
            {
                return false;
            }
            Choose(characterId);
            return true;
        }

        /// <summary>Forgets the list (logout); what was remembered on disk stays.</summary>
        public void Clear()
        {
            m_Characters.Clear();
            m_Username = string.Empty;
            MaxCharacters = 0;
            Loaded = false;
            SelectedId = 0;
        }

        private void Choose(long characterId)
        {
            SelectedId = characterId;
            if (characterId > 0)
            {
                m_Memory.RememberCharacter(m_Username, characterId);
            }
        }

        private AccountCharacter Find(long characterId)
        {
            for (int index = 0; characterId > 0 && index < m_Characters.Count; index++)
            {
                if (m_Characters[index].Id == characterId)
                {
                    return m_Characters[index];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Wraps the requests of the account screens so that nothing escapes as an exception: a
    /// request that throws counts as one that got no answer.
    /// </summary>
    public static class AccountCalls
    {
        /// <summary>Runs a request that answers with a body.</summary>
        /// <param name="send">Starts the request.</param>
        public static async Task<AccountResult<T>> SendAsync<T>(Func<Task<AccountResult<T>>> send) where T : class
        {
            try
            {
                return await send() ?? AccountResult<T>.From(NoAnswer());
            }
            catch (Exception exception)
            {
                LogFailure(exception);
                return AccountResult<T>.From(NoAnswer());
            }
        }

        /// <summary>Runs a request that answers without a body.</summary>
        /// <param name="send">Starts the request.</param>
        public static async Task<AccountResult> SendPlainAsync(Func<Task<AccountResult>> send)
        {
            try
            {
                return await send() ?? NoAnswer();
            }
            catch (Exception exception)
            {
                LogFailure(exception);
                return NoAnswer();
            }
        }

        private static AccountResult NoAnswer()
        {
            return AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage);
        }

        /// <summary>Only the type is logged: a message could repeat parts of the request.</summary>
        private static void LogFailure(Exception exception)
        {
            Debug.LogWarning($"[AccountFlow] A request to the account service failed with {exception.GetType().Name}.");
        }
    }
}
