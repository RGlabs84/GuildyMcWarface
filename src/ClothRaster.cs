using System;
using System.Collections.Generic;

namespace GuildyMcWarface
{
    /// <summary>An sRGB colour, 8 bits a channel. Free of UnityEngine so an off-game harness can run the raster below.</summary>
    public struct Dye : IEquatable<Dye>
    {
        public byte R, G, B;

        public Dye(byte r, byte g, byte b) { R = r; G = g; B = b; }

        public string Hex => $"#{R:X2}{G:X2}{B:X2}";

        public bool Equals(Dye o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object o) => o is Dye d && Equals(d);
        public override int GetHashCode() => (R << 16) | (G << 8) | B;
    }

    /// <summary>
    /// Paints the standard's banner (OP_Banner) from a painter's design (B19), in plain C# so the game and an off-game
    /// harness run the same code. Pixel buffers are RGBA, 4 bytes a pixel, row 0 at the BOTTOM (v = 0): Unity's order.
    ///
    /// The banner's albedo was approved by the owner as it is (art/textures/op_banner_d.png, made by
    /// art/blender/op_textures.py banner()): pale linen with a raven head in dark ink, two side stripes, a top band and three
    /// lozenges, all multiplied by the cloth colour. Nothing of that art is replaced by new art here. The painter:
    ///   - multiplies the linen by the pattern's two colours (as the plain colour already multiplies it), so the weave, the
    ///     grime at the foot and the folds stay; the stripes, band and lozenges stay dark ink, as approved;
    ///   - lifts the raven's ink off the linen once per texture (<see cref="Prepare"/>), so the emblem can be recoloured,
    ///     resized, swapped for another of Sailwright's emblems, or left off. The linen under the raven is taken from the
    ///     same columns a quarter of the banner lower: the weave has 216 threads up the cloth, so a quarter is 54 threads,
    ///     an even number, and the over-and-under of the weave lines up exactly (its brightness is matched by a smooth level).
    /// </summary>
    public static class ClothRaster
    {
        // Where things sit on the banner, in texture fractions (op_textures.py banner(): the raven polygon at scale 1.55,
        // centred on u 0.5, v 0.66; the side stripes at |u - 0.5| 0.40 to 0.435; the lozenges at v 0.475).
        public const float CentreU = 0.5f, CentreV = 0.66f;
        public const float Aspect = 1.2f / 2.69f;                       // the banner's width over its height, in metres
        private const float RegionU0 = 0.105f, RegionU1 = 0.895f;       // inside the side stripes
        private const float RegionV0 = 0.505f, RegionV1 = 0.815f;       // above the lozenges, below the top band
        private const float InkToLinen = 0.16f;                         // the ink (36,30,28) over the clean linen (~208)

        /// <summary>The emblem box's width as a fraction of the banner's, small / medium / large.</summary>
        private static readonly float[] EmblemBox = { 0.50f, 0.64f, 0.76f };
        /// <summary>The approved raven's scale, small / medium (as approved) / large (as large as the stripes allow).</summary>
        private static readonly float[] RavenScale = { 0.80f, 1.00f, 1.08f };

        /// <summary>The banner's albedo, read once: the linen with the raven lifted off, and the raven's own ink as a mask.</summary>
        public sealed class Banner
        {
            public int W, H;
            public byte[] Linen;        // RGBA, the raven's ink replaced by linen
            public float[] Raven;       // 0..1, how much raven ink each pixel had (the region only)
            public int Restored, Fallback;
        }

