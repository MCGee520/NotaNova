// Results page: layout measured from the original, hover bounce ported from its script
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NotaNova
{
    class Hop : MonoBehaviour
    {
        public float height = 14, delay, duration = .57f;
        public bool gentle; // the score only lifts
        float start = -1;
        // time, y, scale x, scale y, rotation (y and rotation in Unity's direction)
        static readonly float[,] Keys = { { 0, 0, 1, 1, 0 }, { .13f, -2, 1.08f, .88f, 3 }, { .38f, 1, .98f, 1.1f, -4 }, { .62f, -1, 1.07f, .91f, 2 }, { .79f, .3f, 1.02f, 1.02f, -1 }, { 1, 0, 1, 1, 0 } };
        public void Play() { if (start < 0) start = Time.unscaledTime + delay; }
        void OnDisable() { start = -1; }
        void Update()
        {
            if (start < 0) return;
            float x = Mathf.Clamp01((Time.unscaledTime - start) / duration);
            var rect = (RectTransform)transform;
            if (gentle) rect.anchoredPosition = new Vector2(0, 5 * Mathf.Sin(x * Mathf.PI));
            else
            {
                int i = 0; while (i < 4 && x > Keys[i + 1, 0]) i++;
                float u = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Keys[i, 0], Keys[i + 1, 0], x));
                float At(int k) => Mathf.Lerp(Keys[i, k], Keys[i + 1, k], u);
                // lift keys are fractions of the height, dips are pixels
                float Y(int row) => row == 2 || row == 4 ? Keys[row, 1] * height : Keys[row, 1];
                rect.anchoredPosition = new Vector2(0, Mathf.Lerp(Y(i), Y(i + 1), u));
                rect.localScale = new Vector3(At(2), At(3), 1);
                rect.localEulerAngles = new Vector3(0, 0, At(4));
            }
            if (x >= 1) start = -1;
        }
    }

    class HoverZone : MonoBehaviour, IPointerEnterHandler
    {
        public Action enter;
        public void OnPointerEnter(PointerEventData e) => enter?.Invoke();
    }

    class Results : MonoBehaviour
    {
        static readonly Color Ink = new Color32(37, 37, 46, 255), Navy = new Color32(41, 41, 66, 255), Mute = new Color32(96, 88, 104, 255);
        Font font; GameObject root; Text score; int target; float born;

        // Coordinates are the original page's 1440x810, top-left based
        RectTransform At(Transform parent, float x, float y, float w, float h)
        {
            var r = new GameObject("r", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchoredPosition = new Vector2(x - 720, 405 - y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        // A holder for the entrance animation with a child that can hop
        RectTransform Cell(float x, float y, float w, float h, float appear, out Hop hop)
        {
            var holder = At(root.transform, x, y, w, h);
            holder.gameObject.AddComponent<Appear>().delay = appear;
            var child = new GameObject("c", typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(holder, false); child.sizeDelta = new Vector2(w, h);
            hop = child.gameObject.AddComponent<Hop>();
            return child;
        }

        Text Write(Transform parent, string value, int size, Color color, Vector2 box)
        {
            var t = new GameObject("t", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false); t.rectTransform.sizeDelta = box;
            t.font = font; t.fontSize = size; t.text = value; t.color = color;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false; t.supportRichText = false;
            return t;
        }

        void Zone(float x, float y, float w, float h, Action enter)
        {
            var r = At(root.transform, x, y, w, h);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            r.gameObject.AddComponent<HoverZone>().enter = enter;
        }

        public void Show(Song song, Judge judge, bool auto)
        {
            if (root != null) Destroy(root);
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Microsoft YaHei UI", "PingFang SC", "Arial" }, 40);
            root = new GameObject("values", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            target = judge.score; born = Time.unscaledTime;

            int s = judge.score;
            var grade = s == 1000000 ? "SSS" : s >= 980000 ? "SS" : s >= 950000 ? "S" : s >= 900000 ? "A" : s >= 800000 ? "B" : "C";
            bool clear = judge.bad > 0 || judge.miss > 0 || judge.perfect + judge.good == 0;
            float lift = clear ? 14 : judge.good > 0 ? 18 : 22;
            var letters = new Hop[grade.Length];
            for (int i = 0; i < grade.Length; i++)
            {
                float x = 837 + (i - (grade.Length - 1) / 2f) * (grade.Length > 2 ? 62 : 79);
                var cell = Cell(x, 294, 118, 144, .3f + i * .12f, out letters[i]);
                var img = cell.gameObject.AddComponent<RawImage>();
                img.texture = Resources.Load<Texture2D>("NotaNova/ui/grade" + grade[i]); img.raycastTarget = false;
                letters[i].height = lift; letters[i].delay = i * .072f;
            }
            Zone(837, 294, 200, 120, () => { foreach (var l in letters) l.Play(); });

            var number = Cell(1152, 294, 360, 110, .27f, out var scoreHop);
            score = Write(number, "0000000", 84, Navy, new Vector2(400, 110));
            score.fontStyle = FontStyle.Bold; scoreHop.gentle = true;
            Zone(1152, 294, 345, 95, scoreHop.Play);

            string[] names = { "✦ PERFECT", "○ GOOD", "◆ BAD", "× MISS", "最大连击" };
            Color[] tones = { new Color32(255, 200, 40, 255), new Color32(52, 205, 172, 255), new Color32(165, 130, 244, 255), new Color32(250, 90, 132, 255), Ink };
            int[] values = { judge.perfect, judge.good, judge.bad, judge.miss, judge.combo };
            float[] centres = { 790, 923, 1031, 1145, 1268 };
            for (int i = 0; i < 5; i++)
            {
                var cell = Cell(centres[i], 462, 112, 84, 1 + i * .1f, out var unused);
                var label = Write(cell, names[i], 19, i < 4 ? tones[i] : Mute, new Vector2(150, 30));
                label.rectTransform.anchoredPosition = new Vector2(0, 29); label.fontStyle = FontStyle.Bold;
                var digit = new GameObject("d", typeof(RectTransform)).GetComponent<RectTransform>();
                digit.SetParent(cell, false); digit.anchoredPosition = new Vector2(0, -15);
                var inner = Write(digit, values[i].ToString(), 44, tones[i], new Vector2(130, 56));
                inner.fontStyle = FontStyle.Bold;
                var hop = inner.gameObject.AddComponent<Hop>(); hop.height = 9;
                Zone(centres[i], 462, 108, 84, hop.Play);
            }
            At(root.transform, 1221, 465, 2, 82).gameObject.AddComponent<Image>().color = new Color32(226, 218, 224, 255);

            // share of each judgement
            float total = Mathf.Max(1, judge.perfect + judge.good + judge.bad + judge.miss), left = 737;
            for (int i = 0; i < 4; i++)
            {
                if (values[i] == 0) continue;
                float width = 587 * values[i] / total;
                At(root.transform, left + width / 2, 392, Mathf.Max(3, width - 3), 12).gameObject.AddComponent<Image>().color = tones[i];
                left += width;
            }

            var status = Write(At(root.transform, 850, 180, 300, 50), "✔ " + (clear ? "CLEAR" : judge.good > 0 ? "FULL COMBO" : "ALL PERFECT"), 32, clear ? Ink : judge.good > 0 ? (Color)new Color32(17, 142, 153, 255) : new Color32(237, 124, 86, 255), new Vector2(300, 50));
            status.fontStyle = FontStyle.Bold;
            int top = Mathf.Max(PlayerPrefs.GetInt("best." + song.id, 0), auto ? 0 : judge.score);
            Write(At(root.transform, 1090, 180, 260, 40), "最高分  " + (top > 0 ? top.ToString("0000000") : "—"), 20, Mute, new Vector2(260, 40)).fontStyle = FontStyle.Bold;

            // credits and the local star rating
            var credits = "谱师 " + song.charter + (string.IsNullOrEmpty(song.illustrator) ? "" : "  •  曲绘 " + song.illustrator);
            Write(At(root.transform, 359, 689, 600, 30), credits, 18, Mute, new Vector2(600, 30));
            Write(At(root.transform, 98, 752, 130, 40), "本机评分", 22, Mute, new Vector2(130, 40)).fontStyle = FontStyle.Bold;
            var stars = new Text[5];
            void Paint(int rating)
            {
                for (int i = 0; i < 5; i++) stars[i].text = i < rating ? "★" : "☆";
            }
            for (int i = 0; i < 5; i++)
            {
                int value = i + 1;
                var star = Write(At(root.transform, 199 + i * 80, 752, 56, 56), "☆", 52, new Color32(240, 150, 176, 255), new Vector2(64, 64));
                stars[i] = star; star.raycastTarget = true;
                star.gameObject.AddComponent<Button>().onClick.AddListener(() => { PlayerPrefs.SetInt("rate." + song.id, value); PlayerPrefs.Save(); Paint(value); });
            }
            Paint(PlayerPrefs.GetInt("rate." + song.id, 0));

            // decorations around the jacket
            Vector3[] deco = { new Vector3(88, 193, 34), new Vector3(163, 172, 28), new Vector3(125, 222, 96), new Vector3(585, 478, 78), new Vector3(626, 449, 30), new Vector3(503, 530, 40) };
            Color32[] paint = { Ink, new Color32(250, 100, 140, 255), new Color32(255, 204, 80, 255), new Color32(255, 110, 148, 255), Ink, new Color32(255, 204, 80, 255) };
            for (int i = 0; i < deco.Length; i++)
                Write(At(root.transform, deco[i].x, deco[i].y, 120, 120), "✦", (int)deco[i].z, paint[i], new Vector2(130, 130)).gameObject.AddComponent<Drift>();
            Write(At(root.transform, 565, 165, 80, 80), "♫", 58, new Color32(80, 215, 185, 255), new Vector2(90, 90)).gameObject.AddComponent<Drift>();
            Write(At(root.transform, 90, 435, 60, 60), "♪", 46, Ink, new Vector2(70, 70)).gameObject.AddComponent<Drift>();

            var title = Write(At(root.transform, 359, 597, 565, 50), song.title, 40, Ink, new Vector2(565, 56));
            title.fontStyle = FontStyle.Bold;
            Write(At(root.transform, 359, 643, 565, 37), song.artist, 25, Mute, new Vector2(565, 40));
            if (auto) Write(At(root.transform, 1030, 700, 400, 40), "自动演示", 24, Mute, new Vector2(400, 40));
        }

        void Update()
        {
            if (score == null) return;
            float u = Mathf.Clamp01((Time.unscaledTime - born - .3f) / 1.2f);
            score.text = Mathf.RoundToInt((1 - Mathf.Pow(1 - u, 2.4f)) * target).ToString("0000000");
        }
    }
}
