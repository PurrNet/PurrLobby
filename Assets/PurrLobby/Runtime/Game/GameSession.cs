using System;
using System.Collections;
using System.Collections.Generic;
#if !PURRNET_SCENE_CLEANUP_SETTER
using System.Reflection;
#endif
using PurrNet.Logging;
using PurrNet.Packing;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;

#if UNITY_6000_3_OR_NEWER
using SceneKey = UnityEngine.SceneManagement.SceneHandle;
#else
using SceneKey = System.Int32;
#endif

namespace PurrNet.Lobby
{
    /// <summary>Server to clients: the matchmaking team a player is on.</summary>
    public struct PlayerTeam : IPackedAuto
    {
        public PlayerID player;
        public int team;
    }

    /// <summary>
    /// Owns the return-to-menu flow for the game scene: voluntary leave,
    /// server-driven game over, and reconnect-then-give-up on an unexpected
    /// disconnect. A plain MonoBehaviour on purpose - it must stay alive while
    /// the network is down to drive the reconnect loop and the scene load.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        [Tooltip("Optional override. The orchestrator asset shared with the menu scene; auto-resolved from GameOrchestrator.Active when empty.")]
        [SerializeField] private GameOrchestrator _orchestrator;

        [Tooltip("Optional override. Scene to return to when leaving the game; auto-resolved from the launch scene when empty.")]
        [SerializeField, PurrScene] private string _menuScene;

        [Header("Reconnect (clients only)")]
        [Tooltip("How long to keep retrying after an unexpected disconnect before giving up and returning to the menu.")]
        [SerializeField] private float _reconnectTimeout = 15f;

        [Tooltip("Delay between reconnect attempts.")]
        [SerializeField] private float _reconnectInterval = 2f;

        /// <summary>
        /// Optional host migration (for example the PurrNet Host Migration package), set by the game. With one, a
        /// host leaving or getting lost doesn't end the game: a leaving listen host hands it over instead of
        /// ending it, and clients let the migration move them to the new host instead of reconnecting to the old
        /// one. Without one (the default), a host leaving ends the game for everyone, as before.
        /// </summary>
        public interface IHostMigration
        {
            /// <summary>A migration owns the connection right now: don't reconnect, don't exit.</summary>
            bool isMigrating { get; }

            /// <summary>
            /// On a listen host that is leaving: starts handing the game to another player. Returns false when it
            /// can't (nobody to hand it to), and the game ends as without migration. Otherwise
            /// <paramref name="onDone"/> runs once this host may leave, whether the handoff worked or not.
            /// </summary>
            bool TryHandOff(Action onDone);
        }

        /// <summary>The game's host migration, if it has one. See <see cref="IHostMigration"/>.</summary>
        public static IHostMigration hostMigration { get; set; }

        /// <summary>How long a client waits for a migration to start after losing the host.</summary>
        private const float HostMigrationStartWait = 1.5f;

        /// <summary>The most recently registered <see cref="GameSession"/>. For the common single-session case; prefer <see cref="TryGet"/> when the scene is known.</summary>
        public static GameSession instance { get; private set; }

        private static readonly Dictionary<SceneKey, GameSession> _byScene = new();

        /// <summary>Gets the <see cref="GameSession"/> living in the given scene, if any.</summary>
        public static bool TryGet(Scene scene, out GameSession session)
        {
            if (_byScene.TryGetValue(GetSceneKey(scene), out session) && session)
                return true;
            session = null;
            return false;
        }

        /// <summary>Returns the scene's <see cref="GameSession"/>, creating one if absent.</summary>
        public static GameSession EnsureInScene(Scene scene)
        {
            if (TryGet(scene, out var existing))
                return existing;

            var go = new GameObject(nameof(GameSession));
            if (go.scene != scene)
                SceneManager.MoveGameObjectToScene(go, scene);
            return go.AddComponent<GameSession>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _byScene.Clear();
            instance = null;
            hostMigration = null;
        }

        /// <summary>True while reconnect attempts are in progress after an unexpected disconnect.</summary>
        public bool isReconnecting { get; private set; }

        /// <summary>True once this session has begun its terminal return-to-menu flow.</summary>
        public bool isExiting => _exiting;

