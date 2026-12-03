using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Core.Accounts;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Covers the account settings file and where the server key comes from.</summary>
    public sealed class AccountSettingsTests
    {
        private const float PresenceLifetimeOfTheServiceSeconds = 90f;

        private static AccountSettings Read(string json, List<string> warnings = null)
        {
            warnings ??= new List<string>();
            return AccountSettings.FromJson(json, warnings.Add);
        }

        [Test]
        public void Settings_ShippedFileEqualsTheDefaultsInCode()
        {
            string path = Path.Combine(Application.streamingAssetsPath, AccountSettingsLoader.SubFolder, AccountSettingsLoader.FileName);
            List<string> warnings = new();

            AccountSettings shipped = Read(File.ReadAllText(path), warnings);
            AccountSettings builtIn = AccountSettings.Default;

            Assert.IsEmpty(warnings);
            Assert.AreNotSame(builtIn, shipped);
            Assert.AreEqual(builtIn.AuthUrl, shipped.AuthUrl);
            Assert.AreEqual(builtIn.GuestLogins, shipped.GuestLogins);
            Assert.AreEqual(builtIn.ServerName, shipped.ServerName);
            Assert.AreEqual(builtIn.SaveIntervalSeconds, shipped.SaveIntervalSeconds);
            Assert.AreEqual(builtIn.PresenceIntervalSeconds, shipped.PresenceIntervalSeconds);
            Assert.AreEqual(builtIn.RequestTimeoutSeconds, shipped.RequestTimeoutSeconds);
        }

        [Test]
        public void Settings_ShippedFileNeverHoldsTheServerKey()
        {
            string path = Path.Combine(Application.streamingAssetsPath, AccountSettingsLoader.SubFolder, AccountSettingsLoader.FileName);
            string text = File.ReadAllText(path);

            StringAssert.DoesNotContain(ServerKey.DevelopmentKey, text);
            StringAssert.DoesNotContain("\"server_key\"", text);
        }

        [Test]
        public void Settings_DefaultsAllowGuestsAndReportOftenEnoughToStayOnline()
        {
            AccountSettings settings = AccountSettings.Default;

            Assert.IsTrue(settings.GuestLogins);
            Assert.AreEqual("http://127.0.0.1:8010", settings.AuthUrl);
            Assert.AreEqual("Riftstorm", settings.ServerName);
            Assert.Less(settings.PresenceIntervalSeconds * 2f, PresenceLifetimeOfTheServiceSeconds,
                "one lost report must not take the characters offline");
        }

        [Test]
        public void Settings_GuestRuleIsReadFromTheFile()
        {
            Assert.IsFalse(Read("{\"guest_logins\":false}").GuestLogins);
            Assert.IsTrue(Read("{\"guest_logins\":true}").GuestLogins);
        }

        [Test]
        public void Settings_GuestRuleOfAnotherKindKeepsTheDefaultAndWarns()
        {
            List<string> warnings = new();

            AccountSettings settings = Read("{\"guest_logins\":\"no\"}", warnings);

            Assert.IsTrue(settings.GuestLogins);
            Assert.IsTrue(warnings.Exists(warning => warning.Contains("guest_logins")));
        }

        [Test]
        public void Settings_ReadEveryValue()
        {
            AccountSettings settings = Read("{\"auth_url\":\"https://accounts.example.org/\",\"guest_logins\":false,"
                + "\"server_name\":\"Falkenfurt\",\"save_interval_seconds\":60,\"presence_interval_seconds\":15,\"request_timeout_seconds\":5}");

            Assert.AreEqual("https://accounts.example.org", settings.AuthUrl, "no trailing slash");
            Assert.IsFalse(settings.GuestLogins);
            Assert.AreEqual("Falkenfurt", settings.ServerName);
            Assert.AreEqual(60f, settings.SaveIntervalSeconds);
            Assert.AreEqual(15f, settings.PresenceIntervalSeconds);
            Assert.AreEqual(5, settings.RequestTimeoutSeconds);
        }

        [TestCase("\"auth_url\":\"ftp://accounts.example.org\"")]
        [TestCase("\"auth_url\":\"accounts.example.org\"")]
        [TestCase("\"auth_url\":\"\"")]
        [TestCase("\"server_name\":\"\"")]
        [TestCase("\"server_name\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"")]
        [TestCase("\"save_interval_seconds\":5")]
        [TestCase("\"presence_interval_seconds\":2")]
        [TestCase("\"presence_interval_seconds\":120")]
        [TestCase("\"request_timeout_seconds\":0")]
        [TestCase("\"request_timeout_seconds\":600")]
        public void Settings_InvalidValueKeepsItsDefaultAndWarns(string pair)
        {
            List<string> warnings = new();
            string key = pair.Substring(1, pair.IndexOf('"', 1) - 1);

            AccountSettings settings = Read("{" + pair + "}", warnings);
            AccountSettings builtIn = AccountSettings.Default;

            // Der eine ungueltige Wert ersetzt genau eine "missing key"-Meldung der leeren Datei.
            Assert.AreEqual(MissingKeyWarnings("{}"), warnings.Count, string.Join(" | ", warnings));
            Assert.IsTrue(warnings.Exists(warning => warning.Contains("'" + key + "'") && !warning.StartsWith("missing key")), key);
            Assert.AreEqual(builtIn.AuthUrl, settings.AuthUrl);
            Assert.AreEqual(builtIn.ServerName, settings.ServerName);
            Assert.AreEqual(builtIn.SaveIntervalSeconds, settings.SaveIntervalSeconds);
            Assert.AreEqual(builtIn.PresenceIntervalSeconds, settings.PresenceIntervalSeconds);
            Assert.AreEqual(builtIn.RequestTimeoutSeconds, settings.RequestTimeoutSeconds);
        }

        [Test]
        public void Settings_UnknownKeyIsReported()
        {
            List<string> warnings = new();

            Read("{\"server_key\":\"must-not-be-here\"}", warnings);

            Assert.IsTrue(warnings.Exists(warning => warning.Contains("server_key")));
        }

        [TestCase("")]
        [TestCase("[]")]
        [TestCase("{ not json")]
        public void Settings_BrokenFileGivesTheDefaults(string json)
        {
            List<string> warnings = new();

            AccountSettings settings = Read(json, warnings);

            Assert.AreSame(AccountSettings.Default, settings);
            Assert.AreEqual(1, warnings.Count);
        }

        [Test]
        public void Settings_CurrentFallsBackToTheDefaults()
        {
            AccountSettings before = AccountSettings.Current;
            try
            {
                AccountSettings own = Read("{\"guest_logins\":false}");
                AccountSettings.Current = own;
                Assert.AreSame(own, AccountSettings.Current);

                AccountSettings.Current = null;
                Assert.AreSame(AccountSettings.Default, AccountSettings.Current);
            }
            finally
            {
                AccountSettings.Current = ReferenceEquals(before, AccountSettings.Default) ? null : before;
            }
        }

        [Test]
        public void ServerKey_CommandLineWinsOverTheEnvironment()
        {
            ServerKey key = ServerKey.Resolve("env-key", new[] { "game.exe", "--server-key", " cli-key ", "-port", "7777" }, isDevelopment: false);

            Assert.AreEqual("cli-key", key.Value);
            Assert.AreEqual(ServerKeyOrigin.CommandLine, key.Origin);
            Assert.IsTrue(key.IsAvailable);
        }

        [Test]
        public void ServerKey_ShortArgumentIsReadToo()
        {
            ServerKey key = ServerKey.Resolve(null, new[] { "game.exe", "-serverKey", "cli-key" }, isDevelopment: false);

            Assert.AreEqual("cli-key", key.Value);
            Assert.AreEqual(ServerKeyOrigin.CommandLine, key.Origin);
        }

        [Test]
        public void ServerKey_ComesFromTheEnvironmentWithoutAnArgument()
        {
            ServerKey key = ServerKey.Resolve("  env-key\n", new[] { "game.exe", "-port", "7777" }, isDevelopment: true);

            Assert.AreEqual("env-key", key.Value);
            Assert.AreEqual(ServerKeyOrigin.Environment, key.Origin);
        }

        [Test]
        public void ServerKey_ArgumentWithoutAValueIsIgnored()
        {
            ServerKey key = ServerKey.Resolve("env-key", new[] { "game.exe", "--server-key" }, isDevelopment: false);

            Assert.AreEqual("env-key", key.Value);
            Assert.AreEqual(ServerKeyOrigin.Environment, key.Origin);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ServerKey_DevelopmentFallsBackToTheKeyOfTheServiceInDevMode(string environmentValue)
        {
            ServerKey key = ServerKey.Resolve(environmentValue, null, isDevelopment: true);

            Assert.AreEqual("dev-server-key", key.Value);
            Assert.AreEqual(ServerKey.DevelopmentKey, key.Value);
            Assert.AreEqual(ServerKeyOrigin.DevelopmentFallback, key.Origin);
            Assert.IsTrue(key.IsAvailable);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ServerKey_IsMissingInAReleaseBuildWithoutConfiguration(string environmentValue)
        {
            ServerKey key = ServerKey.Resolve(environmentValue, new[] { "game.exe" }, isDevelopment: false);

            Assert.IsNull(key.Value);
            Assert.AreEqual(ServerKeyOrigin.Missing, key.Origin);
            Assert.IsFalse(key.IsAvailable);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void ServerAuthUrl_WithoutEnvironmentIsTheAddressOfTheSettings(string environmentValue)
        {
            List<string> warnings = new();

            Assert.AreEqual("https://auth.example.org", ServerAuthUrl.Resolve(environmentValue, "https://auth.example.org", warnings.Add));
            Assert.IsEmpty(warnings);
        }

        [Test]
        public void ServerAuthUrl_EnvironmentReplacesTheAddressForTheServerOnly()
        {
            List<string> warnings = new();

            Assert.AreEqual("http://127.0.0.1:8010", ServerAuthUrl.Resolve(" http://127.0.0.1:8010/ ", "https://auth.example.org", warnings.Add));
            Assert.IsEmpty(warnings);
            Assert.AreEqual("RIFTSTORM_AUTH_URL", ServerAuthUrl.EnvironmentVariable);
        }

        [TestCase("127.0.0.1:8010")]
        [TestCase("ftp://127.0.0.1/")]
        [TestCase("/api")]
        public void ServerAuthUrl_UnusableEnvironmentKeepsTheSettingsAndWarnsOnce(string environmentValue)
        {
            List<string> warnings = new();

            Assert.AreEqual("https://auth.example.org", ServerAuthUrl.Resolve(environmentValue, "https://auth.example.org", warnings.Add));
            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual("https://auth.example.org", ServerAuthUrl.Resolve(environmentValue, "https://auth.example.org", null));
        }

        private static int MissingKeyWarnings(string json)
        {
            List<string> warnings = new();
            Read(json, warnings);
            return warnings.Count;
        }
    }
}
