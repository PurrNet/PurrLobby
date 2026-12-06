using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurrNet.Transports;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PurrNet.Lobby.Tests
{
    /// <summary>
    /// A player that leaves the game through <see cref="GameSession.LeaveToMenu"/> must end up with only the
    /// menu scene loaded, whatever the NetworkRules scene cleanup does at the same time, and without the
    /// manager's GameObject (and whatever shares it) being torn down.
    /// </summary>
    public class GameSessionLeaveToMenuTests
    {
        private const string MenuScene = "MenuScene";
        private const string GameScene = "GameScene";

        private sealed class SceneOnlyAllocator : GameAllocatorProvider
        {
            public override Task<GameStartResponse> AllocateGame(ILobby lobby) =>
                Task.FromResult(default(GameStartResponse));

            public override Task LoadGame(ILobby lobby) => LoadGameScene(GameScene);

            public Task Load() => LoadGameScene(GameScene);

            protected override bool ConfigureTransport(NetworkManager manager, ConnectionInfo connection, bool asHost) => true;
        }

        /// <summary>
        /// Stands in for Steamworks.NET's SteamManager, which users put on the NetworkManager's object: it keeps
        /// that object with DontDestroyOnLoad and shuts Steam down when destroyed.
        /// </summary>
        private sealed class SteamManagerStandIn : MonoBehaviour
        {
            public static bool destroyed;

            private void Awake() => DontDestroyOnLoad(gameObject);

            private void OnDestroy() => destroyed = true;
        }

        private GameOrchestrator _orchestrator;
        private SceneOnlyAllocator _allocator;
        private NetworkRules _rules;
        private GameOrchestrator _previousOrchestrator;
        private readonly List<NetworkManager> _extraManagers = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return new EnterPlayMode();

            // The menu scene boots its own lobby UI and providers; their noise is not what this test checks.
            LogAssert.ignoreFailingMessages = true;
            _previousOrchestrator = GameOrchestrator.active;
            _orchestrator = ScriptableObject.CreateInstance<GameOrchestrator>();
            _orchestrator.menuScene = MenuScene;
            GameOrchestrator.active = _orchestrator;
            _allocator = ScriptableObject.CreateInstance<SceneOnlyAllocator>();
            SteamManagerStandIn.destroyed = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
                yield break;

            // Two managers in one process share prefab pools; their teardown noise is not what these tests check.
            LogAssert.ignoreFailingMessages = true;
            var managers = new List<NetworkManager>(_extraManagers) { NetworkManager.main };
            foreach (var manager in managers)
            {
                if (!manager) continue;
                if (manager.isServer) manager.StopServer();
                if (manager.isClient) manager.StopClient();
            }

            yield return null;

            foreach (var manager in managers)
                if (manager) Object.Destroy(manager.gameObject);
            _extraManagers.Clear();

            yield return null;

            GameOrchestrator.active = _previousOrchestrator;
            if (_orchestrator) Object.Destroy(_orchestrator);
            if (_allocator) Object.Destroy(_allocator);
            if (_rules) Object.Destroy(_rules);
            LogAssert.ignoreFailingMessages = false;
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator HostLeaveToMenu_LeavesOnlyMenuLoaded(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup,
            [Values(false, true)] bool dontDestroyOnLoad)
        {
            var manager = default(NetworkManager);
            yield return LoadGame(m => manager = m);
            Configure(manager, cleanup, dontDestroyOnLoad);

            yield return StartHost(manager);
            yield return LeaveAndSettle();

            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(),
                $"cleanup={cleanup}, dontDestroyOnLoad={dontDestroyOnLoad}");
            // A DontDestroyOnLoad manager outlives the game scene and must be back on its own rules.
            if (manager)
                Assert.AreSame(_rules, manager.networkRules, "the manager did not get its own rules back");
        }

        [UnityTest]
        public IEnumerator ClientLeaveToMenu_LeavesOnlyMenuLoaded(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup,
            [Values(false, true)] bool dontDestroyOnLoad)
        {
            var client = default(NetworkManager);
            yield return LoadGame(m => client = m);
            Configure(client, cleanup, dontDestroyOnLoad: false);

            // A second, server-only manager in the same process stands in for the remote host.
            var server = SpawnServerManager(client);
            server.StartServer();
            yield return WaitUntil(() => server.isServer, 10f, "server start");

            if (dontDestroyOnLoad)
                Object.DontDestroyOnLoad(client.gameObject);

            client.StartClient();
            yield return WaitUntil(() => client.clientState == ConnectionState.Connected && client.localPlayer != default,
                10f, "client connect");

            yield return LeaveAndSettle();

            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(),
                $"cleanup={cleanup}, dontDestroyOnLoad={dontDestroyOnLoad}");
        }

        /// <summary>
        /// When the host goes away, a client keeps the game scene while it tries to reconnect, then returns to
        /// the menu. The manager's scene cleanup must not tear the game scene down (or load it again) meanwhile.
        /// </summary>
        [UnityTest]
        public IEnumerator HostGoesAway_ClientReconnectsInPlace_ThenReturnsToMenu(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup,
            [Values(false, true)] bool dontDestroyOnLoad)
        {
            var client = default(NetworkManager);
            yield return LoadGame(m => client = m);
            Configure(client, cleanup, dontDestroyOnLoad: false);

            var server = SpawnServerManager(client);
            // In one process both managers share the scenes: keep the stand-in host's own cleanup out of them.
            server.SetNetworkRules(CreateRules(server.networkRules, SceneCleanupMode.Off));
            server.StartServer();
            yield return WaitUntil(() => server.isServer, 10f, "server start");

            if (dontDestroyOnLoad)
                Object.DontDestroyOnLoad(client.gameObject);

            client.StartClient();
            yield return WaitUntil(() => client.clientState == ConnectionState.Connected && client.localPlayer != default,
                10f, "client connect");

            var session = GameSession.instance;
            Assert.IsTrue(session, "no GameSession in the game scene");
            var settings = new SerializedObject(session);
            settings.FindProperty("_reconnectTimeout").floatValue = 2f;
            settings.FindProperty("_reconnectInterval").floatValue = 0.5f;
            settings.ApplyModifiedPropertiesWithoutUndo();

            LogAssert.ignoreFailingMessages = true;
            server.StopServer();

            yield return WaitUntil(() => session && session.isReconnecting, 5f, "the client to start reconnecting");
            yield return new WaitForSecondsRealtime(1f);
            CollectionAssert.AreEquivalent(new[] { GameScene }, LoadedSceneNames(), "while reconnecting");

            yield return WaitUntil(() => IsLoaded(MenuScene), 10f, "the menu after giving up");
            yield return new WaitForSecondsRealtime(2f);
            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(), "after giving up");
        }

        [UnityTest]
        public IEnumerator HostLeaveToMenu_KeepsObjectsSharingTheManager(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup)
        {
            var manager = default(NetworkManager);
            yield return LoadGame(m => manager = m);
            Configure(manager, cleanup, dontDestroyOnLoad: false);
            manager.gameObject.AddComponent<SteamManagerStandIn>();

            yield return StartHost(manager);
            yield return LeaveAndSettle();

            Assert.IsFalse(SteamManagerStandIn.destroyed, "leaving destroyed a component on the manager's GameObject");
            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(), $"cleanup={cleanup}");
        }

        /// <summary>
        /// After leaving, the menu must be able to start the next game the way LobbyView does:
        /// load the game scene, then connect through the allocator. With DontDestroyOnLoad (a SteamManager on
        /// the manager's object) the first manager carries over and the new game scene's copy steps aside.
        /// </summary>
        [UnityTest]
        public IEnumerator LeaveToMenu_ThenHostAgain_StartsTheNextGame(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup,
            [Values(false, true)] bool steamManagerOnManager)
        {
            var first = default(NetworkManager);
            yield return LoadGame(m => first = m);
            Configure(first, cleanup, dontDestroyOnLoad: false);
            if (steamManagerOnManager)
                first.gameObject.AddComponent<SteamManagerStandIn>();

            yield return StartHost(first);
            yield return LeaveAndSettle();
            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(), "after the first game");
            if (steamManagerOnManager)
                Assert.AreSame(_rules, first.networkRules, "the carried-over manager is not back on its own rules");

            // The next game, as the lobby starts it.
            var errors = new List<string>();
            void OnLog(string condition, string stack, LogType type)
            {
                if (type is LogType.Error or LogType.Exception)
                    errors.Add(condition);
            }

            Application.logMessageReceived += OnLog;
            try
            {
                var second = default(NetworkManager);
                yield return LoadGame(m => second = m);

                if (steamManagerOnManager)
                {
                    Assert.AreSame(first, second, "the carried-over manager was replaced");
                }
                else
                {
                    Configure(second, cleanup, dontDestroyOnLoad: false);
                }

                _allocator.Connect(default, true);
                yield return WaitUntil(() => second.isServer && second.isClient && second.localPlayer != default,
                    10f, "second host start");
                AssertGameSceneNetworked(second);

                Assert.IsTrue(GameSession.instance, "no GameSession in the second game scene");
                Assert.IsFalse(GameSession.instance.isExiting, "the second game's session is already exiting");
                yield return new WaitForSecondsRealtime(1f);
                Assert.IsTrue(second.isServer && second.isClient, "the second game stopped on its own");
                CollectionAssert.AreEquivalent(new[] { GameScene }, LoadedSceneNames(), "during the second game");
                Assert.IsEmpty(errors, "errors while starting the second game");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            yield return LeaveAndSettle();
            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(), "after the second game");
            Assert.IsFalse(SteamManagerStandIn.destroyed, "a component on the manager's GameObject was destroyed");
        }

        [UnityTest]
        public IEnumerator HostLeaveToMenu_ManagerFromMenu_LeavesOneMenuLoaded(
            [Values(SceneCleanupMode.Off, SceneCleanupMode.OnlineOnly, SceneCleanupMode.All)] SceneCleanupMode cleanup)
        {
            // Boot the menu and give it a persistent NetworkManager, taken from the game scene's layout.
            // The menu's lobby UI gets torn down mid-initialization by the game load below; that noise is expected.
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene(MenuScene);
            yield return WaitUntil(() => IsLoaded(MenuScene), 10f, "menu load");
            var menu = SceneManager.GetSceneByName(MenuScene);
            SceneManager.SetActiveScene(menu);

            NetworkManager.DisableFlags();
            var additive = SceneManager.LoadSceneAsync(GameScene, LoadSceneMode.Additive);
            yield return WaitUntil(() => additive.isDone, 10f, "additive game load");
            var manager = NetworkManager.main;
            Assert.IsTrue(manager, "GameScene has no NetworkManager");
            Object.DontDestroyOnLoad(manager.gameObject);
            manager.ResetOriginalScene(menu);
            var unload = SceneManager.UnloadSceneAsync(GameScene);
            yield return WaitUntil(() => unload.isDone, 10f, "game unload");
            NetworkManager.EnableFlags();
            Configure(manager, cleanup, dontDestroyOnLoad: false);

            // The lobby flow from there: the game scene's own manager steps aside for the persistent one.
            var load = _allocator.Load();
            yield return WaitUntil(() => load.IsCompleted, 10f, "game scene load");
            Assert.IsFalse(load.IsFaulted, load.Exception?.ToString());
            Assert.AreSame(manager, NetworkManager.main);

            yield return StartHost(manager);
            yield return LeaveAndSettle();

            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(), $"cleanup={cleanup}");
            Assert.AreSame(_rules, manager.networkRules, "the manager did not get its own rules back");
        }

        private IEnumerator LoadGame(System.Action<NetworkManager> onLoaded)
        {
            var load = _allocator.Load();
            yield return WaitUntil(() => load.IsCompleted, 10f, "game scene load");
            Assert.IsFalse(load.IsFaulted, load.Exception?.ToString());

            var manager = NetworkManager.main;
            Assert.IsTrue(manager, "GameScene has no NetworkManager");
            onLoaded(manager);
        }

        private static IEnumerator StartHost(NetworkManager manager)
        {
            manager.StartHost();
            yield return WaitUntil(() => manager.isServer && manager.isClient && manager.localPlayer != default, 10f, "host start");
            AssertGameSceneNetworked(manager);
        }

        /// <summary>The game scene's own network objects (a PredictionManager, say) only spawn in a scene the manager networks.</summary>
        private static void AssertGameSceneNetworked(NetworkManager manager)
        {
            Assert.IsTrue(manager.TryGetSceneID(SceneManager.GetSceneByName(GameScene), out _),
                "the game scene is not networked: its scene objects never spawn");
        }

        private static IEnumerator LeaveAndSettle()
        {
            Assert.IsTrue(GameSession.instance, "no GameSession in the game scene");
            LogAssert.ignoreFailingMessages = true;
            GameSession.instance.LeaveToMenu();

            // Let the menu load and any network scene cleanup run to completion.
            yield return WaitUntil(() => IsLoaded(MenuScene), 10f, "menu scene load");
            yield return new WaitForSecondsRealtime(2f);
        }

        private NetworkManager SpawnServerManager(NetworkManager template)
        {
            // NetworkManager keeps one main instance and destroys newcomers; clear it while the copy wakes up.
            var mainProperty = typeof(NetworkManager).GetProperty(nameof(NetworkManager.main), BindingFlags.Static | BindingFlags.Public);
            Assert.IsNotNull(mainProperty, "NetworkManager.main not found");
            mainProperty.SetValue(null, null);

            var copy = Object.Instantiate(template.gameObject);
            copy.name = "Test Server";
            NetworkManager.SetMainInstance(template);
            Object.DontDestroyOnLoad(copy);

            var server = copy.GetComponent<NetworkManager>();
            _extraManagers.Add(server);
            return server;
        }

        private static NetworkRules CreateRules(NetworkRules template, SceneCleanupMode cleanup)
        {
            var rules = Object.Instantiate(template);
            var sceneRulesField = typeof(NetworkRules).GetField("_defaultSceneRules", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(sceneRulesField, "NetworkRules._defaultSceneRules not found");
            var sceneRules = (NetworkSceneRules)sceneRulesField.GetValue(rules);
            sceneRules.sceneCleanupModeOnDisconnect = cleanup;
            sceneRulesField.SetValue(rules, sceneRules);
            return rules;
        }

        private void Configure(NetworkManager manager, SceneCleanupMode cleanup, bool dontDestroyOnLoad)
        {
            _rules = CreateRules(manager.networkRules, cleanup);

            var rulesField = typeof(NetworkManager).GetField("_networkRules", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(rulesField, "NetworkManager._networkRules not found");
            rulesField.SetValue(manager, _rules);

            if (manager.transport is UDPTransport udp)
            {
                udp.address = IPAddress.Loopback.ToString();
                udp.serverPort = GetUnusedLoopbackPort();
                var transportSettings = new SerializedObject(udp);
                var nativeSockets = transportSettings.FindProperty("_useNativeSockets");
                if (nativeSockets != null)
                {
                    nativeSockets.boolValue = false;
                    transportSettings.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // The game scene's session started on the scene's own rules; start it again on these, as if the
            // manager had been set up before the game scene's session began.
            var gameScene = SceneManager.GetSceneByName(GameScene);
            if (gameScene.isLoaded && GameSession.TryGet(gameScene, out var session))
            {
                Object.DestroyImmediate(session.gameObject);
                GameSession.EnsureInScene(gameScene);
            }

            if (dontDestroyOnLoad)
                Object.DontDestroyOnLoad(manager.gameObject);
        }

        private static ushort GetUnusedLoopbackPort()
        {
            using var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            reservation.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)reservation.LocalEndPoint).Port;
        }

        private static bool IsLoaded(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.name == sceneName)
                    return true;
            }
            return false;
        }

        private static List<string> LoadedSceneNames()
        {
            var names = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    names.Add(scene.name);
            }
            return names;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > timeout)
                    Assert.Fail($"Timed out waiting for {what}. Loaded: {string.Join(", ", LoadedSceneNames())}");
                yield return null;
            }
        }
    }
}
