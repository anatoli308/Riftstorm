using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Core.Accounts
{
    /// <summary>
    /// Settings of the account service connection. Immutable; the defaults in code are the values
    /// <c>StreamingAssets/network/_accounts.json</c> ships. The file ships to clients too, so it
    /// never holds the server key (<see cref="ServerKey"/>).
    /// </summary>
    public sealed class AccountSettings
    {
        /// <summary>Longest server name the account service accepts.</summary>
        public const int MaxServerNameLength = 64;

        private const float MinSaveIntervalSeconds = 10f;
        private const float MinPresenceIntervalSeconds = 5f;
        private const float MaxPresenceIntervalSeconds = 60f;
        private const int MaxRequestTimeoutSeconds = 60;

        private static AccountSettings s_Current;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static AccountSettings Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>
        /// Settings the account code reads. The loader assigns the file once at startup; tests
        /// assign their own and restore <c>null</c>, which selects the defaults.
        /// </summary>
        public static AccountSettings Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Base URL of the account service without a trailing slash.</summary>
        public string AuthUrl { get; }

        /// <summary>
        /// The one guest rule. True: a client without account login connects as a guest (fresh
        /// character, never saved). False: the server refuses such clients. A client that sends an
        /// account login is always checked by the account service.
        /// </summary>
        public bool GuestLogins { get; }

        /// <summary>Name this game server reports to the account service.</summary>
        public string ServerName { get; }

        /// <summary>Seconds between two automatic saves of the same account character.</summary>
        public float SaveIntervalSeconds { get; }

        /// <summary>Seconds between two reports of the online account characters.</summary>
        public float PresenceIntervalSeconds { get; }

        /// <summary>Seconds after which a request to the account service counts as failed.</summary>
        public int RequestTimeoutSeconds { get; }

        /// <summary>
        /// Reads the settings from <paramref name="json"/>, reports missing, invalid and unknown
        /// keys through <paramref name="warn"/> and keeps the default for each of them.
        /// </summary>
        /// <param name="json">Text of <c>network/_accounts.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static AccountSettings FromJson(string json, Action<string> warn)
        {
            TuningJson source = TuningJson.Parse(json, warn);
            if (source == null)
            {
                return Default;
            }
            AccountSettings settings = new(source);
            source.WarnUnknownKeys();
            return settings;
        }

        private AccountSettings(TuningJson source)
        {
            const string DefaultAuthUrl = "http://127.0.0.1:8010";
            const string DefaultServerName = "Riftstorm";

            AuthUrl = ReadAuthUrl(source, DefaultAuthUrl);
            GuestLogins = source.Bool(TuningJson.RootGroup, "guest_logins", true);
            ServerName = ReadServerName(source, DefaultServerName);
            SaveIntervalSeconds = source.Float(TuningJson.RootGroup, "save_interval_seconds", 120f, MinSaveIntervalSeconds);
            PresenceIntervalSeconds = source.Float(TuningJson.RootGroup, "presence_interval_seconds", 30f,
                MinPresenceIntervalSeconds, MaxPresenceIntervalSeconds);
            RequestTimeoutSeconds = source.Int(TuningJson.RootGroup, "request_timeout_seconds", 10, 1, MaxRequestTimeoutSeconds);
        }

        private static string ReadAuthUrl(TuningJson source, string fallback)
        {
            string text = source.Text(TuningJson.RootGroup, "auth_url", fallback).Trim().TrimEnd('/');
            bool isWebUrl = Uri.TryCreate(text, UriKind.Absolute, out Uri uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
            if (!isWebUrl)
            {
                source.Warn($"'auth_url' must be an absolute http or https URL; the default {fallback} stays active");
                return fallback;
            }
            return text;
        }

        private static string ReadServerName(TuningJson source, string fallback)
        {
            string text = source.Text(TuningJson.RootGroup, "server_name", fallback).Trim();
            if (text.Length > MaxServerNameLength)
            {
                source.Warn($"'server_name' may have at most {MaxServerNameLength} characters; the default {fallback} stays active");
                return fallback;
            }
            return text;
        }
    }
}
