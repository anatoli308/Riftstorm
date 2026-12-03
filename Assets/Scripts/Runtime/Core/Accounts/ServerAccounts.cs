using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Riftstorm.Core.Characters;

namespace Riftstorm.Core.Accounts
{
    /// <summary>What a spawned player looks like for the account service right now.</summary>
    public readonly struct CharacterStateCapture
    {
        /// <summary>Creates a capture.</summary>
        /// <param name="stateJson">Text of <see cref="CharacterSnapshotCodec.ToJson"/>.</param>
        /// <param name="level">Level of the character.</param>
        /// <param name="mapName">Name of the map the character stands on; may be <c>null</c>.</param>
        public CharacterStateCapture(string stateJson, int level, string mapName)
        {
            StateJson = stateJson;
            Level = level;
            MapName = mapName ?? string.Empty;
        }

        /// <summary>The snapshot as JSON.</summary>
        public string StateJson { get; }

        /// <summary>Level of the character.</summary>
        public int Level { get; }

        /// <summary>Name of the map the character stands on; empty when unknown.</summary>
        public string MapName { get; }
    }

    /// <summary>
    /// Reads the spawned players for <see cref="ServerAccounts"/>. The game implements it, because
    /// the player components live above this assembly.
    /// </summary>
    public interface IServerCharacterSource
    {
        /// <summary>Captures the state of the spawned player of <paramref name="clientId"/>; false when it has none.</summary>
        bool TryCapture(ulong clientId, out CharacterStateCapture capture);

        /// <summary>Level and map of the spawned player of <paramref name="clientId"/>, without capturing its state.</summary>
        bool TryDescribe(ulong clientId, out int level, out string mapName);
    }

    /// <summary>
    /// Server: everything the game server does with the account service. Joins a connecting
    /// client, keeps a session per client, saves the characters (on leave, periodically, on
    /// request) and reports who is online. Driven by the connection states (join, disconnect,
    /// <see cref="Tick"/>, stop) and by the player start flow (started, leaving).
    /// </summary>
    public sealed class ServerAccounts
    {
        private readonly Func<double> m_Clock;
        private readonly AccountLog m_Log;
        private readonly List<PresencePlayer> m_PresenceBuffer = new();

        private double m_EarliestSaveAt = double.MaxValue;
        private double m_PresenceDueAt;
        private bool m_PresenceInFlight;
        private bool m_PresenceFailing;
        private bool m_FinalPresenceSent;

        /// <summary>Creates the server side of the account connection.</summary>
        /// <param name="settings">Account settings.</param>
        /// <param name="client">Client with the server key; without a key every join is refused.</param>
        /// <param name="clock">Current time in seconds; only differences matter.</param>
        /// <param name="log">Receives problems; never tokens, keys or character states.</param>
        public ServerAccounts(AccountSettings settings, AccountServiceClient client, Func<double> clock, AccountLog log)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Client = client ?? throw new ArgumentNullException(nameof(client));
            m_Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_Log = log ?? throw new ArgumentNullException(nameof(log));
            Saves = new CharacterSaveQueue(client, clock, log);
        }

        /// <summary>Account settings of this server.</summary>
        public AccountSettings Settings { get; }

        /// <summary>Client that talks to the account service.</summary>
        public AccountServiceClient Client { get; }

        /// <summary>The account characters at this server.</summary>
        public AccountSessions Sessions { get; } = new();

        /// <summary>States on their way to the account service.</summary>
        public CharacterSaveQueue Saves { get; }

        /// <summary>Reads the spawned players; the game assigns it before the first player starts.</summary>
        public IServerCharacterSource CharacterSource { get; set; }

        /// <summary>True after <see cref="Stop"/>: no joins, only the remaining saves go out.</summary>
        public bool IsStopped { get; private set; }

        /// <summary>True while a save, a leave notice or a presence report is not through yet.</summary>
        public bool HasPendingWork => Saves.Count > 0 || m_PresenceInFlight;

