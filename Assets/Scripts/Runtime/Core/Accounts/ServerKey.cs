using System;
using UnityEngine;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Where the server key of this process came from.</summary>
    public enum ServerKeyOrigin
    {
        /// <summary>No key: account logins fail closed.</summary>
        Missing = 0,
        /// <summary>Command line argument <c>--server-key</c> or <c>-serverKey</c>.</summary>
        CommandLine,
        /// <summary>Environment variable <see cref="ServerKey.EnvironmentVariable"/>.</summary>
        Environment,
        /// <summary>The development key, used in the editor and in development builds without a configured key.</summary>
        DevelopmentFallback,
    }

    /// <summary>
    /// The secret the game server shows to the account service (<c>X-Server-Key</c>). It comes
    /// from the process environment or the command line, never from a shipped file, and is never
    /// logged.
    /// </summary>
    public readonly struct ServerKey
    {
        /// <summary>Environment variable of the game server process that holds the key.</summary>
        public const string EnvironmentVariable = "RIFTSTORM_SERVER_KEY";

        /// <summary>Key the account service accepts in its development mode.</summary>
        public const string DevelopmentKey = "dev-server-key";

        private const string LongArgument = "--server-key";
        private const string ShortArgument = "-serverKey";

        private ServerKey(string value, ServerKeyOrigin origin)
        {
            Value = value;
            Origin = origin;
        }

        /// <summary>The key; <c>null</c> when <see cref="Origin"/> is <see cref="ServerKeyOrigin.Missing"/>.</summary>
        public string Value { get; }

        /// <summary>Where the key came from.</summary>
        public ServerKeyOrigin Origin { get; }

        /// <summary>True when a key exists.</summary>
        public bool IsAvailable => Origin != ServerKeyOrigin.Missing;

        /// <summary>
        /// Chooses the key: the command line argument wins over the environment variable; without
        /// either a development environment falls back to <see cref="DevelopmentKey"/> and a
        /// release build has no key.
        /// </summary>
        /// <param name="environmentValue">Value of <see cref="EnvironmentVariable"/>; may be <c>null</c>.</param>
        /// <param name="commandLine">Command line arguments of the process; may be <c>null</c>.</param>
        /// <param name="isDevelopment">True in the Unity editor and in development builds.</param>
        public static ServerKey Resolve(string environmentValue, string[] commandLine, bool isDevelopment)
        {
            string argument = FindArgument(commandLine);
            if (!string.IsNullOrWhiteSpace(argument))
            {
                return new ServerKey(argument.Trim(), ServerKeyOrigin.CommandLine);
            }
            if (!string.IsNullOrWhiteSpace(environmentValue))
            {
                return new ServerKey(environmentValue.Trim(), ServerKeyOrigin.Environment);
            }
            return isDevelopment
                ? new ServerKey(DevelopmentKey, ServerKeyOrigin.DevelopmentFallback)
                : new ServerKey(null, ServerKeyOrigin.Missing);
        }

        /// <summary>Reads the key of this process and logs where it came from, never the key itself.</summary>
        public static ServerKey ReadForThisProcess()
        {
            ServerKey key = Resolve(
                Environment.GetEnvironmentVariable(EnvironmentVariable),
                Environment.GetCommandLineArgs(),
                Application.isEditor || Debug.isDebugBuild);
            switch (key.Origin)
            {
                case ServerKeyOrigin.Missing:
                    Debug.LogError($"[ServerKey] {EnvironmentVariable} is not set: account logins are refused until the server is restarted with it.");
                    break;
                case ServerKeyOrigin.DevelopmentFallback:
                    Debug.LogWarning($"[ServerKey] {EnvironmentVariable} is not set: using the development key, which only an account service in development mode accepts.");
                    break;
            }
            return key;
        }

        private static string FindArgument(string[] commandLine)
        {
            if (commandLine == null)
            {
                return null;
            }
            for (int index = 0; index < commandLine.Length - 1; index++)
            {
                if (commandLine[index] == LongArgument || commandLine[index] == ShortArgument)
                {
                    return commandLine[index + 1];
                }
            }
            return null;
        }
    }
}