        /// <summary>Raised when <see cref="isReconnecting"/> changes.</summary>
        public event Action<bool> onReconnectingChanged;

        /// <summary>Raised once when the session begins exiting, with the reason for the exit.</summary>
        public event Action<GameExitReason> onExiting;

        /// <summary>
        /// On the game server: the lobby player a game connection belongs to. A connection is bound once it has
        /// proven its lobby player (see <see cref="LobbyPlayerBindings"/>), usually within a second of joining;
        /// a client's own claim is never taken on its word. The listen host's own connection is bound directly.
        /// False on clients, for connections that haven't proven anything (yet), and without a lobby.
        /// </summary>
        public bool TryGetLobbyPlayer(PlayerID player, out IPlayer lobbyPlayer)
        {
            lobbyPlayer = null;
            return _lobbyPlayers != null && _lobbyPlayers.TryGetLobbyPlayer(player, out lobbyPlayer);
        }

        /// <summary>On the game server: the game connection of a lobby player, once it has proven itself.</summary>
        public bool TryGetPlayerID(IPlayer lobbyPlayer, out PlayerID player)
        {
            player = default;
            return lobbyPlayer != null && _lobbyPlayers != null && _lobbyPlayers.TryGetPlayerID(lobbyPlayer.id, out player);
        }

        /// <summary>
        /// On the server and every client: the matchmaking team a player is on, as verified by the matchmaking
        /// service. Teams count from 0. False without a match, and on a client until <see cref="onTeamAssigned"/>,
        /// which comes just after the player joins.
        /// </summary>
        public bool TryGetTeam(PlayerID player, out int team) =>
            _teams.TryGetValue(player, out team) || TryGetVerifiedTeam(player, out team);

        /// <summary>On the server and every client: a player's matchmaking team is known.</summary>
        public event Action<PlayerID, int> onTeamAssigned;

        /// <summary>On the game server: a game connection was bound to its lobby player.</summary>
        public event Action<PlayerID, IPlayer> onLobbyPlayerBound;

        /// <summary>
        /// On the game server: a binding ended because the connection left, the member left the lobby, or the
        /// member reconnected on another connection. Bound members that drop out of the game show up here.
        /// </summary>
        public event Action<PlayerID, IPlayer> onLobbyPlayerUnbound;

        /// <summary>On the game server: a connection didn't prove its lobby player in time. Carries its claim, if any.</summary>
        public event Action<PlayerID, string> onLobbyPlayerBindingFailed;

        private NetworkManager _manager;
        private ILobby _observedLobby;
        private LobbyPlayerBindings _lobbyPlayers;
        private readonly Dictionary<PlayerID, int> _teams = new();
        private string _gameHostId;
        private bool _exiting;
        private bool _isPlayerSession;
        private Coroutine _reconnectRoutine;
        private bool _handingOff;
        private NetworkRules _ownRules;
        private NetworkRules _sessionRules;

        /// <summary>
        /// Marks a game launched by a player's menu. An elected host can be
        /// server-only while publishing readiness, but must still return to its
        /// menu if that startup is interrupted.
        /// </summary>
        public void ConfigurePlayerSession() => _isPlayerSession = true;

        private void Awake()
        {
            var scene = gameObject.scene;
            if (TryGet(scene, out var existing) && existing != this)
            {
                PurrLogger.LogError("Multiple `GameSession` components in the same scene; disabling the extra one.", this);
                enabled = false;
                return;
            }

            _byScene[GetSceneKey(scene)] = this;
            instance = this;

            if (!_orchestrator)
                _orchestrator = GameOrchestrator.active;

            if (string.IsNullOrEmpty(_menuScene) && _orchestrator)
                _menuScene = _orchestrator.menuScene;

            if (string.IsNullOrEmpty(_menuScene))
                PurrLogger.LogError("`GameSession` has no menu scene assigned - it cannot return to the menu.", this);

            _manager = NetworkManager.main;

            if (!_manager)
                PurrLogger.LogError("`GameSession` found no `NetworkManager` in the scene.", this);
            else
            {
                _manager.onClientConnectionState += OnClientConnectionState;
                _manager.onServerConnectionState += OnServerConnectionState;
                _manager.onPlayerJoined += OnGamePlayerJoined;
                _manager.onPlayerLeft += OnGamePlayerLeft;
                _manager.onLocalPlayerReceivedID += OnLocalGamePlayerReceivedID;
                _manager.Subscribe<LobbyPlayerChallenge>(OnLobbyPlayerChallenge, false);
                _manager.Subscribe<LobbyPlayerClaim>(OnLobbyPlayerClaim, true);
                _manager.Subscribe<PlayerTeam>(OnPlayerTeam, false);
                SuppressSceneCleanup();
            }

            if (!_orchestrator)
            {
                PurrLogger.LogError("`GameSession` has no `GameOrchestrator` assigned - it cannot leave the lobby.", this);
                return;
            }

            ObserveLobby(_orchestrator.activeLobby);
        }

