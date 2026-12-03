using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Riftstorm.Core.Accounts
{
    /// <summary>One HTTP request to the account service.</summary>
    public sealed class AccountHttpRequest
    {
        /// <summary>HTTP method: <c>GET</c>, <c>POST</c>, <c>PUT</c> or <c>DELETE</c>.</summary>
        public string Method { get; set; }

        /// <summary>Absolute URL.</summary>
        public string Url { get; set; }

        /// <summary>JSON body; <c>null</c> for a request without one.</summary>
        public string Body { get; set; }

        /// <summary>Login token for the <c>Authorization</c> header; <c>null</c> for none.</summary>
        public string BearerToken { get; set; }

        /// <summary>Server key for the <c>X-Server-Key</c> header; <c>null</c> for none.</summary>
        public string ServerKey { get; set; }

        /// <summary>Seconds after which the request counts as failed.</summary>
        public int TimeoutSeconds { get; set; }
    }

    /// <summary>What came back for an <see cref="AccountHttpRequest"/>.</summary>
    public readonly struct AccountHttpResponse
    {
        /// <summary>Creates the answer of a request that reached the service.</summary>
        /// <param name="statusCode">HTTP status.</param>
        /// <param name="body">Body text; may be empty.</param>
        public AccountHttpResponse(int statusCode, string body)
        {
            Received = true;
            StatusCode = statusCode;
            Body = body ?? string.Empty;
        }

        /// <summary>A request without an answer: connection failure or timeout.</summary>
        public static AccountHttpResponse NoAnswer => default;

        /// <summary>False when no HTTP answer arrived.</summary>
        public bool Received { get; }

        /// <summary>HTTP status of the answer.</summary>
        public int StatusCode { get; }

        /// <summary>Body of the answer.</summary>
        public string Body { get; }
    }

    /// <summary>
    /// Sends the requests of <see cref="AccountServiceClient"/>. The game uses
    /// <see cref="UnityWebRequestAccountTransport"/>; tests answer from memory.
    /// </summary>
    public interface IAccountTransport
    {
        /// <summary>Sends <paramref name="request"/>; never throws for a failed connection.</summary>
        /// <param name="request">Request to send.</param>
        Task<AccountHttpResponse> SendAsync(AccountHttpRequest request);
    }

    /// <summary>
    /// Transport over <see cref="UnityWebRequest"/>, which also works in the browser. Never logs
    /// headers or bodies: they hold tokens, passwords and the server key.
    /// </summary>
    public sealed class UnityWebRequestAccountTransport : IAccountTransport
    {
        private const string JsonContentType = "application/json";
        private const string ServerKeyHeader = "X-Server-Key";

        private bool m_WarnedAboutInsecureHttp;

        /// <inheritdoc/>
        public async Task<AccountHttpResponse> SendAsync(AccountHttpRequest request)
        {
            using UnityWebRequest web = new(request.Url, request.Method);
            web.downloadHandler = new DownloadHandlerBuffer();
            web.timeout = request.TimeoutSeconds;
            if (request.Body != null)
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(request.Body));
                web.SetRequestHeader("Content-Type", JsonContentType);
            }
            if (request.BearerToken != null)
            {
                web.SetRequestHeader("Authorization", "Bearer " + request.BearerToken);
            }
            if (request.ServerKey != null)
            {
                web.SetRequestHeader(ServerKeyHeader, request.ServerKey);
            }

            try
            {
                await Awaitable.FromAsyncOperation(web.SendWebRequest());
            }
            catch (InvalidOperationException exception)
            {
                // Unity refuses plain http unless the player settings allow it.
                WarnOnce(exception.Message);
                return AccountHttpResponse.NoAnswer;
            }

            bool answered = web.result == UnityWebRequest.Result.Success || web.result == UnityWebRequest.Result.ProtocolError;
            return answered
                ? new AccountHttpResponse((int)web.responseCode, web.downloadHandler.text)
                : AccountHttpResponse.NoAnswer;
        }

        private void WarnOnce(string message)
        {
            if (m_WarnedAboutInsecureHttp)
            {
                return;
            }
            m_WarnedAboutInsecureHttp = true;
            Debug.LogError($"[AccountService] The request could not be sent: {message}");
        }
    }
}