        public static Banner Prepare(byte[] src, int w, int h)
        {
            if (src == null || w < 16 || h < 16 || src.Length < w * h * 4) throw new ArgumentException("banner buffer too small");
            int n = w * h;

            // 1. Brightness, and the linen's own level: a blur of the pixels that are clearly not ink. Twice: the first
            //    pass finds the ink, the second leaves out the soft edges of the ink too (they would pull the level down
            //    beside every stripe, band and lozenge).
            var lum = new float[n];
            var keep = new float[n];
            for (int i = 0; i < n; i++)
            {
                lum[i] = (src[i * 4] + src[i * 4 + 1] + src[i * 4 + 2]) / (3f * 255f);
                keep[i] = lum[i] > 0.30f ? 1f : 0f;
            }
            float[] level = Level(lum, keep, w, h);
            float[] ink = Ink(lum, level);
            float[] inkNear = Dilate(Dilate(ink, w, h), w, h);       // two pixels round every inked pixel
            float[] wide = Dilate(Dilate(inkNear, w, h), w, h);       // four
            for (int i = 0; i < n; i++) keep[i] = lum[i] > 0.30f && wide[i] <= 0f ? 1f : 0f;
            level = Level(lum, keep, w, h);
            ink = Ink(lum, level);
            inkNear = Dilate(Dilate(ink, w, h), w, h);

            // 3. The raven: the ink inside its region. Lifted off where it, or a pixel near it, is inked.
            var raven = new float[n];
            var lift = new float[n];
            int x0 = (int)(RegionU0 * w), x1 = (int)Math.Ceiling(RegionU1 * w), y0 = (int)(RegionV0 * h), y1 = (int)Math.Ceiling(RegionV1 * h);
            for (int y = y0; y < Math.Min(h, y1); y++)
                for (int x = x0; x < Math.Min(w, x1); x++)
                {
                    int i = y * w + x;
                    raven[i] = ink[i];
                    lift[i] = Clamp(inkNear[i] * 4f, 0f, 1f);
                }

            var linen = (byte[])src.Clone();
            int restored = 0, fallback = 0;
            int quarter = h / 4;
            int[] shifts = { -quarter, quarter, -2 * quarter, 2 * quarter, -3 * quarter, 3 * quarter };
            float gr = 0f, gg = 0f, gb = 0f;       // the linen's average tint, for the rare pixel with no clean source
            {
                double sr = 0, sg = 0, sb = 0, sl = 0;
                for (int i = 0; i < n; i++) if (keep[i] > 0f && inkNear[i] <= 0f) { sr += src[i * 4]; sg += src[i * 4 + 1]; sb += src[i * 4 + 2]; sl += lum[i]; }
                if (sl > 0) { gr = (float)(sr / sl); gg = (float)(sg / sl); gb = (float)(sb / sl); }
                else { gr = gg = gb = 255f; }
            }
            for (int y = y0; y < Math.Min(h, y1); y++)
                for (int x = x0; x < Math.Min(w, x1); x++)
                {
                    int i = y * w + x;
                    float a = lift[i];
                    if (a <= 0f) continue;
                    float r, g, b;
                    int j = -1;
                    foreach (int dy in shifts)
                    {
                        int ys = y + dy;
                        if (ys < 0 || ys >= h) continue;
                        int cand = ys * w + x;
                        if (inkNear[cand] > 0.02f || keep[cand] <= 0f) continue;
                        j = cand;
                        break;
                    }
                    if (j >= 0)
                    {
                        float s = level[i] / level[j];
                        r = src[j * 4] * s; g = src[j * 4 + 1] * s; b = src[j * 4 + 2] * s;
                        restored++;
                    }
                    else
                    {
                        r = gr * level[i]; g = gg * level[i]; b = gb * level[i];
                        fallback++;
                    }
                    linen[i * 4] = ToByte(Lerp(src[i * 4], r, a));
                    linen[i * 4 + 1] = ToByte(Lerp(src[i * 4 + 1], g, a));
                    linen[i * 4 + 2] = ToByte(Lerp(src[i * 4 + 2], b, a));
                }
            return new Banner { W = w, H = h, Linen = linen, Raven = raven, Restored = restored, Fallback = fallback };
        }