        private void OnDestroy()
        {
            if (_observedLobby != null)
            {
                _observedLobby.onLobbyDestroyed -= OnLobbyDestroyed;
                _observedLobby.onPlayerLeft -= OnLobbyPlayerLeft;
                _observedLobby = null;
            }

            if (_manager)
            {
                _manager.onClientConnectionState -= OnClientConnectionState;
                _manager.onServerConnectionState -= OnServerConnectionState;
                _manager.onPlayerJoined -= OnGamePlayerJoined;
                _manager.onPlayerLeft -= OnGamePlayerLeft;
                _manager.onLocalPlayerReceivedID -= OnLocalGamePlayerReceivedID;
                _manager.Unsubscribe<LobbyPlayerChallenge>(OnLobbyPlayerChallenge, false);
                _manager.Unsubscribe<LobbyPlayerClaim>(OnLobbyPlayerClaim, true);
                _manager.Unsubscribe<PlayerTeam>(OnPlayerTeam, false);
            }

            // Ended without going through ExitToMenu (its scene was replaced some other way).
            ReturnRules(beforeCleanup: false);

            if (_lobbyPlayers != null)
            {
                _lobbyPlayers.onBound -= RaiseLobbyPlayerBound;
                _lobbyPlayers.onUnbound -= RaiseLobbyPlayerUnbound;
                _lobbyPlayers.onBindingFailed -= RaiseLobbyPlayerBindingFailed;
                _lobbyPlayers = null;
            }

            var sceneHandle = GetSceneKey(gameObject.scene);
            if (_byScene.TryGetValue(sceneHandle, out var s) && s == this)
                _byScene.Remove(sceneHandle);

            if (instance == this)
                instance = null;
        }

        private static SceneKey GetSceneKey(Scene scene) => scene.handle;

        private void ObserveLobby(ILobby lobby)
        {
            _observedLobby = lobby;
            if (_observedLobby == null)
                return;

            _lobbyPlayers = new LobbyPlayerBindings(_observedLobby);
            _lobbyPlayers.onBound += RaiseLobbyPlayerBound;
            _lobbyPlayers.onUnbound += RaiseLobbyPlayerUnbound;
            _lobbyPlayers.onBindingFailed += RaiseLobbyPlayerBindingFailed;

            if (_observedLobby.lobbyData.TryGetData(GameStartKeys.ConnInfo, out var rawConnection) &&
                GameStartKeys.TryReadConnectionInfo(rawConnection, out var connection))
            {
                _gameHostId = connection.hostId;
            }

            _observedLobby.onPlayerLeft += OnLobbyPlayerLeft;
            // Lobby destruction is sticky in LobbyBase, so this also catches a kick
            // that completed between scene activation and this component's Awake.
            _observedLobby.onLobbyDestroyed += OnLobbyDestroyed;

            if (_exiting)
                return;

            // Player-left is not replayed. Reconcile the current roster after the
            // subscriptions so a kick or host departure in the scene-loading window
            // cannot fall between the snapshot check and registering the callbacks.
            var localPlayerId = _observedLobby.localPlayer?.id;
            bool hasLocalPlayer = string.IsNullOrEmpty(localPlayerId);
            // With host migration the game can outlive the host that started it.
            bool hasGameHost = string.IsNullOrEmpty(_gameHostId) || hostMigration != null;

            for (int i = 0; i < _observedLobby.players.Count; i++)
            {
                var playerId = _observedLobby.players[i]?.id;
                hasLocalPlayer |= playerId == localPlayerId;
                hasGameHost |= playerId == _gameHostId;

                if (hasLocalPlayer && hasGameHost)
                    return;
            }

            if (!hasLocalPlayer || !hasGameHost)
                ExitToMenu(GameExitReason.ConnectionLost);
        }

