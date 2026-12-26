using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.Networking;

namespace PurrNet.Lobby
{
    /// <summary>
    /// Makes a game build the dedicated server of a lobby's game or of a match. Nothing to place in a scene: start a
    /// Dedicated Server build of the game (a normal Linux one crashes without a display) with the variables below and
    /// <see cref="LobbyManager"/> runs it as the server instead of showing the menu. It loads the allocator's game scene, listens, says where players can join, and says so and quits once
    /// everyone has left. It lets in only the players of its lobby or match; a competitive match's reports who won with
    /// <see cref="ReportResultAsync"/>.
    ///
    /// PURR_SERVER_KEY, PURR_REPORT_URL: the start call's <c>serverKey</c> and <c>reportUrl</c>.
    /// PURR_SERVER_ADDRESS, PURR_SERVER_PORT: where players reach this server.
    /// PURR_LISTEN_PORT: only when it listens on another port than that one (a container's inner port).
    /// On Gameye and Edgegap set PURR_LISTEN_PORT alone: they tell the server its own address and port.
    ///
    /// Or a server that is always on: with PURR_HOST_KEY (from the project's dashboard) in place of the first two it
    /// connects to PurrNet and waits for its next game. It plays one, then quits: have whatever runs it start it again.
    /// PURR_SERVER_ADDRESS is then only needed when players reach it at another address than it connects from, and
    /// PURR_SERVER_REGION keeps it for matches of that region.
    /// </summary>
    public sealed class DedicatedGameServer : MonoBehaviour
    {
        private const float FirstPlayerWait = 300;
        private const float EmptyWait = 60;
        private const float ReportWait = 180;
        private const float StoppedReportWait = 20;
        private const float PlayerCheckWait = 10;
        private const int WaitingFrameRate = 10;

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

            /// <summary>
            /// The socket this server keeps open while its game runs, next to its report address. It shows PurrNet that
            /// the server is still there, and a lobby's server hears its lobby's kicks on it.
            /// </summary>
            public string socketUrl
            {
                get
                {
                    const string api = "/api/game-servers/";
                    int at = path.IndexOf(api, StringComparison.Ordinal);
                    if (at < 0)
                        return null;
                    var socket = path.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "wss://" + path[8..]
                        : path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "ws://" + path[7..]
                        : null;
                    return socket?.Replace(api, "/ws/game-servers/");
                }
            }

            public string address;
            public int port;
            public int listenPort;

            /// <summary>Null for an ordinary game. Throws naming the variable when one is missing or wrong.</summary>
            public static Settings Read(Func<string, string> variable)
            {
                var key = variable("PURR_SERVER_KEY");
                if (string.IsNullOrEmpty(key))
                    return null;

                var providerAddress = FirstSet(variable, "GAMEYE_IP", "ARBITRIUM_PUBLIC_IP");
                var port = providerAddress != null && string.IsNullOrWhiteSpace(variable("PURR_SERVER_PORT"))
                    ? ProviderPort(variable, Port(variable, "PURR_LISTEN_PORT"))
                    : Port(variable, "PURR_SERVER_PORT");
                return new Settings
                {
                    serverKey = key,
                    reportUrl = Required(variable, "PURR_REPORT_URL"),
                    address = FirstSet(variable, "PURR_SERVER_ADDRESS") ?? providerAddress ?? Required(variable, "PURR_SERVER_ADDRESS"),
                    port = port,
                    listenPort = string.IsNullOrEmpty(variable("PURR_LISTEN_PORT")) ? port : Port(variable, "PURR_LISTEN_PORT")
                };
            }

            /// <summary>
            /// The port players reach, from what Gameye (GAMEYE_PORT_UDP_&lt;inner&gt;) or Edgegap
            /// (ARBITRIUM_PORTS_MAPPING) tells every server it starts.
            /// </summary>
            private static int ProviderPort(Func<string, string> variable, int listenPort)
            {
                if (!string.IsNullOrWhiteSpace(variable($"GAMEYE_PORT_UDP_{listenPort}")))
                    return Port(variable, $"GAMEYE_PORT_UDP_{listenPort}");

                if (EdgegapPort(variable("ARBITRIUM_PORTS_MAPPING"), listenPort) is { } port)
                    return port;

                throw new InvalidOperationException($"The server provider opened no UDP port {listenPort} (PURR_LISTEN_PORT) for this server. Add it to the ports in the provider's settings, or set PURR_SERVER_PORT.");
            }

