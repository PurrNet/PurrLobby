using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.Networking;

namespace PurrNet.Lobby
{
    /// <summary>
    /// Makes a game build the dedicated server of a lobby's game or of a match. Nothing to place in a scene: start the
    /// same build with the variables below and <see cref="LobbyManager"/> runs it as the server instead of showing the
    /// menu. It loads the allocator's game scene, listens, says where players can join, and says so and quits once
    /// everyone has left. It lets in only the players of its lobby or match; a competitive match's reports who won with
    /// <see cref="ReportResultAsync"/>.
    ///
    /// PURR_SERVER_KEY, PURR_REPORT_URL: the start call's <c>serverKey</c> and <c>reportUrl</c>.
    /// PURR_SERVER_ADDRESS, PURR_SERVER_PORT: where players reach this server.
    /// PURR_LISTEN_PORT: only when it listens on another port than that one (a container's inner port).
    /// </summary>
    public sealed class DedicatedGameServer : MonoBehaviour
    {
        private const float FirstPlayerWait = 300;
        private const float EmptyWait = 60;
        private const float ReportWait = 180;
        private const float StoppedReportWait = 20;
        private const float PlayerCheckWait = 10;

        internal enum Answer { Done, Retry, Stop }

        [Serializable]
        private struct Report
        {
            public string state;
            public string address;
            public int port;
        }

        [Serializable]
        private struct PlayerCheck
        {
            public string playerId;
            public string connectionToken;
        }

        [Serializable]
        private struct PlayerCheckAnswer
        {
            public bool valid;
            public int team;
        }

        internal sealed class Settings
        {
            public string serverKey;
            public string reportUrl;
            /// <summary>The match this server runs; null when it runs a lobby's game.</summary>
            public string matchId
            {
                get
                {
                    const string key = "?match=";
                    int at = reportUrl.IndexOf(key, StringComparison.Ordinal);
                    return at < 0 ? null : reportUrl[(at + key.Length)..];
                }
            }

            private string path => reportUrl.Split('?')[0];

            /// <summary>The game this server runs: the last part of its report address.</summary>
            public string gameId => path[(path.LastIndexOf('/') + 1)..];

            /// <summary>Where this server asks something of its game ("verify", "result").</summary>
            public string ActionUrl(string action) => $"{path}/{action}";

            public string address;
            public int port;
            public int listenPort;

            /// <summary>Null for an ordinary game. Throws naming the variable when one is missing or wrong.</summary>
            public static Settings Read(Func<string, string> variable)
            {
                var key = variable("PURR_SERVER_KEY");
                if (string.IsNullOrEmpty(key))
                    return null;

                var port = Port(variable, "PURR_SERVER_PORT");
                return new Settings
                {
                    serverKey = key,
                    reportUrl = Required(variable, "PURR_REPORT_URL"),
                    address = Required(variable, "PURR_SERVER_ADDRESS"),
                    port = port,
                    listenPort = string.IsNullOrEmpty(variable("PURR_LISTEN_PORT")) ? port : Port(variable, "PURR_LISTEN_PORT")
                };
            }

            public string RunningReport() =>
                JsonUtility.ToJson(new Report { state = "running", address = address, port = port });

            private static string Required(Func<string, string> variable, string name)
            {
                var value = variable(name);
                return string.IsNullOrWhiteSpace(value)
                    ? throw new InvalidOperationException($"This build was started as a game server (PURR_SERVER_KEY is set) without {name}. Set it where you start the server.")
                    : value.Trim();
            }

            private static int Port(Func<string, string> variable, string name)
            {
                var value = Required(variable, name);
                return ushort.TryParse(value, out var port) && port > 0
                    ? port
                    : throw new InvalidOperationException($"{name} is \"{value}\", which is not a port between 1 and 65535.");
            }
        }

        [Serializable]
        private struct RunningAnswer
        {
            public int secondsLeft;
            public bool playersMayLeaveLobby;
        }

        /// <summary>
        /// Where players may leave the lobby while they play, PurrNet can no longer vouch for one who reconnects: the
        /// server then goes by having let them in before. Anywhere else it remembers nobody and asks each time.
        /// </summary>
        internal sealed class KnownPlayers
        {
            private readonly Dictionary<string, string> _passes = new();
            private readonly bool _mayLeaveLobby;

