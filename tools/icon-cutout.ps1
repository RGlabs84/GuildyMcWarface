# icon-cutout.ps1 -Source <png> -Out <png> [-Size 256] [-Proof <png>] [-Rim]
# Cuts the white ground off a generated sticker-style icon: everything near-white that is connected to the picture's border
# becomes transparent (so white INSIDE the picture stays), the light fringe along the cut is un-mixed from white, the result
# is cropped to what is left, centred in a square and scaled to -Size. -Proof writes it on dark, green and checkered grounds
# so the edge can be looked at.
# -Rim also cuts a sticker's white rim and its grey drop shadow: the cut then runs through every light, colourless pixel
# joined to the border and stops at the picture's dark outline (the owner, 2026-12-06: the rim was to go as well).
param([Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Out, [int]$Size = 256, [string]$Proof = '', [switch]$Rim)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class IconCutout
{
    // near-white and neutral: the generator's ground and the sticker's white rim
    static int floor = 232, spread = 14;
    static bool Ground(byte[] p, int i) { byte b = p[i], g = p[i + 1], r = p[i + 2]; int lo = Math.Min(r, Math.Min(g, b)), hi = Math.Max(r, Math.Max(g, b)); return lo >= floor && hi - lo <= spread; }

    public static string Run(string source, string output, int size, string proof, bool rim)
    {
        if (rim) { floor = 150; spread = 26; } else { floor = 232; spread = 14; }
        Bitmap src;
        using (var loaded = new Bitmap(source)) src = loaded.Clone(new Rectangle(0, 0, loaded.Width, loaded.Height), PixelFormat.Format32bppArgb);
        int w = src.Width, h = src.Height;
        var data = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var p = new byte[w * h * 4];
        Marshal.Copy(data.Scan0, p, 0, p.Length);

        // flood from the border through the ground
        var bg = new bool[w * h];
        var queue = new Queue<int>();
        Action<int, int> seed = (x, y) => { int k = y * w + x; if (!bg[k] && Ground(p, k * 4)) { bg[k] = true; queue.Enqueue(k); } };
        for (int x = 0; x < w; x++) { seed(x, 0); seed(x, h - 1); }
        for (int y = 0; y < h; y++) { seed(0, y); seed(w - 1, y); }
        int cut = 0;
        while (queue.Count > 0)
        {
            int k = queue.Dequeue(); cut++;
            int x = k % w, y = k / w;
            if (x > 0) seed(x - 1, y);
            if (x < w - 1) seed(x + 1, y);
            if (y > 0) seed(x, y - 1);
            if (y < h - 1) seed(x, y + 1);
        }

        // with -Rim: what is left of the drop shadow lies in loose specks around the picture. Keep the one biggest piece.
        int specks = 0;
        if (rim)
        {
            var label = new int[w * h];
            int best = 0, bestSize = 0, next = 0;
            var stack = new Stack<int>();
            for (int s = 0; s < w * h; s++)
            {
                if (bg[s] || label[s] != 0) continue;
                next++; int n = 0; label[s] = next; stack.Push(s);
                while (stack.Count > 0)
                {
                    int k = stack.Pop(); n++;
                    int x = k % w, y = k / w;
                    if (x > 0 && !bg[k - 1] && label[k - 1] == 0) { label[k - 1] = next; stack.Push(k - 1); }
                    if (x < w - 1 && !bg[k + 1] && label[k + 1] == 0) { label[k + 1] = next; stack.Push(k + 1); }
                    if (y > 0 && !bg[k - w] && label[k - w] == 0) { label[k - w] = next; stack.Push(k - w); }
                    if (y < h - 1 && !bg[k + w] && label[k + w] == 0) { label[k + w] = next; stack.Push(k + w); }
                }
                if (n > bestSize) { bestSize = n; best = next; }
            }
            for (int k = 0; k < w * h; k++) if (!bg[k] && label[k] != best) { bg[k] = true; specks++; cut++; }
        }

        // alpha: the ground is clear; a light pixel touching it was a mix of the picture's edge and white: un-mix it
        int fringe = 0, minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = y * w + x, i = k * 4;
                if (bg[k]) { p[i] = p[i + 1] = p[i + 2] = 0; p[i + 3] = 0; continue; }
                bool touches = false;
                for (int dy = -1; dy <= 1 && !touches; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        if (bg[ny * w + nx]) { touches = true; break; }
                    }
                if (touches)
                {
                    int lo = Math.Min(p[i], Math.Min(p[i + 1], p[i + 2]));
                    double a = Math.Max(0.0, Math.Min(1.0, (255 - lo) / 200.0));       // white = clear, anything darker than 55 = solid
                    if (a < 1.0)
                    {
                        fringe++;
                        if (a < 0.04) { p[i] = p[i + 1] = p[i + 2] = 0; p[i + 3] = 0; continue; }
                        for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Max(0, Math.Min(255, Math.Round((p[i + c] - (1 - a) * 255) / a)));
                        p[i + 3] = (byte)Math.Round(a * 255);
                    }
                }
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
        Marshal.Copy(p, 0, data.Scan0, p.Length);
        src.UnlockBits(data);
        if (maxX < 0) throw new Exception("nothing left after the cut");

        // crop to what is left, centre in a square with a 2% margin, scale
        int bw = maxX - minX + 1, bh = maxY - minY + 1, side = Math.Max(bw, bh);
        float scale = size * 0.96f / side;
        using (var icon = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(icon))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                float dw = bw * scale, dh = bh * scale;
                g.DrawImage(src, new RectangleF((size - dw) / 2f, (size - dh) / 2f, dw, dh), new RectangleF(minX, minY, bw, bh), GraphicsUnit.Pixel);
            }
            icon.Save(output, ImageFormat.Png);

            int clear = 0, solid = 0;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { int a = icon.GetPixel(x, y).A; if (a == 0) clear++; else if (a == 255) solid++; }
            bool corners = icon.GetPixel(0, 0).A == 0 && icon.GetPixel(size - 1, 0).A == 0 && icon.GetPixel(0, size - 1).A == 0 && icon.GetPixel(size - 1, size - 1).A == 0;

            if (!string.IsNullOrEmpty(proof))
            {
                using (var sheet = new Bitmap(size * 3, size, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(sheet))
                {
                    g.FillRectangle(new SolidBrush(Color.FromArgb(24, 26, 30)), 0, 0, size, size);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(40, 150, 70)), size, 0, size, size);
                    for (int y = 0; y < size; y += 16) for (int x = 0; x < size; x += 16)
                        g.FillRectangle(new SolidBrush(((x + y) / 16) % 2 == 0 ? Color.FromArgb(200, 200, 200) : Color.FromArgb(120, 120, 120)), size * 2 + x, y, 16, 16);
                    for (int i = 0; i < 3; i++) g.DrawImage(icon, i * size, 0, size, size);
                    sheet.Save(proof, ImageFormat.Png);
                }
            }
            src.Dispose();
            return string.Format("cut {0} of {1} source pixels ({2:0.0}%), {3} fringe pixels un-mixed; kept box {4} x {5}; {6} x {6} icon: {7:0.0}% clear, {8:0.0}% solid, four corners clear: {9}; loose specks removed: {10} px",
                cut, w * h, 100.0 * cut / (w * h), fringe, bw, bh, size, 100.0 * clear / (size * size), 100.0 * solid / (size * size), corners, specks);
        }
    }
}
'@
Write-Output ([IconCutout]::Run((Resolve-Path $Source).Path, $Out, $Size, $Proof, [bool]$Rim))
