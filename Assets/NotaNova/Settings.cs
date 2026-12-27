// Settings page and master volume, laid out from the original screenshot
using System;
using UnityEngine;
using UnityEngine.UI;

namespace NotaNova
{
    static class Prefs
    {
        public static bool Muted => PlayerPrefs.GetInt("mute", 0) == 1;

        public static void Apply()
        {
            AudioListener.volume = 1; // muting only touches menu sources, never the chart
            int fps = PlayerPrefs.GetInt("fps", -2); // -2: not chosen yet, follow the display
            QualitySettings.vSyncCount = fps == -2 ? 1 : 0;
            Application.targetFrameRate = fps == -2 ? -1 : fps;
            QualitySettings.antiAliasing = new[] { 0, 2, 4 }[Mathf.Clamp(PlayerPrefs.GetInt("quality", 0), 0, 2)];
        }

        public static void ApplyScreen()
        {
            var mode = PlayerPrefs.GetInt("full", Screen.fullScreen ? 1 : 0) == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            int h = PlayerPrefs.GetInt("height", 0);
            if (h == 0) Screen.fullScreenMode = mode; else Screen.SetResolution(h * 16 / 9, h, mode);
        }
    }

    class TapZone : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        public Action down;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => down?.Invoke();
    }

    class SettingsPage : MonoBehaviour
    {
        static readonly Color Ink = new Color32(37, 37, 46, 255), Pink = new Color32(255, 186, 204, 255), Soft = new Color32(242, 238, 241, 255);
        Font font; Sprite pill; RectTransform rows, note; float flash; Image ring; Text result;
        double tappedBeat = double.NaN;

        static RectTransform At(Transform parent, float x, float y, float w, float h)
        {
            var r = new GameObject("s", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        Image Shape(Transform p, float x, float y, float w, float h, Color color)
        {
            var img = At(p, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = pill; img.type = Image.Type.Sliced; img.color = color;
            img.pixelsPerUnitMultiplier = Mathf.Max(1, 64 / Mathf.Min(w, h));
            return img;
        }

        Text Write(Transform p, string value, float x, float y, float w, float h, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = At(p, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = value; t.color = Ink; t.alignment = align; t.raycastTarget = false;
            return t;
        }

        void Press(Image img, Action click) => img.gameObject.AddComponent<Button>().onClick.AddListener(() => click());

        public void Init(Font uiFont, Action back)
        {
            font = uiFont;
            var tex = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(32 - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32)))));
            tex.Apply();
            pill = Sprite.Create(tex, new Rect(0, 0, 64, 64), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 31);

            var brand = At(transform, 46, 15, 391, 96).gameObject.AddComponent<RawImage>();
            brand.texture = Resources.Load<Texture2D>("NotaNova/ui/brandText2");
            LogoButton.Make(transform, "brandIdle", "backHover", back);

            // tap test area
            var card = Shape(transform, 103, 196, 398, 491, Color.white);
            card.pixelsPerUnitMultiplier = .25f;
            Shape(card.transform, 198, 4, 3, 340, new Color32(205, 202, 208, 255));
            ring = Shape(card.transform, 158, 325, 83, 83, Ink);
            Shape(ring.transform, 3, 3, 77, 77, Color.white).raycastTarget = false;
            note = Shape(card.transform, 171, 0, 57, 57, Ink).rectTransform;
            result = Write(card.transform, "点击上方区域试打", 0, 425, 398, 40, 21, TextAnchor.MiddleCenter);
            result.color = new Color32(130, 126, 136, 255);
            card.gameObject.AddComponent<Button>();
            card.gameObject.AddComponent<TapZone>().down = Tap;

            Write(transform, "设置", 577, 132, 200, 50, 36).fontStyle = FontStyle.Bold;
            Build();
        }

        void Build()
{
    if (rows != null) Destroy(rows.gameObject);

    rows = At(transform, 0, 0, 1440, 810);

    Slide(215, "流速", "speed", .5f, 2, 1, v => v.ToString("0.00") + " ×");
    Slide(273, "判定偏移", "offset", -500, 500, 0, v => Mathf.RoundToInt(v) + " ms");

    Func<float, string> percent = v => Mathf.RoundToInt(v * 100) + "%";

    Slide(332, "音乐音量", "music", 0, 1, .75f, percent);
    Slide(391, "打击音量", "hit", 0, 1, .48f, percent);
    Slide(450, "界面音量", "ui", 0, 1, .5f, percent);

    Choose(510, "画质", "quality", 0,
        new[] { "流畅", "标准", "高清" },
        new[] { 0, 1, 2 }, Prefs.Apply);

    Choose(569, "游玩分辨率", "height", 0,
        new[] { "自动", "720p", "1080p", "1440p", "4K" },
        new[] { 0, 720, 1080, 1440, 2160 }, Prefs.ApplyScreen);

    Choose(628, "帧率上限", "fps", -2,
        new[] { "30", "60", "90", "120", "144", "无上限" },
        new[] { 30, 60, 90, 120, 144, -1 }, Prefs.Apply);

    Choose(687, "显示模式", "full", Screen.fullScreen ? 1 : 0,
        new[] { "窗口", "全屏" },
        new[] { 0, 1 }, Prefs.ApplyScreen);

    // 恢复默认按钮
    var reset = Shape(rows, 577, 725, 120, 38, Color.clear);
    Write(reset.transform, "恢复默认", 0, 0, 120, 38, 21).fontStyle = FontStyle.Bold;

    Press(reset, () =>
    {
        foreach (var key in new[] {
            "speed", "offset", "music", "hit", "ui",
            "quality", "height", "fps"
        })
            PlayerPrefs.DeleteKey(key);

        Prefs.Apply();
        Prefs.ApplyScreen();
        Build();
    });

    // 版本号
    var version = Write(
        rows,
        "当前版本: v1.0.0",
        710, 725,
        120, 38,
        16
    );

    version.alignment = TextAnchor.MiddleLeft;
    version.color = new Color(0.65f, 0.65f, 0.7f, 0.8f);
}
        void Slide(float y, string name, string key, float min, float max, float initial, Func<float, string> format)
        {
            Write(rows, name, 577, y - 20, 160, 40, 23).fontStyle = FontStyle.Bold;
            var value = Write(rows, "", 1225, y - 20, 112, 40, 21, TextAnchor.MiddleRight);
            var area = Shape(rows, 729, y - 16, 476, 32, Color.clear);
            Shape(area.transform, 0, 11, 476, 11, Soft).raycastTarget = false;
            var fill = At(area.transform, 0, 11, 0, 11);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = pill; fillImage.type = Image.Type.Sliced; fillImage.pixelsPerUnitMultiplier = 6; fillImage.color = new Color32(255, 160, 180, 255); fillImage.raycastTarget = false;
            var handle = At(area.transform, 0, 0, 44, 0);
            handle.pivot = Vector2.one * .5f;
            var knob = handle.gameObject.AddComponent<Image>();
            knob.sprite = pill; knob.color = Ink;
            Shape(handle, 4, 5, 30, 30, Color.white).raycastTarget = false;
            Shape(handle,11,12, 22, 22, Ink).raycastTarget = false;
            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle;
            fill.sizeDelta = Vector2.zero;
            slider.minValue = min; slider.maxValue = max;
            slider.value = PlayerPrefs.GetFloat(key, initial);
            value.text = format(slider.value);
            slider.onValueChanged.AddListener(v => { PlayerPrefs.SetFloat(key, v); value.text = format(v); });
        }

        void Choose(float y, string name, string key, int initial, string[] labels, int[] values, Action apply)
        {
            Write(rows, name, 577, y - 20, 160, 40, 23).fontStyle = FontStyle.Bold;
            var group = Shape(rows, 727, y - 24, 610, 47, Soft);
            var images = new Image[labels.Length];
            float width = 610f / labels.Length;
            void Mark()
            {
                int now = PlayerPrefs.GetInt(key, initial);
                for (int i = 0; i < images.Length; i++) images[i].color = values[i] == now ? Pink : Color.clear;
            }
            for (int i = 0; i < labels.Length; i++)
            {
                int picked = values[i];
                images[i] = Shape(group.transform, i * width + 2, 2, width - 4, 43, Color.clear);
                Write(images[i].transform, labels[i], 0, 0, width - 4, 43, 19, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
                Press(images[i], () => { PlayerPrefs.SetInt(key, picked); apply(); Mark(); });
            }
            Mark();
        }

        static double Elapsed => Time.realtimeSinceStartupAsDouble * 1000 - PlayerPrefs.GetFloat("offset", 0) - 700;

        void Tap()
        {
            double elapsed = Elapsed, beat = Math.Round(elapsed / 1000), delta = elapsed - beat * 1000;
            if (beat == tappedBeat) return;
            int ms = (int)Math.Round(delta);
            double size = Math.Abs(delta);
            if (size <= 150)
            {
                tappedBeat = beat; flash = 1;
                result.text = (size <= 80 ? "Perfect" : size <= 120 ? "Good" : "Bad") + "  ·  " + ms + " ms";
            }
            else result.text = (delta < 0 ? "偏早 " : "偏晚 ") + Math.Abs(ms) + " ms";
        }

        void Update()
        {
            // the note lands on the ring exactly on the beat
            note.anchoredPosition = new Vector2(171, -338 * Mathf.Repeat((float)(Elapsed % 1000) / 1000, 1));
            flash = Mathf.MoveTowards(flash, 0, Time.unscaledDeltaTime * 4);
            ring.color = Color.Lerp(Ink, new Color32(255, 90, 130, 255), flash);
        }

        void OnDisable() => PlayerPrefs.Save();
    }
}
