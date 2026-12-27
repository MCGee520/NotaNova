// Frame sequences captured from the original page
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NotaNova
{
    static class Frames
    {
        public static Texture2D[] Load(string name, int count)
        {
            var frames = new Texture2D[count];
            for (int i = 0; i < count; i++) frames[i] = Resources.Load<Texture2D>($"NotaNova/anim/{name}{i:000}");
            return frames;
        }
    }

    class LoopAnim : MonoBehaviour
    {
        public RawImage picture;
        public Texture2D[] frames;
        public float fps = 12.5f;
        void Update() => picture.texture = frames[(int)(Time.unscaledTime * fps) % frames.Length];
    }

    // Plays forward while hovered and backwards after the pointer leaves
    class HoverAnim : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public RawImage picture;
        public Texture2D[] frames;
        public float fps = 22;
        float position;
        bool over;
        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = false;
        void OnDisable() { over = false; position = 0; }
        void Update()
        {
            position = Mathf.Clamp(position + (over ? 1 : -1) * fps * Time.unscaledDeltaTime, 0, frames.Length - 1);
            picture.texture = frames[(int)position];
        }
    }
}
