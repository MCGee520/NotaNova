using UnityEngine;
using UnityEngine.EventSystems;

namespace NotaNova
{
    static class Curve
    {
        public static float Out(float x) => 1 - Mathf.Pow(1 - Mathf.Clamp01(x), 3);
        public static float Back(float x) { x = Mathf.Clamp01(x) - 1; return 1 + 2.7f * x * x * x + 1.7f * x * x; }
        // Scaling needs a centre pivot: move the pivot without moving the element
        public static void Center(RectTransform r)
        {
            var delta = Vector2.one * .5f - r.pivot;
            r.pivot = Vector2.one * .5f;
            r.anchoredPosition += Vector2.Scale(delta, r.sizeDelta);
        }
    }

    // Fade and rise every time the object is shown
    class Appear : MonoBehaviour
    {
        public float delay, rise = 24;
        CanvasGroup group; RectTransform rect; Vector2 home; float born;
        void Awake()
        {
            rect = (RectTransform)transform; home = rect.anchoredPosition;
            group = gameObject.AddComponent<CanvasGroup>();
        }
        void OnEnable() { born = Time.unscaledTime; group.alpha = 0; }
        void Update()
        {
            float x = (Time.unscaledTime - born - delay) / .45f;
            group.alpha = Curve.Out(x);
            rect.anchoredPosition = home + Vector2.down * rise * (1 - Curve.Back(x));
        }
    }

    class Drift : MonoBehaviour
    {
        RectTransform rect; Vector2 home;
        void Start() { rect = (RectTransform)transform; Curve.Center(rect); home = rect.anchoredPosition; }
        void Update()
        {
            float t = Time.unscaledTime;
            rect.anchoredPosition = home + new Vector2(Mathf.Sin(t * .7f) * 5, Mathf.Sin(t * 1.3f) * 9);
            rect.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * .9f) * 1.2f);
        }
    }

    // Springy hover and press feedback, applied to the picture under a hit area
    class Spring : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform target;
        bool over, down; float scale = 1, speed;
        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = down = false;
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        void OnDisable() { over = down = false; scale = 1; speed = 0; if (target) target.localScale = Vector3.one; }
        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .033f);
            speed += ((down ? .92f : over ? 1.07f : 1) - scale) * 420 * dt;
            speed *= Mathf.Exp(-18 * dt);
            scale += speed * dt;
            if (target) target.localScale = Vector3.one * scale;
        }
    }
}
