#if PURR_SERVICES
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PurrNet.Services;

namespace PurrNet.Lobby.PurrNet
{
    public class PurrNetLobby : LobbyBase<PurrNetPlayer>, IDisposable
#if PURR_SERVICES_GAMES
        , IGameStartingLobby
#endif
    {
        public override string id => _lastData.id;

        public override string joinCode => _lastData.code;

        public override int maxPlayers => _lastData.maxPlayers;

        public override IMetadata lobbyData => _metadata;

        public override bool isLobbyJoinable => _lastData.joinable;

        public override ILobbyChat chat => _chat;

        private readonly LobbyService _service;

        private readonly PurrNetChat _chat;

        private LobbyData _lastData;

        private readonly string _localPlayerId;

        private readonly string _playerToken;

        private readonly LobbyConnection _connection;

        private readonly PurrNetMetadata _metadata;

        private bool _disposed;

        public PurrNetLobby(LobbyService service, LobbyData data, string playerToken)
        {
            _localPlayerId = PurrServices.instance.auth.playerId;
            _playerToken = playerToken;
            _service = service;
            _lastData = data;
            _connection = _service.Connect(data.id, playerToken);
            _metadata = new PurrNetMetadata(service, data.id, false);
            _chat = new PurrNetChat(_connection, this);
            _connection.onDestroyed += OnLobbyDestroyed;
            _connection.onKicked += OnLobbyDestroyed;
            _connection.onSnapshot += OnLobbySnapshot;
            _connection.onPlayerMetadataUpdated += OnPlayerMetadataUpdated;
            _connection.onMetadataUpdated += OnMetadataUpdated;
        }

        private void OnMetadataUpdated(Dictionary<string, string> metadata)
        {
            _metadata.ReplaceFrom(metadata);
        }

        private void OnPlayerMetadataUpdated(string playerId, Dictionary<string, string> metadata)
        {
            if (!TryGetPlayerInternal(playerId, out var player))
                return;

            player.GetMetadata().ReplaceFrom(metadata);
        }

        private void OnLobbySnapshot(LobbySnapshot snapshot)
        {
            _lastData = snapshot.lobby;
#if PURR_SERVICES_GAMES
            _game = snapshot.game;
            _gameWait?.See(_game);
#endif

            if (snapshot.metadata != null)
                _metadata.ReplaceFrom(snapshot.metadata);

            _removedScratch.Clear();
            for (int i = 0; i < playerList.Count; i++)
            {
                var existing = playerList[i];
                bool found = false;

                for (var j = 0; j < snapshot.players.Count; j++)
                {
                    var p = snapshot.players[j];
                    if (existing.id == p.id)
                    {
                        found = true;
                        if (existing.Update(p))
                        {
                            if (existing.id == _localPlayerId)
                                localPlayerInternal = existing;
                            RaisePlayerUpdated(existing);
                        }
                        ApplyPlayerMetadataFromSnapshot(existing, snapshot);
                        break;
                    }
                }

                if (!found)
                    _removedScratch.Add(existing.id);
            }

            for (int i = 0; i < _removedScratch.Count; i++)
                RemovePlayer(_removedScratch[i], out _);
            _removedScratch.Clear();

            for (var j = 0; j < snapshot.players.Count; j++)
            {
                var p = snapshot.players[j];
                if (TryGetPlayerInternal(p.id, out _))
                    continue;

                var player = new PurrNetPlayer(_service, id);
                player.Update(p);

                ApplyPlayerMetadataFromSnapshot(player, snapshot);

                AddPlayer(player, isLocal: player.id == _localPlayerId);
            }

            var newOwner = TryGetPlayerInternal(_lastData.hostPlayerId, out var host) ? host : null;
            if (newOwner != ownerInternal)
                SetOwner(newOwner);
        }

        private readonly List<string> _removedScratch = new();

        private static void ApplyPlayerMetadataFromSnapshot(PurrNetPlayer player, LobbySnapshot snapshot)
        {
            if (snapshot.playerMetadata == null)
                return;

            if (snapshot.playerMetadata.TryGetValue(player.id, out var meta) && meta != null)
                player.GetMetadata().ReplaceFrom(meta);
        }

        private void OnLobbyDestroyed()
        {
            RaiseLobbyDestroyed();
            Dispose();
        }

        public override void KickPlayer(IPlayer player)
        {
            if (!isOwner)
                return;
            _service.KickAsync(_lastData.id, player.id).Forget("[PurrNetLobby] Kick failed");
        }

        public override void SetIsLobbyJoinable(bool isJoinable)
        {
            if (!isOwner)
                return;
            _lastData.joinable = isJoinable;
            _service.SetJoinableAsync(_lastData.id, isJoinable).Forget("[PurrNetLobby] SetJoinable failed");
        }

#if PURR_SERVICES_GAMES
        // The service gives a server 3 minutes to come up, then says the game failed.
        private static readonly TimeSpan _longestStart = TimeSpan.FromMinutes(4);

        private LobbyGame _game;
        private GameWait _gameWait;

        public string liveGameId => LiveGameId(_game);

        internal static string LiveGameId(LobbyGame game) => game?.state is "starting" or "running" ? game.id : null;

        public async Task<GameStartResponse> StartGame()
        {
            var result = await _service.StartGameAsync(id);
            if (!result.success || result.game == null || GameWait.IsSettled(result.game))
            {
                // Already running: the answer can be here before the lobby's connection tells of it.
                _game = result.game ?? _game;
                return ToGameStart(result);
            }

            // A server is coming up: the lobby's connection brings the rest. It may have already.
            var wait = new GameWait(result.game.id);
            _gameWait = wait;
            wait.See(_game);
            if (_disposed)
                wait.Cancel();

            using var answered = new CancellationTokenSource();
            var tooLong = PurrServicesMatchGameAllocator.DelayAsync(_longestStart, answered.Token);
            if (await Task.WhenAny(wait.game, tooLong) == wait.game)
            {
                answered.Cancel();
                result.game = await wait.game;
            }

            if (result.game == null)
                return GameStartResponse.Failure("The lobby was left while its game was starting.");
            return ToGameStart(result);
        }

        /// <summary>Waits for a starting game to be joinable or over. Completes with null when the lobby is gone.</summary>
        internal sealed class GameWait
        {
            private readonly string _id;
            private readonly TaskCompletionSource<LobbyGame> _done = new();

            public GameWait(string id) => _id = id;

            public Task<LobbyGame> game => _done.Task;

            public static bool IsSettled(LobbyGame game) => game.join != null || game.state is "stopped" or "failed";

            public void See(LobbyGame game)
            {
                if (game != null && game.id == _id && IsSettled(game))
                    _done.TrySetResult(game);
            }

            public void Cancel() => _done.TrySetResult(null);
        }

        /// <summary>What lets this player into the lobby's game on a server: made from their seat, for that game only.</summary>
        internal (string gameId, string playerId, string pass) ServerPass(ConnectionInfo connection)
        {
            if (!TryGetServerPass(_game, connection, _playerToken, out var pass))
                throw new InvalidOperationException($"The lobby says its game is at {connection.serverAddress}:{connection.serverPort}, but PurrNet knows of no such game of this lobby. Have the host start the game again.");
            return (_game.id, _localPlayerId, pass);
        }

        // The address in the lobby's data is the host player's word: only the server PurrNet named gets a pass.
        internal static bool TryGetServerPass(LobbyGame game, ConnectionInfo connection, string playerToken, out string pass)
        {
            pass = null;
            if (game?.join is not { kind: "server" } join || join.address != connection.serverAddress || join.port != connection.serverPort)
                return false;

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(playerToken));
            pass = BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(game.id))).Replace("-", "").ToLowerInvariant();
            return true;
        }

        internal static GameStartResponse ToGameStart(StartGameResult result)
        {
            if (!result.success)
                return GameStartResponse.Failure(result.error);

            var game = result.game;
            if (game?.join == null)
                return GameStartResponse.Failure(game?.reason switch
                {
                    "start_timeout" => "The game's server did not come up in time. Try again.",
                    "start_failed" => "The game's server could not be started. Try again.",
                    _ => $"The lobby's game is {game?.state ?? "missing"}, so there is nothing to join. Try again in a moment."
                });

            switch (game.join.kind)
            {
                case "relay":
                    return GameStartResponse.Success(new ConnectionInfo
                    {
                        serverAddress = game.join.address,
                        hostId = game.hostPlayerId,
                    });
                case "server":
                    return GameStartResponse.Success(new ConnectionInfo
                    {
                        serverAddress = game.join.address,
                        serverPort = game.join.port,
                        isDedicatedServer = true,
                    });
                default:
                    return GameStartResponse.Failure($"The lobby's game runs on a {game.join.kind}, which this version of PurrLobby can't join. Update PurrLobby.");
            }
        }
#endif

        public override void LeaveLobby()
        {
            _service.LeaveAsync(_lastData.id).Forget("[PurrNetLobby] Leave failed");
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
#if PURR_SERVICES_GAMES
            _gameWait?.Cancel();
#endif

            _connection.onDestroyed -= OnLobbyDestroyed;
            _connection.onKicked -= OnLobbyDestroyed;
            _connection.onSnapshot -= OnLobbySnapshot;
            _connection.onPlayerMetadataUpdated -= OnPlayerMetadataUpdated;
            _connection.onMetadataUpdated -= OnMetadataUpdated;
            _chat.Dispose();
            _connection.Disconnect();
        }
    }
}
#endif
