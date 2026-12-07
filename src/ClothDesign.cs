using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

namespace GuildyMcWarface
{
    /// <summary>
    /// What one piece's cloth shows: a plain colour, or a painter's design (B19). Two ZDO keys carry it on a piece:
    /// Kit.TintKey (RRGGBB: a guild's colour, or whatever the capture rule writes) and Kit.DesignKey (a painter's design).
    /// A design wins over a tint on the same piece.
    ///
    /// A design is one short string, Sailwright's shape (Sailwright/Core/SailDesign.cs), so the vanilla network carries it
    /// and the world file keeps it with no server code:
    ///     v1|pattern|#main|#second|emblem|#emblemColour|size
    /// Unknown pattern or emblem ids (a newer version's) fall back to solid and the banner's own raven instead of failing.
    /// </summary>
    public sealed class ClothDesign
    {
        public const string Version = "v1";
        public const int MaxLength = 80;

        /// <summary>The main colour. Tiling cloth (tent canvas, tarps, groundsheets, pennants) shows only this.</summary>
        public Color32 Main = new Color32(0x6E, 0x1F, 0x1C, 0xFF);

        /// <summary>The painter's design string, "" for a plain colour. Set by <see cref="Seal"/>.</summary>
        public string Text = "";

        // The painter's parts (meaningful when Text is not ""). The standard's banner shows them all.
        public string Pattern = "solid";
        public Color32 Second = new Color32(0xD9, 0xC9, 0xA3, 0xFF);
        public string Emblem = "raven";
        public Color32 EmblemColour = new Color32(0x12, 0x12, 0x12, 0xFF);
        public int EmblemSize = 2;      // 1 small, 2 medium (the approved raven's own size), 3 large

        /// <summary>The swatches the painter offers (Sailwright's sixteen, its dark red swapped for the kit's oxblood). Any colour can be typed.</summary>
        public static readonly Color32[] Palette =
        {
            new Color32(0xF2, 0xE6, 0xC8, 255), new Color32(0xD9, 0xC9, 0xA3, 255), new Color32(0xFF, 0xFF, 0xFF, 255), new Color32(0x8A, 0x8A, 0x8A, 255),
            new Color32(0x2B, 0x2B, 0x2B, 255), new Color32(0x12, 0x12, 0x12, 255), new Color32(0x6B, 0x4F, 0x3A, 255), new Color32(0xC8, 0x64, 0x1E, 255),
            new Color32(0x6E, 0x1F, 0x1C, 255), new Color32(0xB2, 0x22, 0x22, 255), new Color32(0xD4, 0xA0, 0x17, 255), new Color32(0x55, 0x6B, 0x2F, 255),
            new Color32(0x2E, 0x4A, 0x2E, 255), new Color32(0x1F, 0x3A, 0x5F, 255), new Color32(0x3B, 0x6E, 0x8F, 255), new Color32(0x4B, 0x2E, 0x5C, 255),
        };

        public bool IsPainted => Text.Length > 0;

        /// <summary>Two designs with one key look the same, so they share materials.</summary>
        public string CacheKey => Text.Length > 0 ? Text : Hex(Main);

        public bool Same(ClothDesign o) => o != null && CacheKey == o.CacheKey;

        public static ClothDesign Plain(Color32 colour) => new ClothDesign { Main = new Color32(colour.r, colour.g, colour.b, 255) };

        public ClothDesign Clone() => (ClothDesign)MemberwiseClone();

        /// <summary>The design string of the painter's parts (whatever Text holds now).</summary>
        public string Format() =>
            $"{Version}|{Pattern}|#{Hex(Main)}|#{Hex(Second)}|{Emblem}|#{Hex(EmblemColour)}|{EmblemSize}";

        /// <summary>Makes this a painted design: ids checked, Text written from the parts. Returns this.</summary>
        public ClothDesign Seal()
        {
            if (Array.IndexOf(ClothPatterns.Ids, Pattern) < 0) Pattern = "solid";
            if (Array.IndexOf(ClothEmblems.Ids, Emblem) < 0) Emblem = "raven";
            EmblemSize = Math.Max(1, Math.Min(3, EmblemSize));
            Main.a = Second.a = EmblemColour.a = 255;
            Text = Format();
            return this;
        }

        public static string Hex(Color32 c) => $"{c.r:X2}{c.g:X2}{c.b:X2}";

        /// <summary>RRGGBB or RRGGBBAA, with or without '#'. Alpha is dropped.</summary>
        public static bool TryParseColour(string hex, out Color32 colour)
        {
            colour = new Color32(0, 0, 0, 255);
            if (string.IsNullOrEmpty(hex)) return false;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length != 6 && hex.Length != 8) return false;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return false;
            colour = c;
            colour.a = 255;
            return true;
        }

