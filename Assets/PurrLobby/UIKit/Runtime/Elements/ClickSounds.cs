using UnityEngine;
using UnityEngine.EventSystems;

namespace PurrNet.Lobby.UI
{
    public class ClickSounds : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private AudioSessionPreset _clickSound;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_clickSound)
                _clickSound.Play();
        }
    }
}
