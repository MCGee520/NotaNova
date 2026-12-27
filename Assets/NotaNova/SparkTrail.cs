// Little stars that fall behind the pointer on the menus
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NotaNova
{
    class SparkTrail : MonoBehaviour
    {
        struct Spark { public Text text; public Vector2 velocity; public float born; }
        const float Life = .6f;
        readonly Spark[] sparks = new Spark[28];
        Vector2 last;
        int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("SparkTrail").AddComponent<SparkTrail>();

        void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Segoe UI", "Arial" }, 24);
            var colors = new Color32[] { new Color32(255, 111, 145, 255), new Color32(255, 205, 86, 255), new Color32(100, 222, 196, 255), new Color32(37, 37, 46, 255) };
            for (int i = 0; i < sparks.Length; i++)
            {
                var t = new GameObject("spark", typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(transform, false);
                t.font = font; t.text = i % 3 == 2 ? "•" : "✦"; t.fontSize = 12 + i * 5 % 10; t.color = colors[i % 4];
                t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
                t.rectTransform.sizeDelta = new Vector2(40, 40);
                t.enabled = false;
                sparks[i].text = t;
            }
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && !Player.Playing)
            {
                var at = mouse.position.ReadValue();
                if ((at - last).sqrMagnitude > 22 * 22)
                {
                    last = at;
                    sparks[next].born = Time.unscaledTime;
                    sparks[next].velocity = new Vector2(Random.Range(-35f, 35f), Random.Range(-70f, -15f));
                    sparks[next].text.transform.position = at + new Vector2(14, -20) + Random.insideUnitCircle * 8;
                    sparks[next].text.enabled = true;
                    next = (next + 1) % sparks.Length;
                }
            }
            foreach (var s in sparks)
            {
                if (!s.text.enabled) continue;
                float x = (Time.unscaledTime - s.born) / Life;
                if (x >= 1) { s.text.enabled = false; continue; }
                s.text.transform.position += (Vector3)s.velocity * Time.unscaledDeltaTime;
                s.text.transform.localScale = Vector3.one * (1 - x * .7f);
                var c = s.text.color; c.a = 1 - x * x; s.text.color = c;
            }
        }
    }
}
