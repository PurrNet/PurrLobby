using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PurrNet.Lobby.Tests
{
    /// <summary>What a server that is always on reads, says and hears while it waits for a game.</summary>
    public class AlwaysOnHostTests
    {
        static AlwaysOnHost Read(params string[] pairs)
        {
            var values = new Dictionary<string, string>();
            for (int i = 0; i < pairs.Length; i += 2) values[pairs[i]] = pairs[i + 1];
            return AlwaysOnHost.Read(name => values.TryGetValue(name, out var value) ? value : null, "https://purrnet.dev/");
        }

        [Test]
        public void WithoutItsKeyABuildIsNoAlwaysOnServer() => Assert.IsNull(Read("PURR_SERVER_PORT", "7777"));

        [Test]
        public void ItsKeyAndPortAreEnough()
        {
            var host = Read("PURR_HOST_KEY", " gak_1 ", "PURR_SERVER_PORT", "7777");
            Assert.AreEqual("gak_1", host.key);
            Assert.AreEqual("wss://purrnet.dev/ws/always-on-servers", host.socketUrl);
            Assert.AreEqual(7777, host.listenPort);
            Assert.AreEqual("{\"type\":\"ready\",\"port\":7777,\"compatibility\":\"build-7\"}", host.Ready("build-7"),
                "PurrNet uses the address it connects from, and any region will do");
        }

        [Test]
        public void EverythingElseCanBeSaid()
        {
            var host = Read("PURR_HOST_KEY", "gak_1", "PURR_SERVER_PORT", "30123", "PURR_LISTEN_PORT", "7777",
                "PURR_SERVER_ADDRESS", "play.example.com", "PURR_SERVER_REGION", "eu-central", "PURR_SERVICES_URL", "http://127.0.0.1:5173");
            Assert.AreEqual("ws://127.0.0.1:5173/ws/always-on-servers", host.socketUrl);
            Assert.AreEqual(7777, host.listenPort);
            Assert.AreEqual("{\"type\":\"ready\",\"port\":30123,\"address\":\"play.example.com\",\"region\":\"eu-central\"}", host.Ready(null),
                "a game that names no build takes everyone");
        }

        [TestCase(null)]
        [TestCase("0")]
        [TestCase("game")]
        public void APortThatIsMissingOrNoneIsNamed(string port)
        {
            var error = Assert.Throws<System.InvalidOperationException>(() =>
                Read("PURR_HOST_KEY", "gak_1", port == null ? "OTHER" : "PURR_SERVER_PORT", port));
            StringAssert.Contains("PURR_SERVER_PORT", error.Message);
            StringAssert.Contains(port ?? "PURR_HOST_KEY", error.Message);
        }

        [Test]
        public void AGameBringsItsKeyAndIsPlayedAtTheAddressPurrNetWaitsAt()
        {
            var host = Read("PURR_HOST_KEY", "gak_1", "PURR_SERVER_PORT", "30123", "PURR_LISTEN_PORT", "7777");
            Assert.AreEqual(AlwaysOnHost.News.Waiting, host.Hear("{\"type\":\"waiting\",\"address\":\"203.0.113.9\",\"port\":30123}"));
            Assert.IsNull(host.game);
            Assert.AreEqual(AlwaysOnHost.News.Game, host.Hear("{\"type\":\"game\",\"gameId\":\"g1\",\"serverKey\":\"gsk_1\",\"reportUrl\":\"https://purrnet.dev/api/game-servers/g1?match=g1\",\"maxMinutes\":45}"));
            Assert.AreEqual("gsk_1", host.game.serverKey);
            Assert.AreEqual("g1", host.game.gameId);
            Assert.AreEqual("g1", host.game.matchId);
            Assert.AreEqual(7777, host.game.listenPort);
            Assert.AreEqual("{\"state\":\"running\",\"address\":\"203.0.113.9\",\"port\":30123}", host.game.RunningReport());
        }

        [Test]
        public void TheAddressPurrNetSawIsNotSaidAsItsOwn()
        {
            var host = Read("PURR_HOST_KEY", "gak_1", "PURR_SERVER_PORT", "7777");
            host.Hear("{\"type\":\"waiting\",\"address\":\"203.0.113.9\",\"port\":7777}");
            Assert.AreEqual("{\"type\":\"ready\",\"port\":7777}", host.Ready(null), "its address may be another one when it connects again");
        }

        [Test]
        public void WhatIsMissingInTheGameIsSaidBeforeAGameIsLostToIt()
        {
            var variables = new Dictionary<string, string>
            {
                ["PURR_HOST_KEY"] = "gak_1", ["PURR_SERVER_PORT"] = "47631", ["PURR_SERVICES_URL"] = "http://127.0.0.1:9"
            };
            var main = typeof(NetworkManager).GetProperty(nameof(NetworkManager.main));
            var before = NetworkManager.main;
            int frameRate = Application.targetFrameRate, vSync = QualitySettings.vSyncCount;
            var gameObject = new GameObject("manager");
            gameObject.SetActive(false);
            var allocator = ScriptableObject.CreateInstance<UncheckedAllocator>();
            try
            {
                foreach (var pair in variables) System.Environment.SetEnvironmentVariable(pair.Key, pair.Value);
                main!.SetValue(null, gameObject.AddComponent<NetworkManager>());
                LogAssert.Expect(LogType.Exception, new Regex("does not check who joins"));
                typeof(DedicatedGameServer).GetMethod("Run", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(gameObject.AddComponent<DedicatedGameServer>(), new object[] { allocator });
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                foreach (var pair in variables) System.Environment.SetEnvironmentVariable(pair.Key, null);
                main!.SetValue(null, before);
                Application.targetFrameRate = frameRate;
                QualitySettings.vSyncCount = vSync;
                Object.DestroyImmediate(allocator);
                Object.DestroyImmediate(gameObject);
            }
        }

        /// <summary>One that lets everybody in.</summary>
        private sealed class UncheckedAllocator : GameAllocatorProvider
        {
            public override Task<GameStartResponse> AllocateGame(ILobby lobby) => throw new System.NotSupportedException();
            public override Task LoadGame(ILobby lobby) => Task.CompletedTask;
            protected override bool ConfigureTransport(NetworkManager manager, ConnectionInfo connection, bool asHost) => true;
        }

        [Test]
        public void OnlyItsOwnGameCanBeOver()
        {
            var host = Read("PURR_HOST_KEY", "gak_1", "PURR_SERVER_PORT", "7777");
            host.Hear("{\"type\":\"waiting\",\"address\":\"203.0.113.9\",\"port\":7777}");
            host.Hear("{\"type\":\"game\",\"gameId\":\"g1\",\"serverKey\":\"gsk_1\",\"reportUrl\":\"https://purrnet.dev/api/game-servers/g1\",\"maxMinutes\":45}");
            Assert.AreEqual(AlwaysOnHost.News.None, host.Hear("{\"type\":\"game_over\",\"gameId\":\"g0\"}"));
            Assert.AreEqual(AlwaysOnHost.News.GameOver, host.Hear("{\"type\":\"game_over\",\"gameId\":\"g1\"}"));
        }

        [Test]
        public void ARefusalSaysWhyAndAnythingElseIsNothing()
        {
            var host = Read("PURR_HOST_KEY", "gak_1", "PURR_SERVER_PORT", "7777");
            Assert.AreEqual(AlwaysOnHost.News.Refused, host.Hear("{\"type\":\"error\",\"code\":\"invalid_ready\",\"message\":\"address is needed\"}"));
            Assert.AreEqual("address is needed", host.refusal);
            Assert.AreEqual(AlwaysOnHost.News.Ping, host.Hear("{\"type\":\"ping\"}"));
            Assert.AreEqual(AlwaysOnHost.News.Welcome, host.Hear("{\"type\":\"authenticated\"}"));
            foreach (var other in new[] { "", "nonsense", "[]", "{\"type\":5}", "{\"type\":\"later\"}", "{\"type\":\"game\"}" })
                Assert.AreEqual(AlwaysOnHost.News.None, host.Hear(other), other);
        }
    }
}
