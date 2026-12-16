using System;
using System.Text;
using System.Threading.Tasks;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.Networking;

namespace PurrNet.Lobby
{
    /// <summary>
    /// Makes a game build the dedicated server of a lobby's game. Nothing to place in a scene: start the same build
    /// with the variables below and <see cref="LobbyManager"/> runs it as the server instead of showing the menu.
    /// It loads the allocator's game scene, listens, says where players can join, and says so and quits once
    /// everyone has left.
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

        internal enum Answer { Done, Retry, Stop }

        [Serializable]
        private struct Report
        {
            public string state;
            public string address;
            public int port;
        }

        internal sealed class Settings
        {
            public string serverKey;
            public string reportUrl;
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

        /// <summary>Tells when a server has been empty long enough to end.</summary>
        internal sealed class EmptyClock
        {
            private readonly float _emptyWait;
            private float _wait;
            private float? _emptySince;

            public EmptyClock(float firstPlayerWait, float emptyWait)
            {
                _wait = firstPlayerWait;
                _emptyWait = emptyWait;
            }

            public bool IsOver(int players, float now)
            {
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
        private NetworkManager _manager;
        private bool _isOpen;

        /// <summary>True when this process was started as a server; it then runs as one and the menu is not needed.</summary>
        internal static bool TryStart(GameAllocatorProvider allocator)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PURR_SERVER_KEY")))
                return false;

            var gameObject = new GameObject(nameof(DedicatedGameServer));
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<DedicatedGameServer>().Run(allocator);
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
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = _manager.tickRate;
                _manager.StartServer();
                while (_manager && _manager.serverState == ConnectionState.Connecting)
                    await Task.Yield();
                if (!_manager || _manager.serverState != ConnectionState.Connected)
                    throw new InvalidOperationException($"The server could not listen on port {_settings.listenPort}. Is something else using it?");

                if (!await Send(_settings.RunningReport(), ReportWait))
                {
                    Quit(1);
                    return;
                }

                Debug.Log($"[GameServer] Listening on port {_settings.listenPort}; players join at {_settings.address}:{_settings.port}.");
                _empty = new EmptyClock(FirstPlayerWait, EmptyWait);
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
            Debug.Log(isOver ? "[GameServer] The game is over." : "[GameServer] Nobody is here any more.");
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
            if (_settings != null)
                await Send(JsonUtility.ToJson(new Report { state = "stopped" }), StoppedReportWait);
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

        private async Task<bool> Send(string report, float budget)
        {
            float until = Time.realtimeSinceStartup + budget;
            while (true)
            {
                using var request = new UnityWebRequest(_settings.reportUrl, UnityWebRequest.kHttpVerbPOST)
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
                    return true;

                bool isLast = answer == Answer.Stop || Time.realtimeSinceStartup >= until;
                Debug.LogWarning($"[GameServer] The report was not taken ({request.responseCode} {request.error}): {request.downloadHandler.text}" +
                                 (isLast ? " Giving up." : " Trying again."));
                if (isLast)
                    return false;

                float next = Time.realtimeSinceStartup + 2;
                while (Time.realtimeSinceStartup < next)
                    await Task.Yield();
            }
        }
    }
}