            private static int? EdgegapPort(string mapping, int listenPort)
            {
                if (string.IsNullOrWhiteSpace(mapping))
                    return null;
                try
                {
                    if (JObject.Parse(mapping)["ports"] is not JObject ports)
                        return null;
                    foreach (var entry in ports.Properties())
                        if (entry.Value is JObject port && (int?)port["internal"] == listenPort
                            && !string.Equals((string)port["protocol"], "TCP", StringComparison.OrdinalIgnoreCase)
                            && (int?)port["external"] is > 0 and <= 65535 and var external)
                            return external;
                }
                catch (Exception e) when (e is JsonException or FormatException or ArgumentException or OverflowException)
                {
                    // Not what Edgegap sends: the caller says which port is missing.
                }
                return null;
            }

            /// <summary>The first of these that is set, or null.</summary>
            private static string FirstSet(Func<string, string> variable, params string[] names)
            {
                foreach (var name in names)
                    if (variable(name) is { } value && !string.IsNullOrWhiteSpace(value))
                        return value.Trim();
                return null;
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

            /// <summary>Kicked: from now on PurrNet is asked again, and says no until they are back in the lobby.</summary>
            public void Forget(string playerId) => _passes.Remove(playerId);
        }

        [Serializable]
        private struct SocketMessage
        {
            public string type;
            public string[] playerIds;
        }

        /// <summary>Whom a message on the kicks socket says to drop: nobody, unless it is a kick.</summary>
        internal static string[] Kicked(string message)
        {
            try
            {
                var read = JsonUtility.FromJson<SocketMessage>(message);
                return read.type == "kicked" && read.playerIds != null ? read.playerIds : Array.Empty<string>();
            }
            catch (ArgumentException)
            {
                return Array.Empty<string>();
            }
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

        /// <summary>The course of the one game a server runs: it opens, and ends once. PurrNet can end it before it opens.</summary>
        internal sealed class Course
        {
            private bool _hasEnded;

            public bool isOpen { get; private set; }

            /// <summary>False when it has ended already.</summary>
            public bool TryOpen() => isOpen = !_hasEnded;

            /// <summary>True when that ended an open game.</summary>
            public bool TryEnd()
            {
                bool wasOpen = isOpen;
                _hasEnded = true;
                isOpen = false;
                return wasOpen;
            }
        }

        private Settings _settings;
        private EmptyClock _empty;
        private KnownPlayers _known;
        private NetworkManager _manager;
        private readonly Course _course = new();
        private Task<bool> _result;
        private readonly CancellationTokenSource _lifetime = new();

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
            _lifetime.Cancel();
            if (current == this)
                current = null;
        }

