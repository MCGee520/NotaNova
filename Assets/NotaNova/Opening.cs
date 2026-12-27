// Launch animation: frames captured from the original page at 30 fps.
// They are stored as JPEG bytes and decoded one at a time, so memory stays small.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NotaNova
{
    class Opening : MonoBehaviour
    {
        const int Count = 84;
        const float Fps = 30, Fade = .25f;

        CanvasGroup group;
        RawImage picture;
        Texture2D frame;
        float clock;
        int shown = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("Opening").AddComponent<Opening>();

        void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>(); // keeps clicks off the page underneath
            group = gameObject.AddComponent<CanvasGroup>();

            var cover = new GameObject("cover", typeof(Image)).GetComponent<Image>();
            cover.transform.SetParent(transform, false);
            cover.color = new Color32(255, 251, 252, 255);
            cover.rectTransform.anchorMin = Vector2.zero; cover.rectTransform.anchorMax = Vector2.one;
            cover.rectTransform.sizeDelta = Vector2.zero;

            picture = new GameObject("frame", typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(transform, false);
            picture.raycastTarget = false;
            picture.rectTransform.sizeDelta = new Vector2(1440, 810);
            frame = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
            picture.texture = frame;
            Show(0);
        }

        void Show(int index)
        {
            if (index == shown) return;
            shown = index;
            var data = Resources.Load<TextAsset>("NotaNova/opening/" + index.ToString("000"));
            if (data != null) frame.LoadImage(data.bytes);
        }

        void Update()
        {
            // the first frames after loading can stall: never jump more than a little
            clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && clock > .3f)
                clock = Mathf.Max(clock, Count / Fps); // a click skips to the fade
            Show(Mathf.Min((int)(clock * Fps), Count - 1));
            float out01 = (clock - Count / Fps) / Fade;
            group.alpha = 1 - Mathf.Clamp01(out01);
            if (out01 >= 1) Destroy(gameObject);
        }

        void OnDestroy() => Destroy(frame);
    }
}