        /// <summary>The player chose to leave. Returns to the menu immediately, with no reconnect.</summary>
        public void LeaveToMenu()
        {
            // A listen host owns the game session. Tell observers that it is ending
            // before stopping the transport; otherwise they interpret the clean
            // shutdown as a transient disconnect and retry until the timeout.
            if (_handingOff)
                return;

            // With host migration, a leaving listen host hands the game to another player instead of ending it.
            if (_manager && _manager.isServer && _manager.isClient && hostMigration != null &&
                hostMigration.TryHandOff(() => ExitToMenu(GameExitReason.LeftByChoice)))
            {
                _handingOff = true;
                return;
            }

            if (_manager && _manager.isServer &&
                GameOverBroadcaster.TryGet(gameObject.scene, out var broadcaster) &&
                broadcaster.NotifyHostLeaving())
            {
                return;
            }

            ExitToMenu(GameExitReason.LeftByChoice);
        }

        /// <summary>Invoked on every client by <see cref="GameOverBroadcaster"/> when the server ends the game.</summary>
        public void GameEnded() => ExitToMenu(GameExitReason.GameOver);

        private void OnLobbyDestroyed()
        {
            // A kick or destroyed lobby is terminal. The game transport will also
            // disconnect, but retrying it can only produce repeated auth failures
            // because this player no longer belongs to the lobby roster.
            if (_orchestrator && _orchestrator.activeLobby == _observedLobby)
                _orchestrator.activeLobby = null;

            ExitToMenu(GameExitReason.ConnectionLost);
        }

        private void OnLobbyPlayerLeft(IPlayer player)
        {
            _lobbyPlayers?.OnLobbyPlayerLeft(player);

            // A player-hosted game cannot recover after its original game host
            // leaves the backing lobby. This also covers crashes/forced exits,
            // where the host has no opportunity to send HostLeavingRpc first.
            // With host migration it doesn't end the game: the connection tells whether the game goes on.
            if (player != null && !string.IsNullOrEmpty(_gameHostId) && player.id == _gameHostId && hostMigration == null)
                ExitToMenu(GameExitReason.ConnectionLost);
        }

        /// <summary>Invoked by the server before a listen host voluntarily shuts down.</summary>
        internal void HostLeft(bool wasLocalHost) =>
            ExitToMenu(wasLocalHost ? GameExitReason.LeftByChoice : GameExitReason.GameOver);

        private void Update()
        {
            if (_lobbyPlayers != null && _manager && _manager.isServer)
                _lobbyPlayers.Update(Time.unscaledTime);
        }

        private void OnGamePlayerJoined(PlayerID player, bool isReconnect, bool asServer)
        {
            if (asServer)
                ShareTeams(player);

            if (!asServer || _lobbyPlayers == null || player.isBot)
                return;

            // The listen host's own connection is the server's member; nothing to prove.
            if (_manager.isClient && _manager.localPlayer.Equals(player))
            {
                _lobbyPlayers.BindLocal(player);
                return;
            }

            var nonce = _lobbyPlayers.Challenge(player, Time.unscaledTime);
            _manager.Send(player, new LobbyPlayerChallenge { nonce = nonce });
        }

        /// <summary>Server: tells everyone the new player's team, and the new player everyone else's.</summary>
        private void ShareTeams(PlayerID joined)
        {
            if (!TryGetVerifiedTeam(joined, out var team))
                return;

            foreach (var (player, known) in _teams)
                _manager.Send(joined, new PlayerTeam { player = player, team = known });

            _teams[joined] = team;
            _manager.SendToAll(new PlayerTeam { player = joined, team = team });
            onTeamAssigned?.Invoke(joined, team);
        }

        private void OnPlayerTeam(PlayerID sender, PlayerTeam message, bool asServer)
        {
            // A host already has it from its own server.
            if (_manager.isServer)
                return;

            _teams[message.player] = message.team;
            onTeamAssigned?.Invoke(message.player, message.team);
        }