        /// <summary>
        /// Keeps the socket open that shows PurrNet this server is still there: gone for 2 minutes, its game is over.
        /// A player the lobby's host kicks leaves the game too: PurrNet pushes each kick on this socket, and on every
        /// (re)connection everyone kicked meanwhile. Nobody polls. Lost, it connects again, waiting longer each time.
        /// </summary>
        private async Task KeepSocket(string url, CancellationToken lifetime)
        {
            if (url == null)
                return;
            float wait = 1;
            while (!lifetime.IsCancellationRequested)
            {
                using (var socket = new System.Net.WebSockets.ClientWebSocket())
                {
                    socket.Options.SetRequestHeader("Authorization", "Bearer " + _settings.serverKey);
                    try
                    {
                        await socket.ConnectAsync(new Uri(url), lifetime);
                        wait = 1;
                        var buffer = new byte[16 * 1024];
                        while (socket.State == System.Net.WebSockets.WebSocketState.Open)
                        {
                            var text = await Receive(socket, buffer, lifetime);
                            if (text == null)
                                break;
                            if (text.Contains("\"ping\""))
                                await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"type\":\"pong\"}")),
                                    System.Net.WebSockets.WebSocketMessageType.Text, true, lifetime);
                            foreach (var playerId in Kicked(text))
                                Drop(playerId);
                        }
                        // The game is over for PurrNet, which lets nobody else in. An always-on server may hear it only here.
                        if (socket.CloseStatus == (System.Net.WebSockets.WebSocketCloseStatus)4001)
                        {
                            OnEndedByPurrNet();
                            return;
                        }
                    }
                    catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[GameServer] Lost the socket to PurrNet ({e.Message}); connecting again in {wait:0} s.");
                    }
                }
                try { await Task.Delay(TimeSpan.FromSeconds(wait), lifetime); }
                catch (OperationCanceledException) { return; }
                wait = Math.Min(wait * 2, 30);
            }
        }

        /// <summary>One whole message, or null once the socket closed.</summary>
        internal static async Task<string> Receive(System.Net.WebSockets.ClientWebSocket socket, byte[] buffer, CancellationToken lifetime)
        {
            int length = 0;
            while (true)
            {
                var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), lifetime);
                if (part.MessageType == System.Net.WebSockets.WebSocketMessageType.Close)
                    return null;
                length += part.Count;
                if (part.EndOfMessage)
                    return Encoding.UTF8.GetString(buffer, 0, length);
                if (length == buffer.Length)
                    throw new InvalidOperationException("PurrNet sent a message longer than 16 KiB.");
            }
        }

        /// <summary>Takes a kicked player out of the game, and keeps them out until they are back in the lobby.</summary>
        private void Drop(string playerId)
        {
            _known?.Forget(playerId);
            if (!_manager || _manager.authenticator is not IProvideConnectionToPlayerID players
                || !players.TryGetConnection(playerId, out var connection))
                return;
            Debug.Log("[GameServer] A player the lobby's host kicked was taken out of the game.");
            _manager.transport.transport.CloseConnection(connection);
        }

        /// <summary>True when this process was started as a server; it then runs as one and the menu is not needed.</summary>
        internal static bool TryStart(GameAllocatorProvider allocator)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PURR_SERVER_KEY"))
                && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(AlwaysOnHost.KeyVariable)))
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

                var host = _settings == null ? AlwaysOnHost.Read(Environment.GetEnvironmentVariable, allocator.servicesUrl) : null;

                await allocator.LoadGame((ILobby)null);
                _manager = NetworkManager.main;
                if (!_manager)
                    throw new InvalidOperationException("The game scene has no `NetworkManager`.");

                if (host != null)
                {
                    // It may wait for days: hardly any work until there is a game.
                    host.CheckPort();
                    TrySetup(allocator, host.placeholder);
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = WaitingFrameRate;
                    _settings = await host.WaitForGame(allocator.gameBuild, OnEndedByPurrNet, _lifetime.Token);
                    Debug.Log($"[GameServer] Got game {_settings.gameId}.");
                }

                Setup(allocator);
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
                if (_course.TryOpen())
                    _ = KeepSocket(_settings.socketUrl, _lifetime.Token);
                else
                {
                    Debug.Log("[GameServer] PurrNet ended the game while it was opening.");
                    await End(0);
                }
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                // Shut down while it waited for a game.
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await End(1);
            }
        }

        /// <summary>Points the game at this server's port, and has it check who joins.</summary>
        private void Setup(GameAllocatorProvider allocator)
        {
            allocator.ConfigureServerTransport(_manager,
                new ConnectionInfo { serverAddress = _settings.address, serverPort = _settings.listenPort, isDedicatedServer = true });
            if (!_manager.authenticator)
                throw new InvalidOperationException($"`{allocator.GetType().Name}` does not check who joins, so anyone who knows this server's address could. Use the PurrTransport Game Allocator or the Matchmaking Game Allocator, with PurrServices 1.4 or newer.");
        }

        /// <summary>Throws what would go wrong with a game, before one is lost to it.</summary>
        private void TrySetup(GameAllocatorProvider allocator, Settings placeholder)
        {
            _settings = placeholder;
            try { Setup(allocator); }
            // There is no game yet: nothing to report, and no game to name.
            finally { _settings = null; }
        }

        /// <summary>The lobby's host stopped the game, or its time is up. One still opening ends as soon as it is open.</summary>
        private void OnEndedByPurrNet()
        {
            if (!_course.TryEnd())
                return;
            Debug.Log("[GameServer] PurrNet ended the game.");
            _ = End(0);
        }

        private void Update()
        {
            if (!_course.isOpen)
                return;

            // The session stops the server when the game is over; otherwise it ends once nobody is left in it.
            bool isOver = !_manager || _manager.serverState != ConnectionState.Connected;
            if (!isOver && !_empty.IsOver(PeopleCount(), Time.realtimeSinceStartup))
                return;

            _course.TryEnd();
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
