using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace PurrNet.Lobby
{
    /// <summary>
    /// A server that is always on and waits for its next game, instead of being started for one. It connects to PurrNet
    /// with its project's key and is handed a game over that socket; from there it is a <see cref="DedicatedGameServer"/>
    /// like any other.
    /// </summary>
    internal sealed class AlwaysOnHost
    {
        internal enum News { None, Ping, Welcome, Waiting, Game, GameOver, Refused }

        internal const string KeyVariable = "PURR_HOST_KEY";
        /// <summary>PurrNet sends something every 15 s: past this the connection is dead, whatever the socket says.</summary>
        private const int SilenceSeconds = 45;
        private const float RefusedWait = 30;

        public string key;
        public string socketUrl;
        public int listenPort;
        private int _port;
        /// <summary>The address it was told to say, or null.</summary>
        private string _ownAddress;
        /// <summary>Where PurrNet sends players: its own, or the one PurrNet saw it connect from.</summary>
        private string _address;
        private string _region;

        /// <summary>Stands in for a game before there is one, to try the game's setup with.</summary>
        public DedicatedGameServer.Settings placeholder => new()
        {
            serverKey = "none", reportUrl = $"none/{Guid.Empty}", address = _ownAddress ?? "127.0.0.1", port = _port, listenPort = listenPort
        };

        /// <summary>The game it was given, once it was.</summary>
        public DedicatedGameServer.Settings game { get; private set; }
        /// <summary>What PurrNet last refused, in words.</summary>
        public string refusal { get; private set; }

        /// <summary>Null for any other build. Throws naming the variable when one is missing or wrong.</summary>
        public static AlwaysOnHost Read(Func<string, string> variable, string servicesUrl)
        {
            var key = variable(KeyVariable);
            if (string.IsNullOrWhiteSpace(key))
                return null;

            var url = variable("PURR_SERVICES_URL") is { } own && !string.IsNullOrWhiteSpace(own) ? own.Trim() : servicesUrl;
            int port = Port(variable, "PURR_SERVER_PORT");
            return new AlwaysOnHost
            {
                key = key.Trim(),
                socketUrl = "ws" + url.TrimEnd('/')["http".Length..] + "/ws/always-on-servers",
                listenPort = string.IsNullOrWhiteSpace(variable("PURR_LISTEN_PORT")) ? port : Port(variable, "PURR_LISTEN_PORT"),
                _port = port,
                _ownAddress = Optional(variable, "PURR_SERVER_ADDRESS"),
                _region = Optional(variable, "PURR_SERVER_REGION")
            };
        }

        /// <summary>Throws when its port is taken, before a game is lost to finding out.</summary>
        public void CheckPort()
        {
            try
            {
                using var _ = new System.Net.Sockets.UdpClient(listenPort);
            }
            catch (System.Net.Sockets.SocketException)
            {
                throw new InvalidOperationException($"Something else is using port {listenPort}. Give each server on this machine its own PURR_SERVER_PORT.");
            }
        }

        private static string Optional(Func<string, string> variable, string name) =>
            variable(name) is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

        private static int Port(Func<string, string> variable, string name)
        {
            var value = Optional(variable, name) ?? throw new InvalidOperationException(
                $"This build was started as an always-on server ({KeyVariable} is set) without {name}. Set it to the port players reach.");
            return ushort.TryParse(value, out var port) && port > 0
                ? port
                : throw new InvalidOperationException($"{name} is \"{value}\", which is not a port between 1 and 65535.");
        }

        /// <summary>What it says when it can take a game. Left out: PurrNet uses the address it connects from, and any region will do.</summary>
        public string Ready(string build)
        {
            var ready = new JObject { ["type"] = "ready", ["port"] = _port };
            if (_ownAddress != null) ready["address"] = _ownAddress;
            if (_region != null) ready["region"] = _region;
            if (!string.IsNullOrEmpty(build)) ready["compatibility"] = build;
            return ready.ToString(Formatting.None);
        }

        /// <summary>Takes in one message.</summary>
        public News Hear(string message)
        {
            JObject read;
            try { read = JObject.Parse(message); }
            catch (JsonException) { return News.None; }

            switch (Text(read, "type"))
            {
                case "ping":
                    return News.Ping;
                case "authenticated":
                    return News.Welcome;
                case "waiting":
                    // Players are sent there, so it is the address to report.
                    _address = Text(read, "address") ?? _ownAddress;
                    return News.Waiting;
                case "game" when Text(read, "serverKey") is { } serverKey && Text(read, "reportUrl") is { } reportUrl:
                    game = new DedicatedGameServer.Settings
                    {
                        serverKey = serverKey, reportUrl = reportUrl, address = _address, port = _port, listenPort = listenPort
                    };
                    return News.Game;
                case "game_over" when game != null && Text(read, "gameId") == game.gameId:
                    return News.GameOver;
                case "error":
                    refusal = Text(read, "message") ?? "no reason given";
                    return News.Refused;
                default:
                    return News.None;
            }
        }

        private static string Text(JObject read, string name) =>
            read[name] is JValue { Type: JTokenType.String } value ? (string)value : null;

        /// <summary>
        /// Waits for a game, however long that takes: a lost connection is made again. <paramref name="gameOver"/> is
        /// called when PurrNet ends the game that was given.
        /// </summary>
        public async Task<DedicatedGameServer.Settings> WaitForGame(string build, Action gameOver, CancellationToken lifetime)
        {
            float wait = 1;
            while (true)
            {
                lifetime.ThrowIfCancellationRequested();
                refusal = null;
                var socket = new ClientWebSocket();
                try
                {
                    socket.Options.SetRequestHeader("Authorization", "Bearer " + key);
                    using (var connecting = CancellationTokenSource.CreateLinkedTokenSource(lifetime))
                    {
                        connecting.CancelAfter(TimeSpan.FromSeconds(SilenceSeconds));
                        await socket.ConnectAsync(new Uri(socketUrl), connecting.Token);
                    }

                    var buffer = new byte[16 * 1024];
                    while (await Next(socket, buffer, lifetime) is { } news)
                    {
                        if (news == News.Welcome)
                            await Say(socket, Ready(build), lifetime);
                        else if (news == News.Waiting)
                        {
                            wait = 1;
                            Debug.Log($"[GameServer] Waiting for a game. Players will join at {_address}:{_port}.");
                        }
                        else if (news == News.Refused)
                            break;
                        else if (news == News.Game)
                        {
                            var listening = socket;
                            socket = null;
                            _ = HearGameOver(listening, buffer, gameOver, lifetime);
                            return game;
                        }
                    }
                }
                catch (Exception e) when (!lifetime.IsCancellationRequested)
                {
                    Debug.LogWarning($"[GameServer] No connection to PurrNet ({e.Message}).");
                }
                finally
                {
                    socket?.Dispose();
                }

                if (refusal != null)
                {
                    Debug.LogError($"[GameServer] PurrNet gives this server no games: {refusal}. Trying again in {RefusedWait:0} s.");
                    wait = RefusedWait;
                }
                else
                    Debug.Log($"[GameServer] Connecting to PurrNet again in {wait:0} s.");
                await Task.Delay(TimeSpan.FromSeconds(wait), lifetime);
                wait = Math.Min(wait * 2, 30);
            }
        }

        /// <summary>For as long as the socket lasts. Lost, the game goes on: it also ends by its own clock, and when it reports.</summary>
        private async Task HearGameOver(ClientWebSocket socket, byte[] buffer, Action gameOver, CancellationToken lifetime)
        {
            using (socket)
            {
                try
                {
                    while (await Next(socket, buffer, lifetime) is { } news)
                    {
                        if (news != News.GameOver)
                            continue;
                        gameOver();
                        return;
                    }
                }
                catch (Exception e) when (e is OperationCanceledException or WebSocketException or ObjectDisposedException or InvalidOperationException)
                {
                    // Nothing to do about it here.
                }
            }
        }

        /// <summary>The next news, a ping answered; null once the socket closed.</summary>
        private async Task<News?> Next(ClientWebSocket socket, byte[] buffer, CancellationToken lifetime)
        {
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            silence.CancelAfter(TimeSpan.FromSeconds(SilenceSeconds));
            var message = await DedicatedGameServer.Receive(socket, buffer, silence.Token);
            if (message == null)
                return null;
            var news = Hear(message);
            if (news == News.Ping)
                await Say(socket, "{\"type\":\"pong\"}", lifetime);
            return news;
        }

        private static Task Say(ClientWebSocket socket, string message, CancellationToken lifetime) =>
            socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, lifetime);
    }
}