            public KnownPlayers(string runningAnswer) =>
                _mayLeaveLobby = JsonUtility.FromJson<RunningAnswer>(runningAnswer).playersMayLeaveLobby;

            public void Add(string playerId, string connectionToken)
            {
                if (_mayLeaveLobby)
                    _passes[playerId] = connectionToken;
            }

            public bool Knows(string playerId, string connectionToken) =>
                _passes.TryGetValue(playerId, out var pass) && pass == connectionToken;
        }

        /// <summary>Tells when a server has been empty long enough to end, or its time is long up.</summary>
        internal sealed class EmptyClock
        {
            private readonly float _emptyWait;
            private float _wait;
            private float? _emptySince;
            private float _endsAt = float.PositiveInfinity;

            public EmptyClock(float firstPlayerWait, float emptyWait)
            {
                _wait = firstPlayerWait;
                _emptyWait = emptyWait;
            }

            /// <summary>
            /// PurrNet has a server stopped when its time is up. One still here a minute later could not be, and ends by
            /// itself, however many are in it: nobody else will end what it costs.
            /// </summary>
            public void EndAfter(string runningAnswer, float now)
            {
                int left = JsonUtility.FromJson<RunningAnswer>(runningAnswer).secondsLeft;
                if (left > 0)
                    _endsAt = now + left + 60;
            }

            public bool IsOver(int players, float now)
            {
                if (now >= _endsAt)
                    return true;

                if (players > 0)
                {
                    _wait = _emptyWait;
                    _emptySince = null;
                    return false;
                }

                _emptySince ??= now;
                return now - _emptySince.Value >= _wait;
            }
        }

        private Settings _settings;
        private EmptyClock _empty;
        private KnownPlayers _known;
        private NetworkManager _manager;
        private bool _isOpen;
        private Task<bool> _result;

        /// <summary>The server this process runs, or null in an ordinary game.</summary>
        public static DedicatedGameServer current { get; private set; }

        /// <summary>The game this server runs, a lobby's or a match's.</summary>
        public string gameId => _settings?.gameId;

        /// <summary>The match this server runs; null when it runs a lobby's game.</summary>
        public string matchId => _settings?.matchId;

        /// <summary>
        /// Reports who won the match, once: the index of the winning team, or null for a draw. Competitive queues change
        /// the ratings by it; a match whose server ends without one counts for nobody. The server waits for it to arrive
        /// before it quits. False when it was not taken (the log says why).
        /// </summary>
        public Task<bool> ReportResultAsync(int? winningTeam)
        {
            if (matchId == null)
                throw new InvalidOperationException("This server runs a lobby's game, which has no result to report.");
            return _result ??= Report();

            async Task<bool> Report() => await Send(_settings.ActionUrl("result"), ResultReport(matchId, winningTeam), ReportWait) != null;
        }

        // One match has one result, so the match's id names it: sent again, it is the same one.
        internal static string ResultReport(string matchId, int? winningTeam) =>
            $"{{\"resultId\":\"{matchId}\",\"winningTeam\":{(winningTeam.HasValue ? winningTeam.Value.ToString() : "null")}}}";

        /// <summary>The team of a player who belongs to this server's game (0 for a lobby's), or null when they do not.</summary>
        public async Task<int?> CheckPlayerAsync(string playerId, string connectionToken, CancellationToken cancellation = default)
        {
            if (_known != null && _known.Knows(playerId, connectionToken))
                return 0;

            var answer = await Send(_settings.ActionUrl("verify"),
                JsonUtility.ToJson(new PlayerCheck { playerId = playerId, connectionToken = connectionToken }), PlayerCheckWait, cancellation);
            if (string.IsNullOrEmpty(answer))
                return null;
            var check = JsonUtility.FromJson<PlayerCheckAnswer>(answer);
            if (!check.valid)
                return null;
            _known?.Add(playerId, connectionToken);
            return check.team;
        }

        private void OnDestroy()
        {
            if (current == this)
                current = null;
        }

        /// <summary>True when this process was started as a server; it then runs as one and the menu is not needed.</summary>
        internal static bool TryStart(GameAllocatorProvider allocator)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PURR_SERVER_KEY")))
                return false;

