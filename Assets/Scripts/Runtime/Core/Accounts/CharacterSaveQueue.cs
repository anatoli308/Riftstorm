using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Where the server-side account code reports; tests collect the messages instead of logging.</summary>
    public sealed class AccountLog
    {
        private const string Prefix = "[Accounts] ";

        private readonly Action<string> m_Info;
        private readonly Action<string> m_Warning;
        private readonly Action<string> m_Error;

        /// <summary>Creates a log; a <c>null</c> receiver drops its messages.</summary>
        public AccountLog(Action<string> info, Action<string> warning, Action<string> error)
        {
            m_Info = info;
            m_Warning = warning;
            m_Error = error;
        }

        /// <summary>Log that writes to the Unity console.</summary>
        public static AccountLog ToUnityConsole()
        {
            return new AccountLog(
                message => Debug.Log(Prefix + message),
                message => Debug.LogWarning(Prefix + message),
                message => Debug.LogError(Prefix + message));
        }

        /// <summary>Reports something an operator may want to know.</summary>
        public void Info(string message) => m_Info?.Invoke(message);

        /// <summary>Reports a problem the server recovers from.</summary>
        public void Warning(string message) => m_Warning?.Invoke(message);

        /// <summary>Reports a problem that loses data or locks a player out.</summary>
        public void Error(string message) => m_Error?.Invoke(message);
    }

    /// <summary>One state of a character that goes to the account service.</summary>
    public sealed class CharacterSave
    {
        /// <summary>Id of the character.</summary>
        public long CharacterId { get; set; }

        /// <summary>Name of the character, for the presence list while the save waits.</summary>
        public string Name { get; set; }

        /// <summary>Snapshot JSON; <c>null</c> stores nothing (leave notice only).</summary>
        public string StateJson { get; set; }

        /// <summary>Level of the character.</summary>
        public int Level { get; set; }

        /// <summary>Name of the map the character stands on; may be empty.</summary>
        public string MapName { get; set; }

        /// <summary>True for the last save of a character that left: the leave notice follows the save.</summary>
        public bool LeaveAfter { get; set; }
    }

    /// <summary>
    /// Server: sends character states to the account service, one request per character at a
    /// time. A newer state replaces one that still waits. A failed request is repeated after a
    /// growing pause, <see cref="MaxRetries"/> times; then it is given up and reported. The last
    /// state of a character that left is never given up while the service may still take it: it is
    /// repeated at the longest pause, and the character stays busy here until then. The leave
    /// notice of a character goes out only after its last state was stored or refused for good.
    /// </summary>
    public sealed class CharacterSaveQueue
    {
        /// <summary>How often a failed request is repeated before it is given up.</summary>
        public const int MaxRetries = 5;

        private const int FirstServerErrorStatus = 500;
        private const int TooManyRequestsStatus = 429;

        private static readonly double[] s_RetryPauseSeconds = { 5d, 15d, 45d, 120d, 300d };

        private readonly AccountServiceClient m_Client;
        private readonly Func<double> m_Clock;
        private readonly AccountLog m_Log;
        private readonly Dictionary<long, Entry> m_Entries = new();
        private readonly List<Entry> m_PumpBuffer = new();

        /// <summary>Creates the queue.</summary>
        /// <param name="client">Client with the server key.</param>
        /// <param name="clock">Current time in seconds; only differences matter.</param>
        /// <param name="log">Receives failures; never the state itself.</param>
        public CharacterSaveQueue(AccountServiceClient client, Func<double> clock, AccountLog log)
        {
            m_Client = client ?? throw new ArgumentNullException(nameof(client));
            m_Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_Log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Number of characters with a request waiting or under way.</summary>
        public int Count => m_Entries.Count;

        /// <summary>Seconds to wait before the repetition number <paramref name="retry"/> (1 = first repetition).</summary>
        public static double RetryPauseSeconds(int retry)
        {
            int index = Math.Min(Math.Max(retry, 1), s_RetryPauseSeconds.Length) - 1;
            return s_RetryPauseSeconds[index];
        }

        /// <summary>True while a state or the leave notice of <paramref name="characterId"/> is not through yet.</summary>
        public bool IsPending(long characterId) => m_Entries.ContainsKey(characterId);

        /// <summary>Queues <paramref name="save"/> and sends it at once when nothing of that character is under way.</summary>
        public void Enqueue(CharacterSave save)
        {
            if (!m_Entries.TryGetValue(save.CharacterId, out Entry entry))
            {
                entry = new Entry(save.CharacterId);
                m_Entries.Add(save.CharacterId, entry);
            }
            entry.Name = save.Name;
            entry.Level = save.Level;
            entry.MapName = save.MapName;
            entry.LeavePending |= save.LeaveAfter;
            if (save.StateJson != null)
            {
                entry.Waiting = save;
                entry.Retries = 0;
                entry.NextAttemptAt = 0d;
            }
            Pump(entry);
        }

        /// <summary>Repeats what failed earlier and is due again; call regularly.</summary>
        public void Update()
        {
            if (m_Entries.Count == 0)
            {
                return;
            }
            m_PumpBuffer.Clear();
            m_PumpBuffer.AddRange(m_Entries.Values);
            for (int index = 0; index < m_PumpBuffer.Count; index++)
            {
                Pump(m_PumpBuffer[index]);
            }
            m_PumpBuffer.Clear();
        }

        /// <summary>Repeats a waiting request of <paramref name="characterId"/> now instead of after its pause.</summary>
        public void RetryNow(long characterId)
        {
            if (m_Entries.TryGetValue(characterId, out Entry entry))
            {
                entry.NextAttemptAt = 0d;
                Pump(entry);
            }
        }

        /// <summary>
        /// Adds the characters that left but whose last state or leave notice is not through yet:
        /// for the account service they stay online until then.
        /// </summary>
        /// <param name="target">Presence list to add to.</param>
        public void CopyLeaving(List<PresencePlayer> target)
        {
            foreach (Entry entry in m_Entries.Values)
            {
                // The service refuses a whole report for one empty name (join that was cut short).
                if (entry.LeavePending && !string.IsNullOrEmpty(entry.Name))
                {
                    target.Add(new PresencePlayer { CharacterId = entry.CharacterId, Name = entry.Name, Level = entry.Level, Map = entry.MapName });
                }
            }
        }

        private void Pump(Entry entry)
        {
            if (entry.InFlight || m_Clock() < entry.NextAttemptAt)
            {
                return;
            }
            if (entry.Waiting != null)
            {
                SendState(entry, entry.Waiting);
            }
            else if (entry.LeavePending)
            {
                SendLeave(entry);
            }
            else
            {
                m_Entries.Remove(entry.CharacterId);
            }
        }

        private async void SendState(Entry entry, CharacterSave save)
        {
            entry.InFlight = true;
            AccountResult result = await Guard(m_Client.SaveStateAsync(save.CharacterId, save.StateJson, save.Level, save.MapName));
            entry.InFlight = false;

            bool isNewest = ReferenceEquals(entry.Waiting, save);
            if (result.IsOk)
            {
                entry.Retries = 0;
                entry.Waiting = isNewest ? null : entry.Waiting;
            }
            else if (isNewest && !ScheduleRetry(entry, result, "state", keepTrying: entry.LeavePending))
            {
                m_Log.Error($"The state of character {save.CharacterId} was NOT saved ({Describe(result)}); the progress since its last successful save is lost unless a later save succeeds.");
                entry.Waiting = null;
            }
            Pump(entry);
        }

        private async void SendLeave(Entry entry)
        {
            entry.InFlight = true;
            AccountResult result = await Guard(m_Client.LeaveAsync(entry.CharacterId));
            entry.InFlight = false;

            if (result.IsOk || !ScheduleRetry(entry, result, "leave notice", keepTrying: false))
            {
                if (!result.IsOk)
                {
                    m_Log.Warning($"The leave notice of character {entry.CharacterId} was not delivered ({Describe(result)}); the next presence report corrects it.");
                }
                entry.Retries = 0;
                entry.LeavePending = false;
            }
            Pump(entry);
        }

        /// <summary>Plans the next attempt; false when the failure is final or the retries are used up.</summary>
        /// <param name="keepTrying">True for a request that is repeated beyond <see cref="MaxRetries"/>.</param>
        private bool ScheduleRetry(Entry entry, AccountResult result, string what, bool keepTrying)
        {
            if (!IsWorthRetrying(result) || (entry.Retries >= MaxRetries && !keepTrying))
            {
                entry.Retries = 0;
                entry.NextAttemptAt = 0d;
                return false;
            }
            entry.Retries++;
            double pause = RetryPauseSeconds(entry.Retries);
            entry.NextAttemptAt = m_Clock() + pause;
            string limit = keepTrying ? string.Empty : $" of {MaxRetries}";
            m_Log.Warning($"The {what} of character {entry.CharacterId} could not be sent ({Describe(result)}); retry {entry.Retries}{limit} in {pause:0} s.");
            return true;
        }

        // A refusal about the request itself (unknown character, state too large) never changes; everything else may.
        private static bool IsWorthRetrying(AccountResult result)
        {
            return result.Status != AccountResultStatus.Refused
                || result.HttpStatus >= FirstServerErrorStatus
                || result.HttpStatus == TooManyRequestsStatus
                || result.ErrorCode == AccountErrorCodes.InvalidServerKey;
        }

        private static string Describe(AccountResult result)
        {
            return result.Status == AccountResultStatus.Refused
                ? $"refused: {result.ErrorCode}, HTTP {result.HttpStatus}"
                : result.Status.ToString();
        }

        private async Task<AccountResult> Guard(Task<AccountResult> request)
        {
            try
            {
                return await request;
            }
            catch (Exception exception)
            {
                // The request must end as a result: an entry that stays under way blocks its character for good.
                m_Log.Error($"A request to the account service failed unexpectedly: {exception.GetType().Name}.");
                return AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage);
            }
        }

        private sealed class Entry
        {
            public readonly long CharacterId;
            public CharacterSave Waiting;
            public bool LeavePending;
            public bool InFlight;
            public int Retries;
            public double NextAttemptAt;
            public string Name;
            public int Level;
            public string MapName;

            public Entry(long characterId)
            {
                CharacterId = characterId;
            }
        }
    }
}
