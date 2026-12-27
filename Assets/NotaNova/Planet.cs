// The home planet drawn live: a port of the idle pose in site/motion.js and site/expressions.js.
// Coordinates are the original 800 x 730 canvas, y pointing down.
#pragma warning disable UAL0010, UAL0013
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NotaNova
{
    [RequireComponent(typeof(CanvasRenderer))]
    class Planet : MaskableGraphic
    {
        class Orbit { public Color front, back, edge, rails, ring, outer, accent, dot, note, pad; }
        struct Tap { public float at; public Color color; }
        struct Heart { public float t, x, y, dir, r; }
        struct State { public float a, b, c, d, e, f, alpha; }

        const float Pi = Mathf.PI, Tau = Mathf.PI * 2;
        static Color Hex(int rgb, float alpha = 1) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);
        static readonly Color Ink = Hex(0x25252e), Gold = Hex(0xffcd56), White = Hex(0xfffdfd), Pure = Hex(0xffffff);

        // click order: rose, mint, gold
        static readonly Orbit[] Orbits =
        {
            new Orbit { front = Hex(0xff728e), back = Hex(0xffd1dc), edge = Hex(0xefd9e0), rails = Hex(0xf8edf2), ring = Hex(0xfaeff2),
                        outer = Hex(0xf9eff2), accent = Hex(0xf4d8e1), dot = Hex(0xffcad5), note = Hex(0x64dfc3), pad = Hex(0xd6f8ee) },
            new Orbit { front = Hex(0x57d8bd), back = Hex(0xbdeee3), edge = Hex(0xcfe8e4), rails = Hex(0xe8f6f3), ring = Hex(0xeaf7f4),
                        outer = Hex(0xecf7f5), accent = Hex(0xc9ebe2), dot = Hex(0xafeadd), note = Hex(0xff708d), pad = Hex(0xd6f8ee) },
            new Orbit { front = Hex(0xffcb51), back = Hex(0xffe6b8), edge = Hex(0xefe2cc), rails = Hex(0xf9f3e9), ring = Hex(0xfbf4e8),
                        outer = Hex(0xfaf5eb), accent = Hex(0xf5e3c5), dot = Hex(0xffe0a9), note = Hex(0x9484f7), pad = Hex(0xe9e5ff) }
        };

        float born, lastSky = -1e9f, lapStart, eyeX, eyeY, active;
        bool focused;
        int mood;
        readonly List<Tap> taps = new List<Tap>();
        readonly List<Heart> hearts = new List<Heart>();

        // petting: the face leans towards a pointer resting on it
        float stamp, pet, lean, up, pat, heat, nextHeart, offsetX, offsetY, faceX = 400, faceY = 361, pointerX = -2000, pointerY = -2000;
        bool inside, hadPointer;

        static float Now => Time.unscaledTime * 1000;

        protected override void OnEnable()
        {
            base.OnEnable();
            born = Now; lastSky = -1e9f; active = pet = lean = up = pat = heat = offsetX = offsetY = 0;
            focused = inside = hadPointer = false; taps.Clear(); hearts.Clear();
        }

        // hovering the start button turns the face towards it
        public void Focus(bool on) => focused = on;

        public void Pop() => Pop((mood + 1) % Orbits.Length);

        public void Pop(int next)
        {
            mood = next;
            float at = Now;
            if (taps.Count == 0 || at - taps[taps.Count - 1].at >= 30) taps.Add(new Tap { at = at, color = Orbits[mood].front });
        }

        void Update()
        {
            var pointer = Pointer.current;
            var box = rectTransform.rect;
            bool present = false;
            float tx = 0, ty = 0;
            pointerX = pointerY = -2000;
            if (pointer != null && box.width > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform, pointer.position.ReadValue(), null, out Vector2 local))
            {
                float u = (local.x - box.xMin) / box.width, v = (box.yMax - local.y) / box.height;
                tx = (float)System.Math.Tanh((u - .5f) * 2.5f);
                ty = (float)System.Math.Tanh((v - .5f) * 2.5f);
                present = u >= 0 && u <= 1 && v >= 0 && v <= 1;
                if (present) { pointerX = 800 * u; pointerY = 730 * v; }
            }
            float dt = Mathf.Clamp(Now - lastSky, 0, 62);
            float follow = 1 - Mathf.Exp(-dt / 150);
            eyeX += (tx - eyeX) * follow;
            eyeY += (ty - eyeY) * follow;
            active += ((focused ? 1 : 0) - active) * (1 - Mathf.Exp(-dt / 143));
            hadPointer = present;
            SetVerticesDirty();
        }

        // ---------------------------------------------------------------- canvas-like drawing

        VertexHelper mesh;
        State now;
        readonly Stack<State> saved = new Stack<State>();
        float unit = 1; // screen pixels per canvas unit before the current transform

        void Save() => saved.Push(now);
        void Restore() => now = saved.Pop();
        void Translate(float x, float y) { now.e += now.a * x + now.c * y; now.f += now.b * x + now.d * y; }
        void Scale(float x, float y) { now.a *= x; now.b *= x; now.c *= y; now.d *= y; }
        void Rotate(float r)
        {
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            float a = now.a * cos + now.c * sin, b = now.b * cos + now.d * sin;
            float c = now.c * cos - now.a * sin, d = now.d * cos - now.b * sin;
            now.a = a; now.b = b; now.c = c; now.d = d;
        }
        // width of one screen pixel in the current user space, used to soften edges
        float Soft => 1 / Mathf.Max(.0001f, unit * Mathf.Sqrt(Mathf.Abs(now.a * now.d - now.b * now.c)));

        int Vertex(Vector2 p, Color color, float coverage = 1)
        {
            float x = now.a * p.x + now.c * p.y + now.e, y = now.b * p.x + now.d * p.y + now.f;
            var box = rectTransform.rect;
            color.a *= now.alpha * coverage;
            mesh.AddVert(new Vector3(box.xMin + x / 800 * box.width, box.yMax - y / 730 * box.height), color, Vector2.zero);
            return mesh.currentVertCount - 1;
        }

        void Quad(int a, int b, int c, int d) { mesh.AddTriangle(a, b, c); mesh.AddTriangle(a, c, d); }

        // a filled shape whose whole outline can be seen from the centre
        void Fan(Vector2 centre, List<Vector2> outline, Color color)
        {
            int n = outline.Count, middle = Vertex(centre, color);
            float soft = Soft;
            var edge = new int[n]; var fade = new int[n];
            for (int i = 0; i < n; i++)
            {
                var out_ = (outline[i] - centre).normalized;
                edge[i] = Vertex(outline[i] - out_ * (soft * .5f), color);
                fade[i] = Vertex(outline[i] + out_ * (soft * .5f), color, 0);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                mesh.AddTriangle(middle, edge[i], edge[j]);
                Quad(edge[i], fade[i], fade[j], edge[j]);
            }
        }

        // one stroked polyline with round caps; colour may vary along it
        void Stroke(List<Vector2> points, float width, Color color, bool closed = false, System.Func<Vector2, Color> paint = null)
        {
            int n = points.Count;
            if (n < 2) return;
            float soft = Soft, half = width / 2;
            float inner = Mathf.Max(0, half - soft * .5f), outer = half + soft * .5f;
            var last = new int[4]; var first = new int[4]; var row = new int[4];
            for (int i = 0; i < n; i++)
            {
                var before = points[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)];
                var after = points[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)];
                var along = (after - before).normalized;
                var side = new Vector2(-along.y, along.x);
                var tint = paint == null ? color : paint(points[i]);
                row[0] = Vertex(points[i] + side * outer, tint, 0);
                row[1] = Vertex(points[i] + side * inner, tint);
                row[2] = Vertex(points[i] - side * inner, tint);
                row[3] = Vertex(points[i] - side * outer, tint, 0);
                if (i == 0) row.CopyTo(first, 0);
                else for (int k = 0; k < 3; k++) Quad(last[k], row[k], row[k + 1], last[k + 1]);
                row.CopyTo(last, 0);
            }
            if (closed) { for (int k = 0; k < 3; k++) Quad(last[k], first[k], first[k + 1], last[k + 1]); return; }
            Cap(points[0], points[0] - points[1], half, paint == null ? color : paint(points[0]));
            Cap(points[n - 1], points[n - 1] - points[n - 2], half, paint == null ? color : paint(points[n - 1]));
        }

        void Cap(Vector2 at, Vector2 outward, float half, Color color)
        {
            float soft = Soft, start = Mathf.Atan2(outward.y, outward.x) - Pi / 2;
            float inner = Mathf.Max(0, half - soft * .5f), outer = half + soft * .5f;
            int middle = Vertex(at, color), lastIn = 0, lastOut = 0;
            for (int i = 0; i <= 10; i++)
            {
                float angle = start + Pi * i / 10;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int a = Vertex(at + way * inner, color), b = Vertex(at + way * outer, color, 0);
                if (i > 0) { mesh.AddTriangle(middle, lastIn, a); Quad(lastIn, lastOut, b, a); }
                lastIn = a; lastOut = b;
            }
        }

        static List<Vector2> Oval(float x, float y, float rx, float ry, float from, float to, int count)
        {
            var points = new List<Vector2>(count + 1);
            for (int i = 0; i <= count; i++)
            {
                float angle = Mathf.Lerp(from, to, (float)i / count);
                points.Add(new Vector2(x + rx * Mathf.Cos(angle), y + ry * Mathf.Sin(angle)));
            }
            return points;
        }

        void Ellipse(float x, float y, float rx, float ry, float from, float to, float width, Color color)
        {
            float sweep = to - from;
            if (sweep <= .001f) return;
            int count = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(sweep, Tau) / Tau * (24 + Mathf.Max(rx, ry) * .4f)), 3, 180);
            if (sweep >= Tau - .001f)
            {
                var ring = Oval(x, y, rx, ry, 0, Tau, count);
                ring.RemoveAt(ring.Count - 1);
                Stroke(ring, width, color, true);
            }
            else Stroke(Oval(x, y, rx, ry, from, to, count), width, color);
        }

        void Arc(float x, float y, float r, Color color, float width, float from = 0, float to = Tau) =>
            Ellipse(x, y, r, r, from, to, width, color);

        void Disc(float x, float y, float r, Color color)
        {
            var points = Oval(x, y, r, r, 0, Tau, Mathf.Clamp((int)(12 + r * .6f), 16, 128));
            points.RemoveAt(points.Count - 1);
            Fan(new Vector2(x, y), points, color);
        }

        void Oblong(float x, float y, float rx, float ry, Color color)
        {
            var points = Oval(x, y, rx, ry, 0, Tau, 32);
            points.RemoveAt(points.Count - 1);
            Fan(new Vector2(x, y), points, color);
        }

        void Line(float x, float y, float u, float v, Color color, float width) =>
            Stroke(new List<Vector2> { new Vector2(x, y), new Vector2(u, v) }, width, color);

        static void Curve2(List<Vector2> to, Vector2 a, Vector2 c, Vector2 b, int count = 10)
        {
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count, s = 1 - t;
                to.Add(s * s * a + 2 * s * t * c + t * t * b);
            }
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            float s = 1 - t;
            return s * s * s * a + 3 * s * s * t * b + 3 * s * t * t * c + t * t * t * d;
        }

        void Star(float x, float y, float r, Color color, float turn = 0)
        {
            float s = r * .18f;
            Save(); Translate(x, y); Rotate(turn);
            var p = new List<Vector2>();
            Curve2(p, new Vector2(0, -r), new Vector2(s, -s), new Vector2(r, 0));
            Curve2(p, new Vector2(r, 0), new Vector2(s, s), new Vector2(0, r));
            Curve2(p, new Vector2(0, r), new Vector2(-s, s), new Vector2(-r, 0));
            Curve2(p, new Vector2(-r, 0), new Vector2(-s, -s), new Vector2(0, -r));
            Fan(Vector2.zero, p, color);
            Restore();
        }

        // ---------------------------------------------------------------- the scene

        static float Clamp01(float n) => Mathf.Clamp01(n);
        static float Beat(float ms, float begin, float duration) => .5f - .5f * Mathf.Cos(Pi * Clamp01((ms - begin) / duration));

        static float Step(float v, params float[] keys)
        {
            for (int i = 2; i < keys.Length; i += 2)
            {
                if (v > keys[i]) continue;
                float a = keys[i - 2], x = keys[i - 1], b = keys[i], y = keys[i + 1];
                float u = Mathf.Max(0, (v - a) / (b - a));
                return x + (y - x) * u * u * (3 - 2 * u);
            }
            return keys[keys.Length - 1];
        }

        float BounceAt(float ts)
        {
            while (taps.Count > 0 && ts - taps[0].at >= 620) taps.RemoveAt(0);
            float lift = 0;
            foreach (var tap in taps)
            {
                float age = ts - tap.at;
                lift = lift * (1 - Beat(age, 0, 240)) + Step(age, 0, 0, 80, -.18f, 250, 1, 450, -.14f, 620, 0);
            }
            return lift;
        }

        float OrbitPhase(float ts)
        {
            if (ts - lastSky > 500) lapStart = ts + 5400;
            lastSky = ts;
            float u = Clamp01((ts - lapStart) / 1900);
            if (u >= 1) lapStart = ts + 6200 + Random.value * 2400;
            return u * u * (3 - 2 * u);
        }

        void Express(float ts, float y)
        {
            float dt = Mathf.Clamp(ts - stamp, 1, 62); stamp = ts;
            float Approach(float v, float to, float s) => v + (to - v) * (1 - Mathf.Exp(-dt / s));
            float dx = pointerX - faceX, dy = pointerY - faceY;
            bool over = hadPointer && Mathf.Sqrt(dx * dx + dy * dy) < (inside ? 170 : 150) && active < .35f;
            if (over && !inside) { pat = .38f; nextHeart = ts + 100; }
            inside = over;
            pet = Approach(pet, over ? 1 : 0, over ? 99 : 223);
            pat *= Mathf.Exp(-dt / 355);
            if (pet < .001f) pet = 0;
            lean = Approach(lean, over ? Mathf.Clamp(dx / 125, -1, 1) : 0, 155);
            up = Approach(up, over ? Mathf.Clamp(dy / 125, -1, 1) : 0, 146);
            heat = pet * (.63f + .37f * pat);
            offsetX = -37 * active + 11 * lean;
            offsetY = 9 * up - 5 * heat + 4 * heat * Mathf.Sin(ts * .007f);
            faceX = 400 + offsetX;
            faceY = 361 + y + offsetY;
            if (over && ts >= nextHeart && hearts.Count < 6)
            {
                hearts.Add(new Heart { t = ts, x = faceX + 105 + Random.value * 54, y = faceY - 112,
                                       dir = Random.value > .5f ? 1 : -1, r = 9 + Random.value * 7 });
                nextHeart = ts + (pat > .32f ? 265 : 1290);
            }
        }

        // the happy closed eyes shown while being petted
        void Caress()
        {
            Save(); Translate(lean * 10, up * 7);
            float open = (pet - .43f) / .57f;
            foreach (int d in new[] { -1, 1 })
            {
                float x = 47 * d;
                var lid = new List<Vector2>();
                Curve2(lid, new Vector2(x - 16, -4), new Vector2(x, -4 - (21 + 4 * heat) * open), new Vector2(x + 16, -4), 16);
                lid.Add(new Vector2(x + 16, -4));
                Stroke(lid, 10, Hex(0xfffdfc));
                Oblong(77 * d, 19, 12 + open * 9, 5 + open * 7, Hex(0xff90ae));
                for (int i = -1; i <= 1; i++) { float a = d * 77 + i * 8; Line(a - 2, 22, a + 2, 15, Hex(0xffd1d6), 2.6f); }
            }
            var mouth = new List<Vector2>();
            Curve2(mouth, new Vector2(-18, 12), new Vector2(-12, 28), new Vector2(0, 14), 12);
            Curve2(mouth, new Vector2(0, 14), new Vector2(12, 28), new Vector2(18, 12), 12);
            mouth.Add(new Vector2(18, 12));
            Stroke(mouth, 6.6f, Pure);
            Restore();
        }

        void DrawHearts(float ts)
        {
            for (int i = hearts.Count - 1; i >= 0; i--)
            {
                var h = hearts[i];
                float u = (ts - h.t) / 1190;
                if (u >= 1) { hearts.RemoveAt(i); continue; }
                float r = h.r * Mathf.Min(1, u * 6) * (1 + .14f * Mathf.Sin(u * 8));
                if (r <= .01f) continue;
                Save(); now.alpha = Mathf.Min(1, (1 - u) * 3);
                Translate(h.x + h.dir * 16 * Mathf.Sin(u * 4) + u * 28, h.y - 101 * u);
                Rotate(.26f * h.dir + .16f * Mathf.Sin(5 * u));
                Scale(r, r);
                var p = new List<Vector2>();
                void Part(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
                {
                    for (int k = 0; k < 9; k++)
                        p.Add(Bezier(new Vector2(ax, ay), new Vector2(bx, by), new Vector2(cx, cy), new Vector2(dx, dy), k / 9f));
                }
                Part(0, 1, -.25f, .65f, -1.43f, -.07f, -.87f, -.77f);
                Part(-.87f, -.77f, -.56f, -1.11f, -.15f, -.89f, 0, -.55f);
                Part(0, -.55f, .15f, -.89f, .56f, -1.11f, .87f, -.77f);
                Part(.87f, -.77f, 1.43f, -.07f, .25f, .65f, 0, 1);
                Fan(Vector2.zero, p, Hex(0xff799b));
                Stroke(p, .27f, Pure, true);
                Restore();
            }
        }

        // the moving ribbon; the planet hides its far half
        void Ribbon(bool back, float phase, float end, Orbit orbit)
        {
            float head = end - Tau * phase, tail = head + (Pi + .14f - end);
            bool behind = Mathf.Sin(head) < 0;
            float motion = Mathf.Sin(Pi * phase);
            var col = orbit.front;
            float x = 336 * Mathf.Cos(head), y = 103 * Mathf.Sin(head);
            if (!back && motion > 0)
            {
                Save(); now.alpha *= motion;
                Ellipse(0, 0, 336, 103, 0, Pi, 21, orbit.back);
                Restore();
            }
            float from = back ? Mathf.Max(head, -Pi) : head < -Pi ? head : Mathf.Max(head, 0);
            float to = back ? Mathf.Min(tail, 0) : head < -Pi ? Mathf.Min(tail, -Pi) : tail;
            if (to > from)
            {
                var start = new Vector2(336 * Mathf.Cos(tail), 103 * Mathf.Sin(tail) * motion);
                var way = new Vector2(x, y * motion) - start;
                Color Paint(Vector2 p)
                {
                    float t = Clamp01(Vector2.Dot(p - start, way) / Mathf.Max(1, way.sqrMagnitude));
                    var c = col;
                    c.a = t < .37f ? Mathf.Lerp(.086f, .647f, t / .37f) : Mathf.Lerp(.647f, 1, (t - .37f) / .63f);
                    return c;
                }
                Stroke(Oval(0, 0, 336, 103, from, to, 96), 38 - 10 * motion, col, false, Paint);
            }
            if (back != behind) return;
            Save(); Translate(x, y);
            float size = 1 + .2f * Mathf.Min(0, Mathf.Sin(head)) + .055f * motion;
            Scale(size, size); Rotate(-Tau * phase);
            Disc(0, 0, 28, col);
            Arc(0, 0, 38, col, 5, -2.66f, 1.76f); Arc(0, 0, 38, col, 5, 1.98f, 2.14f); Arc(0, 0, 38, col, 5, 3.13f, 3.39f);
            Star(-3, -1, 14, White, .04f);
            Restore();
        }

        void NoteSatellite(float x, float y, Orbit orbit, float spin)
        {
            Save(); Translate(x, y);
            Disc(0, 0, 50, orbit.pad);
            Disc(-3, -8, 35 * .78f, orbit.note);
            for (int d = 0; d < 2; d++) Arc(-3, -8, 35, orbit.note, 35 * .102f, d * Pi + spin + .129f, (d + 1) * Pi + spin - .129f);
            Restore();
        }

        void HoldSatellite(float x, float y, float angle, Color col)
        {
            const float r = 26, len = 109;
            Save(); Translate(x, y); Rotate(angle);
            float h = r * .735f;
            var faded = col; faded.a = 0;
            var near = col; near.a = .906f;
            int a = Vertex(new Vector2(-len, -h), faded), b = Vertex(new Vector2(-len, h), faded);
            int c = Vertex(new Vector2(-len * .15f, -h), near), d = Vertex(new Vector2(-len * .15f, h), near);
            int e = Vertex(new Vector2(0, -h), col), f = Vertex(new Vector2(0, h), col);
            Quad(a, c, d, b); Quad(c, e, f, d);
            Disc(0, 0, r * .735f, col);
            Arc(0, 0, r, col, r * .115f, -2.1f, 2.1f); Arc(0, 0, r, col, r * .115f, -2.54f, -2.35f); Arc(0, 0, r, col, r * .115f, 2.35f, 2.54f);
            Restore();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!Application.isPlaying) return;
            mesh = vh;
            saved.Clear();
            now = new State { a = 1, d = 1, alpha = 1 };
            unit = rectTransform.rect.width / 800 * (canvas != null ? canvas.scaleFactor : 1);
            Sketch(Now);
        }

        // 0 = the title planet, 1 = the vinyl record in the library sleeve
        public float Trip;
        static float Ramp(float v, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, v));

        void Record(float mix)
        {
            Save(); now.alpha = mix;
            float r = Mathf.Lerp(199, 209, mix);
            Disc(faceX, faceY, r, White); Disc(faceX, faceY, r - 9, Ink);
            for (float g = 92; g < r - 18; g += 11) Arc(faceX, faceY, g, Hex(0x393944), 1.6f);
            Disc(faceX, faceY, 74 * mix, Hex(0xff829d));
            Arc(faceX, faceY, 60 * mix, White, 2, 1.1f, 2.6f);
            Disc(faceX, faceY, 24 * mix, Ink); Disc(faceX, faceY, 8 * mix, White);
            Arc(faceX, faceY, r - 36, White, 4, 5.35f, 5.95f);
            Restore();
        }

        void Sketch(float ts)
        {
            float t = (ts - born) / 1000, f = t * 60;
            float enter = Step(f, 0, .28f, 14, 1.12f, 22, .96f, 34, 1);
            float sway = Mathf.Max(0, t - 34f / 60) * Tau / 2.8f, bob = Mathf.Sin(sway), kick = BounceAt(ts);
            float y = Step(f, 0, 80, 13, -18, 23, 6, 34, 0) + 11 * bob - 31 * kick;
            float a = Step(f, 0, -32, 17, -6, 34, -13) * Pi / 180 + .04f * Mathf.Sin(sway * .8f) - .13f * kick;
            float fold = Ramp(Trip, .015f, .47f), mix = Ramp(Trip, .195f, .69f);
            float grow = Step(f, 3, 0, 37, 1) * (1 - fold), pull = 1 - .3f * fold;
            Express(ts, y);

            var orbit = Orbits[mood];
            var col = orbit.front;
            float angle = -.42f - .041f * Mathf.Sin(sway * .64f);
            float phase = OrbitPhase(ts);
            float end = .41f + .123f * Mathf.Sin(sway + .21f) - .17f * kick - .11f * active;
            float lift = Mathf.Pow(Mathf.Sin(Pi * Clamp01(phase / .46f)), 2);
            float drift = Mathf.Pow(Mathf.Sin(Pi * Clamp01((phase - .33f) / .59f)), 2);

            // behind the planet
            Save(); Translate(406, 360); Scale(pull, pull); now.alpha = grow;
            Save(); Translate(0, 8); Rotate(angle);
            Ellipse(0, 0, 363, 124, end - Tau, end, 3, orbit.edge);
            Ellipse(0, 0, 336, 103, Tau - Pi, Tau, 21, orbit.back);
            Restore();
            Save(); Translate(4, 7); Rotate(-.8f);
            for (int i = -1; i < 2; i++) { float h = i * 37; Line(-275, h, 272, h, orbit.rails, 8); }
            Restore();
            Arc(2, 9, 265, orbit.ring, 2, 3.92f, 3.92f + Tau); Arc(2, 9, 321, orbit.outer, 1.6f, .36f, .36f + 2.07f);
            Arc(2, 9, 265, orbit.accent, 3, 3.92f, 3.92f + 1.03f);
            for (int i = 0; i < 3; i++)
            {
                float d = 2.16f + i * .086f;
                Line(245 * Mathf.Cos(d), 245 * Mathf.Sin(d), 258 * Mathf.Cos(d), 258 * Mathf.Sin(d), Ink, 5);
            }
            float moon = .15f * Mathf.Sin(sway * .66f);
            float mx = 189 + moon * 90 + 14 * lift, my = -205 + moon * 50 - 52 * lift;
            NoteSatellite(mx, my, orbit, .7f + moon * 4);
            Arc(-254, 12 + 8 * bob, 11, col, 4);
            Disc(-199, -173 - 8 * bob, 7, Ink);
            Disc(206, 115 + bob * 15, 6, Ink); Disc(84, 248 + 14 * bob, 13, orbit.dot);
            Star(-43, -268 + 4 * bob, 14, Ink, .08f); Star(-253, -84 + 8 * bob, 21, Ink, .32f);
            Star(187, 177 + 16 * bob, 40, Gold, .17f - .12f * bob); Star(222, 142 + 16 * bob, 14, Ink);
            Restore();
            if (phase > 0)
            {
                Save(); now.alpha = grow; Translate(406, 368); Scale(pull, pull); Rotate(angle);
                Ribbon(true, phase, end, orbit);
                Restore();
            }

            Face(t, sway, bob, kick, enter, a * (1 - mix), col);
            if (mix > 0) Record(mix);

            // in front of the planet
            Save(); now.alpha = grow; Translate(406, 368); Scale(pull, pull); Rotate(angle);
            Ribbon(false, phase, end, orbit);
            Restore();
            Save(); now.alpha = grow;
            float dx = Mathf.Sin(.9f * sway) * 11;
            HoldSatellite(193 + dx - 12 * drift, 560 - 13 * bob + 58 * drift, -.57f, orbit.note);
            Star(118 - 32 * drift, 506 + 8 * bob - 55 * drift, 18, Gold, .1f); Star(687, 374 + bob * 7, 17, col, -.22f);
            foreach (var tap in taps)
            {
                float elapsed = ts - tap.at;
                if (elapsed <= 0 || elapsed >= 580) continue;
                float u = elapsed / 580;
                now.alpha = Beat(elapsed, 0, 42) * (1 - u) * (1 - u);
                Arc(faceX, faceY, 190 + 104 * (1 - Mathf.Pow(1 - u, 3)), tap.color, 9 * (1 - u) + .15f);
            }
            Restore();
            DrawHearts(ts);
        }

        void Face(float t, float sway, float bob, float kick, float enter, float a, Color col)
        {
            Save(); Translate(faceX, faceY);
            float sx = enter * (1 - .052f * kick + .025f * active);
            float sy = enter * enter / sx * (1 + .025f * active);
            Rotate(a + .09f * lean + .06f * pet * Mathf.Sin(stamp * .006f));
            Scale(sx, sy);
            Disc(0, 0, 199, White); Disc(0, 0, 165, Ink);
            // the two pen strokes of the rim
            for (int j = 0; j < 2; j++)
            {
                float head = j * Pi - .088f;
                Arc(0, 0, 185, Ink, 9, head - (Pi - .176f), head);
            }
            Arc(0, 0, 148, Hex(0x393944), 2, 3.65f, 4.51f); Arc(0, 0, 143, Hex(0x393944), 2, 3.66f, 4.43f);

            float joy = Beat(kick, .12f, .72f), caress = Beat(pet, .43f, .18f);
            // the eyes, cheeks and mouth follow the pointer together
            Save(); Translate(-6 + eyeX * 13, -13 + eyeY * 12);
            if (caress < 1)
            {
                Save(); now.alpha *= 1 - caress;
                float blink = Step(t % 5.2f, 0, 1, 2.44f, 1, 2.51f, 0, 2.62f, 1, 2.75f, 1, 2.82f, .15f, 2.9f, 1, 5.2f, 1);
                float open = blink * Clamp01(1 - pet / .43f), shut = 1 - Beat(open, 0, .32f);
                foreach (int d in new[] { -1, 1 })
                {
                    float wink = Mathf.Max(joy, d == 1 ? Beat(active, .69f, .28f) : 0) * (1 - Beat(pet, .12f, .31f));
                    float x = d * (46 + 11 * wink), h = 12 * open * (1 - wink), w = 10 * shut * (1 - wink);
                    float width = (16 - 8 * shut) * (1 - wink) + 12 * wink;
                    float mx = d * (46 - 9 * wink), my = -7 + wink;
                    // two segments with round ends make the round joint of a wink
                    Line(x - w, -7 - h - 12 * wink, mx, my, Pure, width);
                    Line(mx, my, x + w, -7 + h + 11 * wink, Pure, width);
                    Line(d * 72, 18, d * 91, 18, Hex(0xff97ac), 10);
                }
                Mouth(joy);
                Restore();
            }
            if (caress > 0)
            {
                now.alpha *= caress;
                Scale(1 + .04f * joy, 1 - .06f * joy);
                if (pet >= .43f) Caress();
            }
            Restore();

            Save(); Translate(-97, -150); Rotate(.2f + .08f * Mathf.Sin(sway));
            float r = 1 + .055f * bob + .15f * kick;
            Star(0, 0, r * 62, White); Star(0, 0, r * 50, Gold); Star(-58, -31, 15, col);
            Restore();
            Restore();
        }

        void Mouth(float joy)
        {
            const int n = 18;
            float lip = 11 + 3 * joy;
            Vector2 left = new Vector2(-14, lip), right = new Vector2(14, lip);
            var low = new List<Vector2>(); var high = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n;
                low.Add(Bezier(left, new Vector2(-11, 26 + 6 * joy), new Vector2(11, 26 + 6 * joy), right, u));
                high.Add(Bezier(left, new Vector2(-11, 26 - 12 * joy), new Vector2(11, 26 - 12 * joy), right, u));
            }
            for (int i = 0; i < n; i++)
                Quad(Vertex(high[i], Pure), Vertex(high[i + 1], Pure), Vertex(low[i + 1], Pure), Vertex(low[i], Pure));
            float width = 6 - 3 * joy;
            Stroke(low, width, Pure);
            Stroke(high, width, Pure);
        }
    }

    // the face turns to the start button while it is hovered, and the ring goes back to rose
    class PlanetFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Planet planet;
        public void OnPointerEnter(PointerEventData e) { planet.Focus(true); planet.Pop(0); }
        public void OnPointerExit(PointerEventData e) => planet.Focus(false);
    }
}