        /// <summary>
        /// Asks the account service whether the client may play the character and, if so, opens
        /// its session. A client that disconnects meanwhile (<see cref="ClientDisconnected"/>) gets
        /// <see cref="AccountJoinRefusal.ClientGone"/> and the character is reported as left.
        /// </summary>
        /// <param name="clientId">Network id of the connecting client.</param>
        /// <param name="token">Login token of the connection request.</param>
        /// <param name="characterId">Character id of the connection request.</param>
        /// <param name="options">Genders and heads that exist.</param>
        /// <param name="timeoutSeconds">Seconds the account service may take; 0 uses the request timeout of the settings.</param>
        public async Task<AccountJoinResult> JoinAsync(ulong clientId, string token, long characterId, CharacterOptions options, int timeoutSeconds = 0)
        {
            if (IsStopped || !Client.HasServerKey)
            {
                return AccountJoinResult.Refuse(AccountJoinRefusal.ServiceUnavailable, "this server cannot ask the account service");
            }
            if (Saves.IsPending(characterId))
            {
                Saves.RetryNow(characterId);
                return AccountJoinResult.Refuse(AccountJoinRefusal.StillSaving);
            }
            if (!Sessions.TryBeginJoin(clientId, characterId))
            {
                return AccountJoinResult.Refuse(AccountJoinRefusal.AlreadyOnline, "the character is already at this server");
            }

            AccountResult<JoinResponse> answer = await AskServiceAsync(token, characterId, timeoutSeconds);

            bool clientIsWaiting = !IsStopped && Sessions.IsJoining(clientId);
            AccountJoinResult result = clientIsWaiting
                ? AccountJoinRules.Decide(answer, characterId, options)
                : AccountJoinResult.Refuse(AccountJoinRefusal.ClientGone);
            if (result.Approved)
            {
                result.Session = new AccountSession(clientId, result.AccountId, characterId, result.Character.Name, result.GmLevel, result.Level);
                Sessions.TryCompleteJoin(result.Session);
                m_PresenceDueAt = m_Clock();
                return result;
            }

            Sessions.CancelJoin(clientId);
            if (AccountJoinRules.MayHaveGoneOnline(answer))
            {
                Saves.Enqueue(new CharacterSave { CharacterId = characterId, LeaveAfter = true });
            }
            LogRefusal(characterId, result);
            return result;
        }

        /// <summary>The player of <paramref name="clientId"/> ran its start flow.</summary>
        /// <param name="clientId">Owner of the player object.</param>
        /// <param name="maySave">False when the player started fresh although a saved state exists.</param>
        public void PlayerStarted(ulong clientId, bool maySave)
        {
            if (!Sessions.TryGet(clientId, out AccountSession session))
            {
                return;
            }
            session.HasStarted = true;
            session.MaySave = maySave;
            session.NextSaveAt = m_Clock() + Settings.SaveIntervalSeconds;
            m_EarliestSaveAt = Math.Min(m_EarliestSaveAt, session.NextSaveAt);
            if (!maySave)
            {
                m_Log.Error($"Character {session.CharacterId} started fresh although a saved state exists; it is NOT saved in this session so the stored state stays intact.");
            }
        }

        /// <summary>
        /// The player of <paramref name="clientId"/> is about to despawn: its last state and then
        /// its leave notice go to the account service.
        /// </summary>
        public void PlayerLeaving(ulong clientId)
        {
            if (!Sessions.TryGet(clientId, out AccountSession session) || session.LeaveQueued)
            {
                return;
            }
            session.LeaveQueued = true;
            Saves.Enqueue(BuildSave(session, leaveAfter: true));
        }

        /// <summary>
        /// The client is gone: its session ends. A client that never spawned a player, or left
        /// while its join was under way, is reported as left as well.
        /// </summary>
        public void ClientDisconnected(ulong clientId)
        {
            if (Sessions.Remove(clientId, out AccountSession session) && !session.LeaveQueued)
            {
                Saves.Enqueue(new CharacterSave { CharacterId = session.CharacterId, Name = session.CharacterName, LeaveAfter = true });
            }
        }

        /// <summary>
        /// Makes every account character due for a save; <see cref="Tick"/> then saves one per call.
        /// </summary>
        /// <returns>Number of characters that will be saved.</returns>
        public int SaveAll()
        {
            double now = m_Clock();
            int count = 0;
            foreach (AccountSession session in Sessions.All)
            {
                if (IsSaved(session))
                {
                    session.NextSaveAt = now;
                    count++;
                }
            }
            if (count > 0)
            {
                m_EarliestSaveAt = now;
            }
            return count;
        }

        /// <summary>
        /// Call every frame: saves at most one due character, repeats failed requests and reports
        /// the online characters when the report is due.
        /// </summary>
        public void Tick()
        {
            if (!IsStopped && Client.HasServerKey)
            {
                double now = m_Clock();
                SaveOneDueCharacter(now);
                if (!m_PresenceInFlight && now >= m_PresenceDueAt)
                {
                    m_PresenceDueAt = now + Settings.PresenceIntervalSeconds;
                    ReportPresence();
                }
            }
            Saves.Update();
        }

        /// <summary>
        /// The server stopped: every character that is still here is saved (when its player can
        /// still be read) and reported as left, the sessions end, and the account service gets one
        /// last presence list that holds only the characters whose last state is still on its way.
        /// Those requests keep going through <see cref="Tick"/>.
        /// </summary>
        public void Stop()
        {
            if (IsStopped)
            {
                return;
            }
            IsStopped = true;
            foreach (AccountSession session in Sessions.All)
            {
                if (!session.LeaveQueued)
                {
                    session.LeaveQueued = true;
                    Saves.Enqueue(BuildSave(session, leaveAfter: true));
                }
            }
            Sessions.Clear();
            ReportFinalPresence();
        }

        private static bool IsSaved(AccountSession session)
        {
            return session.HasStarted && session.MaySave && !session.LeaveQueued;
        }

