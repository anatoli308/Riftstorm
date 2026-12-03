using Riftstorm.Core.Accounts;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The login of this client: who is logged in and the token that proves it. It exists only
    /// in memory; nothing of it is written to disk or to a log.
    /// </summary>
    public sealed class LoginSession
    {
        /// <summary>Seconds before the real expiry at which the token already counts as expired.</summary>
        public const double ExpiryMarginSeconds = 30d;

        /// <summary>Id of the account; 0 when nobody is logged in.</summary>
        public long AccountId { get; private set; }

        /// <summary>Account name as the service stores it; empty when nobody is logged in.</summary>
        public string Username { get; private set; } = string.Empty;

        /// <summary>Login token; <c>null</c> when nobody is logged in.</summary>
        public string Token { get; private set; }

        /// <summary>Time on the clock of <see cref="Start"/> after which the token is no longer used.</summary>
        public double ExpiresAt { get; private set; }

        /// <summary>True when a token is held.</summary>
        public bool IsLoggedIn => !string.IsNullOrEmpty(Token);

        /// <summary>Takes over a successful login.</summary>
        /// <param name="login">Answer of the account service.</param>
        /// <param name="now">Current time in seconds on the clock <see cref="IsExpired"/> is asked with.</param>
        public void Start(LoginResponse login, double now)
        {
            AccountId = login.AccountId;
            Username = login.Username ?? string.Empty;
            Token = login.Token;
            ExpiresAt = now + login.ExpiresInSeconds - ExpiryMarginSeconds;
        }

        /// <summary>True when a token is held that the service will no longer accept.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool IsExpired(double now) => IsLoggedIn && now >= ExpiresAt;

        /// <summary>Forgets the login.</summary>
        public void Clear()
        {
            AccountId = 0;
            Username = string.Empty;
            Token = null;
            ExpiresAt = 0d;
        }

        /// <summary>Text for logs; never holds the token.</summary>
        public override string ToString() => IsLoggedIn ? $"account {AccountId} ({Username})" : "not logged in";
    }

    /// <summary>
    /// Tells whether the answer of a request still belongs to what the screen shows. Every new
    /// request and every change of the screen takes a new number; an answer whose number is no
    /// longer the newest is ignored.
    /// </summary>
    public sealed class RequestGuard
    {
        private int m_Newest;

        /// <summary>Starts a request and returns its number.</summary>
        public int Begin() => ++m_Newest;

        /// <summary>Makes every running request stale.</summary>
        public void Invalidate() => m_Newest++;

        /// <summary>True when no request was started and nothing was invalidated since <paramref name="ticket"/>.</summary>
        /// <param name="ticket">Number from <see cref="Begin"/>.</param>
        public bool IsCurrent(int ticket) => ticket == m_Newest;
    }
}
