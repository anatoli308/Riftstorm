using System;
using UnityEngine;

namespace Riftstorm.Core.Accounts
{
    /// <summary>
    /// Address under which the game server reaches the account service. Players use
    /// <see cref="AccountSettings.AuthUrl"/>, the public address behind the reverse proxy. A game
    /// server on the same host names the loopback address in its environment instead, so the
    /// <c>/api/server/*</c> routes never have to be reachable from outside.
    /// </summary>
    public static class ServerAuthUrl
    {
        /// <summary>Environment variable of the game server process that replaces <c>auth_url</c> for its own requests.</summary>
        public const string EnvironmentVariable = "RIFTSTORM_AUTH_URL";

        /// <summary>
        /// Chooses the address: the environment value when it is an absolute http or https URL,
        /// else the address of the settings. The result has no trailing slash.
        /// </summary>
        /// <param name="environmentValue">Value of <see cref="EnvironmentVariable"/>; may be <c>null</c>.</param>
        /// <param name="settingsUrl">Address of the shipped settings, <see cref="AccountSettings.AuthUrl"/>.</param>
        /// <param name="warn">Receives one message when the environment value is not usable; may be <c>null</c>.</param>
        public static string Resolve(string environmentValue, string settingsUrl, Action<string> warn)
        {
            if (string.IsNullOrWhiteSpace(environmentValue))
            {
                return settingsUrl;
            }
            string text = environmentValue.Trim().TrimEnd('/');
            bool isWebUrl = Uri.TryCreate(text, UriKind.Absolute, out Uri uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
            if (!isWebUrl)
            {
                warn?.Invoke($"{EnvironmentVariable} must be an absolute http or https URL; {settingsUrl} stays active");
                return settingsUrl;
            }
            return text;
        }

        /// <summary>Reads the address of this process.</summary>
        /// <param name="settings">Account settings, usually <see cref="AccountSettings.Current"/>.</param>
        public static string ReadForThisProcess(AccountSettings settings)
        {
            return Resolve(Environment.GetEnvironmentVariable(EnvironmentVariable), settings.AuthUrl,
                message => Debug.LogWarning($"[ServerAuthUrl] {message}"));
        }
    }
}
