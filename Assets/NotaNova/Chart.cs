// Port of play/player.js (compileChart, Judge) and the evaluator in play/stage.js
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace NotaNova
{
    public class Ev { public float start, end, a, b; public int ease; public bool bez; public Vector2[] path; public Color ca, cb; }

    public class Layer
    {
        public List<Ev> move, rot, col, sx, sy, sc;
        public Vector2 pos; public float angle, scaleX, scaleY, scale; public Color color;
        static float F(XElement e, string k, float d = 0) =>
            float.TryParse((string)e?.Element(k), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
        public static float Num(XElement e, string k, float d = 0) => F(e, k, d);
        public static Color Hex(string s, Color d)
        {
            if (string.IsNullOrEmpty(s)) return d;
            return ColorUtility.TryParseHtmlString("#" + s.TrimStart('#'), out var c) ? c : d;
        }
        static Vector2[] Path(XElement e)
        {
            var list = new List<Vector2>();
            foreach (var part in ((string)e.Element("_pos") ?? "").Split(new[] { '(' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var n = part.TrimEnd(')', ' ').Split(',');
                if (n.Length > 1) list.Add(new Vector2(float.Parse(n[0], CultureInfo.InvariantCulture), float.Parse(n[1], CultureInfo.InvariantCulture)));
            }
            if (list.Count == 0) list.Add(Vector2.zero);
            return list.ToArray();
        }
        List<Ev> Events(XElement o, string key, string field) =>
            (o.Element("eventList")?.Element(key)?.Elements() ?? Enumerable.Empty<XElement>()).Select(e =>
            {
                var ev = new Ev { start = F(e, "startTime"), ease = (int)F(e, "type"), a = F(e, "start" + field), b = F(e, "end" + field) };
                ev.end = F(e, "endTime", ev.start);
                if (key == "moveEvents") { ev.path = Path(e); var p = (string)e.Element("pathType"); ev.bez = !string.IsNullOrEmpty(p) && p != "0" && p != "false"; }
                if (key == "colorModifyEvents") { ev.ca = Hex((string)e.Element("_startcolor"), color); ev.cb = Hex((string)e.Element("_endcolor"), ev.ca); }
                return ev;
            }).OrderBy(e => e.start).ToList();
        public void Read(XElement o)
        {
            color = Hex((string)o.Element("_color"), Color.white);
            pos = Path(o)[0]; angle = F(o, "angle");
            scaleX = F(o, "scaleX", 1); scaleY = F(o, "scaleY", 1); scale = F(o, "scale", 1);
            move = Events(o, "moveEvents", ""); rot = Events(o, "rotateEvents", "Angle"); col = Events(o, "colorModifyEvents", "");
            sx = Events(o, "scaleXEvents", "Scale"); sy = Events(o, "scaleYEvents", "Scale"); sc = Events(o, "scaleEvents", "Scale");
        }
        static Ev At(List<Ev> list, float t)
        {
            int lo = 0, hi = list.Count;
            while (lo < hi) { int m = (lo + hi) / 2; if (list[m].start <= t) lo = m + 1; else hi = m; }
            return lo > 0 ? list[lo - 1] : null;
        }
        static float U(Ev e, float t) => t >= e.end ? 1 : Ease(e.ease, (t - e.start) / (e.end - e.start));
        static float Val(List<Ev> l, float t, float d) { var e = At(l, t); return e == null ? d : e.a + (e.b - e.a) * U(e, t); }
        public float Angle(float t) => Val(rot, t, angle);
        public float ScaleX(float t) => Val(sx, t, scaleX) * Val(sc, t, scale);
        public float ScaleY(float t) => Val(sy, t, scaleY) * Val(sc, t, scale);
        public Color Tint(float t) { var e = At(col, t); return e == null ? color : Color.LerpUnclamped(e.ca, e.cb, U(e, t)); }
        public Vector2 Pos(float t)
        {
            var e = At(move, t);
            if (e == null) return pos;
            float u = U(e, t); var p = e.path; int n = p.Length;
            if (n == 1 || u == 1) return p[n - 1];
            if (!e.bez) { int i = Mathf.Clamp(Mathf.FloorToInt(u * (n - 1)), 0, n - 2); return Vector2.LerpUnclamped(p[i], p[i + 1], u * (n - 1) - i); }
            var a = (Vector2[])p.Clone();
            for (int k = n - 1; k > 0; k--) for (int i = 0; i < k; i++) a[i] = Vector2.LerpUnclamped(a[i], a[i + 1], u);
            return a[0];
        }
        static float Bounce(float t)
        {
            const float n = 7.5625f, d = 2.75f;
            if (t < 1 / d) return n * t * t;
            if (t < 2 / d) { t -= 1.5f / d; return n * t * t + .75f; }
            if (t < 2.5f / d) { t -= 2.25f / d; return n * t * t + .9375f; }
            t -= 2.625f / d; return n * t * t + .984375f;
        }
        static float Ease(int k, float x)
        {
            if (k == 0) return x;
            int j = (k - 1) / 3, m = (k - 1) % 3;
            if (j == 0) return m == 0 ? 1 - Mathf.Cos(x * Mathf.PI / 2) : m == 1 ? Mathf.Sin(x * Mathf.PI / 2) : .5f - .5f * Mathf.Cos(Mathf.PI * x);
            if (x == 0 || x == 1) return x;
            float Into(float u)
            {
                if (j <= 4) return Mathf.Pow(u, j + 1);
                if (j == 5) return Mathf.Pow(2, 10 * (u - 1));
                if (j == 6) return 1 - Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
                if (j == 7) { float v = 1.70158f * (m == 2 ? 1.525f : 1); return (v + 1) * u * u * u - v * u * u; }
                if (j == 8) return -Mathf.Pow(2, 10 * u - 10) * Mathf.Sin((10 * u - 10 - (m == 2 ? 1.125f : .75f)) * 2 * Mathf.PI / (m == 2 ? 4.5f : 3));
                return j == 9 ? 1 - Bounce(1 - u) : u;
            }
            return m == 0 ? Into(x) : m == 1 ? 1 - Into(1 - x) : x < .5f ? Into(2 * x) * .5f : 1 - Into(2 - 2 * x) * .5f;
        }
    }

    public class Note { public float time, end, speed, life; public int type, line; public bool fake, caught; public Color color; public string result; }
    public class Art : Layer { public string name; public float layer, order, start, finish; public Note link; public bool stripe; }

    public class Chart
    {
        public List<Layer> lanes = new List<Layer>();
        public List<Note> notes = new List<Note>(), real;
        public List<Art> art = new List<Art>();

        public static Chart Load(string file)
        {
            XElement root;
            using (var s = File.OpenRead(file))
            {
                if (s.ReadByte() != 239) s.Position = 0; else s.Position = 3;
                using (var r = JsonReaderWriterFactory.CreateJsonReader(s, XmlDictionaryReaderQuotas.Max)) root = XElement.Load(r);
            }
            var c = new Chart();
            var refs = new Dictionary<string, Note>();
            foreach (var l in root.Element("judgelineList").Elements())
            {
                int i = c.lanes.Count;
                var lane = new Layer(); lane.Read(l); c.lanes.Add(lane);
                var speeds = (l.Element("regionalSpeedEvent")?.Elements() ?? Enumerable.Empty<XElement>())
                    .Select(e => new Vector2(float.Parse((string)e.Attribute("item") ?? e.Name.LocalName, CultureInfo.InvariantCulture),
                        float.TryParse(e.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 1))
                    .OrderBy(v => v.x).ToList();
                foreach (var e in l.Element("noteList")?.Elements() ?? Enumerable.Empty<XElement>())
                {
                    var n = new Note { line = i, time = Layer.Num(e, "time"), type = (int)Layer.Num(e, "type"), fake = (string)e.Element("fake") == "true", color = Layer.Hex((string)e.Element("_color"), Color.white) };
                    n.end = n.time + (n.type == 2 ? Mathf.Max(0, Layer.Num(e, "duration")) : 0);
                    float region = 1; foreach (var v in speeds) if (v.x <= n.time) region = v.y;
                    var side = (string)e.Element("lineSide");
                    n.speed = region * Layer.Num(e, "speed", 10) * .1f * (side == "true" || side == "1" ? -1 : 1);
                    n.life = Mathf.Max(0, Layer.Num(e, "livingTime", 2000));
                    c.notes.Add(n);
                    refs[(i + 1) + "_" + (string)e.Element("time")] = n;
                }
            }
            c.notes = c.notes.OrderBy(n => n.time).ToList();
            c.real = c.notes.Where(n => !n.fake).ToList();
            if (c.real.Count == 0) throw new InvalidDataException("这张谱面还没有可打的音符");
            foreach (var e in (root.Element("performImgList")?.Elements() ?? Enumerable.Empty<XElement>()).Reverse())
            {
                var a = new Art { name = (string)e.Element("path"), layer = Layer.Num(e, "layer"), order = Layer.Num(e, "sortingOrder"), start = Layer.Num(e, "startTime"), finish = Layer.Num(e, "endTime", float.MaxValue) };
                a.Read(e);
                var key = ((string)e.Element("name") ?? "").Split(new[] { '_' }, 2);
                if (a.layer >= 2 && key.Length == 2 && (key[0] == "Core" || key[0] == "Straw" || key[0] == "Inlay") && refs.TryGetValue(key[1], out a.link)) a.stripe = key[0] == "Straw";
                c.art.Add(a);
            }
            c.art = c.art.OrderBy(a => a.layer).ThenBy(a => a.order).ToList();
            return c;
        }
    }

    public class Judge
    {
        const float PERFECT = 80, GOOD = 120, BAD = 150;
        readonly List<Note> notes; readonly bool auto; readonly Action<Note, string> onHit;
        readonly HashSet<int> contacts = new HashSet<int>();
        readonly List<Note> holds = new List<Note>(), waiting = new List<Note>();
        int start; float? emptyAt; float heldSince = float.PositiveInfinity;
        public int perfect, good, bad, miss, combo, streak, score;

        public Judge(Chart c, bool autoPlay, Action<Note, string> hit)
        {
            notes = c.real; auto = autoPlay; onHit = hit;
            foreach (var n in c.notes) { n.result = null; n.caught = false; }
        }
        void Award(string kind)
        {
            if (kind == "perfect") perfect++; else if (kind == "good") good++; else if (kind == "bad") bad++; else miss++;
            streak = kind == "miss" || kind == "bad" ? 0 : streak + 1;
            combo = Math.Max(combo, streak);
            float unit = 1e6f / notes.Count;
            score = (int)Math.Round((float)(unit * perfect + unit * .5f * good));
        }
        void Feedback(Note n, string kind) { n.result = kind; onHit(n, kind); }
        void Sustain(float now)
        {
            foreach (var h in holds.ToArray())
            {
                if (emptyAt.HasValue && emptyAt < h.end - BAD) { holds.Remove(h); Award("miss"); Feedback(h, "miss"); }
                else if (now >= h.end - BAD) { holds.Remove(h); Award(h.result); }
                else if (!auto && contacts.Count == 0) { holds.Remove(h); Award("miss"); Feedback(h, "miss"); }
            }
        }
        void Scan(float now, bool down)
        {
            foreach (var n in waiting.ToArray()) if (now >= n.time) { waiting.Remove(n); Feedback(n, "perfect"); }
            Sustain(now);
            for (int j = start; j < notes.Count; j++)
            {
                var n = notes[j]; float dt = now - n.time;
                if (dt < (auto ? 0 : -BAD)) break;
                if (n.result != null || n.caught) continue;
                if (n.type == 1 && (auto || contacts.Count > 0 && dt > -BAD && heldSince < n.time + BAD))
                {
                    n.caught = true; Award("perfect");
                    if (dt < 0) waiting.Add(n); else Feedback(n, "perfect");
                }
                else if (!auto && dt > BAD) { Award("miss"); Feedback(n, "miss"); }
                else if (n.type != 1 && (auto || down && (n.type == 0 || Math.Abs(dt) < BAD)))
                {
                    down = false;
                    float d = auto ? 0 : Math.Abs(dt);
                    var kind = d <= PERFECT ? "perfect" : d <= GOOD ? "good" : "bad";
                    if (n.end > n.time && now < n.end - BAD) holds.Add(n); else Award(kind);
                    Feedback(n, kind);
                }
            }
            while (start < notes.Count && (notes[start].result != null || notes[start].caught)) start++;
        }
        public void Advance(float now) => Scan(now, false);
        public void Press(int id, float now)
        {
            if (auto || contacts.Contains(id)) return;
            if (contacts.Count == 0) heldSince = now;
            if (emptyAt.HasValue && now - emptyAt > 1000f / 60) Sustain(now);
            emptyAt = null; contacts.Add(id); Scan(now, true);
        }
        public void Release(int id, float now)
        {
            if (!contacts.Contains(id)) return;
            Advance(now); contacts.Remove(id);
            if (contacts.Count == 0) emptyAt = now;
        }
        public void Freeze() { contacts.Clear(); emptyAt = null; }
        public void Reconnect(int id) { if (!auto) contacts.Add(id); }
    }
}