        /// <summary>A stored value of either key: a colour (RRGGBB) or a painter's design string.</summary>
        public static bool TryParse(string stored, out ClothDesign design)
        {
            design = null;
            if (string.IsNullOrEmpty(stored)) return false;
            if (TryParseColour(stored, out Color32 c)) { design = Plain(c); return true; }
            return TryParseDesign(stored, out design);
        }

        /// <summary>A painter's design string only; a plain colour is not one.</summary>
        public static bool TryParseDesign(string s, out ClothDesign design)
        {
            design = null;
            if (string.IsNullOrEmpty(s) || s.Length > MaxLength) return false;
            string[] p = s.Split('|');
            if (p.Length < 7 || p[0] != Version) return false;
            if (!ParseHexOnly(p[2], out Color32 main) || !ParseHexOnly(p[3], out Color32 second) || !ParseHexOnly(p[5], out Color32 emblem)) return false;
            if (!int.TryParse(p[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int size)) return false;
            design = new ClothDesign { Pattern = p[1], Main = main, Second = second, Emblem = p[4], EmblemColour = emblem, EmblemSize = size }.Seal();
            return true;
        }

        /// <summary>The canonical form of a stored design string: parsed and re-formatted, or "" for none or garbage.</summary>
        public static string Normalise(string s) => TryParseDesign(s, out ClothDesign d) ? d.Text : "";

        // "#RRGGBB" exactly: six hex digits, so a design string never carries alpha or a colour name.
        private static bool ParseHexOnly(string s, out Color32 c)
        {
            c = new Color32(0, 0, 0, 255);
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
            c = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
            return true;
        }

        /// <summary>The server's DefaultClothColour, or oxblood when that is not a colour.</summary>
        public static ClothDesign Default()
        {
            if (TryParseColour(Configuration.defaultClothColour != null ? Configuration.defaultClothColour.Value : "", out Color32 c)) return Plain(c);
            TryParseColour(Configuration.DefaultClothColour, out c);
            return Plain(c);
        }

        internal static Dye ToDye(Color32 c) => new Dye(c.r, c.g, c.b);
    }

    /// <summary>
    /// One material per (kit material, design), shared by every piece that shows it: never a material per piece (B15).
    /// Not a MaterialPropertyBlock: the game's MaterialMan writes one block over every renderer of a piece when the hammer
    /// hovers it and clears it afterwards, which would wipe a block-based tint.
    ///
    /// A plain colour, and a design on TILING cloth (OP_Canvas, OP_ClothTint): the original material with _Color = the main
    /// colour. A design on the standard's banner (OP_Banner): a painted texture (ClothRaster) on a copy of the original with a
    /// white _Color. The banner's albedo is not readable on the CPU, so it is read back once through a GPU blit, as
    /// Sailwright reads vanilla sails. Any failure, and every dedicated server, falls back to the plain main colour.
    /// Painted entries are kept to <see cref="MaxPainted"/>: past that, entries no piece shows any more are destroyed.
    /// </summary>
    public static class ClothMaterials
    {
        public const string BannerMaterial = "OP_Banner";
        public const int MaxPainted = 8;        // 512 x 1024 with mips: about 2.8 MB each
        public const int MaxPlain = 128;

        private sealed class Painted
        {
            public Material Material;
            public Texture2D Texture;
        }

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Painted> PaintedCache = new Dictionary<string, Painted>();
        private static readonly Dictionary<int, ClothRaster.Banner> Bases = new Dictionary<int, ClothRaster.Banner>();
        private static readonly HashSet<int> Failed = new HashSet<int>();
        private static bool _saidFirst;

        /// <summary>Painted banner textures alive now (for the test driver).</summary>
        public static int LivePainted => PaintedCache.Count;

        public static Material For(Material original, ClothDesign design)
        {
            if (design.IsPainted && original.name == BannerMaterial && !Kit.Headless)
            {
                Material painted = PaintedFor(original, design);
                if (painted != null) return painted;
            }
            return PlainFor(original, design.Main);
        }

        private static Material PlainFor(Material original, Color32 colour)
        {
            string hex = ClothDesign.Hex(colour);
            string key = original.GetInstanceID() + "|" + hex;
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            if (Cache.Count >= MaxPlain) Sweep(false);
            m = new Material(original) { name = $"{original.name}#{hex}" };
            m.color = new Color32(colour.r, colour.g, colour.b, 255);
            Cache[key] = m;
            return m;
        }