        /// <summary>The banner painted with a design: linen x pattern colours, the emblem in its colour on top.</summary>
        public static byte[] Paint(Banner b, string pattern, Dye main, Dye second, string emblem, Dye emblemColour, int size)
        {
            int w = b.W, h = b.H;
            var dst = new byte[w * h * 4];
            size = Math.Max(1, Math.Min(3, size));
            Func<float, float, bool> pat = ClothPatterns.Get(pattern);
            bool solid = pattern == null || pattern == "solid" || Array.IndexOf(ClothPatterns.Ids, pattern) < 0;
            Func<float, float, bool> shape = ClothEmblems.Get(emblem);
            bool raven = emblem == "raven";
            float box = EmblemBox[size - 1], scale = RavenScale[size - 1];
            float boxH = box * Aspect;
            float[] off = { 0.25f, 0.75f };

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;

                    float pm = 0f;
                    if (!solid)
                        foreach (float oy in off)
                            foreach (float ox in off)
                                if (pat((x + ox) / w, (y + oy) / h)) pm += 0.25f;

                    float em = 0f;
                    if (raven)
                        em = Sample(b.Raven, w, h, CentreU + (u - CentreU) / scale, CentreV + (v - CentreV) / scale);
                    else if (shape != null && Math.Abs(u - CentreU) <= box * 0.5f + 1f / w && Math.Abs(v - CentreV) <= boxH * 0.5f + 1f / h)
                        foreach (float oy in off)
                            foreach (float ox in off)
                            {
                                float ex = ((x + ox) / w - CentreU) / box + 0.5f, ey = ((y + oy) / h - CentreV) / boxH + 0.5f;
                                if (ex >= 0f && ex <= 1f && ey >= 0f && ey <= 1f && shape(ex, ey)) em += 0.25f;
                            }

                    float r = Lerp(main.R, second.R, pm), g = Lerp(main.G, second.G, pm), bl = Lerp(main.B, second.B, pm);
                    if (em > 0f) { r = Lerp(r, emblemColour.R, em); g = Lerp(g, emblemColour.G, em); bl = Lerp(bl, emblemColour.B, em); }
                    dst[i * 4] = ToByte(b.Linen[i * 4] * r / 255f);
                    dst[i * 4 + 1] = ToByte(b.Linen[i * 4 + 1] * g / 255f);
                    dst[i * 4 + 2] = ToByte(b.Linen[i * 4 + 2] * bl / 255f);
                    dst[i * 4 + 3] = b.Linen[i * 4 + 3];
                }
            return dst;
        }

        // ── helpers ──────────────────────────────────────────────────────────

        /// <summary>The linen's smooth brightness everywhere: a near blur of the kept pixels, a wide one where few are near.</summary>
        private static float[] Level(float[] lum, float[] keep, int w, int h)
        {
            int n = w * h;
            var lumKeep = new float[n];
            double sum = 0; int count = 0;
            for (int i = 0; i < n; i++)
            {
                lumKeep[i] = lum[i] * keep[i];
                if (keep[i] > 0f) { sum += lum[i]; count++; }
            }
            float global = count > 0 ? (float)(sum / count) : 0.75f;
            int rs = Math.Max(4, w / 32), rb = Math.Max(16, w / 4);
            float[] ws = Blur(keep, w, h, rs), ls = Blur(lumKeep, w, h, rs);
            float[] wb = Blur(keep, w, h, rb), lb = Blur(lumKeep, w, h, rb);
            var level = new float[n];
            for (int i = 0; i < n; i++)
            {
                float big = wb[i] > 0.02f ? lb[i] / wb[i] : global;
                float small = ws[i] > 0.02f ? ls[i] / ws[i] : big;
                level[i] = Math.Max(0.05f, Lerp(big, small, Clamp(ws[i] / 0.35f, 0f, 1f)));
            }
            return level;
        }

        /// <summary>Ink: how far below the linen's level a pixel is, as a share of the ink's own depth, 0 (linen) to 1.</summary>
        private static float[] Ink(float[] lum, float[] level)
        {
            var ink = new float[lum.Length];
            for (int i = 0; i < lum.Length; i++)
            {
                float k = (1f - lum[i] / level[i]) / (1f - InkToLinen);
                ink[i] = Clamp((k - 0.25f) / 0.5f, 0f, 1f);
            }
            return ink;
        }

