#pragma warning disable UAL0010, UAL0013
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace NotaNova
{
    class Player : MonoBehaviour
    {
        static float OffsetMs, Speed;
        public static bool Playing;
        RectTransform pauseUI, resultUI; Text pauseTitle, pauseInfo, pauseNow, pauseEnd, comboText, comboLabel;
        RectTransform pauseBar, topBar; RawImage iris; Text introName, introTitle; RawImage introLogo; float introAt = -9;
        Splash splash;
        AudioSource jingle;

        // result sounds are interface sounds: interface volume, silenced by the speaker button
        void Jingle(string name)
        {
            if (jingle == null) jingle = gameObject.AddComponent<AudioSource>();
            var clip = Resources.Load<AudioClip>("NotaNova/sfx/" + name);
            if (clip == null || Prefs.Muted) return;
            jingle.PlayOneShot(clip, Mathf.Clamp01(PlayerPrefs.GetFloat("ui", .5f) * 1.6f));
        } RawImage resultArt; Song current;
        Chart chart; Judge judge; AudioSource music, fx; AudioClip click, dragClip; Action done;
        RectTransform stage; Text hud, verdict, center;
        Texture2D tap, disc, ring, fade;
        readonly Dictionary<string, Texture2D> images = new Dictionary<string, Texture2D>();
        readonly List<RawImage> pool = new List<RawImage>();
        struct Burst { public Note note; public float struck; public bool accent; }
        readonly List<Burst> bursts = new List<Burst>();
        int used; bool ready, paused, auto, finished; double anchor, anchorMs; float verdictAt;

        public void Begin(Library library, Song song, bool autoPlay, Action onExit)
        {
            auto = autoPlay; done = onExit; current = song;
            OffsetMs = PlayerPrefs.GetFloat("offset", 0); Speed = PlayerPrefs.GetFloat("speed", 1);
            BuildUI();
            StartCoroutine(Load(library, song));
        }

        IEnumerator Load(Library library, Song song)
        {
            var audioFile = library.Resolve(new Uri(song.audio).AbsolutePath.Trim('/').Split('/'));
            var scoreFile = library.Resolve(new[] { "data", song.id, "score.json" });
            var ext = Path.GetExtension(audioFile ?? "").ToLowerInvariant();
            var type = ext == ".wav" ? AudioType.WAV : ext == ".mp3" ? AudioType.MPEG : ext == ".ogg" ? AudioType.OGGVORBIS : AudioType.UNKNOWN;
            if (scoreFile == null || type == AudioType.UNKNOWN) { iris.enabled = introLogo.enabled = false; center.transform.SetAsLastSibling(); center.text = "缺少谱面，或音频格式不支持\n按 Esc 返回"; yield break; }
            try
            {
                chart = Chart.Load(scoreFile);
                foreach (var n in chart.notes) { if (n.speed != 0) n.life /= Mathf.Min(1, Speed); n.speed *= Speed; }
                foreach (var a in chart.art)
                    if (a.link != null && a.link.speed != 0 && Speed < 1) a.start = a.link.time - (a.link.time - a.start) / Speed;
                var cover = string.IsNullOrEmpty(library.CoverFile(song.id)) ? null : new Texture2D(2, 2);
                if (cover != null) { cover.LoadImage(File.ReadAllBytes(library.CoverFile(song.id))); images["\n cover"] = cover; resultArt.texture = cover; }
                foreach (var a in chart.art)
                {
                    if (string.IsNullOrEmpty(a.name) || images.ContainsKey(a.name)) continue;
                    var f = library.Resolve(new[] { "data", song.id, "art", a.name + ".png" });
                    if (f == null) continue;
                    var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(f)); t.wrapMode = TextureWrapMode.Clamp;
                    images[a.name] = t;
                }
            }
            catch (Exception e) { iris.enabled = introLogo.enabled = false; center.transform.SetAsLastSibling(); center.text = e.Message + "\n按 Esc 返回"; chart = null; yield break; }
            using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(audioFile).AbsoluteUri, type))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { iris.enabled = introLogo.enabled = false; center.transform.SetAsLastSibling(); center.text = req.error; yield break; }
                music.clip = DownloadHandlerAudioClip.GetContent(req);
            }
            music.volume = PlayerPrefs.GetFloat("music", .75f); fx.volume = PlayerPrefs.GetFloat("hit", .48f);
            judge = new Judge(chart, auto, OnHit);
            ready = true;
            introTitle.text = current.title;
            introAt = Time.unscaledTime;
            pauseInfo.text = $"曲师 {current.artist}  /  谱师 {current.charter}";
            Play(Mathf.Min(0, chart.real[0].time + OffsetMs - 2200), 1.9);
        }

        void Play(double fromMs, double delay)
        {
            run++;
            if (jingle != null) jingle.Stop();
            if (splash != null) Destroy(splash.gameObject);
            splash = null;
            paused = false; pauseUI.gameObject.SetActive(false); resultUI.gameObject.SetActive(false); anchorMs = fromMs; anchor = AudioSettings.dspTime + delay;
            if (fromMs / 1000 < music.clip.length)
            {
                music.time = (float)Math.Max(0, fromMs / 1000);
                music.PlayScheduled(anchor + Math.Max(0, -fromMs / 1000));
            }
        }

        double Now => anchorMs + (AudioSettings.dspTime - anchor) * 1000;
        double smooth;

        void OnHit(Note n, string kind)
        {
            verdict.text = "✦ " + char.ToUpper(kind[0]) + kind.Substring(1) + " ✦";
            verdict.color = kind == "perfect" ? new Color32(255, 214, 90, 255) : kind == "good" ? new Color32(92, 190, 168, 255) : new Color32(240, 110, 140, 255);
            verdictAt = Time.unscaledTime;
            if (kind == "miss") return;
            fx.PlayOneShot(n.type == 1 && dragClip != null ? dragClip : click);
            bool chord = chart.real.Exists(o => o != n && Mathf.Abs(o.time - n.time) < 1);
            float now = (float)smooth - OffsetMs;
            bursts.Add(new Burst { note = n, struck = Mathf.Max(n.time - 150, Mathf.Min(now, n.time + 150)), accent = chord || n.type == 2 });
        }

        void Exit() { done(); Destroy(gameObject); }

        void OnDestroy()
        {
            Playing = false;
            foreach (var t in images.Values) Destroy(t);
            if (music && music.clip) Destroy(music.clip);
        }

        void Pause()
        {
            if (!ready || finished || paused) return;
            anchorMs = Math.Max(Math.Min(Now, smooth), anchorMs);
            paused = true; music.Stop(); judge.Freeze();
            center.text = ""; verdict.text = ""; pauseTitle.text = current.title;
            float at = Mathf.Clamp((float)anchorMs / 1000, 0, music.clip.length);
            pauseNow.text = $"{(int)at / 60}:{(int)at % 60:00}";
            pauseEnd.text = $"{(int)music.clip.length / 60}:{(int)music.clip.length % 60:00}";
            pauseBar.sizeDelta = new Vector2(450 * at / music.clip.length, 6);
            pauseUI.gameObject.SetActive(true);
        }

        void OnApplicationFocus(bool focus) { if (!focus) Pause(); }

        void Update()
        {
            Playing = ready && !paused && !finished;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { if (!ready || paused || finished) Exit(); else Pause(); return; }
            if (!ready) return;
            Intro();
            if ((paused || finished) && kb != null && kb.rKey.wasPressedThisFrame) { Restart(); return; }
            if (paused) { if (kb != null && kb.spaceKey.wasPressedThisFrame) Play(anchorMs, 1.5); return; }
            if (finished) return;

            // dspTime advances in blocks: interpolate with frame time and correct the drift
            double raw = Now;
            smooth += Time.unscaledDeltaTime * 1000;
            if (Math.Abs(raw - smooth) > 60 || AudioSettings.dspTime < anchor) smooth = raw; else smooth += (raw - smooth) * .02;
            bool counting = AudioSettings.dspTime < anchor;
            float t = (float)(counting ? anchorMs : smooth) - OffsetMs;
            center.text = counting && Time.unscaledTime - introAt > 1.9f ? Math.Ceiling(anchor - AudioSettings.dspTime).ToString() : "";
            if (!counting) { ReadInput(t); judge.Advance(t); }
            Paint(t);
            hud.text = $"{judge.score:0000000}";
            comboText.text = judge.streak > 1 ? judge.streak.ToString() : "";
            comboLabel.text = judge.streak > 1 ? "COMBO" : "";
            topBar.sizeDelta = new Vector2(1600 * Mathf.Clamp01(t / 1000 / music.clip.length), 4);
            if (Time.unscaledTime - verdictAt > .45f) verdict.text = "";
            verdict.transform.localScale = Vector3.one * (1.35f - .35f * Curve.Back((Time.unscaledTime - verdictAt) / .18f));
            if (!counting && smooth >= music.clip.length * 1000 + Math.Max(0, OffsetMs) + 160)
            {
                judge.Advance(t + 1000); finished = true; verdict.text = "";
                center.text = ""; hud.text = comboText.text = comboLabel.text = "";
                if (!auto && judge.score > PlayerPrefs.GetInt("best." + current.id, -1))
                {
                    PlayerPrefs.SetInt("best." + current.id, judge.score); PlayerPrefs.Save();
                }
                // FC and AP are remembered separately from the score
                int tier = judge.bad > 0 || judge.miss > 0 || judge.perfect + judge.good == 0 ? 0 : judge.good > 0 ? 1 : 2;
                if (!auto && tier > PlayerPrefs.GetInt("tier." + current.id, 0))
                {
                    PlayerPrefs.SetInt("tier." + current.id, tier); PlayerPrefs.Save();
                }
                var word = judge.bad > 0 || judge.miss > 0 || judge.perfect + judge.good == 0 ? "CLEAR" : judge.good > 0 ? "FULL COMBO" : "ALL PERFECT";
                splash = Splash.Show(transform, word, Caption, center.font);
                Jingle(word == "ALL PERFECT" ? "ap" : word == "FULL COMBO" ? "fc" : "clear");
                StartCoroutine(Reveal());
                resultArt.enabled = resultArt.texture != null;
            }
        }

        string Caption => auto ? "自动演示 · " + current.title : current.title;
        int run; // changes on every restart, so an old reveal cannot continue

        // fanfare card, then a short title card, then the results (timed from the original)
        IEnumerator Reveal()
        {
            int mine = run;
            while (splash != null && mine == run) yield return null;
            if (mine != run) yield break;
            var card = splash = Splash.Show(transform, "DEMO", Caption, center.font);
            yield return new WaitForSecondsRealtime(.9f);
            if (mine != run) yield break;
            resultUI.gameObject.SetActive(true);
            resultUI.GetComponent<Results>().Show(current, judge, auto);
            Jingle("result");
            if (card != null) card.transform.SetAsLastSibling();
        }

        void Restart()
        {
            music.Stop(); finished = false; verdict.text = "";
            judge = new Judge(chart, auto, OnHit);
            bursts.Clear();
            Play(Mathf.Min(0, chart.real[0].time + OffsetMs - 2200), .5);
        }

        void ReadInput(float t)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                var keys = kb.allKeys;
                for (int i = 0; i < keys.Count; i++)
                {
                    var keyControl = keys[i];
                    if (keyControl == null) continue;
                    var key = keyControl.keyCode;
                    if (key == Key.Escape || (key >= Key.F1 && key <= Key.F12)) continue;
                    Contact((int)key, keyControl.wasPressedThisFrame, keyControl.wasReleasedThisFrame, t);
                }
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                Contact(1000, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.wasReleasedThisFrame, t);
                Contact(1001, mouse.rightButton.wasPressedThisFrame, mouse.rightButton.wasReleasedThisFrame, t);
                Contact(1002, mouse.middleButton.wasPressedThisFrame, mouse.middleButton.wasReleasedThisFrame, t);
            }

            var touch = Touchscreen.current;
            if (touch != null)
            {
                var touches = touch.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    var p = touches[i];
                    if (p == null) continue;
                    var phase = p.phase.ReadValue();
                    int id = 2000 + p.touchId.ReadValue();
                    Contact(id, phase == TouchPhase.Began, phase == TouchPhase.Ended || phase == TouchPhase.Canceled, t);
                }
            }
        }

        void Contact(int id, bool down, bool up, float t)
        {
            if (down) judge.Press(id, t);
            if (up) judge.Release(id, t);
        }

        void Draw(Texture tex, Vector2 p, float w, float h, float deg, Color c)
        {
            if (c.a < .002f || w == 0 || h == 0) return;
            if (used == pool.Count)
            {
                var img = new GameObject("s", typeof(RawImage)).GetComponent<RawImage>();
                img.transform.SetParent(stage, false); img.raycastTarget = false; pool.Add(img);
            }
            var r = pool[used++]; r.gameObject.SetActive(true); r.texture = tex; r.color = c;
            var rt = r.rectTransform;
            rt.anchoredPosition = p; rt.sizeDelta = new Vector2(Mathf.Abs(w), Mathf.Abs(h));
            rt.localScale = new Vector3(Mathf.Sign(w), Mathf.Sign(h), 1);
            rt.localEulerAngles = new Vector3(0, 0, deg);
        }

        static Vector2 Dir(float deg) => new Vector2(-Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad));

        void Paint(float t)
        {
            used = 0;
            float scene = Mathf.Max(0, t);
            int next = 0;
            void Artwork(float layer)
            {
                for (; next < chart.art.Count && chart.art[next].layer <= layer; next++)
                {
                    var o = chart.art[next];
                    if (scene < o.start || scene > o.finish || o.name == null || !images.TryGetValue(o.name, out var img)) continue;
                    var n = o.link;
                    if (n != null && (t < 0 && n.time - t > n.life || n.result != null && (n.end == n.time || n.result == "miss"))) continue;
                    var p = o.Pos(scene) * 100;
                    float a = o.Angle(scene), w = img.width * o.ScaleX(scene) * .9f, h = img.height * o.ScaleY(scene) * .9f;
                    if (n != null && (t < 0 || n.result != null || Speed != 1))
                    {
                        var lane = chart.lanes[n.line];
                        float dist = n.result != null ? 0 : Mathf.Max(0, n.time - t) * n.speed;
                        float mid = o.stripe ? ((n.end - t) * n.speed + dist) * .5f : dist;
                        p = lane.Pos(scene) * 100 + Dir(lane.Angle(scene)) * mid;
                        if (o.stripe) { h = Mathf.Abs((n.end - t) * n.speed - dist); a = lane.Angle(scene) + (n.speed < 0 ? 180 : 0); }
                    }
                    Draw(img, p, w, h, a, o.Tint(scene));
                }
            }
            Artwork(0);
            foreach (var l in chart.lanes)
            {
                var c = l.Tint(scene); var p = l.Pos(scene) * 100; float a = l.Angle(scene);
                if (c.a <= 0) continue;
                foreach (var d in new[] { -1, 1 }) Draw(Texture2D.whiteTexture, p + Dir(a) * d * 1848, 4, 3600, a, c);
                Draw(ring, p, 107, 107, 0, c);
            }
            Artwork(1);
            for (int i = chart.notes.Count - 1; i >= 0; i--)
            {
                var n = chart.notes[i];
                if (n.time - t > n.life || n.end < t || n.result != null && n.end == n.time) continue;
                var lane = chart.lanes[n.line];
                float a = lane.Angle(scene), dist = n.result != null ? 0 : Mathf.Max(n.time - t, 0) * n.speed;
                var p = lane.Pos(scene) * 100 + Dir(a) * dist;
                var c = n.color; if (n.result == "miss") c.a *= .3f;
                if (n.result == null && chart.real.Exists(o => o != n && Mathf.Abs(o.time - n.time) < 1))
                {
                    float size = n.type == 1 ? 90 : 160; // glow behind notes pressed together
                    Draw(HitFx.Art("glow"), p, size, size, 0, new Color(1, 1, 1, .9f));
                }
                if (n.type == 2)
                {
                    float len = (n.end - t) * n.speed - dist;
                    float turn = a + (n.speed < 0 ? 180 : 0);
                    Draw(HitFx.Art("holdBody"), p + Dir(a) * len / 2, 62, Mathf.Abs(len), turn, c);
                    Draw(HitFx.Art("holdHead"), p, 89, 89, turn, c);
                }
                else if (n.type == 1) Draw(HitFx.Art("drag"), p, 48, 48, 0, c);
                else Draw(tap, p, 89, 89, 0, c);
            }
            Artwork(3);
            // hit effects, using the original timings
            bursts.RemoveAll(e => t - e.struck > 700 && t > e.note.end + 300);
            foreach (var e in bursts)
            {
                var n = e.note;
                if (n.result == null || n.result == "miss") continue;
                var lane = chart.lanes[n.line];
                int seed = (n.line * 11 + Mathf.FloorToInt(n.time / 83)) % 29;
                float age = t - e.struck, release = t - n.end;
                bool hold = n.end > n.time;
                if (age < (n.type == 1 ? 214 : e.accent ? 416 : 374))
                    HitFx.Bloom(Draw, lane.Pos(e.struck) * 100, age, n.color, lane.Angle(e.struck), seed, n.type == 1, e.accent, false);
                if (hold && release < 0 && age > 145)
                {
                    float u = (age - 145) % 365 / 365, r = 124 + 14 * u, live = lane.Angle(Mathf.Max(0, t));
                    var at = lane.Pos(Mathf.Max(0, t)) * 100;
                    var c = n.color; c.a = .58f * (1 - u);
                    Draw(HitFx.Art("halo"), at, r, r, live, c);
                    c.a = .91f;
                    foreach (int side in new[] { -1, 1 })
                    {
                        float a = (-live * Mathf.Deg2Rad) + side * (u - .5f) * .88f, size = (1 - u) * u * 55;
                        var offset = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * side * r * .5f;
                        Draw(HitFx.Art("star"), at + offset, size, size, -a * Mathf.Rad2Deg, c);
                    }
                }
                if (hold && release >= 0)
                    HitFx.Bloom(Draw, lane.Pos(n.end) * 100, release, n.color, lane.Angle(n.end), seed + 1, false, false, true);
            }
            for (int i = used; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
        }

        static Texture2D Make(int size, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, new Color(1, 1, 1, alpha((x + .5f) / size, (y + .5f) / size)));
            t.Apply(); return t;
        }

        void BuildUI()
        {
            disc = Make(128, (x, y) => Mathf.Clamp01((.5f - Vector2.Distance(new Vector2(x, y), Vector2.one * .5f)) * 128));
            ring = Make(128, (x, y) => Mathf.Clamp01((.04f - Mathf.Abs(Vector2.Distance(new Vector2(x, y), Vector2.one * .5f) - .44f)) * 128));
            // opaque at the head (bottom), fading towards the tail (top)
            fade = Make(64, (x, y) => Mathf.Clamp01((1 - y) * 1.2f));
            tap = Resources.Load<Texture2D>("NotaNova/tap"); if (tap == null) tap = disc;
            music = gameObject.AddComponent<AudioSource>(); fx = gameObject.AddComponent<AudioSource>();
            var data = new float[2646];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.PingPong(i / 44100f * 2300, 1) * Mathf.Exp(-i / 500f) - .25f * Mathf.Exp(-i / 500f);
            click = AudioClip.Create("hit", data.Length, 1, 44100, false); click.SetData(data, 0);
            // tap and hold heads share sfx/tap (generated tone until that file exists); drags use sfx/drag
            var tapClip = Resources.Load<AudioClip>("NotaNova/sfx/tap");
            if (tapClip != null) click = tapClip;
            dragClip = Resources.Load<AudioClip>("NotaNova/sfx/drag");

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            var bg = new GameObject("bg", typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(transform, false); bg.color = new Color(.074f, .074f, .109f);
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one; bg.rectTransform.sizeDelta = Vector2.zero;
            stage = new GameObject("stage", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            stage.SetParent(transform, false); stage.sizeDelta = new Vector2(1600, 900);
            var cream = new Color32(203, 206, 168, 255);
            hud = Label(new Vector2(575, 405), 40); hud.alignment = TextAnchor.MiddleRight; hud.rectTransform.sizeDelta = new Vector2(300, 60);
            comboText = Label(new Vector2(0, 402), 62); comboText.color = cream; comboText.fontStyle = FontStyle.Bold;
            comboLabel = Label(new Vector2(0, 354), 19); comboLabel.color = cream; comboLabel.fontStyle = FontStyle.Bold;
            verdict = Label(new Vector2(0, 308), 50); verdict.fontStyle = FontStyle.Bold; center = Label(Vector2.zero, 44);
            center.text = "";
            var pauseIcon = Box(transform, new Vector2(-736, 398), new Vector2(100, 100), Color.white);
            pauseIcon.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("NotaNova/ui/pauseHover");
            Click(new Vector2(-736, 398), new Vector2(100, 100), Pause, Color.clear);
            var play = Label(new Vector2(-645, 398), 22); play.text = auto ? "AUTO" : "PLAY"; play.color = cream; play.fontStyle = FontStyle.Bold;
            topBar = Box(transform, new Vector2(-800, 448), new Vector2(0, 4), cream);
            topBar.pivot = new Vector2(0, .5f);

            var sheet = new GameObject("pause", typeof(Image)).GetComponent<Image>();
            sheet.transform.SetParent(transform, false); sheet.color = new Color32(236, 235, 239, 244);
            pauseUI = sheet.rectTransform; pauseUI.anchorMin = Vector2.zero; pauseUI.anchorMax = Vector2.one; pauseUI.sizeDelta = Vector2.zero;
            sheet.gameObject.SetActive(false);
            var pink = new Color32(236, 76, 122, 255); var grey = new Color32(105, 103, 112, 255);
            var heading = TextIn(pauseUI, new Vector2(0, 244), new Vector2(500, 50), 28);
            heading.text = "—  暂停游玩  —"; heading.color = pink; heading.fontStyle = FontStyle.Bold;
            pauseTitle = TextIn(pauseUI, new Vector2(0, 160), new Vector2(1400, 90), 60);
            pauseTitle.color = new Color32(32, 31, 38, 255); pauseTitle.fontStyle = FontStyle.Bold;
            pauseInfo = TextIn(pauseUI, new Vector2(0, 90), new Vector2(1400, 40), 25); pauseInfo.color = grey;
            pauseNow = TextIn(pauseUI, new Vector2(-270, 17), new Vector2(80, 30), 20);
            pauseEnd = TextIn(pauseUI, new Vector2(270, 17), new Vector2(80, 30), 20);
            pauseNow.color = pauseEnd.color = grey;
            Box(pauseUI, new Vector2(0, 17), new Vector2(450, 6), new Color32(214, 212, 219, 255));
            pauseBar = Box(pauseUI, new Vector2(-225, 17), new Vector2(0, 6), new Color32(96, 220, 190, 255));
            pauseBar.pivot = new Vector2(0, .5f);
            ImageButton("pBack", new Vector2(-191, -85), new Vector2(121, 169), Exit);
            ImageButton("pPlay", new Vector2(0, -99), new Vector2(150, 200), () => Play(anchorMs, 1.5));
            ImageButton("pRetry", new Vector2(192, -85), new Vector2(121, 169), Restart);

            resultUI = Panel("results", 1440, 810);
            resultUI.gameObject.AddComponent<Appear>().rise = 40;
            pauseUI.gameObject.AddComponent<Appear>().rise = 0;
            resultUI.localScale = Vector3.one * (1600f / 1440f);
            resultArt = new GameObject("art", typeof(RawImage)).GetComponent<RawImage>();
            resultArt.transform.SetParent(resultUI, false);
            resultArt.rectTransform.anchoredPosition = new Vector2(-430, 65);
            resultArt.rectTransform.sizeDelta = new Vector2(322, 322);
            resultArt.rectTransform.localEulerAngles = new Vector3(0, 0, 7);
            resultUI.gameObject.AddComponent<Results>();
            Click(new Vector2(160, -214), new Vector2(270, 75), Restart, Color.clear, resultUI);
            Click(new Vector2(453, -214), new Vector2(175, 60), Exit, Color.clear, resultUI);

            iris = new GameObject("iris", typeof(RawImage)).GetComponent<RawImage>();
            iris.transform.SetParent(transform, false); iris.texture = Iris(); iris.raycastTarget = false;
            iris.rectTransform.anchorMin = Vector2.zero; iris.rectTransform.anchorMax = Vector2.one; iris.rectTransform.sizeDelta = Vector2.zero;
            iris.uvRect = new UnityEngine.Rect(-500, -500, 1000, 1000); // solid until the chart is ready
            introLogo = Box(transform, new Vector2(0, 20), new Vector2(419, 125), Color.white).GetComponent<RawImage>();
            introLogo.texture = Resources.Load<Texture2D>("NotaNova/ui/logo");
            introTitle = Label(new Vector2(0, -68), 24); introTitle.color = new Color32(110, 106, 116, 255);
        }

        RectTransform Box(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var img = new GameObject("box", typeof(RawImage)).GetComponent<RawImage>();
            img.transform.SetParent(parent, false); img.color = color; img.raycastTarget = false;
            img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = size;
            return img.rectTransform;
        }

        void ImageButton(string name, Vector2 pos, Vector2 size, Action click)
        {
            var picture = Box(pauseUI, pos, size, Color.white);
            picture.GetComponent<RawImage>().texture = Resources.Load<Texture2D>("NotaNova/ui/" + name);
            Click(pos, size, click, Color.clear, pauseUI);
            pauseUI.GetChild(pauseUI.childCount - 1).gameObject.AddComponent<Spring>().target = picture;
        }

        // Cream sheet with a round hole; enlarging the hole reveals the stage
        static Texture2D Iris()
        {
            var t = new Texture2D(512, 512) { wrapMode = TextureWrapMode.Clamp };
            var cream = new Color32(251, 248, 246, 255);
            for (int y = 0; y < 512; y++)
                for (int x = 0; x < 512; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(255.5f, 255.5f));
                    t.SetPixel(x, y, d < 64 ? (Color)new Color32(0, 0, 0, 0) : d < 69 ? (Color)new Color32(242, 116, 160, 255) : d < 77 ? (Color)new Color32(249, 214, 224, 255) : (Color)cream);
                }
            t.Apply(); return t;
        }

        void Intro()
        {
            float since = Time.unscaledTime - introAt, open = Mathf.Clamp01((since - 1.1f) / .7f);
            bool show = since < 1.8f;
            iris.enabled = show; introLogo.enabled = introTitle.enabled = show && open <= 0;
            if (!show) return;
            var size = stage.parent is RectTransform r ? r.rect.size : new Vector2(1600, 900);
            float radius = Mathf.Max(.5f, open * open * size.magnitude * .6f);
            float w = size.x * .125f / radius, h = size.y * .125f / radius;
            iris.uvRect = new UnityEngine.Rect(.5f - w / 2, .5f - h / 2, w, h);
        }

        RectTransform Panel(string image, float w, float h)
        {
            var r = new GameObject(image, typeof(RawImage)).GetComponent<RawImage>();
            r.transform.SetParent(transform, false); r.texture = Resources.Load<Texture2D>("NotaNova/ui/" + image);
            r.rectTransform.sizeDelta = new Vector2(w, h); r.gameObject.SetActive(false);
            return r.rectTransform;
        }

        Text TextIn(Transform parent, Vector2 pos, Vector2 size, int font)
        {
            var t = Label(pos, font); t.transform.SetParent(parent, false);
            t.rectTransform.anchoredPosition = pos; t.rectTransform.sizeDelta = size;
            return t;
        }

        void Click(Vector2 pos, Vector2 size, Action click, Color color, Transform parent = null)
        {
            var img = new GameObject("button", typeof(Image), typeof(Button)).GetComponent<Image>();
            img.transform.SetParent(parent != null ? parent : transform, false); img.color = color;
            img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = size;
            img.GetComponent<Button>().onClick.AddListener(() => { EventSystem.current.SetSelectedGameObject(null); click(); });
        }

        Text Label(Vector2 pos, int size)
        {
            var t = new GameObject("text", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(transform, false); t.raycastTarget = false;
            t.font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Arial" }, size);
            t.fontSize = size; t.alignment = TextAnchor.MiddleCenter;
            t.rectTransform.anchoredPosition = pos; t.rectTransform.sizeDelta = new Vector2(1400, 300);
            return t;
        }
    }
}