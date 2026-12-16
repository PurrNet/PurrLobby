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
    }
}
