using UnityEngine;

namespace PurrNet.Lobby.UI
{
    public interface IColored
    {
        public string[] keys { get; }

        public Color GetColor(int keyIndex);

        public void SetColor(int keyIndex, Color color);
    }
}