        private static Material PaintedFor(Material original, ClothDesign design)
        {
            string key = original.GetInstanceID() + "|" + design.Text;
            if (PaintedCache.TryGetValue(key, out Painted p) && p.Material != null && p.Texture != null) return p.Material;
            PaintedCache.Remove(key);
            Texture src = original.mainTexture;
            if (src == null || Failed.Contains(src.GetInstanceID())) return null;
            try
            {
                var watch = Stopwatch.StartNew();
                ClothRaster.Banner b = Base(src);
                byte[] px = ClothRaster.Paint(b, design.Pattern, ClothDesign.ToDye(design.Main), ClothDesign.ToDye(design.Second),
                    design.Emblem, ClothDesign.ToDye(design.EmblemColour), design.EmblemSize);
                var tex = new Texture2D(b.W, b.H, TextureFormat.RGBA32, true) { name = "GuildyMcWarface " + design.Text };
                tex.wrapMode = src.wrapMode;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = Math.Max(1, src.anisoLevel);
                // Mip 0 only, then Apply builds the rest of the chain and frees the CPU copy (Sailwright's autotest trap:
                // LoadRawTextureData would want every mip level).
                tex.SetPixelData(px, 0);
                tex.Apply(true, true);
                var m = new Material(original) { name = $"{original.name}#{design.Text}" };
                m.color = Color.white;
                m.mainTexture = tex;
                if (PaintedCache.Count >= MaxPainted) Sweep(true);
                PaintedCache[key] = new Painted { Material = m, Texture = tex };
                string line = $"GuildyMcWarface: painted the standard's banner {design.Text} ({b.W} x {b.H}) in {watch.ElapsedMilliseconds} ms; {PaintedCache.Count} painted banner(s) held.";
                if (!_saidFirst) { _saidFirst = true; Plugin.Log.LogInfo(line); } else Plugin.Log.LogDebug(line);
                return m;
            }
            catch (Exception ex)
            {
                Failed.Add(src.GetInstanceID());
                Plugin.Log.LogWarning($"GuildyMcWarface: could not paint the standard's banner (it shows the design's main colour instead, for the rest of this session): {ex.Message}");
                return null;
            }
        }

        /// <summary>The banner's albedo, read back and prepared once per texture.</summary>
        private static ClothRaster.Banner Base(Texture src)
        {
            int id = src.GetInstanceID();
            if (Bases.TryGetValue(id, out ClothRaster.Banner b)) return b;
            byte[] px = ReadBack(src, out int w, out int h);
            var watch = Stopwatch.StartNew();
            b = ClothRaster.Prepare(px, w, h);
            Plugin.Log.LogInfo($"GuildyMcWarface: read the standard's banner ({w} x {h}) and lifted its raven off the linen in {watch.ElapsedMilliseconds} ms ({b.Restored} pixels restored, {b.Fallback} by the fallback).");
            Bases[id] = b;
            return b;
        }

        /// <summary>A GPU copy of a texture that is not readable, read back as RGBA (row 0 at the bottom). Sailwright's ReadSource.</summary>
        private static byte[] ReadBack(Texture src, out int w, out int h)
        {
            w = src.width; h = src.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var read = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                read.Apply(false, false);
                byte[] raw = read.GetRawTextureData();
                UnityEngine.Object.Destroy(read);
                return (byte[])raw.Clone();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>Destroys cached materials (painted ones, or plain ones) that no tinted piece shows now.</summary>
        private static void Sweep(bool painted)
        {
            var inUse = new HashSet<Material>();
            foreach (ClothTint t in ClothTint.Instances)
            {
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.sharedMaterial != null) inUse.Add(r.sharedMaterial);
            }
            var doomed = new List<string>();
            if (painted)
            {
                foreach (var kv in PaintedCache)
                    if (kv.Value.Material == null || !inUse.Contains(kv.Value.Material)) doomed.Add(kv.Key);
                foreach (string k in doomed)
                {
                    Painted p = PaintedCache[k];
                    PaintedCache.Remove(k);
                    if (p.Material != null) UnityEngine.Object.Destroy(p.Material);
                    if (p.Texture != null) UnityEngine.Object.Destroy(p.Texture);
                }
            }
            else
            {
                foreach (var kv in Cache)
                    if (kv.Value == null || !inUse.Contains(kv.Value)) doomed.Add(kv.Key);
                foreach (string k in doomed)
                {
                    Material m = Cache[k];
                    Cache.Remove(k);
                    if (m != null) UnityEngine.Object.Destroy(m);
                }
            }
            if (doomed.Count > 0) Plugin.Log.LogDebug($"GuildyMcWarface: {doomed.Count} unused cloth material(s) destroyed.");
        }
    }
}
