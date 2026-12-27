// The full-screen CLEAR / FULL COMBO / ALL PERFECT card shown before the results
using UnityEngine;
using UnityEngine.UI;

namespace NotaNova
{
    class Splash : MonoBehaviour
    {
        float life = 3.7f, fadeIn = .8f;
        RectTransform swoosh;
        RectTransform[] letters, sparks;
        CanvasGroup group;
        float born;

        public static Splash Show(Transform canvas, string word, string title, Font font)
        {
            var go = new GameObject("splash", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(canvas, false);
            var full = (RectTransform)go.transform;
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.sizeDelta = Vector2.zero;
            // mint for FULL COMBO, peach with gold letters for ALL PERFECT
            go.GetComponent<Image>().color = word == "FULL COMBO" ? new Color32(220, 246, 238, 255)
                : word == "ALL PERFECT" ? new Color32(251, 227, 222, 255) : new Color32(253, 232, 236, 255);
            var s = go.AddComponent<Splash>();
            s.Build(word, title, font);
            return s;
        }

        static Text Write(Transform parent, string value, Vector2 pos, int size, Color color, Font font)
        {
            var t = new GameObject("t", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.rectTransform.anchoredPosition = pos; t.rectTransform.sizeDelta = new Vector2(1400, size * 1.6f);
            t.font = font; t.fontSize = size; t.text = value; t.color = color;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            return t;
        }

        // after an auto demo the original shows a quiet title card instead of the fanfare
        void Demo(string title, Font font)
        {
            GetComponent<Image>().color = new Color32(251, 248, 246, 255);
            letters = sparks = new RectTransform[0];
            life = 1.3f; fadeIn = .2f;
            var logo = new GameObject("logo", typeof(RawImage)).GetComponent<RawImage>();
            logo.transform.SetParent(transform, false);
            logo.texture = Resources.Load<Texture2D>("NotaNova/ui/logo"); logo.raycastTarget = false;
            logo.rectTransform.anchoredPosition = new Vector2(0, 20); logo.rectTransform.sizeDelta = new Vector2(419, 125);
            Write(transform, title, new Vector2(0, -68), 24, new Color32(110, 106, 116, 255), font);
        }

        void Build(string word, string title, Font font)
        {
            group = GetComponent<CanvasGroup>(); born = Time.unscaledTime;
            if (word == "DEMO") { Demo(title, font); return; }
            sparks = new RectTransform[26];
            var colors = new Color32[] { new Color32(255, 160, 185, 255), new Color32(160, 222, 205, 255), new Color32(255, 205, 170, 255) };
            for (int i = 0; i < sparks.Length; i++)
            {
                // fixed scatter that keeps the middle clear
                float a = i * 2.39996f, r = 380 + i * 97 % 390;
                var t = Write(transform, i % 4 == 0 ? "○" : "✦", new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .55f), 18 + i * 7 % 18, colors[i % 3], font);
                sparks[i] = t.rectTransform;
            }
            var prefix = word == "FULL COMBO" ? "NotaNova/ui/wfc" : word == "ALL PERFECT" ? "NotaNova/ui/wap" : "NotaNova/ui/w";
            var caption = word == "FULL COMBO" ? new Color32(80, 119, 121, 255) : new Color32(138, 98, 122, 255);
            var row = new GameObject("word", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(transform, false); row.anchoredPosition = new Vector2(0, 38); row.localEulerAngles = new Vector3(0, 0, 4);
            float step = word.Length > 7 ? 104 : 123;
            letters = new RectTransform[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                if (word[i] == ' ') continue;
                var img = new GameObject("l", typeof(RawImage)).GetComponent<RawImage>();
                img.texture = Resources.Load<Texture2D>(prefix + word[i]); img.raycastTarget = false;
                letters[i] = img.rectTransform; letters[i].SetParent(row, false);
                letters[i].anchoredPosition = new Vector2((i - (word.Length - 1) / 2f) * step, 0);
                letters[i].sizeDelta = new Vector2(156, 191) * (step / 123);
                letters[i].localScale = Vector3.zero;
            }
            if (word == "ALL PERFECT")
            {
                var ring = new GameObject("swoosh", typeof(RawImage)).GetComponent<RawImage>();
                ring.transform.SetParent(transform, false);
                ring.texture = HitFx.Art("ring"); ring.raycastTarget = false;
                swoosh = ring.rectTransform; swoosh.anchoredPosition = new Vector2(0, 30);
                swoosh.localEulerAngles = new Vector3(0, 0, 14);
                ring.color = Color.clear;
            }
            Write(transform, "✦   " + title + "   ✦", new Vector2(0, -199), 28, caption, font).fontStyle = FontStyle.Bold;
        }

        void Update()
        {
            float t = Time.unscaledTime - born;
            for (int i = 0; i < letters.Length; i++)
                if (letters[i] != null) letters[i].localScale = Vector3.one * Mathf.Max(0, Curve.Back((t - fadeIn - i * .07f) / .4f));
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i].anchoredPosition += Vector2.up * Time.unscaledDeltaTime * (8 + i % 5 * 4);
                sparks[i].localScale = Vector3.one * (.8f + .25f * Mathf.Sin(t * 5 + i));
            }
            group.alpha = Mathf.Clamp01(Mathf.Min(t / fadeIn, (life - t) / .35f));
            if (swoosh != null)
            {
                // a gold streak sweeps around the lettering once
                float u = Mathf.Clamp01((t - 1.2f) / 1.2f);
                swoosh.sizeDelta = new Vector2(Mathf.Lerp(500, 1000, Curve.Out(u)), Mathf.Lerp(90, 230, u));
                swoosh.GetComponent<RawImage>().color = new Color(1, .76f, .2f, Mathf.Sin(u * Mathf.PI));
            }
            // a click skips the card
            if (t >= life || t > .5f && UnityEngine.InputSystem.Pointer.current?.press.wasPressedThisFrame == true) Destroy(gameObject);
        }
    }
}
