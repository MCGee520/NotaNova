using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NotaNova
{
    // White when idle, dark when hovered; the speaker shows a cross while muted
    class SpeakerButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RawImage picture;
        bool over;

        public void OnPointerEnter(PointerEventData e) { over = true; Refresh(); }
        public void OnPointerExit(PointerEventData e) { over = false; Refresh(); }
        void OnDisable() { over = false; if (picture != null) Refresh(); }

        public void Flip()
        {
            PlayerPrefs.SetInt("mute", Prefs.Muted ? 0 : 1);
            PlayerPrefs.Save();
            Refresh();
        }

        public void Refresh()
        {
            string name = (Prefs.Muted ? "mute" : "sound") + (over ? "Hover" : "");
            picture.texture = Resources.Load<Texture2D>("NotaNova/ui/" + name);
        }
    }
}