        private void SaveOneDueCharacter(double now)
        {
            if (now < m_EarliestSaveAt)
            {
                return;
            }
            AccountSession due = null;
            double earliestOther = double.MaxValue;
            foreach (AccountSession session in Sessions.All)
            {
                if (!IsSaved(session))
                {
                    continue;
                }
                if (due == null && session.NextSaveAt <= now)
                {
                    due = session;
                }
                else
                {
                    earliestOther = Math.Min(earliestOther, session.NextSaveAt);
                }
            }
            if (due == null)
            {
                m_EarliestSaveAt = earliestOther;
                return;
            }
            due.NextSaveAt = now + Settings.SaveIntervalSeconds;
            m_EarliestSaveAt = Math.Min(earliestOther, due.NextSaveAt);
            CharacterSave save = BuildSave(due, leaveAfter: false);
            if (save.StateJson != null)
            {
                Saves.Enqueue(save);
            }
        }

        /// <summary>The save of a session: with its state when it may be saved and its player can be read, else without.</summary>
        private CharacterSave BuildSave(AccountSession session, bool leaveAfter)
        {
            CharacterSave save = new() { CharacterId = session.CharacterId, Name = session.CharacterName, LeaveAfter = leaveAfter };
            if (session.HasStarted && session.MaySave && CharacterSource != null
                && CharacterSource.TryCapture(session.ClientId, out CharacterStateCapture capture))
            {
                session.Level = capture.Level;
                session.MapName = capture.MapName;
                save.StateJson = capture.StateJson;
            }
            save.Level = session.Level;
            save.MapName = session.MapName;
            return save;
        }

        private void ReportPresence()
        {
            m_PresenceBuffer.Clear();
            foreach (AccountSession session in Sessions.All)
            {
                if (session.LeaveQueued)
                {
                    continue;
                }
                if (session.HasStarted && CharacterSource != null
                    && CharacterSource.TryDescribe(session.ClientId, out int level, out string mapName))
                {
                    session.Level = level;
                    session.MapName = mapName ?? string.Empty;
                }
                m_PresenceBuffer.Add(new PresencePlayer
                {
                    CharacterId = session.CharacterId,
                    Name = session.CharacterName,
                    Level = session.Level,
                    Map = session.MapName,
                });
            }
            Saves.CopyLeaving(m_PresenceBuffer);
            SendPresence(m_PresenceBuffer);
        }

        private void ReportFinalPresence()
        {
            if (m_FinalPresenceSent || m_PresenceInFlight || !Client.HasServerKey)
            {
                return;
            }
            m_FinalPresenceSent = true;
            m_PresenceBuffer.Clear();
            Saves.CopyLeaving(m_PresenceBuffer);
            SendPresence(m_PresenceBuffer);
        }

        // The join must end as a result: a waiting join that never ends blocks its character for good.
        private async Task<AccountResult<JoinResponse>> AskServiceAsync(string token, long characterId, int timeoutSeconds)
        {
            try
            {
                return await Client.JoinAsync(token, characterId, timeoutSeconds);
            }
            catch (Exception exception)
            {
                m_Log.Error($"The join request of character {characterId} failed unexpectedly: {exception.GetType().Name}.");
                return AccountResult<JoinResponse>.From(
                    AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage));
            }
        }

        // Only one report is under way at a time, so an older list never arrives after a newer one.
        private async void SendPresence(List<PresencePlayer> players)
        {
            m_PresenceInFlight = true;
            AccountResult result;
            try
            {
                result = await Client.PresenceAsync(players);
            }
            catch (Exception exception)
            {
                m_Log.Error($"The presence report failed unexpectedly: {exception.GetType().Name}.");
                result = AccountResult.Failed(AccountResultStatus.Unreachable, 0, null, AccountResult.UnreachableMessage);
            }
            m_PresenceInFlight = false;

            if (result.IsOk == m_PresenceFailing)
            {
                m_PresenceFailing = !result.IsOk;
                if (m_PresenceFailing)
                {
                    m_Log.Warning($"The account service does not take presence reports ({result.Status}, HTTP {result.HttpStatus}, {result.ErrorCode ?? "no code"}).");
                }
                else
                {
                    m_Log.Info("The account service takes presence reports again.");
                }
            }
            if (IsStopped)
            {
                ReportFinalPresence();
            }
        }

        private void LogRefusal(long characterId, AccountJoinResult result)
        {
            switch (result.Refusal)
            {
                case AccountJoinRefusal.CannotLoad:
                    m_Log.Error($"Character {characterId} cannot be loaded and was refused: {result.Detail}");
                    break;
                case AccountJoinRefusal.ServiceUnavailable:
                    m_Log.Warning($"Join of character {characterId} failed: {result.Detail}");
                    break;
                case AccountJoinRefusal.ClientGone:
                    m_Log.Info($"The client of character {characterId} left while the account service was asked.");
                    break;
            }
        }
    }
}
