// The title screen's now-playing capsule and playlist, after the original's home player
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NotaNova
{
    class HomePlayer : MonoBehaviour
    {
        static readonly Color Ink = new Color32(37, 37, 46, 255), Pink = new Color32(236, 76, 122, 255),
                              Blush = new Color32(255, 228, 236, 255), White = new Color32(255, 253, 253, 255);
        enum Icon { Loop, Prev, Next, Play, Pause, List }

        Library library; Func<Song[]> songs; RectTransform home, logo, start, list, arrow;
        CanvasGroup bar, sheet; AudioSource audioSource; Font font; Sprite round; Text label, total, modeMark;
        Image playIcon, listBack;
        readonly RectTransform[] bars = new RectTransform[4];
        readonly Dictionary<Icon, Sprite> icons = new Dictionary<Icon, Sprite>();
        readonly Dictionary<string, Texture2D> covers = new Dictionary<string, Texture2D>();
        Song current; bool paused, loading, single, open; int request; float shown, spread, hideAt;

        // The library uses this same player, so changing pages never restarts a song
        public Func<bool> Audible, Looping;
        public bool IsPlaying => audioSource != null && audioSource.isPlaying;
        public Song Current => current;
        public void Select(Song song) { if (current == null || current.id != song.id) Load(song); }
        public void TogglePause() => paused = !paused;

        public void Init(Library lib, Func<Song[]> source, RectTransform page, Font uiFont, RectTransform logoRoot, RectTransform startRoot)
        {
            library = lib; songs = source; home = page; font = uiFont; logo = logoRoot; start = startRoot;
            audioSource = gameObject.AddComponent<AudioSource>(); audioSource.volume = 0;
            single = PlayerPrefs.GetInt("homeRepeat", 0) == 1;
            round = Sprite.Create(Paint(64, (x, y) => 32 - Vector2.Distance(new Vector2(x, y), new Vector2(32, 32))),
                new Rect(0, 0, 64, 64), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 31);
            foreach (Icon icon in Enum.GetValues(typeof(Icon)))
                icons[icon] = Sprite.Create(Paint(48, (x, y) => Shape(icon, x, y)), new Rect(0, 0, 48, 48), Vector2.one * .5f);

            // footer: equaliser, current title and the arrow
            for (int i = 0; i < 4; i++)
            {
                bars[i] = At(home, 66 + i * 8, 758, 4, 14);
                bars[i].pivot = Vector2.one * .5f;
                bars[i].gameObject.AddComponent<Image>().color = Pink;
            }
            label = Write(home, "", 111, 743, 600, 30, 20);
            var footer = Box(home, 55, 736, 440, 44, Color.clear);
            Click(footer, Toggle);
            arrow = Box(home, 520, 742, 32, 32, White).rectTransform;
            Click(arrow.GetComponent<Image>(), Toggle);
            Write(arrow, "↑", 0, 0, 32, 32, 20, TextAnchor.MiddleCenter);

            // playlist sheet, above the capsule
            var card = Box(home, 55, 290, 548, 425, White);
            sheet = card.gameObject.AddComponent<CanvasGroup>();
            Write(card.transform, "全部曲目", 26, 20, 200, 34, 21).fontStyle = FontStyle.Bold;
            total = Write(card.transform, "", 136, 22, 80, 32, 16); total.color = new Color32(150, 144, 154, 255);
            var close = Box(card.transform, 500, 20, 32, 32, Color.clear);
            Click(close, () => open = false);
            Write(close.transform, "↓", 0, 0, 32, 32, 22, TextAnchor.MiddleCenter);
            var view = At(card.transform, 10, 66, 528, 290);
            view.gameObject.AddComponent<Image>().color = Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            list = At(view, 0, 0, 528, 0);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view; scroll.content = list; scroll.horizontal = false; scroll.scrollSensitivity = 30;

            // capsule with the transport buttons
            var capsule = Box(home, 55, 645, 548, 66, White);
            bar = capsule.gameObject.AddComponent<CanvasGroup>();
            var t = capsule.transform;
            var mode = Button(t, 56, Icon.Loop, () => { single = !single; PlayerPrefs.SetInt("homeRepeat", single ? 1 : 0); });
            modeMark = Write(mode.transform, "1", 0, 0, 44, 44, 13, TextAnchor.MiddleCenter);
            Button(t, 165, Icon.Prev, () => Step(-1));
            var play = Box(t, 250, 9, 48, 48, Ink);
            Click(play, () => paused = !paused);
            playIcon = Glyph(play.transform, Icon.Pause, 12, 24, White);
            Button(t, 383, Icon.Next, () => Step(1));
            listBack = Button(t, 492, Icon.List, Toggle);
            footer.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------ drawing helpers

        static Texture2D Paint(int size, Func<float, float, float> distance)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(distance(x + .5f, y + .5f) + .5f)));
            t.Apply();
            return t;
        }

        // signed coverage for the 48px transport icons (y points up)
        static float Shape(Icon icon, float x, float y)
        {
            float Bar(float ax, float ay, float bx, float by)
            {
                Vector2 p = new Vector2(x - ax, y - ay), d = new Vector2(bx - ax, by - ay);
                return 2.4f - (p - d * Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude)).magnitude;
            }
            float Tri(float back, float tip) // triangle pointing from back towards tip
            {
                float u = (x - back) / (tip - back);
                return u < 0 || u > 1 ? -1 : (1 - u) * 15 - Mathf.Abs(y - 24);
            }
            switch (icon)
            {
                case Icon.Play: return Tri(15, 39);
                case Icon.Pause: return Mathf.Max(Bar(17, 13, 17, 35), Bar(31, 13, 31, 35));
                case Icon.Prev: return Mathf.Max(Tri(36, 16), Bar(12, 12, 12, 36));
                case Icon.Next: return Mathf.Max(Tri(12, 32), Bar(36, 12, 36, 36));
                case Icon.List: return Mathf.Max(Bar(9, 35, 37, 35), Bar(9, 24, 37, 24), Mathf.Max(Bar(9, 13, 22, 13), Tri(29, 41) - 4));
                default:
                    return Mathf.Max(Mathf.Max(Bar(10, 24, 10, 34), Bar(10, 34, 37, 34), Bar(32, 40, 38, 34)),
                                     Mathf.Max(Bar(38, 24, 38, 14), Bar(38, 14, 11, 14), Bar(16, 8, 10, 14)),
                                     Mathf.Max(Bar(32, 28, 38, 34), Bar(16, 20, 10, 14)));
            }
        }

        static RectTransform At(Transform parent, float x, float y, float w, float h)
        {
            var r = new GameObject("h", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
            return r;
        }

        Image Box(Transform parent, float x, float y, float w, float h, Color color)
        {
            var img = At(parent, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = color;
            img.pixelsPerUnitMultiplier = Mathf.Max(1, 64 / Mathf.Min(w, h));
            return img;
        }

        Text Write(Transform parent, string value, float x, float y, float w, float h, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = At(parent, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = value; t.color = Ink; t.alignment = align; t.raycastTarget = false;
            return t;
        }

        static void Click(Image target, Action action) => target.gameObject.AddComponent<Button>().onClick.AddListener(() => action());

        Image Glyph(Transform parent, Icon icon, float inset, float size, Color color)
        {
            var img = At(parent, inset, inset, size, size).gameObject.AddComponent<Image>();
            img.sprite = icons[icon]; img.color = color; img.raycastTarget = false;
            return img;
        }

        Image Button(Transform parent, float centre, Icon icon, Action action)
        {
            var back = Box(parent, centre - 22, 11, 44, 44, Color.clear);
            Click(back, action);
            Glyph(back.transform, icon, 9, 26, Ink);
            return back;
        }

        // ------------------------------------------------------------ playlist and audio

        Texture2D Cover(Song s)
        {
            if (covers.TryGetValue(s.id, out var t)) return t;
            var file = library.CoverFile(s.id);
            if (file != null) { t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(file)); }
            return covers[s.id] = t;
        }

        void Fill()
        {
            foreach (Transform child in list) Destroy(child.gameObject);
            var all = songs();
            total.text = all.Length + " 首";
            for (int i = 0; i < all.Length; i++)
            {
                var song = all[i];
                bool on = song.id == current?.id;
                var row = Box(list, 6, i * 46, 516, 44, on ? Blush : Color.clear);
                Click(row, () => Load(song));
                var cover = At(row.transform, 14, 7, 30, 30).gameObject.AddComponent<RawImage>();
                cover.texture = Cover(song); cover.raycastTarget = false;
                var name = Write(row.transform, song.title, 58, 0, 400, 44, 18);
                var mark = Glyph(row.transform, Icon.Play, 0, 14, on ? Pink : new Color32(170, 165, 174, 255));
                mark.rectTransform.anchoredPosition = new Vector2(480, -15);
                if (on) { name.color = Pink; name.fontStyle = FontStyle.Bold; }
            }
            list.sizeDelta = new Vector2(528, all.Length * 46);
        }

        void Toggle()
        {
            open = !open;
            if (open) Fill();
        }

        void Step(int direction)
        {
            var all = songs();
            if (all.Length == 0) return;
            int i = Array.FindIndex(all, s => s.id == current?.id);
            Load(all[((i + direction) % all.Length + all.Length) % all.Length]);
        }

        void Load(Song song)
        {
            current = song; paused = false; loading = true;
            PlayerPrefs.SetString("homeTrack", song.id);
            label.text = "<b>" + song.title + "</b>    <color=#6e6a74>" + song.artist + "</color>";
            arrow.anchoredPosition = new Vector2(111 + Mathf.Min(label.preferredWidth, 600) + 16, -742);
            if (open) Fill();
            StartCoroutine(Fetch(song, ++request));
        }

        IEnumerator Fetch(Song song, int mine)
        {
            var file = library.Resolve(new Uri(song.audio).AbsolutePath.Trim('/').Split('/'));
            var ext = Path.GetExtension(file ?? "").ToLowerInvariant();
            var type = ext == ".wav" ? AudioType.WAV : ext == ".mp3" ? AudioType.MPEG : ext == ".ogg" ? AudioType.OGGVORBIS : AudioType.UNKNOWN;
            if (type == AudioType.UNKNOWN) { loading = false; yield break; }
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, type))
            {
                yield return req.SendWebRequest();
                if (mine != request) yield break;
                loading = false;
                if (req.result != UnityWebRequest.Result.Success) yield break;
                audioSource.Stop();
                if (audioSource.clip != null) Destroy(audioSource.clip);
                audioSource.clip = DownloadHandlerAudioClip.GetContent(req);
                audioSource.volume = 0;
                audioSource.Play();
            }
        }

        void Audio(bool home)
        {
            bool here = Audible == null ? home : Audible();
            var all = songs();
            if (home && current == null && all.Length > 0)
                Load(Array.Find(all, s => s.id == PlayerPrefs.GetString("homeTrack", "")) ?? all[0]);
            if (current != null && !loading && all.Length > 0 && Array.FindIndex(all, s => s.id == current.id) < 0)
            {
                current = null; audioSource.Stop(); return;
            }
            bool want = here && !paused;
            audioSource.mute = Prefs.Muted;
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, want ? PlayerPrefs.GetFloat("music", .75f) : 0, Time.unscaledDeltaTime * 1.5f);
            if (audioSource.clip == null || loading) return;
            if (!want && audioSource.volume <= 0 && audioSource.isPlaying) audioSource.Pause();
            else if (want && !audioSource.isPlaying && Application.isFocused)
            {
                if (audioSource.time > 0 && audioSource.time < audioSource.clip.length - .2f) audioSource.UnPause();
                else if (single || Looping != null && Looping()) audioSource.Play();
                else Step(1);
            }
        }

        void Update()
        {
            if (home == null) return;
            bool here = home.gameObject.activeInHierarchy;
            Audio(here);
            if (!here) { open = false; shown = spread = 0; }

            // the capsule shows while the pointer rests on the footer corner
            var mouse = Mouse.current;
            if (here && mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(home, mouse.position.ReadValue(), null, out var local))
            {
                float x = local.x - home.rect.xMin, y = home.rect.yMax - local.y;
                if (x > 50 && x < 610 && y > (shown > .5f ? 630 : 730) && y < 785) hideAt = Time.unscaledTime + .6f;
            }
            float ease = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            shown = Mathf.Lerp(shown, open || Time.unscaledTime < hideAt ? 1 : 0, ease);
            spread = Mathf.Lerp(spread, open ? 1 : 0, ease);

            bar.alpha = shown; bar.blocksRaycasts = shown > .5f;
            ((RectTransform)bar.transform).anchoredPosition = new Vector2(55, -645 - 18 * (1 - shown));
            sheet.alpha = spread; sheet.blocksRaycasts = open;
            ((RectTransform)sheet.transform).anchoredPosition = new Vector2(55, -290 - 40 * (1 - spread));
            // the title shrinks upwards and the start button moves in beside it
            Move(logo, new Vector2(390, -300), new Vector2(188, -207), .54f);
            Move(start, new Vector2(385, -472), new Vector2(499, -207), .66f);
            arrow.gameObject.SetActive(current != null && !open);

            modeMark.text = single ? "1" : "";
            playIcon.sprite = icons[paused ? Icon.Play : Icon.Pause];
            listBack.color = open ? Blush : Color.clear;
            for (int i = 0; i < 4; i++)
            {
                float h = audioSource.isPlaying ? 6 + 16 * Mathf.PerlinNoise(Time.unscaledTime * 5, i * 1.7f) : 5;
                bars[i].sizeDelta = new Vector2(4, Mathf.Lerp(bars[i].sizeDelta.y, h, ease));
            }
        }

        // scale a full-page layer about one of its elements and carry that element to a new spot
        void Move(RectTransform layer, Vector2 from, Vector2 to, float size)
        {
            float k = Mathf.Lerp(1, size, spread);
            layer.localScale = Vector3.one * k;
            layer.anchoredPosition = Vector2.Lerp(from, to, spread) - from * k;
        }
    }
}
