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
    /// A host that leaves the game through <see cref="GameSession.LeaveToMenu"/> must end up with only the
    /// menu scene loaded, whatever the NetworkRules scene cleanup does at the same time.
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

        private GameOrchestrator _orchestrator;
        private SceneOnlyAllocator _allocator;
        private NetworkRules _rules;
        private GameOrchestrator _previousOrchestrator;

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
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!Application.isPlaying)
                yield break;

            var manager = NetworkManager.main;
            if (manager)
            {
                if (manager.isServer) manager.StopServer();
                if (manager.isClient) manager.StopClient();
                yield return null;
                Object.Destroy(manager.gameObject);
            }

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
            var load = _allocator.Load();
            yield return WaitUntil(() => load.IsCompleted, 10f, "game scene load");
            Assert.IsFalse(load.IsFaulted, load.Exception?.ToString());

            var manager = NetworkManager.main;
            Assert.IsTrue(manager, "GameScene has no NetworkManager");
            Configure(manager, cleanup, dontDestroyOnLoad);

            manager.StartHost();
            yield return WaitUntil(() => manager.isServer && manager.isClient && manager.localPlayer != default, 10f, "host start");

            Assert.IsTrue(GameSession.instance, "no GameSession in the game scene");
            GameSession.instance.LeaveToMenu();

            // Let the menu load and any network scene cleanup run to completion.
            yield return WaitUntil(() => IsLoaded(MenuScene), 10f, "menu scene load");
            yield return new WaitForSecondsRealtime(2f);

            CollectionAssert.AreEquivalent(new[] { MenuScene }, LoadedSceneNames(),
                $"cleanup={cleanup}, dontDestroyOnLoad={dontDestroyOnLoad}");
        }

        private void Configure(NetworkManager manager, SceneCleanupMode cleanup, bool dontDestroyOnLoad)
        {
            _rules = Object.Instantiate(manager.networkRules);
            var sceneRulesField = typeof(NetworkRules).GetField("_defaultSceneRules", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(sceneRulesField, "NetworkRules._defaultSceneRules not found");
            var sceneRules = (NetworkSceneRules)sceneRulesField.GetValue(_rules);
            sceneRules.sceneCleanupModeOnDisconnect = cleanup;
            sceneRulesField.SetValue(_rules, sceneRules);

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
            var scene = SceneManager.GetSceneByName(sceneName);
            return scene.IsValid() && scene.isLoaded;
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
