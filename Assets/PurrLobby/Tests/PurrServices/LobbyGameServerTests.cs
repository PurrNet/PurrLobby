#if PURR_SERVICES_GAMES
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
