using System;
using System.Threading.Tasks;
using NUnit.Framework;
using PurrNet.Lobby.PurrNet;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PurrNet.Lobby.Tests
{
    public class LobbyGameStartTests
    {
        class Member : LobbyPlayerBase
        {
            public Member() : base("owner", "owner", true) { }
            public override IMetadata userData => null;
        }

        class PlainLobby : LobbyBase<Member>
        {
            public PlainLobby() { var owner = new Member(); AddPlayer(owner, true); SetOwner(owner); }
            public override string id => "abc";
            public override int maxPlayers => 4;
            public override IMetadata lobbyData => null;
            public override bool isLobbyJoinable => true;
            public override ILobbyChat chat => null;
            public override void KickPlayer(IPlayer player) { }
            public override void SetIsLobbyJoinable(bool isJoinable) { }
            public override void LeaveLobby() { }
        }

        class StartingLobby : PlainLobby, IGameStartingLobby
        {
            public GameStartResponse answer;
            public Task<GameStartResponse> StartGame() => Task.FromResult(answer);
        }

        static async Task<GameStartResponse> Allocate(Type allocatorType, ILobby lobby)
        {
            var allocator = (GameAllocatorProvider)ScriptableObject.CreateInstance(allocatorType);
            try { return await allocator.AllocateGame(lobby); }
            finally { Object.DestroyImmediate(allocator); }
        }

        [TestCase(typeof(PurrTransportGameAllocator))]
        [TestCase(typeof(PurrServicesMatchGameAllocator))]
        public async Task ALobbyThatStartsItsGameSaysWhereToJoin(Type allocator)
        {
            var lobby = new StartingLobby { answer = GameStartResponse.Success(new ConnectionInfo { serverAddress = "game-1", hostId = "owner" }) };
            var response = await Allocate(allocator, lobby);
            Assert.IsTrue(response.success);
            Assert.AreEqual("game-1", response.connection.serverAddress);

            lobby.answer = GameStartResponse.Failure("Only the host can start the game");
            response = await Allocate(allocator, lobby);
            Assert.IsFalse(response.success);
            Assert.AreEqual("Only the host can start the game", response.error);
        }

        [TestCase(typeof(PurrTransportGameAllocator))]
        [TestCase(typeof(PurrServicesMatchGameAllocator))]
        public async Task AnyOtherLobbyKeepsItsOwnRoom(Type allocator)
        {
            var response = await Allocate(allocator, new PlainLobby());
            Assert.AreEqual("PURRLOBBY_GAME_abc", response.connection.serverAddress);
            Assert.AreEqual("owner", response.connection.hostId);
        }

#if PURR_SERVICES_GAMES
        [Test]
        public void TheServicesAnswerBecomesTheConnection()
        {
            var response = PurrNetLobby.ToGameStart(new Services.StartGameResult
            {
                success = true,
                game = new Services.LobbyGame
                {
                    state = "running", hostPlayerId = "p1",
                    join = new Services.LobbyGameJoin { kind = "relay", address = "game-1" }
                }
            });
            Assert.IsTrue(response.success);
            Assert.AreEqual("game-1", response.connection.serverAddress);
            Assert.AreEqual("p1", response.connection.hostId);
        }

        [Test]
        public void AGameNobodyCanJoinIsAFailureThatSaysWhy()
        {
            Assert.AreEqual("Only the host can start the game",
                PurrNetLobby.ToGameStart(new Services.StartGameResult { error = "Only the host can start the game" }).error);

            var starting = PurrNetLobby.ToGameStart(new Services.StartGameResult { success = true, game = new Services.LobbyGame { state = "starting" } });
            Assert.IsFalse(starting.success);
            StringAssert.Contains("starting", starting.error);

            var server = PurrNetLobby.ToGameStart(new Services.StartGameResult
            {
                success = true,
                game = new Services.LobbyGame { state = "running", join = new Services.LobbyGameJoin { kind = "server", address = "192.0.2.1", port = 7777 } }
            });
            Assert.IsFalse(server.success, "a relay client cannot join a server's address");
            StringAssert.Contains("server", server.error);
        }
#endif
    }
}