        private bool TryGetVerifiedTeam(PlayerID player, out int team)
        {
            team = 0;
            return _manager && _manager.isServer
                && _manager.authenticator is IProvideConnectionToPlayerID players
                && _manager.playerModule.TryGetConnection(player, out var connection)
                && players.TryGetPlayerID(connection, out var playerId)
                && players.TryGetTeam(playerId, out team);
        }

        private void OnLocalGamePlayerReceivedID(PlayerID player)
        {
            // On a listen host the server can see its own client join before that client has its id.
            if (_lobbyPlayers != null && _manager.isServer)
                _lobbyPlayers.BindLocal(player);
        }

        private void OnGamePlayerLeft(PlayerID player, bool asServer)
        {
            if (asServer)
                _lobbyPlayers?.Remove(player);
        }

        private void OnLobbyPlayerChallenge(PlayerID sender, LobbyPlayerChallenge challenge, bool asServer)
        {
            // Client: prove which lobby player we are by writing the nonce to our own member data, then claim it.
            if (_manager.isServer || _observedLobby == null)
                return;

            var localPlayer = _observedLobby.localPlayer;
            if (localPlayer == null || !LobbyPlayerBindings.Answer(_observedLobby, challenge.nonce))
                return;

            _manager.SendToServer(new LobbyPlayerClaim { lobbyPlayerId = localPlayer.id });
        }

        private void OnLobbyPlayerClaim(PlayerID player, LobbyPlayerClaim claim, bool asServer)
        {
            if (_lobbyPlayers == null)
                return;

            _lobbyPlayers.Claim(player, claim.lobbyPlayerId);
            _lobbyPlayers.Update(Time.unscaledTime);
        }

        private void RaiseLobbyPlayerBound(PlayerID player, IPlayer lobbyPlayer) =>
            onLobbyPlayerBound?.Invoke(player, lobbyPlayer);

        private void RaiseLobbyPlayerUnbound(PlayerID player, IPlayer lobbyPlayer) =>
            onLobbyPlayerUnbound?.Invoke(player, lobbyPlayer);

        private void RaiseLobbyPlayerBindingFailed(PlayerID player, string claimedId) =>
            onLobbyPlayerBindingFailed?.Invoke(player, claimedId);

        private void OnClientConnectionState(ConnectionState state)
        {
            if (_exiting || _handingOff || state != ConnectionState.Disconnected)
                return;

            if (hostMigration != null)
            {
                // The host may be gone: give the migration the connection first, reconnect only if it doesn't run.
                if (_reconnectRoutine == null)
                    _reconnectRoutine = StartCoroutine(HostMigrationRoutine());
                return;
            }

            if (_manager.isServer)
            {
                ExitToMenu(GameExitReason.ConnectionLost);
                return;
            }

            if (!isReconnecting)
            {
                SetReconnecting(true);
                _reconnectRoutine = StartCoroutine(ReconnectRoutine());
            }
        }

        private void OnServerConnectionState(ConnectionState state)
        {
            if (_exiting || _handingOff || state != ConnectionState.Disconnected)
                return;

            // A promotion restarts the server role; the migration decides how it ends.
            if (hostMigration != null && hostMigration.isMigrating)
                return;

            ExitToMenu(GameExitReason.ConnectionLost);
        }

        private IEnumerator HostMigrationRoutine()
        {
            SetReconnecting(true);

            // The migration starts a moment after the disconnect: wait for it, then for it to finish.
            float waited = 0f;
            while (!hostMigration.isMigrating && waited < HostMigrationStartWait &&
                   _manager.clientState != ConnectionState.Connected)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            while (hostMigration != null && hostMigration.isMigrating)
                yield return null;

            _reconnectRoutine = null;
            if (_exiting)
                yield break;

            if (_manager.clientState == ConnectionState.Connected || (_manager.isServer && _manager.isClient))
            {
                SetReconnecting(false);
                yield break;
            }

            // No migration (or it failed): the usual reconnect, then the menu.
            _reconnectRoutine = StartCoroutine(ReconnectRoutine());
        }

