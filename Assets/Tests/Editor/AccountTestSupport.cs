using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Riftstorm.Core.Accounts;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Account service in memory: records every request and answers from its fields. Requests
    /// that <see cref="HoldWhen"/> selects stay under way until <see cref="ReleaseHeld"/>.
    /// </summary>
    internal sealed class FakeAccountService : IAccountTransport
    {
        public const string JoinPath = "/api/server/join";
        public const string LeavePath = "/api/server/leave";
        public const string PresencePath = "/api/server/presence";
        public const string StateSuffix = "/state";

        private readonly List<TaskCompletionSource<AccountHttpResponse>> m_Held = new();

        /// <summary>Every request in the order it was sent.</summary>
        public List<AccountHttpRequest> Requests { get; } = new();

        /// <summary>Answer to <c>POST /api/server/join</c>.</summary>
        public AccountHttpResponse JoinAnswer { get; set; } = new(200, AccountSamples.Join(7, "Alva", null));

        /// <summary>Answer to <c>PUT .../state</c>.</summary>
        public AccountHttpResponse StateAnswer { get; set; } = new(204, string.Empty);

        /// <summary>Answer to <c>POST /api/server/leave</c>.</summary>
        public AccountHttpResponse LeaveAnswer { get; set; } = new(204, string.Empty);

        /// <summary>Answer to <c>POST /api/server/presence</c>.</summary>
        public AccountHttpResponse PresenceAnswer { get; set; } = new(204, string.Empty);

        /// <summary>Answer to every other request.</summary>
        public AccountHttpResponse OtherAnswer { get; set; } = new(204, string.Empty);

        /// <summary>Requests that stay under way; <c>null</c> answers everything at once.</summary>
        public Func<AccountHttpRequest, bool> HoldWhen { get; set; }

        /// <summary>When set, sending throws it instead of answering.</summary>
        public Exception ThrowOnSend { get; set; }

        /// <summary>Number of requests that wait for <see cref="ReleaseHeld"/>.</summary>
        public int HeldCount => m_Held.Count;

        /// <inheritdoc/>
        public Task<AccountHttpResponse> SendAsync(AccountHttpRequest request)
        {
            Requests.Add(request);
            if (ThrowOnSend != null)
            {
                throw ThrowOnSend;
            }
            if (HoldWhen != null && HoldWhen(request))
            {
                TaskCompletionSource<AccountHttpResponse> pending = new();
                m_Held.Add(pending);
                return pending.Task;
            }
            return Task.FromResult(AnswerFor(request));
        }

        /// <summary>Answers the oldest held request with <paramref name="answer"/>.</summary>
        public void ReleaseHeld(AccountHttpResponse answer)
        {
            TaskCompletionSource<AccountHttpResponse> pending = m_Held[0];
            m_Held.RemoveAt(0);
            pending.SetResult(answer);
        }

        /// <summary>Number of recorded requests whose URL holds <paramref name="pathPart"/>.</summary>
        public int Count(string pathPart)
        {
            int count = 0;
            for (int index = 0; index < Requests.Count; index++)
            {
                if (Requests[index].Url.Contains(pathPart))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>The newest recorded request whose URL holds <paramref name="pathPart"/>; <c>null</c> without one.</summary>
        public AccountHttpRequest Last(string pathPart)
        {
            for (int index = Requests.Count - 1; index >= 0; index--)
            {
                if (Requests[index].Url.Contains(pathPart))
                {
                    return Requests[index];
                }
            }
            return null;
        }

        /// <summary>The URL paths of the recorded requests after the base URL, in order.</summary>
        public List<string> Paths()
        {
            List<string> paths = new();
            for (int index = 0; index < Requests.Count; index++)
            {
                paths.Add(Requests[index].Url.Substring(AccountSamples.BaseUrl.Length));
            }
            return paths;
        }

        private AccountHttpResponse AnswerFor(AccountHttpRequest request)
        {
            if (request.Url.EndsWith(JoinPath, StringComparison.Ordinal))
            {
                return JoinAnswer;
            }
            if (request.Url.EndsWith(StateSuffix, StringComparison.Ordinal))
            {
                return StateAnswer;
            }
            if (request.Url.EndsWith(LeavePath, StringComparison.Ordinal))
            {
                return LeaveAnswer;
            }
            return request.Url.EndsWith(PresencePath, StringComparison.Ordinal) ? PresenceAnswer : OtherAnswer;
        }
    }

    /// <summary>Collects what the account code logs.</summary>
    internal sealed class RecordedAccountLog
    {
        public List<string> Infos { get; } = new();

        public List<string> Warnings { get; } = new();

        public List<string> Errors { get; } = new();

        /// <summary>Log that writes into the lists.</summary>
        public AccountLog Log => new(Infos.Add, Warnings.Add, Errors.Add);
    }

    /// <summary>Bodies as the account service sends them (authserver-riftstorm, API summary).</summary>
    internal static class AccountSamples
    {
        public const string BaseUrl = "http://127.0.0.1:8010";
        public const string ServerName = "Riftstorm";
        public const string ServerKeyValue = "test-server-key";
        public const string Token = "q3J8mZ0Yt1c5nB7vK9xD2fH4sL6pR8wA0eG2iU4oW6y";
        public const string State = "{\"version\":1,\"level\":4,\"experience\":120,\"gold\":35}";

        /// <summary>Client with the server key that talks to <paramref name="service"/>.</summary>
        public static AccountServiceClient ServerClient(FakeAccountService service, int timeoutSeconds = 10)
        {
            return new AccountServiceClient(BaseUrl, timeoutSeconds, service, ServerName, ServerKeyValue);
        }

        /// <summary>Answer body of <c>POST /api/server/join</c>; <paramref name="stateJson"/> <c>null</c> = never played.</summary>
        public static string Join(long characterId, string name, string stateJson, int gmLevel = 0, int gender = 1, int head = 2, int level = 4)
        {
            return "{\"account_id\":3,\"username\":\"alva_acc\",\"gm_level\":" + gmLevel
                + ",\"character\":{\"id\":" + characterId + ",\"name\":\"" + name + "\",\"gender\":" + gender
                + ",\"head\":" + head + ",\"level\":" + level + ",\"state\":" + (stateJson ?? "null") + "}}";
        }

        /// <summary>Failure body of the account service.</summary>
        public static string Error(string code, string message)
        {
            return "{\"error\":\"" + code + "\",\"message\":\"" + message + "\"}";
        }

        /// <summary>Failure answer of the account service.</summary>
        public static AccountHttpResponse Refusal(int status, string code)
        {
            return new AccountHttpResponse(status, Error(code, "Refused for the test."));
        }
    }
}