        private static float Sample(float[] m, int w, int h, float u, float v)
        {
            float fx = u * w - 0.5f, fy = v * h - 0.5f;
            if (fx < -1f || fy < -1f || fx > w || fy > h) return 0f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : m[y * w + x];
            return Lerp(Lerp(At(x0, y0), At(x0 + 1, y0), tx), Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), tx), ty);
        }

        /// <summary>A box blur, edges clamped (the banner does not tile).</summary>
        private static float[] Blur(float[] src, int w, int h, int r)
        {
            var tmp = new float[w * h];
            var dst = new float[w * h];
            float norm = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float s = 0f;
                for (int k = -r; k <= r; k++) s += src[row + Math.Min(w - 1, Math.Max(0, k))];
                for (int x = 0; x < w; x++)
                {
                    tmp[row + x] = s * norm;
                    s += src[row + Math.Min(w - 1, x + r + 1)] - src[row + Math.Max(0, x - r)];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += tmp[Math.Min(h - 1, Math.Max(0, k)) * w + x];
                for (int y = 0; y < h; y++)
                {
                    dst[y * w + x] = s * norm;
                    s += tmp[Math.Min(h - 1, y + r + 1) * w + x] - tmp[Math.Max(0, y - r) * w + x];
                }
            }
            return dst;
        }

        /// <summary>The largest value within one pixel (3 x 3).</summary>
        private static float[] Dilate(float[] src, int w, int h)
        {
            var dst = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float m = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = y + dy;
                        if (yy < 0 || yy >= h) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0 || xx >= w) continue;
                            float v = src[yy * w + xx];
                            if (v > m) m = v;
                        }
                    }
                    dst[y * w + x] = m;
                }
            return dst;
        }

        private static byte ToByte(float v) => (byte)(v <= 0f ? 0 : v >= 255f ? 255 : (int)(v + 0.5f));
        internal static float Lerp(float a, float b, float t) => a + (b - a) * t;
        internal static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>Two-colour patterns (Sailwright's ten, unchanged): u, v in 0..1 across the banner, v up. True = second colour.</summary>
    public static class ClothPatterns
    {
        public static readonly string[] Ids =
            { "solid", "stripes", "bands", "chevron", "quartered", "border", "cross", "saltire", "diagonal", "checker" };

        public static Func<float, float, bool> Get(string id)
        {
            switch (id)
            {
                case "stripes":   return (x, y) => ((int)Math.Floor(x * 5f) & 1) == 1;
                case "bands":     return (x, y) => ((int)Math.Floor(y * 5f) & 1) == 1;
                case "chevron":   return (x, y) => ((int)Math.Floor((y + Math.Abs(x - 0.5f) * 0.9f) * 4f) & 1) == 1;
                case "quartered": return (x, y) => (x < 0.5f) != (y < 0.5f);
                case "border":    return (x, y) => Math.Min(Math.Min(x, 1f - x), Math.Min(y, 1f - y)) < 0.09f;
                case "cross":     return (x, y) => Math.Abs(x - 0.5f) < 0.08f || Math.Abs(y - 0.5f) < 0.08f;
                case "saltire":   return (x, y) => Math.Abs(x - y) < 0.11f || Math.Abs(x - (1f - y)) < 0.11f;
                case "diagonal":  return (x, y) => y > x;
                case "checker":   return (x, y) => (((int)Math.Floor(x * 4f) + (int)Math.Floor(y * 4f)) & 1) == 1;
                default:          return (x, y) => false;   // solid
            }
        }
    }

    /// <summary>
    /// The emblems. "raven" is the banner's OWN approved raven (read from its texture, recoloured and resized), not
    /// Sailwright's; the other five are Sailwright's silhouettes (owner-approved list 2026-11-19), drawn in a unit box
    /// (x, y in 0..1, y up). "none" leaves the linen bare.
    /// </summary>
    public static class ClothEmblems
    {
        public static readonly string[] Ids = { "raven", "none", "wolf", "serpent", "sunwheel", "valknut", "hammer" };

        /// <summary>The shape for an id; null for "none" and for "raven" (which comes from the texture).</summary>
        public static Func<float, float, bool> Get(string id)
        {
            switch (id)
            {
                case "wolf":     return Wolf;
                case "serpent":  return Serpent;
                case "sunwheel": return SunWheel;
                case "valknut":  return Valknut;
                case "hammer":   return Hammer;
                default:         return null;
            }
        }

        // Wolf head in profile, facing right, muzzle raised.
        private static readonly float[] WolfHead =
        {
            0.22f,0.06f, 0.24f,0.40f, 0.30f,0.62f, 0.31f,0.92f, 0.43f,0.74f, 0.47f,0.94f, 0.55f,0.70f, 0.66f,0.66f,
            0.90f,0.60f, 0.95f,0.55f, 0.92f,0.50f, 0.74f,0.47f, 0.86f,0.42f, 0.84f,0.38f, 0.66f,0.36f, 0.58f,0.24f,
            0.56f,0.06f,
        };
        private static readonly float[] WolfEar = { 0.36f,0.80f, 0.40f,0.72f, 0.33f,0.68f };
        private static bool Wolf(float x, float y)
        {
            if (!Poly(x, y, WolfHead)) return false;
            if (Ellipse(x, y, 0.58f, 0.60f, 0.035f, 0.016f, -0.25f)) return false;   // eye
            if (Poly(x, y, WolfEar)) return false;                                     // inner ear
            return true;
        }

        // Jormungandr: a ring serpent, thick at the head, tapering to a tail the head bites.
        private static bool Serpent(float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.5f;
            float r = (float)Math.Sqrt(dx * dx + dy * dy);
            double ang = Math.Atan2(dx, dy);
            if (ang < 0) ang += 2 * Math.PI;
            float t = (float)(ang / (2 * Math.PI));
            if (t > 0.06f && t < 0.97f)
            {
                float width = ClothRaster.Lerp(0.17f, 0.05f, (t - 0.06f) / 0.91f);
                if (Math.Abs(r - 0.37f) < width * 0.5f) return true;
            }
            if (Ellipse(x, y, 0.45f, 0.87f, 0.14f, 0.095f, 0.15f))
                return !Circle(x, y, 0.42f, 0.91f, 0.022f);
            return false;
        }

        // Sun wheel: ring, four spokes, hub.
        private static bool SunWheel(float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.5f, r = (float)Math.Sqrt(dx * dx + dy * dy);
            if (r > 0.38f && r < 0.47f) return true;
            if (r < 0.40f && (Math.Abs(dx) < 0.045f || Math.Abs(dy) < 0.045f)) return true;
            return r < 0.09f;
        }

        // Valknut: three interlocked triangles drawn as thick outlines.
        private static bool Valknut(float x, float y)
        {
            for (int k = 0; k < 3; k++)
            {
                double a = Math.PI / 2 + k * 2 * Math.PI / 3;
                float cx = 0.5f + 0.13f * (float)Math.Cos(a), cy = 0.47f + 0.13f * (float)Math.Sin(a);
                if (TriangleOutline(x, y, cx, cy, 0.30f, 0.05f)) return true;
            }
            return false;
        }

        // Mjolnir: pommel, handle, flared head.
        private static readonly float[] HammerHead = { 0.12f,0.58f, 0.88f,0.58f, 0.78f,0.38f, 0.96f,0.04f, 0.64f,0.17f, 0.50f,0.12f, 0.36f,0.17f, 0.04f,0.04f, 0.22f,0.38f };
        private static bool Hammer(float x, float y)
        {
            if (Poly(x, y, HammerHead)) return true;
            if (Math.Abs(x - 0.5f) < 0.07f && y > 0.56f && y < 0.84f) return true;
            if (Circle(x, y, 0.5f, 0.89f, 0.075f)) return !Circle(x, y, 0.5f, 0.89f, 0.03f);
            return false;
        }

        // ── primitives ───────────────────────────────────────────────────────

        private static bool Circle(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;

        private static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry, float rot)
        {
            float dx = x - cx, dy = y - cy;
            float c = (float)Math.Cos(rot), s = (float)Math.Sin(rot);
            float lx = dx * c + dy * s, ly = -dx * s + dy * c;
            return (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry) < 1f;
        }

        /// <summary>Even-odd point in polygon; points as x0,y0,x1,y1,...</summary>
        private static bool Poly(float x, float y, float[] p)
        {
            bool inside = false;
            int n = p.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        private static bool TriangleOutline(float x, float y, float cx, float cy, float r, float width)
        {
            var v = new List<(float, float)>(3);
            for (int k = 0; k < 3; k++)
            {
                double a = Math.PI / 2 + k * 2 * Math.PI / 3;
                v.Add((cx + r * (float)Math.Cos(a), cy + r * (float)Math.Sin(a)));
            }
            for (int k = 0; k < 3; k++)
                if (SegmentDistance(x, y, v[k].Item1, v[k].Item2, v[(k + 1) % 3].Item1, v[(k + 1) % 3].Item2) < width * 0.5f) return true;
            return false;
        }

        private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            float dx = px - (ax + t * vx), dy = py - (ay + t * vy);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
