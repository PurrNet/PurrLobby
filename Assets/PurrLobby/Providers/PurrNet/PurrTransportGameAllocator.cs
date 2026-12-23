using System.Threading.Tasks;
using PurrNet.Transports;
using UnityEngine;

namespace PurrNet.Lobby.PurrNet
{
    [CreateAssetMenu(menuName = "PurrLobby/PurrNet/Game Allocator", fileName = "PurrTransport Game Allocator", order = -200)]
    public class PurrTransportGameAllocator : GameAllocatorProvider
    {
        [SerializeField, PurrScene] private string _gameScene;
        [SerializeField] private bool _useP2P = true;

        public override Task<GameStartResponse> AllocateGame(ILobby lobby)
        {
            if (lobby is IGameStartingLobby starting)
                return starting.StartGame();

            return Task.FromResult(GameStartResponse.Success(new ConnectionInfo
            {
                serverAddress = "PURRLOBBY_GAME_" + lobby.id,
                hostId = lobby.owner?.id,
            }));
        }

        public override Task LoadGame(ILobby lobby)
        {
            return LoadGameScene(_gameScene);
        }

#if PURR_SERVICES
        public override string servicesUrl => global::PurrNet.Services.PurrServicesSettings.serverUrl;
        public override string gameBuild => global::PurrNet.Services.PurrServicesSettings.lobbyCompatibility;
#endif

#if PURR_SERVICES_MATCHMAKING
        public override void ConfigureServerTransport(NetworkManager manager, ConnectionInfo connection)
        {
            base.ConfigureServerTransport(manager, connection);
            PurrServicesMatchAuthenticator.Guard(manager, connection);
        }
#endif

        protected override bool ConfigureTransport(NetworkManager manager, ConnectionInfo connection, bool asHost)
        {
            var transport = manager.transport as PurrTransport ?? GetOrAddComponent<PurrTransport>(manager.gameObject);
            manager.transport = transport;
            transport.roomName = connection.serverAddress;
            transport.useNat = _useP2P;
#if PURR_SERVICES_MATCHMAKING
            PurrServicesMatchAuthenticator.Remove(manager);
#endif
            return true;
        }
    }
}
