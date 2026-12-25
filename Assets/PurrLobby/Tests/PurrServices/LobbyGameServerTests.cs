#if PURR_SERVICES_GAMES
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurrNet.Lobby.PurrNet;
using PurrNet.Services;
using PurrNet.Transports;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PurrNet.Lobby.Tests
{
    /// <summary>A lobby's game on a dedicated server: waiting for it, and joining it.</summary>
    public class LobbyGameServerTests
    {
        static readonly LobbyGame Starting = new() { id = "g1", gameHost = "custom", state = "starting" };

        static LobbyGame Running(string id = "g1") => new()
        {
            id = id, gameHost = "custom", state = "running",
            join = new LobbyGameJoin { kind = "server", address = "192.0.2.1", port = 7777 }
        };

        [Test]
        public void AServersAddressIsJoinedAsADedicatedServer()
        {
            var response = PurrNetLobby.ToGameStart(new StartGameResult { success = true, game = Running() });
            Assert.IsTrue(response.success, response.error);
            Assert.AreEqual("192.0.2.1", response.connection.serverAddress);
            Assert.AreEqual(7777, response.connection.serverPort);
            Assert.IsTrue(response.connection.isDedicatedServer);
            Assert.IsTrue(string.IsNullOrEmpty(response.connection.hostId), "no player hosts it, so nobody leaving ends it");
        }

        [Test]
        public void OnlyAGameThatIsStartingOrRunningIsLive()
        {
            Assert.AreEqual("g1", PurrNetLobby.LiveGameId(Starting));
            Assert.AreEqual("g1", PurrNetLobby.LiveGameId(Running()));
            Assert.IsNull(PurrNetLobby.LiveGameId(new LobbyGame { id = "g1", state = "stopped" }));
            Assert.IsNull(PurrNetLobby.LiveGameId(new LobbyGame { id = "g1", state = "failed" }));
            Assert.IsNull(PurrNetLobby.LiveGameId(null), "no game was started in this lobby");
        }

        [Test]
        public void TheAddressReachesTheOtherPlayersThroughTheLobby()
        {
            var sent = PurrNetLobby.ToGameStart(new StartGameResult { success = true, game = Running() }).connection;
            Assert.IsTrue(GameStartKeys.TryReadConnectionInfo(JsonUtility.ToJson(sent), out var read));
            Assert.IsTrue(read.isDedicatedServer);
            Assert.AreEqual(7777, read.serverPort);
        }

        [Test]
        public async Task AStartingServerIsWaitedFor()
        {
            var wait = new PurrNetLobby.GameWait("g1");
            wait.See(null);
            wait.See(Starting);
            wait.See(Running("an older game"));
            Assert.IsFalse(wait.game.IsCompleted);
            wait.See(Running());
            Assert.AreEqual("running", (await wait.game).state);
        }

        [Test]
        public async Task AServerThatNeverCameUpIsAFailureThatSaysSo()
        {
            var wait = new PurrNetLobby.GameWait("g1");
            wait.See(new LobbyGame { id = "g1", state = "failed", reason = "start_timeout" });
            var response = PurrNetLobby.ToGameStart(new StartGameResult { success = true, game = await wait.game });
            Assert.IsFalse(response.success);
            StringAssert.Contains("did not come up in time", response.error);
        }

        /// <summary>Makes this process the server, as its environment variables would.</summary>
        static void RunAs(DedicatedGameServer server, string reportUrl)
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = typeof(DedicatedGameServer);
            type.GetProperty("current", any)!.SetValue(null, server);
            if (!server) return;
            var settings = System.Activator.CreateInstance(type.GetNestedType("Settings", any)!);
            settings.GetType().GetField("reportUrl", any)!.SetValue(settings, reportUrl);
            type.GetField("_settings", any)!.SetValue(server, settings);
        }

        static bool Pass(LobbyGame game, string address, int port, out string pass) =>
            PurrNetLobby.TryGetServerPass(game, new ConnectionInfo { serverAddress = address, serverPort = port, isDedicatedServer = true }, "seat-secret", out pass);

        [Test]
        public void APlayersPassIsMadeFromTheirSeatForThisGameOnly()
        {
            Assert.IsTrue(Pass(Running(), "192.0.2.1", 7777, out var pass));
            // HMAC-SHA256("seat-secret", "g1"), as PurrNet computes it.
            Assert.AreEqual("bcf68631fb973a30a4c4244a283c6ced1c068b72facfcf4b83677dabf006b94d", pass);
            Assert.IsTrue(Pass(Running("g2"), "192.0.2.1", 7777, out var other));
            Assert.AreNotEqual(pass, other);
        }

        [Test]
        public void APassGoesOnlyToTheServerPurrNetNamed()
        {
            // The address in the lobby's data is the host player's word.
            Assert.IsFalse(Pass(Running(), "198.51.100.66", 7777, out _));
            Assert.IsFalse(Pass(Running(), "192.0.2.1", 7778, out _));
            Assert.IsFalse(Pass(Starting, "192.0.2.1", 7777, out _));
            Assert.IsFalse(Pass(null, "192.0.2.1", 7777, out _));
        }

        [TestCase(typeof(PurrTransportGameAllocator))]
        [TestCase(typeof(PurrServicesMatchGameAllocator))]
        public void EveryAllocatorsServerChecksWhoJoins(System.Type type)
        {
            var gameObject = new GameObject("manager");
            gameObject.SetActive(false);
            var manager = gameObject.AddComponent<NetworkManager>();
            var server = gameObject.AddComponent<DedicatedGameServer>();
            var allocator = (GameAllocatorProvider)ScriptableObject.CreateInstance(type);
            try
            {
                RunAs(server, "https://example.com/api/game-servers/92db3997-e783-43f4-b6db-d691a8fa51d7");
                allocator.ConfigureServerTransport(manager, new ConnectionInfo
                    { serverAddress = "127.0.0.1", serverPort = 7777, isDedicatedServer = true });
                Assert.IsInstanceOf<PurrServicesMatchAuthenticator>(manager.authenticator);
            }
            finally
            {
                RunAs(null, null);
                Object.DestroyImmediate(allocator);
                Object.DestroyImmediate(gameObject);
            }
        }

        [TestCase(typeof(PurrTransportGameAllocator))]
        [TestCase(typeof(PurrServicesMatchGameAllocator))]
        public void AServerThatWaitsForItsGameCanTryItsSetupBefore(System.Type type)
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var host = typeof(DedicatedGameServer).Assembly.GetType("PurrNet.Lobby.AlwaysOnHost")!;
            System.Func<string, string> variables = name => name switch { "PURR_HOST_KEY" => "gak_1", "PURR_SERVER_PORT" => "7777", _ => null };
            var placeholder = host.GetProperty("placeholder", any)!.GetValue(
                host.GetMethod("Read", any)!.Invoke(null, new object[] { variables, "https://purrnet.dev" }));

            var gameObject = new GameObject("manager");
            gameObject.SetActive(false);
            var manager = gameObject.AddComponent<NetworkManager>();
            var server = gameObject.AddComponent<DedicatedGameServer>();
            var allocator = (GameAllocatorProvider)ScriptableObject.CreateInstance(type);
            try
            {
                RunAs(server, null);
                typeof(DedicatedGameServer).GetField("_manager", any)!.SetValue(server, manager);
                typeof(DedicatedGameServer).GetMethod("TrySetup", any)!.Invoke(server, new[] { allocator, placeholder });
                Assert.IsInstanceOf<PurrServicesMatchAuthenticator>(manager.authenticator);
                Assert.IsNull(server.gameId, "it has no game yet");
            }
            finally
            {
                RunAs(null, null);
                Object.DestroyImmediate(allocator);
                Object.DestroyImmediate(gameObject);
            }
        }

        [TestCase(typeof(PurrTransportGameAllocator))]
        [TestCase(typeof(PurrServicesMatchGameAllocator))]
        public void EveryAllocatorPointsTheGameAtTheServer(System.Type type)
        {
            var gameObject = new GameObject("manager");
            gameObject.SetActive(false);
            var manager = gameObject.AddComponent<NetworkManager>();
            var allocator = (GameAllocatorProvider)ScriptableObject.CreateInstance(type);
            try
            {
                allocator.ConfigureServerTransport(manager, new ConnectionInfo
                    { serverAddress = "192.0.2.1", serverPort = 7777, isDedicatedServer = true });
                var udp = manager.transport as UDPTransport;
                Assert.IsNotNull(udp);
                Assert.AreEqual("192.0.2.1", udp.address);
                Assert.AreEqual(7777, udp.serverPort);
            }
            finally
            {
                Object.DestroyImmediate(allocator);
                Object.DestroyImmediate(gameObject);
            }
        }
    }
}
#endif
