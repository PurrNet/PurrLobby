using System.Threading.Tasks;

namespace PurrNet.Lobby
{
    /// <summary>
    /// A lobby whose service starts its game and says where to join. Allocators ask it instead of making up
    /// an address themselves. Calling it again while a game is on answers that same game.
    /// </summary>
    public interface IGameStartingLobby
    {
        Task<GameStartResponse> StartGame();

        /// <summary>
        /// The lobby's game that is starting or running, or null. The service can start one with the lobby, before
        /// anyone is ready: the lobby screen then takes its owner straight into it.
        /// </summary>
        string liveGameId => null;
    }
}
