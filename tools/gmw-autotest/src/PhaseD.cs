// D: the cloth painter, a guildless player's own design (DESIGN.md B19). Written and first run 2026-12-06 (a client autotest
// runs only on the owner's go). Uses the pieces phase P built (the player is their builder) and the war tent phase T recoloured.
//   D1 a design round-trips through its string; unknown ids fall back; plain colours still parse as before; garbage refused
//   D2 the builder may paint; a stranger may not, and the owner's own check ignores a request from an unknown peer
//   D3 Use opens the painter on the standard, both tents and the pennant line; the hover text says so; the game takes no input
//   D4 the bedroll and the supply cache: Use stays vanilla's (the cache opens as a chest), Shift + Use opens the painter
//   D5 a design previews on the standard's banner for this player only (nothing saved), screenshot of the open panel
//   D6 Apply saves the design string on the standard's ZDO; the banner shows a painted texture; it is the player's own now
//   D7 the next cloth piece built is stamped with the player's own design; the placement ghost would show it
//   D8 Apply on the war tent: its canvas takes the main colour; D9 Reset takes the design off and the canvas goes back
//   D10 the server's switch turns the painter off
//   D12, D13 (0.3.0) a tip shows while the pointer rests on its control; a closed window's tip is not drawn by the next one (Menus rule 7)
// The run has no Guilds: a guild member being refused (the guild's colour rules) is not assessed by it.
using System;
using System.Collections;
using System.Linq;
using GuildyMcWarface;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        static Material ClothOf(GameObject go, string prefix) =>
            go.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && m.name.StartsWith(prefix, StringComparison.Ordinal));

        static string Hex(Color c) { Color32 k = c; return $"{k.r:X2}{k.g:X2}{k.b:X2}"; }


        // The real pointer put on a GUI point (IMGUI: origin top left = the game window's client area). AwayFromHome's PhaseS.SPointerAt.
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern System.IntPtr GetActiveWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(System.IntPtr hWnd, ref DPoint p);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        struct DPoint { public int X, Y; }
        static void DPointerAt(float guiX, float guiY)
        {
            try
            {
                var pt = new DPoint { X = Mathf.RoundToInt(guiX), Y = Mathf.RoundToInt(guiY) };
                System.IntPtr w = GetActiveWindow();
                if (w != System.IntPtr.Zero && ClientToScreen(w, ref pt)) SetCursorPos(pt.X, pt.Y);
            }
            catch (Exception ex) { Log("moving the pointer failed: " + ex.Message); }
        }

        IEnumerator PhaseD()
        {
            // The tip seams go in BEFORE the painter is first drawn (run 20261213-192139: D13b's control failed, the sentinel was not
            // drawn with BeginWindowTip skipped). BeginWindowTip is a one-line method that Mono's JIT inlines into DrawWindow when it is
            // first compiled; Harmony stops the inlining only for callers compiled after the patch. AwayFromHome's U14 installs its
            // seams before its admin window ever draws, which is why its control worked.
            InstallTipSeams();
            Player me = Player.m_localPlayer;
            string[] useKey = { "OP_Standard", "OP_WarTent", "OP_CommandTent", "OP_PennantLine" };
            string[] altKey = { "OP_Bedroll", "OP_SupplyCache" };
            RefreshBuilt();
            if (useKey.Concat(altKey).Any(p => !built.TryGetValue(p, out GameObject g) || g == null))
            { Result("FAIL", "D the painter", "phase P did not leave all six cloth pieces standing"); yield break; }
            ClothPainter.SetOwn("");
            try
            {
                // ---------------------------------------------------------------- D1
                var d = new ClothDesign { Pattern = "quartered", Main = new Color32(0x1F, 0x3A, 0x5F, 255), Second = new Color32(0xD4, 0xA0, 0x17, 255),
                    Emblem = "wolf", EmblemColour = new Color32(0xF2, 0xE6, 0xC8, 255), EmblemSize = 3 }.Seal();
                bool back = ClothDesign.TryParse(d.Text, out ClothDesign e) && e.IsPainted && e.Text == d.Text && e.Pattern == "quartered" && e.Emblem == "wolf" && e.EmblemSize == 3 && Hex(e.Main) == "1F3A5F";
                bool unknown = ClothDesign.TryParseDesign("v1|tartan|#112233|#445566|kraken|#778899|9", out ClothDesign f) && f.Pattern == "solid" && f.Emblem == "raven" && f.EmblemSize == 3;
                bool plain = ClothDesign.TryParse("2060C0", out ClothDesign g) && !g.IsPainted && Hex(g.Main) == "2060C0";
                bool garbage = !ClothDesign.TryParse("v1|solid|#zz0000|#000000|none|#000000|2", out _) && !ClothDesign.TryParse(new string('x', 81), out _) && !ClothDesign.TryParse("v9|solid|#110000|#000000|none|#000000|2", out _);
                Check(back && unknown && plain && garbage, "D1 a design round-trips through its string; unknown ids fall back; a plain colour parses as before; garbage is refused (B19)",
                    $"'{d.Text}' ({d.Text.Length} chars) back {back}; unknown ids fall back {unknown} ('{f?.Text}'); RRGGBB plain {plain}; garbage refused {garbage}");

                // ---------------------------------------------------------------- D2
                GameObject standard = built["OP_Standard"];
                ZNetView snv = standard.GetComponent<ZNetView>();
                bool builderMay = ClothPainter.LocalRefusal(standard.GetComponent<Piece>()) == null;
                bool strangerMay = ClothPainter.MayPaint(standard.GetComponent<Piece>(), me.GetPlayerID() + 7, false);
                string before = snv.GetZDO().GetString(Kit.DesignKey, "");
                ClothPainter.OnRequest(standard.GetComponent<ClothPaintMark>(), snv, 424242L, d.Text);
                bool ignored = snv.GetZDO().GetString(Kit.DesignKey, "") == before;
                Check(builderMay && !strangerMay && ignored, "D2 the builder may paint; a stranger may not; the owner's check ignores a request from an unknown peer (B19)",
                    $"builder {builderMay}, stranger {strangerMay}, unknown peer's request left the ZDO unchanged {ignored}; Guilds installed {GuildColours.Installed} (a guild member's refusal is not assessed here)");

                // ---------------------------------------------------------------- D3
                int opened = 0; string notes = "";
                foreach (string prefab in useKey)
                {
                    GameObject go = built[prefab];
                    var paintable = go.GetComponent<ClothPaintable>();
                    Stand(OnGround(go.transform.position - go.transform.forward * 2.5f) + Vector3.up * 0.2f);
                    yield return Sec(0.8f);
                    string hover = paintable != null ? paintable.GetHoverText() : "";
                    paintable?.Interact(me, false, false);
                    yield return null;
                    bool open = PainterPanel.IsOpen && PainterPanel.Piece == go.GetComponent<ClothTint>();
                    bool blocked = open && !me.TakeInput();
                    bool hint = hover.Contains(Localization.instance.Localize("$gmw_paint_hover")) && !MissingToken(hover);
                    if (open && blocked && hint) opened++;
                    notes += $"{prefab}: open {open}, game input blocked {blocked}, hover '{hover.Replace("\n", " / ")}'; ";
                    PainterPanel.Close();
                    yield return null;
                }
                Check(opened == useKey.Length && !PainterPanel.IsOpen, "D3 Use opens the painter on the standard, both tents and the pennant line, and the game takes no input meanwhile (B19)", $"{opened} of {useKey.Length}: {notes}");

                // ---------------------------------------------------------------- D4
                GameObject cache = built["OP_SupplyCache"], roll = built["OP_Bedroll"];
                Stand(OnGround(cache.transform.position - cache.transform.forward * 2f) + Vector3.up * 0.2f);
                yield return Sec(1f);
                Container box = cache.GetComponent<Container>();
                string cacheHover = box.GetHoverText();
                box.Interact(me, false, false);
                yield return Sec(1f);
                bool chestOpened = InventoryGui.instance.IsContainerOpen() && !PainterPanel.IsOpen;
                InventoryGui.instance.Hide();
                yield return Sec(0.5f);
                box.Interact(me, false, true);
                yield return null;
                bool cachePaint = PainterPanel.IsOpen && PainterPanel.Piece == cache.GetComponent<ClothTint>() && !InventoryGui.instance.IsContainerOpen();
                PainterPanel.Close();
                Stand(OnGround(roll.transform.position - roll.transform.forward * 2f) + Vector3.up * 0.2f);
                yield return Sec(1f);
                Bed bed = roll.GetComponent<Bed>();
                string bedHover = bed.GetHoverText();
                bed.Interact(me, false, true);
                yield return null;
                bool bedPaint = PainterPanel.IsOpen && PainterPanel.Piece == roll.GetComponent<ClothTint>();
                PainterPanel.Close();
                string altHint = Localization.instance.Localize("$gmw_paint_hover");
                Check(chestOpened && cachePaint && bedPaint && cacheHover.Contains(altHint) && bedHover.Contains(altHint),
                    "D4 the bedroll and the supply cache keep vanilla's Use (the cache opens as a chest); Shift + Use opens the painter on both (B9, B19)",
                    $"Use opened the chest {chestOpened}; alt-use painter on the cache {cachePaint}, on the bedroll {bedPaint}; hover: cache '{cacheHover.Replace("\n", " / ")}', bedroll '{bedHover.Replace("\n", " / ")}'");

                // ---------------------------------------------------------------- D5
                Stand(OnGround(standard.transform.position - standard.transform.forward * 4f) + Vector3.up * 0.2f);
                yield return LookAt(standard, 3f);
                standard.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return null;
                if (!PainterPanel.IsOpen) { Result("FAIL", "D5 painter on the standard", "did not open"); yield break; }
                ClothDesign edit = PainterPanel.Design;
                edit.Pattern = d.Pattern; edit.Main = d.Main; edit.Second = d.Second; edit.Emblem = d.Emblem; edit.EmblemColour = d.EmblemColour; edit.EmblemSize = d.EmblemSize;
                PainterPanel.MarkDirty();      // what a click on a swatch does; the preview follows after PreviewDelay
                yield return Sec(1.0f);
                Material preview = ClothOf(standard, "OP_Banner");
                bool painted = preview != null && preview.name.Contains(d.Text) && preview.mainTexture != null && preview.mainTexture.name.StartsWith("GuildyMcWarface", StringComparison.Ordinal);
                bool unsaved = snv.GetZDO().GetString(Kit.DesignKey, "") == "";
                Check(painted && unsaved, "D5 a pick previews at once on the standard's real banner (a painted texture), for this player only: nothing is saved (B19)",
                    $"banner material '{preview?.name}', texture '{preview?.mainTexture?.name}' {preview?.mainTexture?.width}x{preview?.mainTexture?.height}; ZDO design still empty {unsaved}");
                yield return Shot("D_painter_open_standard");

                // ---------------------------------------------------------------- D6
                PainterPanel.Apply();
                yield return Sec(1.5f);
                string stored = snv.GetZDO().GetString(Kit.DesignKey, "");
                Material banner = ClothOf(standard, "OP_Banner");
                bool shows = banner != null && banner.name.Contains(d.Text) && Hex(banner.color) == "FFFFFF";
                Check(!PainterPanel.IsOpen && stored == d.Text && shows && ClothPainter.OwnText() == d.Text && ClothMaterials.LivePainted <= ClothMaterials.MaxPainted,
                    "D6 Apply saves the design string on the standard's ZDO, the banner shows it, and it becomes the player's own (B19)",
                    $"stored '{stored}'; banner '{banner?.name}' colour {(banner != null ? Hex(banner.color) : "-")}; own '{ClothPainter.OwnText()}'; {ClothMaterials.LivePainted} painted banner(s) held (at most {ClothMaterials.MaxPainted})");
                yield return LookAt(standard, 3f);
                yield return Shot("D_standard_painted", false);

                // ---------------------------------------------------------------- D7
                bool ghost = ClothPainter.TryOwnDesign(out ClothDesign ghostDesign) && ghostDesign.Text == d.Text;
                GameObject fresh = Build("OP_WarTent", Site(30f, 70f), Quaternion.LookRotation(north));
                yield return Sec(2f);
                string stamped = fresh != null ? fresh.GetComponent<ZNetView>().GetZDO().GetString(Kit.DesignKey, "") : "";
                Material freshCanvas = fresh != null ? ClothOf(fresh, "OP_Canvas") : null;
                Check(ghost && stamped == d.Text && freshCanvas != null && Hex(freshCanvas.color) == "1F3A5F",
                    "D7 the next cloth piece the player builds is stamped with their own design, and its canvas takes the main colour; the placement ghost would show it (B19)",
                    $"ghost {ghost}; new war tent's design '{stamped}'; canvas '{freshCanvas?.name}' {(freshCanvas != null ? Hex(freshCanvas.color) : "-")}");

                // ---------------------------------------------------------------- D8
                GameObject tent = built["OP_WarTent"];
                ZNetView tnv = tent.GetComponent<ZNetView>();
                Stand(OnGround(tent.transform.position - tent.transform.forward * 4f) + Vector3.up * 0.2f);
                yield return Sec(1f);
                tent.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return null;
                if (!PainterPanel.IsOpen) { Result("FAIL", "D8 painter on the war tent", "did not open"); yield break; }
                PainterPanel.Design.Main = new Color32(0x2E, 0x4A, 0x2E, 255);
                PainterPanel.Design.Pattern = "stripes";
                PainterPanel.Apply();
                yield return Sec(1.5f);
                string tentDesign = tnv.GetZDO().GetString(Kit.DesignKey, "");
                Material canvas = ClothOf(tent, "OP_Canvas");
                Check(tentDesign.StartsWith("v1|stripes|#2E4A2E", StringComparison.Ordinal) && canvas != null && Hex(canvas.color) == "2E4A2E",
                    "D8 Apply on the war tent saves its design, and its canvas (tiling cloth) takes the design's main colour (B19)",
                    $"stored '{tentDesign}'; canvas '{canvas?.name}' {(canvas != null ? Hex(canvas.color) : "-")}");
                yield return LookAt(tent, 4f);
                yield return Shot("D_tent_painted", false);

                // ---------------------------------------------------------------- D9
                tent.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return null;
                PainterPanel.Reset();
                yield return Sec(1.5f);
                ClothDesign want = ClothDesign.TryParse(tnv.GetZDO().GetString(Kit.TintKey, ""), out ClothDesign t) ? t : ClothDesign.Default();
                Material after = ClothOf(tent, "OP_Canvas");
                Check(tnv.GetZDO().GetString(Kit.DesignKey, "") == "" && after != null && Hex(after.color) == ClothDesign.Hex(want.Main) && ClothPainter.OwnText() == "",
                    "D9 Reset takes the design off the war tent: it shows its own colour again, and the player's own design is forgotten (B19)",
                    $"design '{tnv.GetZDO().GetString(Kit.DesignKey, "")}'; canvas {(after != null ? Hex(after.color) : "-")} (want {ClothDesign.Hex(want.Main)}); own '{ClothPainter.OwnText()}'");

                // ---------------------------------------------------------------- D12, D13 (Menus schema rule 7 as amended 2026-12-13)
                // As AwayFromHome's U13/U14 (commit f164d54): GUI.tooltip is IMGUI's ONE global string, so a window clears it first.
                // D12: rest the REAL pointer on the painter's controls until one draws its tip (a colour swatch's hex).
                tent.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return Sec(0.5f);
                string tip = null; int pass = 0; bool focused = Application.isFocused;
                // run 20261213-185316: no tip found with the window open, where the full run 181420 found one. A second, slower pass (8
                // frames a point) before a FAIL, and the game window's focus on the line: the real pointer only drives IMGUI's hover in a
                // focused window.
                for (pass = 1; pass <= 2 && tip == null && PainterPanel.IsOpen; pass++)
                {
                    Rect w = PainterPanel.Window._rect;
                    for (float fy = 0.25f; fy <= 0.85f && tip == null; fy += 0.025f)
                        for (float fx = 0.10f; fx <= 0.90f && tip == null; fx += 0.08f)
                        {
                            DPointerAt(w.x + w.width * fx, w.y + w.height * fy);
                            int f0 = Time.frameCount;
                            for (int k = 0; k < (pass == 1 ? 4 : 8); k++) yield return null;
                            if (PainterWindow.LastTipFrame > f0 && !string.IsNullOrEmpty(PainterWindow.LastTipDrawn)) tip = PainterWindow.LastTipDrawn;
                        }
                }
                Check(tip != null, "D12 a control's tip is drawn while the pointer rests on it (Menus schema rule 7)",
                    tip != null ? $"'{tip}' (pass {pass - 1})" : $"no tip found over the painter window in 2 passes (open {PainterPanel.IsOpen}; the game window focused {focused} at the start, {Application.isFocused} at the end)");
                // D13 by SENTINEL (the lead's ruling, 2026-12-13; AwayFromHome's U14 and ALICE's U07 the same day): no pointer and no focus.
                // The painter is closed, the sentinel is put into GUI.tooltip just before the painter window draws (TipChecks.cs), the
                // painter opens again on the tent, and the sentinel must never be drawn. D13b, the control: with BeginWindowTip skipped
                // (the pre-fix path) the same sentinel IS drawn, so D13 can fail.
                PainterPanel.Close();
                yield return null;
                InstallTipSeams();
                sTipSentinel = TipSentinel;
                int open0 = Time.frameCount;
                tent.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return Sec(1.5f);
                bool drawn = PainterWindow.LastTipFrame > open0 && PainterWindow.LastTipDrawn == TipSentinel;
                Check(PainterPanel.IsOpen && !drawn, "D13 a closed window's tip is not drawn by the next window (a leftover tip, the sentinel, is never drawn) (Menus schema rule 7)",
                    $"sentinel '{TipSentinel}' left in GUI.tooltip before the painter window drew; drawn: {(drawn ? "YES" : "never")}; painter open {PainterPanel.IsOpen}");
                sSkipBeginWindowTip = true;
                int open1 = Time.frameCount;
                yield return Sec(1.0f);
                bool drawnPreFix = PainterWindow.LastTipFrame > open1 && PainterWindow.LastTipDrawn == TipSentinel;
                sSkipBeginWindowTip = false;
                sTipSentinel = null;
                Check(drawnPreFix, "D13b control: with BeginWindowTip skipped (the pre-fix path) the same sentinel IS drawn, so D13 can fail",
                    $"sentinel drawn on the pre-fix path: {(drawnPreFix ? "yes" : "NO")}");
                PainterPanel.Close();
                yield return null;

                // ---------------------------------------------------------------- D10
                bool was = Configuration.painterEnabled.Value;
                Configuration.painterEnabled.Value = false;
                yield return null;
                string off = ClothPainter.LocalRefusal(standard.GetComponent<Piece>());
                standard.GetComponent<ClothPaintable>().Interact(me, false, false);
                yield return null;
                bool stayedShut = !PainterPanel.IsOpen;
                Configuration.painterEnabled.Value = was;
                Check(off == "$gmw_paint_msg_off" && stayedShut, "D10 the server's switch (5 - Painter, Enabled) turns the painter off for everyone (B13, B19)", $"refusal '{off}', the painter stayed shut {stayedShut}");
            }
            finally
            {
                PainterPanel.Close();
                ClothPainter.SetOwn("");      // the character is reused by the next run: phase T must find no own design
            }
        }
    }
}
