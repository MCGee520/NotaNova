// Port of bloom() and its spark table from play/stage.js
#pragma warning disable UAL0010, UAL0013
using UnityEngine;

namespace NotaNova
{
    static class HitFx
    {
        // kind, angle, range, life, width, delay, spin
        static readonly (string kind, float a, float range, float life, float w, float delay, float spin)[] Sparks =
        {
            ("star",.24f,144,320,33,0,.55f), ("dash",-.44f,155,242,31,0,-.09f), ("seed",.78f,118,283,12,13,.09f), ("star",-.12f,130,345,24,16,-.74f),
            ("dash",-.64f,145,226,29,15,.07f), ("bubble",.68f,159,347,17,21,-.12f), ("seed",-.06f,178,351,10,33,-.12f), ("dash",.27f,134,228,32,18,.12f),
            ("bubble",-.92f,111,326,16,12,.09f), ("seed",.93f,146,289,12,9,-.12f), ("star",.56f,170,389,21,26,.61f), ("star",-.79f,174,378,26,18,-.58f),
            ("dash",-.33f,192,306,23,29,-.08f), ("seed",-.57f,155,361,9,22,.12f)
        };
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> art = new System.Collections.Generic.Dictionary<string, Texture2D>();
        public static Texture2D Art(string name)
        {
            if (!art.TryGetValue(name, out var t) || t == null) art[name] = t = Resources.Load<Texture2D>("NotaNova/fx/" + name);
            return t;
        }

        public delegate void Painter(Texture tex, Vector2 p, float w, float h, float degrees, Color color);

        // p is in stage units (y up); axis is the lane angle in degrees; age in milliseconds
        public static void Bloom(Painter draw, Vector2 p, float age, Color c, float axis, int seed, bool light, bool accent, bool release)
        {
            if (age < 0) return;
            Color Fade(float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
            float ms = light ? 135 : release ? 172 : accent ? 228 : 196;
            if (age < ms)
            {
                float u = age / ms, r = 102 + (light ? 40 : accent ? 121 : 88) * (1 - Mathf.Pow(1 - u, 2.9f));
                draw(Art("ring"), p, r, r, 0, Fade(Mathf.Pow(1 - u, 1.52f) * (light ? .67f : 1)));
                if (!light)
                {
                    float h = r + 12 + 37 * u;
                    draw(Art("halo"), p, h, h, axis + (.18f - .45f * u) * Mathf.Rad2Deg, Fade(.86f * Mathf.Pow(1 - u, 1.25f)));
                }
            }
            int count = light ? 3 : release ? 6 : accent ? 14 : 10;
            float mirrored = seed % 2 == 1 ? -1 : 1, scale = light ? .63f : release ? .84f : accent ? 1.04f : .92f;
            float clock = age * (light ? 1.62f : release ? 1.32f : 1);
            for (int i = 0; i < count; i++)
            {
                var s = Sparks[i];
                float u = (clock - s.delay) / s.life;
                if (u < 0 || u >= 1) continue;
                float side = (i % 2 == 0 ? 1 : -1) * mirrored;
                float glide = u * (2 - u), push = (1 - Mathf.Pow(1 - u, 5)) * .63f + glide * .37f;
                // the original works clockwise with y down: negate the angle and the sine
                float angle = -axis * Mathf.Deg2Rad + (side < 0 ? Mathf.PI : 0) + side * (s.a + ((seed + i * 3) % 9 - 4) * .023f + s.spin * .13f * glide);
                float r = 50 + (s.range * scale - 50) * push;
                float width = s.w * scale * (.5f + Mathf.Min(1, u * 9) * .63f) * (1 - u * u);
                float height = s.kind == "dash" ? Mathf.Min(width * 1.5f, 28 * scale) : width;
                float fade = (1 - u * u) * (1 - u * .44f) * (light ? .8f : 1);
                if (width < 2 || fade < .04f) continue;
                var at = p + new Vector2(Mathf.Cos(angle) * r, -Mathf.Sin(angle) * r - 8 * u * u);
                float turn = s.kind == "star" ? angle + s.spin * push : angle;
                draw(Art(s.kind), at, width, height, -turn * Mathf.Rad2Deg, Fade(fade));
            }
        }
    }
}
