using System;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;

namespace Riftstorm.Game.UI.Social
{
    /// <summary>
    /// Players online on all game servers, asked from the account service (<c>GET /api/status</c>,
    /// needs no login). A count exists only after an answer; a failed question removes it
    /// without a message, so an unreachable service simply shows nothing.
    /// </summary>
    public sealed class GlobalPopulation
    {
        private readonly Func<Task<AccountResult<StatusResponse>>> m_Ask;
        private int m_Ticket;

        /// <summary>True while <see cref="Online"/> holds an answer of the service.</summary>
        public bool HasCount { get; private set; }

        /// <summary>Account characters online on all game servers.</summary>
        public int Online { get; private set; }

        /// <summary>The count appeared, changed or went away.</summary>
        public event Action Changed;

        /// <summary>Creates the source.</summary>
        /// <param name="ask">Asks the service; expected failures come back as results, not exceptions.</param>
        public GlobalPopulation(Func<Task<AccountResult<StatusResponse>>> ask)
        {
            m_Ask = ask ?? throw new ArgumentNullException(nameof(ask));
        }

        /// <summary>The source that asks the account service of <see cref="AccountSettings.Current"/>.</summary>
        public static GlobalPopulation OfAccountService()
        {
            AccountServiceClient client = AccountServiceClient.ForPlayers(AccountSettings.Current);
            return new GlobalPopulation(client.StatusAsync);
        }

        /// <summary>Asks the service; the answer of an older question that arrives later is ignored.</summary>
        public async void Refresh()
        {
            int ticket = ++m_Ticket;
            AccountResult<StatusResponse> result = await m_Ask();
            if (ticket != m_Ticket)
            {
                return;
            }
            bool answered = result != null && result.IsOk && result.Value != null;
            Set(answered, answered ? result.Value.Online : 0);
        }

        /// <summary>Forgets the count and any answer still under way.</summary>
        public void Clear()
        {
            m_Ticket++;
            Set(false, 0);
        }

        private void Set(bool hasCount, int online)
        {
            if (hasCount == HasCount && online == Online)
            {
                return;
            }
            HasCount = hasCount;
            Online = online;
            Changed?.Invoke();
        }
    }
}