        private IEnumerator ReconnectRoutine()
        {
            float interval = Mathf.Max(0.1f, _reconnectInterval);
            float elapsed = 0f;

            while (elapsed < _reconnectTimeout)
            {
                if (_exiting)
                    yield break;

                switch (_manager.clientState)
                {
                    case ConnectionState.Connected:
                        SetReconnecting(false);
                        _reconnectRoutine = null;
                        yield break;
                    case ConnectionState.Disconnected:
                        _manager.StartClient();
                        break;
                    case ConnectionState.Connecting:
                    case ConnectionState.Disconnecting:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                yield return new WaitForSecondsRealtime(interval);
                elapsed += interval;
            }

            SetReconnecting(false);
            _reconnectRoutine = null;
            ExitToMenu(GameExitReason.ConnectionLost);
        }

        private void SetReconnecting(bool value)
        {
            if (isReconnecting == value)
                return;

            isReconnecting = value;
            onReconnectingChanged?.Invoke(value);
        }

        private void ExitToMenu(GameExitReason reason)
        {
            if (_exiting)
                return;

            _exiting = true;

            if (_reconnectRoutine != null)
            {
                StopCoroutine(_reconnectRoutine);
                _reconnectRoutine = null;
            }

            SetReconnecting(false);

            if (_orchestrator)
                _orchestrator.lastExitReason = reason;

            // Exit listeners may stop networking as they cancel admission.
            // Preserve the hosting role before those callbacks run.
            bool isDedicatedServer = !_isPlayerSession && _manager && _manager.isServerOnly;

            try { onExiting?.Invoke(reason); }
            catch (Exception e) { Debug.LogException(e); }

            if (_manager)
            {
                if (_manager.isServer)
                    _manager.StopServer();
                if (_manager.isClient)
                    _manager.StopClient();

                // The disconnect cleanup runs on a later network tick. A dedicated server, or a session with no
                // menu to load, gets the manager's own rules back first, so the cleanup runs as they say.
                // Otherwise the session loads the menu, and the cleanup stays off until it is over.
                if (isDedicatedServer || string.IsNullOrEmpty(_menuScene))
                {
                    ReturnRules(beforeCleanup: true);
                }
                else
                {
                    // In case the manager was already online when this session started.
                    SuppressSceneCleanup();
                    ReturnRules(beforeCleanup: false);
                }
            }

            if (_orchestrator != null && _orchestrator.activeLobby != null)
            {
                _orchestrator.activeLobby.LeaveLobby();
                _orchestrator.activeLobby = null;
            }

            if (isDedicatedServer)
            {
                Debug.Log($"`GameSession` ended on a dedicated server ({reason}); skipping menu load.", this);
                return;
            }

            if (string.IsNullOrEmpty(_menuScene))
            {
                PurrLogger.LogError("`GameSession` has no menu scene set - cannot return to the menu.", this);
                return;
            }

            SceneManager.LoadSceneAsync(_menuScene);
        }

        /// <summary>
        /// Keeps the manager's scene cleanup on disconnect out of this session's scenes: the session owns them.
        /// That cleanup reloads the manager's starting scene, which tears down the game scene (and this session
        /// with it) while a client tries to reconnect, loads the game scene again on top of the menu after
        /// leaving (with a manager kept by DontDestroyOnLoad, by a SteamManager on its object for example), or
        /// loads a second menu (with a manager from the menu).
        /// The manager runs the session on a copy of its rules that has cleanup off, and gets its own rules back
        /// when the session ends (<see cref="ReturnRules"/>). The manager and its GameObject are left alive:
        /// destroying them also destroys whatever shares the object, and a SteamManager there shuts Steam down
        /// under the menu's lobby provider.
        /// </summary>
        private void SuppressSceneCleanup()
        {
            // The rules can only change while the manager is offline.
            if (!_manager || !_manager.isOffline)
                return;

            if (_sessionRules)
            {
                if (_manager.networkRules == _sessionRules)
                    return;

                // Something else gave the manager other rules since: those are its own now.
                Destroy(_sessionRules);
                _sessionRules = null;
                _ownRules = null;
            }

            var rules = _manager.networkRules;
            if (!rules || !rules.ShouldCleanupScenesOnDisconnect())
                return;

            var sessionRules = Instantiate(rules);
            sessionRules.name = rules.name;

            if (!TryDisableSceneCleanup(sessionRules))
            {
                Destroy(sessionRules);
                PurrLogger.LogWarning("`GameSession` could not turn off the network rules' scene cleanup; " +
                                      "it may load scenes on top of the game or the menu.", this);
                return;
            }

            _manager.SetNetworkRules(sessionRules);
            _ownRules = rules;
            _sessionRules = sessionRules;
        }

        /// <summary>
        /// Gives the manager its own rules back. With <paramref name="beforeCleanup"/>, right away while it is
        /// offline, so the disconnect cleanup (which runs on a later tick) uses them. Otherwise only once that
        /// cleanup is over (see <see cref="NetworkRulesRestorer"/>).
        /// </summary>
        private void ReturnRules(bool beforeCleanup)
        {
            if (!_sessionRules)
                return;

            var rules = _ownRules;
            var sessionRules = _sessionRules;
            _ownRules = null;
            _sessionRules = null;

            if (_manager && _manager.networkRules == sessionRules && _manager.isOffline &&
                (beforeCleanup || NetworkRulesRestorer.IsDone(_manager)))
            {
                _manager.SetNetworkRules(rules);
                Destroy(sessionRules);
                return;
            }

            NetworkRulesRestorer.Watch(_manager, rules, sessionRules);
        }

        /// <summary>
        /// Gives a manager its own rules back once the disconnect cleanup that ran on the session rules is over.
        /// The cleanup runs on network ticks, so it can still be pending when the menu has already loaded;
        /// <see cref="NetworkManager.serverState"/> and <see cref="NetworkManager.clientState"/> read
        /// Disconnecting until it is done. Lives on its own hidden object, as the game scene goes away first.
        /// </summary>
        private sealed class NetworkRulesRestorer : MonoBehaviour
        {
            private NetworkManager _manager;
            private NetworkRules _rules;
            private NetworkRules _sessionRules;

            /// <summary>Offline, with its disconnect cleanup over.</summary>
            public static bool IsDone(NetworkManager manager) =>
                manager.isOffline &&
                manager.serverState == ConnectionState.Disconnected &&
                manager.clientState == ConnectionState.Disconnected;

            public static void Watch(NetworkManager manager, NetworkRules rules, NetworkRules sessionRules)
            {
                var go = new GameObject(nameof(NetworkRulesRestorer)) { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(go);
                var restorer = go.AddComponent<NetworkRulesRestorer>();
                restorer._manager = manager;
                restorer._rules = rules;
                restorer._sessionRules = sessionRules;
            }

            private void Update()
            {
                // The manager is gone, or something else set its rules: the session rules have no use left.
                if (!_manager || _manager.networkRules != _sessionRules)
                {
                    Destroy(_sessionRules);
                    Destroy(gameObject);
                    return;
                }

                // Still connected, or the cleanup is still running on the session rules. A game started from the
                // menu meanwhile keeps them too (its session finds cleanup already off), until it is over as well.
                if (!IsDone(_manager))
                    return;

                _manager.SetNetworkRules(_rules);
                Destroy(_sessionRules);
                Destroy(gameObject);
            }
        }

#if PURRNET_SCENE_CLEANUP_SETTER
        private static bool TryDisableSceneCleanup(NetworkRules rules)
        {
            rules.SetSceneCleanupModeOnDisconnect(SceneCleanupMode.Off);
            return true;
        }
#else
        // PurrNet before 1.26.2-beta.2 has no setter for the scene cleanup mode; set the field it reads instead.
        private static readonly FieldInfo _defaultSceneRulesField =
            typeof(NetworkRules).GetField("_defaultSceneRules", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool TryDisableSceneCleanup(NetworkRules rules)
        {
            if (_defaultSceneRulesField == null || _defaultSceneRulesField.FieldType != typeof(NetworkSceneRules))
                return false;

            var sceneRules = (NetworkSceneRules)_defaultSceneRulesField.GetValue(rules);
            sceneRules.sceneCleanupModeOnDisconnect = SceneCleanupMode.Off;
            _defaultSceneRulesField.SetValue(rules, sceneRules);
            return !rules.ShouldCleanupScenesOnDisconnect();
        }
#endif
    }
}