            var gameObject = new GameObject(nameof(DedicatedGameServer));
            DontDestroyOnLoad(gameObject);
            current = gameObject.AddComponent<DedicatedGameServer>();
            current.Run(allocator);
            return true;
        }

        private async void Run(GameAllocatorProvider allocator)
        {
            try
            {
                _settings = Settings.Read(Environment.GetEnvironmentVariable);
                if (!allocator)
                    throw new InvalidOperationException("The `GameOrchestrator` has no game allocator, so there is no game scene to serve.");

                await allocator.LoadGame((ILobby)null);
                _manager = NetworkManager.main;
                if (!_manager)
                    throw new InvalidOperationException("The game scene has no `NetworkManager`.");

                allocator.ConfigureServerTransport(_manager,
                    new ConnectionInfo { serverAddress = _settings.address, serverPort = _settings.listenPort, isDedicatedServer = true });
                if (!_manager.authenticator)
                    throw new InvalidOperationException($"`{allocator.GetType().Name}` does not check who joins, so anyone who knows this server's address could. Use the PurrTransport Game Allocator or the Matchmaking Game Allocator, with PurrServices 1.4 or newer.");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = _manager.tickRate;
                _manager.StartServer();
                while (_manager && _manager.serverState == ConnectionState.Connecting)
                    await Task.Yield();
                if (!_manager || _manager.serverState != ConnectionState.Connected)
                    throw new InvalidOperationException($"The server could not listen on port {_settings.listenPort}. Is something else using it?");

                var answer = await Send(_settings.reportUrl, _settings.RunningReport(), ReportWait);
                if (answer == null)
                {
                    Quit(1);
                    return;
                }

                Debug.Log($"[GameServer] Listening on port {_settings.listenPort}; players join at {_settings.address}:{_settings.port}.");
                _empty = new EmptyClock(FirstPlayerWait, EmptyWait);
                _empty.EndAfter(answer, Time.realtimeSinceStartup);
                _known = new KnownPlayers(answer);
                _isOpen = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await End(1);
            }
        }

        private void Update()
        {
            if (!_isOpen)
                return;

            // The session stops the server when the game is over; otherwise it ends once nobody is left in it.
            bool isOver = !_manager || _manager.serverState != ConnectionState.Connected;
            if (!isOver && !_empty.IsOver(PeopleCount(), Time.realtimeSinceStartup))
                return;

            _isOpen = false;
            Debug.Log(isOver ? "[GameServer] The game is over." : "[GameServer] Nobody is here any more, or its time is up.");
            _ = End(0);
        }

        private int PeopleCount()
        {
            int count = 0;
            for (int i = 0; i < _manager.players.Count; i++)
                if (!_manager.players[i].isBot)
                    count++;
            return count;
        }

        private async Task End(int exitCode)
        {
            // The result first: a match whose server has stopped takes none any more.
            if (_result != null)
                await _result;
            if (_settings != null)
                await Send(_settings.reportUrl, JsonUtility.ToJson(new Report { state = "stopped" }), StoppedReportWait);
            Quit(exitCode);
        }

        private static void Quit(int exitCode)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(exitCode);
#endif
        }

        internal static Answer Judge(long status) => status switch
        {
            >= 200 and < 300 => Answer.Done,
            0 or 408 or 429 or >= 500 => Answer.Retry,
            _ => Answer.Stop
        };

        /// <summary>What PurrNet answered, or null when it refused or could not be reached in time.</summary>
        private async Task<string> Send(string url, string report, float budget, CancellationToken cancellation = default)
        {
            float until = Time.realtimeSinceStartup + budget;
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                using var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(report)),
                    downloadHandler = new DownloadHandlerBuffer(),
                    timeout = 15
                };
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + _settings.serverKey);
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                    await Task.Yield();

                var answer = Judge(request.responseCode);
                if (answer == Answer.Done)
                    return request.downloadHandler.text;

                bool isLast = answer == Answer.Stop || Time.realtimeSinceStartup >= until;
                Debug.LogWarning($"[GameServer] The report was not taken ({request.responseCode} {request.error}): {request.downloadHandler.text}" +
                                 (isLast ? " Giving up." : " Trying again."));
                if (isLast)
                    return null;

                float next = Time.realtimeSinceStartup + 2;
                while (Time.realtimeSinceStartup < next)
                    await Task.Yield();
            }
        }
    }
}
