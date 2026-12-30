using PurrNet.Transports;

namespace PurrNet.Lobby
{
    public interface IProvideConnectionToPlayerID
    {
        public bool TryGetConnection(string playerID, out Connection conn);

        public bool TryGetPlayerID(Connection conn, out string playerID);

        /// <summary>The player's matchmaking team. False for an authenticator that has no teams.</summary>
        public bool TryGetTeam(string playerID, out int team)
        {
            team = 0;
            return false;
        }
    }
}