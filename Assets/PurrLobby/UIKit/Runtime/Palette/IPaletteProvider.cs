using System;

namespace PurrNet.Lobby.UI
{
    public interface IPaletteProvider
    {
        public ColorPalette palette { get; }

        public event Action onColorChange;
    }
}
