using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NotaNova
{
    public sealed class NotaNovaApp : MonoBehaviour
    {
        Library library;
        Font font;
        RectTransform home, lib, list, planet, dialog, guide, settings;
        int sortMode;
        bool moving;
        float jacketAt, wheelAt, scrollTo = -1;
        readonly System.Collections.Generic.List<Song> shown = new System.Collections.Generic.List<Song>();
        readonly System.Collections.Generic.Dictionary<string, Texture2D> covers = new System.Collections.Generic.Dictionary<string, Texture2D>();
        RectTransform record, quit, album;
        Text empty;
        Image tint; Text artist, best; Texture2D disc;
        readonly System.Collections.Generic.Dictionary<Song, RawImage> rows = new System.Collections.Generic.Dictionary<Song, RawImage>();
        RawImage sky, jacket;
        Text count, info, sub, status;
        InputField search, path;
        Song[] all = new Song[0];
        Song selected;
        bool busy;
        HomePlayer radio;
        bool inGame;
        static readonly Color Ink = new Color32(37, 37, 46, 255), Mute = new Color32(129, 129, 142, 255), Clear = new Color(0, 0, 0, 0);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("NotaNova").AddComponent<NotaNovaApp>();

        void Start()
        {
            disc = new Texture2D(128, 128) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                    disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(63.5f - Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)))));
            disc.Apply();
            Prefs.Apply();
            library = new Library(Application.persistentDataPath);
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Microsoft YaHei UI", "PingFang SC", "Arial" }, 24);
            BuildUI();
            Run(() => null);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Browse()
        {
            if (lib == null || !lib.gameObject.activeInHierarchy || busy) return;
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0;
            int step = wheel < 0 ? 1 : wheel > 0 ? -1 : 0;
            if (keys != null) step = keys.downArrowKey.wasPressedThisFrame ? 1 : keys.upArrowKey.wasPressedThisFrame ? -1 : step;
            if (step != 0 && shown.Count > 0 && Time.unscaledTime - wheelAt > .12f)
            {
                wheelAt = Time.unscaledTime;
                int i = Mathf.Clamp(shown.IndexOf(selected) + step, 0, shown.Count - 1);
                if (shown[i] != selected) Select(shown[i]);
                scrollTo = Mathf.Clamp(6 + i * 96 - 233, 0, Mathf.Max(0, list.sizeDelta.y - 558));
            }
            if (mouse != null && mouse.leftButton.isPressed) scrollTo = -1;
            if (scrollTo >= 0)
            {
                var at = list.anchoredPosition;
                at.y = Mathf.Lerp(at.y, scrollTo, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
                list.anchoredPosition = at;
                if (Mathf.Abs(at.y - scrollTo) < .5f) scrollTo = -1;
            }
        }

        void Update()
        {
            Browse();
            if (jacket != null)
            {
                float k = Curve.Back((Time.unscaledTime - jacketAt) / .35f);
                jacket.rectTransform.localScale = Vector3.one * (.88f + .12f * k);
                jacket.rectTransform.localEulerAngles = new Vector3(0, 0, -6 * (1 - k));
            }
            bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (!busy && escapePressed && home.gameObject.activeSelf) quit.gameObject.SetActive(!quit.gameObject.activeSelf);
            if (record != null && radio != null && radio.IsPlaying) record.Rotate(0, 0, -100 * Time.unscaledDeltaTime);
        }

        static void Bounce(Button hit, RawImage picture)
        {
            Curve.Center((RectTransform)picture.transform);
            hit.gameObject.AddComponent<Spring>().target = (RectTransform)picture.transform;
        }

        static void Enter(Component c, float delay) => c.gameObject.AddComponent<Appear>().delay = delay;

        // Layout uses the original page's 1440x810 top-left coordinates
        static RectTransform At(Transform parent, float x, float y, float w, float h)
        {
            var r = new GameObject("ui", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        RawImage Pic(Transform p, string name, float x, float y, float w, float h)
        {
            var img = At(p, x, y, w, h).gameObject.AddComponent<RawImage>();
            img.texture = Resources.Load<Texture2D>("NotaNova/ui/" + name);
            img.raycastTarget = false;
            return img;
        }

        Button Hit(Transform p, float x, float y, float w, float h, Action click, Color? color = null)
        {
            var r = At(p, x, y, w, h);
            r.gameObject.AddComponent<Image>().color = color ?? Clear;
            var b = r.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => click());
            return b;
        }

        Text Label(Transform p, string value, float x, float y, float w, float h, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = At(p, x, y, w, h).gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = value; t.color = Ink;
            t.alignment = align; t.supportRichText = false; t.raycastTarget = false;
            return t;
        }

        InputField Field(Transform p, float x, float y, float w, float h, string hint, Color bg)
        {
            var r = At(p, x, y, w, h);
            r.gameObject.AddComponent<Image>().color = bg;
            var text = Label(r, "", 12, 0, w - 24, h, 20);
            var ph = Label(r, hint, 12, 0, w - 24, h, 20);
            ph.color = Mute;
            var f = r.gameObject.AddComponent<InputField>();
            f.textComponent = text; f.placeholder = ph;
            return f;
        }

        void Page(bool library)
        {
            guide.gameObject.SetActive(false); settings.gameObject.SetActive(false);
            home.gameObject.SetActive(!library);
            lib.gameObject.SetActive(library);
            if (!library) tint.color = Clear;
            else if (radio.Current != null)
            {
                int i = shown.FindIndex(o => o.id == radio.Current.id);
                if (i >= 0)
                {
                    Select(shown[i]);
                    scrollTo = Mathf.Clamp(6 + i * 96 - 233, 0, Mathf.Max(0, list.sizeDelta.y - 558));
                }
                else if (selected != null) Select(selected);
            }
            sky.texture = Resources.Load<Texture2D>(library ? "NotaNova/ui/sky2" : "NotaNova/ui/sky");
        }

        // Port of the original's RecordTrip: one 800 ms clock that also runs backwards
        float trip;
        int heading;

        void Travel(bool toLibrary)
        {
            if (busy) return;
            heading = toLibrary ? 1 : 0;
            if (moving) return; // turning round halfway: the running trip follows
            if (all.Length == 0) { Page(toLibrary); return; }
            if (toLibrary) Burst(new Vector2(496, -470));
            StartCoroutine(RecordTrip(toLibrary));
        }

        static float Ramp(float v, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, v));
        static float Pulse(float v, float from, float to) =>
            v <= from || v >= to ? 0 : Mathf.Pow(Mathf.Sin(Mathf.PI * (v - from) / (to - from)), 2);

        class Part { public RectTransform rect; public CanvasGroup group; public Vector2 rest, offset; public float from, to, turn; }

        static Part Track(RectTransform r, float from, float to, float x, float y, float turn = 0)
        {
            var group = r.GetComponent<CanvasGroup>();
            if (group == null) group = r.gameObject.AddComponent<CanvasGroup>();
            return new Part { rect = r, group = group, rest = r.anchoredPosition, offset = new Vector2(x, -y), from = from, to = to, turn = turn };
        }

        // every library element gets the time window and drift it has in the original
        System.Collections.Generic.List<Part> Parts()
        {
            var parts = new System.Collections.Generic.List<Part>();
            int stagger = 0;
            foreach (RectTransform r in album)
            {
                if (r == record) parts.Add(Track(r, .9f, .99f, 0, 0));
                else if (r.anchoredPosition.y > -300) parts.Add(Track(r, .315f, .668f, -105, 23, -9));
                else { float q = Mathf.Min(stagger++, 4) * .045f; parts.Add(Track(r, .47f + q, .81f + q, 0, 25)); }
            }
            foreach (RectTransform r in lib)
            {
                if (r == album) continue;
                if (r.anchoredPosition.y > -110) parts.Add(Track(r, .28f, .66f, 21, -5));
                else parts.Add(Track(r, .51f, .81f, 72, -5));
            }
            int row = 0;
            foreach (RectTransform r in list)
            {
                if (r.anchoredPosition.y + list.anchoredPosition.y > 100) continue;
                float q = Mathf.Min(row++, 8) * .031f;
                parts.Add(Track(r, .53f + q, .816f + q, 77, 7));
            }
            return parts;
        }

        IEnumerator RecordTrip(bool toLibrary)
        {
            moving = true;
            var homeGroup = home.GetComponent<CanvasGroup>();
            var homeAppear = home.GetComponent<Appear>();
            var libAppear = lib.GetComponent<Appear>();
            var libGroup = lib.GetComponent<CanvasGroup>();
            homeAppear.enabled = libAppear.enabled = false;

            // turn the library on first so the selection and playing song are in place
            if (toLibrary) Page(true);
            home.gameObject.SetActive(true);
            lib.gameObject.SetActive(true);
            sky.texture = Resources.Load<Texture2D>("NotaNova/ui/sky2");
            // keep the arriving page invisible for the frame before the clock starts
            homeGroup.alpha = toLibrary ? 1 : 0;
            libGroup.alpha = toLibrary ? 0 : 1;
            yield return null;

            var art = planet.GetComponent<Planet>();
            art.Focus(false);
            int order = planet.GetSiblingIndex();
            var rest = planet.anchoredPosition;
            var pivot = planet.pivot;
            var face = new Vector2(991.6f, -410.7f);
            planet.SetParent(home.parent, false);
            planet.pivot = new Vector2(.5f, 1 - 361f / 730);
            planet.SetAsLastSibling();
            var fade = planet.GetComponent<CanvasGroup>();
            if (fade == null) fade = planet.gameObject.AddComponent<CanvasGroup>();
            homeGroup.blocksRaycasts = false;
            var homeRest = home.anchoredPosition;
            var parts = Parts();
            trip = toLibrary ? 0 : 1;
            libGroup.alpha = 1;

            while (true)
            {
                trip = Mathf.MoveTowards(trip, heading, Time.unscaledDeltaTime / .8f);
                float p = trip, travel = Ramp(p, .062f, .93f), wind = Pulse(p, 0, .24f), seat = Pulse(p, .745f, 1);
                float arc = Mathf.Sin(Mathf.PI * travel), stretch = 1 + .038f * wind + .018f * arc - .018f * seat;
                float zoom = Mathf.Lerp(1, .658f, Ramp(p, .115f, .87f));
                var move = new Vector2((400 - face.x) * travel + 15 * wind - 10 * seat,
                                       -((293 + face.y) * travel - 60 * arc + 9 * wind + 4 * seat));
                art.Trip = p;
                planet.anchoredPosition = face + move;
                planet.localScale = new Vector3(zoom * stretch, zoom / stretch, 1);
                fade.alpha = 1 - Ramp(p, .93f, 1);

                float gone = Ramp(p, .03f, .4f);
                homeGroup.alpha = 1 - gone;
                home.anchoredPosition = homeRest + new Vector2(-43, -10) * gone;
                foreach (var part in parts)
                {
                    if (part.rect == null) continue;
                    float a = Ramp(p, part.from, part.to);
                    part.group.alpha = a;
                    part.rect.anchoredPosition = part.rest + part.offset * (1 - a);
                    if (part.turn != 0) part.rect.localEulerAngles = new Vector3(0, 0, -part.turn * (1 - a));
                }
                if (p == heading) break;
                yield return null;
            }

            foreach (var part in parts)
            {
                if (part.rect == null) continue;
                part.rect.anchoredPosition = part.rest;
                part.group.alpha = 1;
            }
            art.Trip = 0;
            planet.SetParent(home, false);
            planet.SetSiblingIndex(order);
            planet.pivot = pivot;
            planet.anchoredPosition = rest;
            planet.localScale = Vector3.one;
            fade.alpha = 1;
            home.anchoredPosition = homeRest;
            homeGroup.alpha = 1; homeGroup.blocksRaycasts = true;
            moving = false;
            bool arrived = heading == 1;
            if (arrived) home.gameObject.SetActive(false);
            else { lib.gameObject.SetActive(false); sky.texture = Resources.Load<Texture2D>("NotaNova/ui/sky"); tint.color = Clear; }
            // only the hidden page gets its entrance back, so nothing on screen blinks
            homeAppear.enabled = arrived;
            libAppear.enabled = !arrived;
        }

        // the ring of little stars that leaves the start button
        void Burst(Vector2 at)
        {
            var colours = new Color32[] { new Color32(255, 111, 145, 255), new Color32(255, 205, 86, 255), new Color32(100, 222, 196, 255), new Color32(37, 37, 46, 255) };
            for (int i = 0; i < 14; i++)
            {
                var t = Label(home.parent, i % 4 == 3 ? "•" : "✦", 0, 0, 40, 40, 16 + i * 5 % 12, TextAnchor.MiddleCenter);
                t.color = colours[i % 4];
                t.rectTransform.pivot = Vector2.one * .5f;
                StartCoroutine(Fly(t, at, i * Mathf.PI * 2 / 14, 70 + i * 37 % 60));
            }
        }

        IEnumerator Fly(Text star, Vector2 at, float angle, float reach)
        {
            for (float time = 0; time < .5f; time += Time.unscaledDeltaTime)
            {
                float u = time / .5f;
                star.rectTransform.anchoredPosition = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach * Curve.Out(u);
                star.rectTransform.localScale = Vector3.one * (1 - u * u);
                yield return null;
            }
            Destroy(star.gameObject);
        }

        void BuildUI()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            sky = Pic(canvas.transform, "sky", 0, 0, 1440, 810);
            var root = At(canvas.transform, 0, 0, 1440, 810);
            var full = (RectTransform)sky.transform;
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one;
            full.pivot = Vector2.one * .5f; full.anchoredPosition = full.sizeDelta = Vector2.zero;
            foreach (var r in new[] { root })
            {
                r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f;
                r.anchoredPosition = Vector2.zero;
            }
            tint = At(root, -200, -200, 1840, 1210).gameObject.AddComponent<Image>();
            tint.color = Clear; tint.raycastTarget = false;
            home = At(root, 0, 0, 1440, 810);
            lib = At(root, 0, 0, 1440, 810);

            var art = At(home, 558, 20, 867, 790).gameObject.AddComponent<Planet>();
            art.raycastTarget = false;
            planet = art.rectTransform;
            // the eyes follow the pointer; a click moves on to the next colour
            Hit(home, 558, 20, 867, 790, () => art.Pop());
            Pic(home, "brandText", 46, 15, 222, 96);
            var logoRoot = At(home, 0, 0, 1440, 810);
            Enter(Pic(logoRoot, "logo", 111, 216, 559, 167), .08f);
            var startArea = At(home, 0, 0, 1440, 810);
            var start = Pic(startArea, "start", 186, 342, 412, 240);
            var startHit = Hit(startArea, 230, 420, 325, 105, () => Travel(true));
            var morph = startHit.gameObject.AddComponent<HoverAnim>();
            morph.picture = start; morph.frames = Frames.Load("start", 16);
            start.texture = morph.frames[0];
            startHit.gameObject.AddComponent<PlanetFocus>().planet = art;
            Enter(startArea, .18f);
            // wrap the start layer so its entrance animation and the playlist layout do not fight
            var startRoot = At(home, 0, 0, 1440, 810);
            startArea.SetParent(startRoot, false);
            radio = gameObject.AddComponent<HomePlayer>();
            radio.Init(library, () => all, home, font, logoRoot, startRoot);
            // heard on the title and in the library; other pages hold it where it is
            radio.Audible = () => !inGame && (home.gameObject.activeInHierarchy || lib.gameObject.activeInHierarchy);
            radio.Looping = () => lib.gameObject.activeInHierarchy;
            LogoButton.Make(home, "brandIdle", "exitHover", () => quit.gameObject.SetActive(true));

            Pic(lib, "brandText2", 46, 15, 391, 96);
            LogoButton.Make(lib, "brandIdle", "backHover", () => Travel(false));
            Pic(lib, "nav", 649, 22, 565, 82);
            Hit(lib, 850, 36, 165, 54, Import);
            Pic(lib, "tools", 820, 112, 558, 92);
            count = Label(lib, "曲库", 640, 135, 180, 50, 36);
            count.fontStyle = FontStyle.Bold;
            search = Field(lib, 880, 132, 236, 52, "搜索曲名 / 曲师", new Color32(244, 240, 243, 255));
            search.onValueChanged.AddListener(_ => Show());
            Hit(lib, 1223, 127, 62, 62, () => { if (all.Length > 0) Select(all[UnityEngine.Random.Range(0, all.Length)]); });
            Hit(lib, 1301, 127, 62, 62, () => Run(() => null));

            var view = At(lib, 631, 204, 744, 558);
            view.gameObject.AddComponent<Image>().color = Clear;
            view.gameObject.AddComponent<RectMask2D>();
            list = At(view, 0, 0, 744, 0);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = list; scroll.viewport = view; scroll.horizontal = false; scroll.scrollSensitivity = 0;
            var track = At(lib, 1365, 210, 5, 548);
            var thumb = At(track, 0, 0, 0, 0);
            thumb.pivot = Vector2.one * .5f;
            var thumbImage = thumb.gameObject.AddComponent<Image>();
            thumbImage.color = new Color32(247, 160, 184, 255);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = thumb; bar.targetGraphic = thumbImage; bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;

            empty = Label(lib, "导入含谱面和音乐的单曲 ZIP，开始游玩。", 631, 310, 744, 40, 21, TextAnchor.MiddleCenter);
            empty.color = Mute;
            album = At(lib, 0, 0, 1440, 810);
            record = (RectTransform)Pic(album, "record", 251, 144, 298, 298).transform;
            Curve.Center(record);
            At(album, 130, 149, 287, 287).gameObject.AddComponent<Image>().color = Color.white;
            jacket = Pic(album, "none", 130, 149, 287, 287);
            Curve.Center(jacket.rectTransform);
            Hit(album, 130, 149, 287, 287, () => radio.TogglePause());
            info = Label(album, "", 67, 454, 520, 48, 34, TextAnchor.MiddleCenter);
            info.fontStyle = FontStyle.Bold;
            sub = Label(album, "", 67, 544, 520, 30, 19, TextAnchor.MiddleCenter);
            sub.color = Mute;
            artist = Label(album, "", 67, 505, 520, 30, 22, TextAnchor.MiddleCenter);
            best = Label(album, "", 67, 586, 520, 30, 19, TextAnchor.MiddleCenter);
            best.supportRichText = true; artist.color = best.color = Mute;
            var go = Pic(album, "go", 266, 624, 122, 122);
            Bounce(Hit(album, 280, 638, 94, 94, () => Game(false)), go);
            var robot = Pic(album, "auto", 412, 638, 94, 94);
            Bounce(Hit(album, 426, 652, 66, 66, () => Game(true)), robot);
            Hit(album, 67, 742, 140, 28, () =>
            {
                if (selected == null || busy) return;
                var id = selected.id;
                Run(() => library.Remove(id) ? "已移到备份目录" : "这首曲目不能删除");
            });
            Label(album, "删除本地副本", 67, 742, 140, 28, 16, TextAnchor.MiddleCenter).color = Mute;

            var speaker = Pic(root, "sound", 1220, 17, 92, 92);
            // one click mutes menu sound; the artwork follows the mute and hover state
            var speakerHit = Hit(root, 1235, 32, 62, 62, () => { });
            var look = speakerHit.gameObject.AddComponent<SpeakerButton>();
            look.picture = speaker;
            speakerHit.onClick.AddListener(look.Flip);
            look.Refresh();
            Pic(root, "prefs", 1302, 17, 92, 92);
            status = Label(root, "", 700, 778, 1310, 30, 16);
            status.color = Mute;

            Hit(lib, 1040, 36, 165, 54, () => Overlay(guide));
            Hit(lib, 1145, 127, 62, 62, () => { sortMode = (sortMode + 1) % 2; status.text = sortMode == 0 ? "按曲名排序" : "按难度排序"; Show(); });

            guide = At(root, 0, 0, 1440, 810);
            guide.gameObject.AddComponent<RawImage>().texture = Resources.Load<Texture2D>("NotaNova/ui/guide");
            LogoButton.Make(guide, "brandIdle", "backHover", () => Page(true));
            Hit(guide, 569, 638, 302, 65, () => Page(true));

            settings = At(root, 0, 0, 1440, 810);
            settings.gameObject.AddComponent<RawImage>().texture = Resources.Load<Texture2D>("NotaNova/ui/sky");
            settings.gameObject.AddComponent<SettingsPage>().Init(font, () => Page(false));
            Hit(root, 1317, 32, 62, 62, () => { if (!busy) Overlay(settings); });

            dialog = At(root, 420, 340, 600, 140);
            dialog.gameObject.AddComponent<Image>().color = Color.white;
            path = Field(dialog, 20, 20, 560, 50, "单曲 ZIP 的完整路径", new Color32(244, 240, 243, 255));
            Hit(dialog, 150, 85, 140, 40, () => dialog.gameObject.SetActive(false), new Color32(234, 229, 232, 255));
            Label(dialog, "取消", 150, 85, 140, 40, 18, TextAnchor.MiddleCenter);
            Hit(dialog, 310, 85, 140, 40, () => { dialog.gameObject.SetActive(false); Install(path.text); }, new Color32(255, 186, 204, 255));
            Label(dialog, "导入", 310, 85, 140, 40, 18, TextAnchor.MiddleCenter);
            dialog.gameObject.SetActive(false);
            foreach (var top in new[] { speaker.transform, speakerHit.transform }) top.SetAsLastSibling();
            quit = At(root, -200, -200, 1840, 1210);
            quit.gameObject.AddComponent<Image>().color = new Color(.1f, .08f, .1f, .35f);
            var box = At(quit, 665, 430, 510, 349);
            Pic(box, "exit", 0, 0, 510, 349);
            Hit(box, 43, 254, 202, 57, () => quit.gameObject.SetActive(false));
            Hit(box, 265, 254, 202, 57, Quit);
            Enter(box, 0);
            quit.gameObject.SetActive(false);
            foreach (var page in new[] { home, lib, guide, settings }) Enter(page, 0);
            Page(false);
        }

        void Overlay(RectTransform page)
        {
            home.gameObject.SetActive(false); lib.gameObject.SetActive(false);
            guide.gameObject.SetActive(page == guide); settings.gameObject.SetActive(page == settings);
        }

        void Import()
        {
            if (busy) return;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Install(FileDialog.OpenZip());
#elif UNITY_ANDROID || UNITY_IOS
            ZipImporter.Pick(Install, message => status.text = message);
#else
            dialog.gameObject.SetActive(true);
#endif
        }

        void Install(string file)
        {
            file = file.Trim().Trim('"');
            if (file.Length == 0) return;
            var cache = Application.temporaryCachePath; // Unity paths are read on the main thread
            Run(() =>
            {
                var clean = ZipImporter.Clean(file, cache);
                try { return "已导入：" + library.Install(clean).title; }
                finally { Directory.Delete(Path.GetDirectoryName(clean), true); }
            });
        }

        Texture2D Cover(Song s)
        {
            if (!covers.TryGetValue(s.id, out var cached) || cached == null) covers[s.id] = cached = ReadCover(s);
            return cached;
        }

        Texture2D ReadCover(Song s)
        {
            if (string.IsNullOrEmpty(s.cover)) return null;
            var parts = new Uri(s.cover).AbsolutePath.Trim('/').Split('/');
            for (int i = 0; i < parts.Length; i++) parts[i] = Uri.UnescapeDataString(parts[i]);
            var file = library.Resolve(parts);
            if (file == null) return null;
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(file));
            return t;
        }

        void Select(Song s)
        {
            selected = s;
            if (s != null && lib.gameObject.activeInHierarchy) radio.Select(s);
            album.gameObject.SetActive(s != null);
            empty.gameObject.SetActive(all.Length == 0);
                        jacket.texture = s == null ? null : Cover(s);
            jacket.enabled = jacket.texture != null;
            jacketAt = Time.unscaledTime;
            info.text = s?.title ?? "";
            foreach (var pair in rows) pair.Value.texture = Resources.Load<Texture2D>(pair.Key == s ? "NotaNova/ui/rowSel" : "NotaNova/ui/row");
            artist.text = s?.artist ?? "";
            sub.text = s == null ? "" : $"谱师 {s.charter}  {s.bpm:0.##} BPM  {(int)s.duration / 60}:{(int)s.duration % 60:00}";
            var score = s == null ? -1 : PlayerPrefs.GetInt("best." + s.id, -1);
            best.text = s == null ? "" : "<color=#f59a3c>★</color> 最高分 " + (score < 0 ? "—" : score.ToString("0000000"));
            int cleared = s == null ? 0 : Mathf.Max(PlayerPrefs.GetInt("tier." + s.id, 0), score == 1000000 ? 2 : 0);
            if (cleared > 0) best.text += cleared == 2 ? "  <color=#ff8c32>ALL PERFECT</color>" : "  <color=#14beaa>FULL COMBO</color>";
            // soft background tint taken from the jacket, like the original
            var average = new Color(1, 1, 1, 0);
            if (jacket.texture is Texture2D art)
            {
                var pixels = art.GetPixels32();
                float r = 0, g = 0, blue = 0; int n = 0;
                for (int i = 0; i < pixels.Length; i += 97) { r += pixels[i].r; g += pixels[i].g; blue += pixels[i].b; n++; }
                if (n > 0 && art.width > 1) average = new Color(r / n / 255, g / n / 255, blue / n / 255, .1f);
            }
            tint.color = average;
        }

        readonly System.Collections.Generic.List<Texture2D> thumbs = new System.Collections.Generic.List<Texture2D>();

        void Show()
        {
            foreach (Transform child in list) Destroy(child.gameObject);
                        rows.Clear();
            shown.Clear();
            var key = search.text.Trim();
            float y = 6;
            if (sortMode == 0) Array.Sort(all, (a, b) => string.Compare(a.title, b.title, StringComparison.CurrentCulture));
            else Array.Sort(all, (a, b) => Level(b).CompareTo(Level(a)));
            foreach (var s in all)
            {
                if ((s.title + " " + s.artist).IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var song = s;
                shown.Add(song);
                var row = Hit(list, 8, y, 723, 91, () => Select(song)).transform;
                var back = Pic(row, song == selected ? "rowSel" : "row", 0, 0, 723, 91);
                rows[song] = back;
                Enter(row, Mathf.Min((y - 6) / 96, 8) * .04f);
                var cover = Cover(song);
                if (cover != null)
                {
                                        var mask = At(row, 11, 14, 63, 63).gameObject.AddComponent<RawImage>();
                    mask.texture = disc; mask.raycastTarget = false;
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    var img = At(mask.transform, 0, 0, 63, 63).gameObject.AddComponent<RawImage>();
                    img.texture = cover; img.raycastTarget = false;
                }
                Label(row, song.title, 94, 17, 500, 32, 23).fontStyle = FontStyle.Bold;
                Label(row, song.artist, 94, 49, 500, 26, 19).color = Mute;
                Label(row, "Lv." + (string.IsNullOrEmpty(song.level) ? "—" : song.level), 480, 15, 195, 34, 28, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
                var time = Label(row, $"{(int)song.duration / 60}:{(int)song.duration % 60:00}", 480, 49, 195, 26, 19, TextAnchor.MiddleRight);
                time.color = Mute;
                var top = PlayerPrefs.GetInt("best." + song.id, -1);
                if (top >= 0)
                {
                    var letters = top == 1000000 ? "SSS" : top >= 980000 ? "SS" : top >= 950000 ? "S" : top >= 900000 ? "A" : top >= 800000 ? "B" : "C";
                    for (int i = 0; i < letters.Length; i++)
                        Pic(row, "grade" + letters[i], 575 - (letters.Length - i) * 22, 12, 47, 58);
                }
                int tier = Mathf.Max(PlayerPrefs.GetInt("tier." + song.id, 0), top == 1000000 ? 2 : 0);
                if (tier > 0)
                {
                    var mark = Label(row, tier == 2 ? "AP" : "FC", 430, 22, 60, 30, 24, TextAnchor.MiddleRight);
                    mark.color = tier == 2 ? new Color32(255, 140, 50, 255) : new Color32(20, 190, 170, 255);
                    mark.fontStyle = FontStyle.BoldAndItalic;
                    mark.gameObject.AddComponent<Outline>().effectColor = Color.white;
                }
                y += 96;
            }
            list.sizeDelta = new Vector2(744, y + 6);
            count.text = $"曲库 {all.Length:00}";
        }

        static float Level(Song s) => float.TryParse(s.level, out var v) ? v : 0;

        void Game(bool auto)
        {
            if (selected == null || busy) return;
            busy = true;
            inGame = true;
            EventSystem.current.SetSelectedGameObject(null);
            new GameObject("Player").AddComponent<Player>().Begin(library, selected, auto, () => { busy = false; inGame = false; Show(); Select(selected); });
        }

        // Runs file work off the main thread, then refreshes the list.
        async void Run(Func<string> work)
        {
            if (busy) return;
            busy = true;
            status.text = "处理中…";
            try
            {
                string message = await Task.Run(work);
                Song[] songs = await Task.Run(() => library.List());
                if (this == null) return;
                if (message != null)
                {
                    foreach (var t in covers.Values) Destroy(t);
                    covers.Clear();
                    jacket.texture = null;
                }
                all = songs;
                Show();
                Select(Array.Find(songs, o => o.id == selected?.id) ?? (songs.Length > 0 ? songs[0] : null));
                status.text = message ?? "";
            }
            catch (Exception e)
            {
                if (this != null) status.text = e.Message;
            }
            finally { busy = false; }
        }

    }
}