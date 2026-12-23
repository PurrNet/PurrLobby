using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PurrNet.Lobby.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PurrNet.Lobby.Tests
{
    /// <summary>
    /// A lobby whose game the service started by itself: its owner goes in without anyone pressing ready. A view stack
    /// opens nothing outside Play Mode, so every launch here fails right after it began, like a game that cannot be
    /// entered; what the owner told the lobby shows that it began.
    /// </summary>
    public class LobbyViewStartedGameTests
    {
        class ServiceLobby : TestLobby, IGameStartingLobby
        {
            public string liveGameId { get; set; }
            public Task<GameStartResponse> StartGame() => Task.FromResult(GameStartResponse.Failure("not asked in these tests"));
        }

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        GameObject _root;
        LobbyView _view;
        ServiceLobby _lobby;
        GameOrchestrator _orchestrator;

        [SetUp]
        public void SetUp()
        {
            _root =new GameObject("stack");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PurrLobby/Prefabs/Views/LobbyView.prefab");
            _view = Object.Instantiate(prefab, _root.transform).GetComponent<LobbyView>();
            _view.Initialize(_root.AddComponent<ViewStack>());
            _orchestrator = ScriptableObject.CreateInstance<GameOrchestrator>();
            _lobby = new ServiceLobby();
            Set("_orchestrator", _orchestrator);
            Set("_lobby", _lobby);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_orchestrator);
        }

        void Set(string field, object value) => typeof(LobbyView).GetField(field, Private)!.SetValue(_view, value);
        void Frame() => typeof(LobbyView).GetMethod("Update", Private)!.Invoke(_view, null);
        int launches => ((TestMetadata)_lobby.lobbyData).pushedChanges.Count(change => change.value == "LOADING ...");

        void Join(bool asOwner)
        {
            LogAssert.ignoreFailingMessages = true; // the launches that fail here log it
            var me = new TestPlayer("me", isOwner: asOwner);
            _lobby.AddPlayerPublic(me, true);
            if (asOwner)
                _lobby.SetOwnerPublic(me);
        }

        [Test]
        public void TheOwnerGoesIntoAGameThatIsAlreadyOn()
        {
            Join(asOwner: true);
            Frame();
            Assert.AreEqual(0, launches, "nobody is ready and no game is on");

            _lobby.liveGameId = "g1";
            Frame();
            Assert.AreEqual(1, launches, "without anyone pressing ready");
        }

        [Test]
        public void AGameThatCouldNotBeEnteredIsNotTriedAgainByItself()
        {
            Join(asOwner: true);
            _lobby.liveGameId = "g1";
            Frame();
            Frame();
            Frame();
            Assert.AreEqual(1, launches, "the players can ready up instead");
            Assert.IsTrue(_lobby.lobbyData.TryGetData(LobbyView.LOBBY_STATUS_DETAILS_STRING,out var details));
            Assert.AreEqual("READY UP!", details, "and the others are told so, not left at LOADING");

            _lobby.liveGameId = "g2";
            Frame();
            Assert.AreEqual(2, launches, "another game is another chance");
        }

        [Test]
        public void AMemberWaitsForTheAddress()
        {
            Join(asOwner: false);
            _lobby.liveGameId = "g1";
            Frame();
            Assert.AreEqual(0, launches, "the owner puts the address in the lobby's data");
        }
    }
}
