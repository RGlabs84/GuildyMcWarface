using System;
using System.Collections.Generic;
using SharedUI;
using UnityEngine;

namespace GuildyMcWarface
{
    /// <summary>
    /// The cloth painter (B19), Sailwright's painter (Sailwright/UI/PainterPanel.cs) adapted: pattern, main and second
    /// colour, emblem, emblem colour and size; swatches plus hex entry; every pick previews on the real piece for this
    /// player alone (ClothTint.SetPreview); Apply sends it to the piece's owner and from there to everyone; Reset takes the
    /// design off; Cancel and Esc close. Drawn in <see cref="PainterWindow"/>, the stable's gilt frame (libs-Tools/SharedUI).
    /// </summary>
    internal static class PainterPanel
    {
        private const float Width = 660f, Height = 720f;
        private const float CloseDistance = 10f;
        private const float PreviewDelay = 0.2f;      // painting a banner costs a few frames: wait until clicking settles
        private const float ApplyTimeout = 6f;

        private static readonly PainterWindow Window = new PainterWindow("ClothPainter", Width, Height);

        private static ClothTint _tint;
        private static ClothDesign _design;
        private static string _title, _message;
        private static bool _dirty, _inOutpost;
        private static float _dirtyAt;
        private static Action _pending;
        private static readonly Dictionary<string, string> HexBuffers = new Dictionary<string, string>();

        /// <summary>Pieces waiting for their owner to store what was applied; the preview stays until it lands.</summary>
        private static readonly List<(ClothTint tint, string design, float until)> Applied = new List<(ClothTint, string, float)>();

        /// <summary>Frame on which Esc closed the painter: the pause menu must not open on that same key press.</summary>
        internal static int ClosedByEscFrame = -1;

        public static bool IsOpen => _tint != null;

        /// <summary>The piece the painter is open on (for the test driver).</summary>
        public static ClothTint Piece => _tint;

        /// <summary>The design being edited (for the test driver).</summary>
        public static ClothDesign Design => _design;

        // ── open / close ─────────────────────────────────────────────────────

        internal static void Open(ClothTint tint)
        {
            _tint = tint;
            _design = StartingDesign(tint);
            Piece piece = tint.GetComponent<Piece>();
            string name = piece != null && Localization.instance != null ? Localization.instance.Localize(piece.m_name) : tint.name;
            _title = GmwText.L("gmw_paint_title") + ": " + name;
            _inOutpost = OutpostColours.TryFor(tint, out _);
            HexBuffers.Clear();
            _message = null;
            _dirty = false;
            _pending = null;
            Applied.RemoveAll(a => a.tint == tint);
            Window.Open();
        }

        /// <summary>What the painter starts from: the piece's design, else its colour as the main colour, else the player's own design, else the default.</summary>
        private static ClothDesign StartingDesign(ClothTint tint)
        {
            ClothDesign own = tint.Own();
            if (own != null && own.IsPainted) return own.Clone();
            if (own == null && ClothPainter.TryOwnDesign(out ClothDesign mine)) return mine.Clone();
            var start = new ClothDesign { Main = (own ?? ClothDesign.Default()).Main };
            return start.Seal();
        }

        public static void Close(bool keepPreview = false)
        {
            if (_tint != null && !keepPreview) _tint.SetPreview(null);
            _tint = null;
            _pending = null;
        }

        internal static void FreeCursor()
        {
            if (!IsOpen) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        // ── per frame ────────────────────────────────────────────────────────

        public static void Tick()
        {
            TickApplied();
            if (!IsOpen) return;

            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || p.InCutscene() || _tint == null || _tint.View == null || !ClothPainter.Enabled ||
                Vector3.Distance(p.transform.position, _tint.transform.position) > CloseDistance || PainterWindow.VanillaMenuOpen())
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ClosedByEscFrame = Time.frameCount;
                Close();
                return;
            }
            if (_dirty && Time.unscaledTime - _dirtyAt >= PreviewDelay)
            {
                _dirty = false;
                _tint.SetPreview(_design.Clone().Seal());
            }
        }

        private static void TickApplied()
        {
            for (int i = Applied.Count - 1; i >= 0; i--)
            {
                var (t, design, until) = Applied[i];
                if (t == null || t.View == null) { Applied.RemoveAt(i); continue; }
                if (t.View.GetZDO().GetString(Kit.DesignKey, "") == design)
                {
                    if (t != _tint) t.SetPreview(null);      // the stored design shows on its own now
                    Applied.RemoveAt(i);
                }
                else if (Time.unscaledTime > until)
                {
                    if (t != _tint) t.SetPreview(null);
                    Applied.RemoveAt(i);
                    Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "$gmw_paint_msg_not_taken");
                }
            }
        }

        private static void MarkDirty()
        {
            _dirty = true;
            _dirtyAt = Time.unscaledTime;
        }

        // ── drawing ──────────────────────────────────────────────────────────

        public static void OnGUI()
        {
            // A click from the last pass runs at the start of a Layout pass, before anything is drawn: an action that adds or
            // removes a control must change the state before Layout counts the controls (Sailwright's rule 10b and 11).
            if (_pending != null && Event.current.type == EventType.Layout)
            {
                Action a = _pending;
                _pending = null;
                try { a(); } catch (Exception e) { Plugin.Log.LogWarning($"GuildyMcWarface: painter: {e.Message}"); }
            }
            if (!IsOpen) return;
            FreeCursor();
            Window.Draw(_title, DrawBody, _message, DrawButtons, T("gmw_paint_footer"));
        }

        private static string T(string key) => GmwText.L(key);

        private static void DrawBody()
        {
            GUILayout.Label(T("gmw_paint_hint"), PainterWindow.WrappedNote);
            GUILayout.Label(T("gmw_paint_where"), PainterWindow.WrappedNote);
            if (_inOutpost) GUILayout.Label(T("gmw_paint_outpost"), PainterWindow.WrappedNote);

            Section("gmw_paint_sec_pattern");
            Grid(ClothPatterns.Ids, _design.Pattern, 5, id => { _design.Pattern = id; MarkDirty(); }, id => T("gmw_pattern_" + id));

            Section("gmw_paint_sec_main");
            ColourRow("main", _design.Main, c => { _design.Main = c; MarkDirty(); }, true);

            Section("gmw_paint_sec_second");
            ColourRow("second", _design.Second, c => { _design.Second = c; MarkDirty(); }, _design.Pattern != "solid");

            Section("gmw_paint_sec_emblem");
            Grid(ClothEmblems.Ids, _design.Emblem, 4, id => { _design.Emblem = id; MarkDirty(); }, id => T("gmw_emblem_" + id));

            bool hasEmblem = _design.Emblem != "none";
            Section("gmw_paint_sec_emblem_colour");
            ColourRow("emblem", _design.EmblemColour, c => { _design.EmblemColour = c; MarkDirty(); }, hasEmblem);

            Section("gmw_paint_sec_emblem_size");
            GUI.enabled = hasEmblem;
            string[] sizes = { "gmw_paint_size_small", "gmw_paint_size_medium", "gmw_paint_size_large" };
            float sizeWidth = 110f;
            foreach (string key in sizes)
                sizeWidth = Math.Max(sizeWidth, Fit(new GUIContent(T(key)), GiltFrameTheme.Primary, 110f));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
            {
                int size = i + 1;
                if (GUILayout.Button(T(sizes[i]), _design.EmblemSize == size ? GiltFrameTheme.Primary : GiltFrameTheme.Button, GUILayout.Width(sizeWidth)))
                    _pending = () => { _design.EmblemSize = size; MarkDirty(); };
                GUILayout.Space(4f);
            }
            GUILayout.EndHorizontal();
            GUI.enabled = true;
        }

        private static void DrawButtons()
        {
            var apply = new GUIContent(T("gmw_paint_apply"), T("gmw_paint_apply_tip"));
            var reset = new GUIContent(T("gmw_paint_reset"), T("gmw_paint_reset_tip"));
            var cancel = new GUIContent(T("gmw_paint_cancel"), T("gmw_paint_cancel_tip"));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(apply, GiltFrameTheme.Primary, GUILayout.Width(Fit(apply, GiltFrameTheme.Primary, 150f))))
                _pending = Apply;
            GUILayout.Space(4f);
            if (GUILayout.Button(reset, GiltFrameTheme.Button, GUILayout.Width(Fit(reset, GiltFrameTheme.Button, 150f))))
                _pending = Reset;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(cancel, GiltFrameTheme.Button, GUILayout.Width(Fit(cancel, GiltFrameTheme.Button, 150f))))
                _pending = () => Close();
            GUILayout.EndHorizontal();
        }

        private static void Section(string key)
        {
            GUILayout.Space(8f);
            GUILayout.Label(T(key), GiltFrameTheme.Header);
        }

        /// <summary>A button wide enough for its words (German and Russian run long), never under <paramref name="min"/>.</summary>
        private static float Fit(GUIContent content, GUIStyle style, float min) => Math.Max(min, style.CalcSize(content).x + 20f);

        private static float BodyWidth()
        {
            Rect r = Window.Rect;
            return GiltFrameTheme.Body(new Rect(0f, 0f, r.width, r.height)).width - 20f;
        }

        private static void Grid(string[] ids, string selected, int maxColumns, Action<string> pick, Func<string, string> label)
        {
            const float gap = 4f;
            float cell = 104f;
            foreach (string id in ids)
                cell = Math.Max(cell, Fit(new GUIContent(label(id)), GiltFrameTheme.Primary, 104f));
            int columns = Mathf.Clamp(Mathf.FloorToInt((BodyWidth() + gap) / (cell + gap)), 1, maxColumns);

            for (int i = 0; i < ids.Length; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Math.Min(ids.Length, i + columns); j++)
                {
                    string id = ids[j];
                    if (GUILayout.Button(label(id), id == selected ? GiltFrameTheme.Primary : GiltFrameTheme.Button, GUILayout.Width(cell)))
                        _pending = () => pick(id);
                    GUILayout.Space(gap);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(2f);
            }
        }

        private static void ColourRow(string slot, Color32 current, Action<Color32> pick, bool enabled)
        {
            GUI.enabled = enabled;
            Color32[] pal = ClothDesign.Palette;
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int k = row * 8; k < row * 8 + 8 && k < pal.Length; k++)
                {
                    Color32 c = pal[k];
                    string hex = "#" + ClothDesign.Hex(c);
                    Rect r = GUILayoutUtility.GetRect(34f, 26f, GUILayout.Width(34f), GUILayout.Height(26f));
                    GiltFrameTheme.DrawFill(r, new Color(c.r / 255f, c.g / 255f, c.b / 255f, enabled ? 1f : 0.35f));
                    if (SameColour(c, current)) GiltFrameTheme.DrawOutline(r, GiltFrameTheme.GoldBright, 3f);
                    else GiltFrameTheme.DrawOutline(r, GiltFrameTheme.MetalDeep(0.9f), 1f);
                    if (GUI.Button(r, new GUIContent("", hex), GUIStyle.none))
                        _pending = () => { pick(c); HexBuffers[slot] = hex; };
                    GUILayout.Space(4f);
                }
                if (row == 0)
                {
                    GUILayout.Space(10f);
                    if (!HexBuffers.TryGetValue(slot, out string buf)) buf = "#" + ClothDesign.Hex(current);
                    Rect field = GUILayoutUtility.GetRect(96f, 26f, GiltFrameTheme.Field, GUILayout.Width(96f));
                    string edited = GUI.TextField(field, buf, 7, GiltFrameTheme.Field);
                    GUI.Label(field, new GUIContent("", T("gmw_paint_hex_tip")), GUIStyle.none);
                    if (edited != buf)
                    {
                        HexBuffers[slot] = edited;
                        string bare = edited.Trim().TrimStart('#');
                        if (bare.Length == 6 && ClothDesign.TryParseColour(bare, out Color32 typed)) _pending = () => pick(typed);
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(3f);
            }
            GUI.enabled = true;
        }

        private static bool SameColour(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        // ── actions ──────────────────────────────────────────────────────────

        /// <summary>Saves the design on the piece (through its owner) and as the player's own.</summary>
        internal static void Apply()
        {
            if (_tint == null) return;
            string refusal = ClothPainter.LocalRefusal(_tint);
            if (refusal != null) { _message = T("gmw_paint_msg_no_longer"); return; }
            ClothDesign d = _design.Clone().Seal();
            _tint.SetPreview(d);              // keep showing it until the owner has stored it
            ClothPainter.Request(_tint, d.Text);
            ClothPainter.SetOwn(d.Text);
            Applied.RemoveAll(a => a.tint == _tint);
            Applied.Add((_tint, d.Text, Time.unscaledTime + ApplyTimeout));
            Player.m_localPlayer?.Message(MessageHud.MessageType.TopLeft, "$gmw_paint_msg_painted");
            Close(keepPreview: true);
        }

        /// <summary>Takes the design off the piece (it shows its own colour or the default again) and forgets the player's own.</summary>
        internal static void Reset()
        {
            if (_tint == null) return;
            ClothTint t = _tint;
            ClothPainter.Request(t, "");
            ClothPainter.SetOwn("");
            string tint = t.View != null ? t.View.GetZDO().GetString(Kit.TintKey, "") : "";
            t.SetPreview(ClothDesign.TryParse(tint, out ClothDesign plain) && !plain.IsPainted ? plain : ClothDesign.Default());
            Applied.RemoveAll(a => a.tint == t);
            Applied.Add((t, "", Time.unscaledTime + ApplyTimeout));
            Player.m_localPlayer?.Message(MessageHud.MessageType.TopLeft, "$gmw_paint_msg_reset");
            Close(keepPreview: true);
        }
    }

    /// <summary>
    /// The window every painter page is drawn in: SailwrightWindow (menus schema v2) adapted. A real GUI.Window in the
    /// shared gilt frame, dragged by any empty part; never taller than the screen (the body scrolls); a fixed button row and
    /// a footer; tooltips at the cursor. Where it was dragged to is kept for this session only: the kit has no client-only
    /// setting (B13), so nothing is written to a config file.
    /// </summary>
    internal sealed class PainterWindow
    {
        private readonly int _id;
        private readonly float _width, _designHeight;
        private Rect _rect;
        private bool _placed;
        private Vector2 _bodyScroll;
        private Action _body, _buttons;
        private string _title, _status, _footer;

        private static GUIStyle _statusStyle, _tooltipStyle;
        private static Texture2D _tooltipBg;

        public static GUIStyle WrappedNote
        {
            get
            {
                if (_statusStyle == null || _statusStyle.font != GiltFrameTheme.Note.font || _statusStyle.fontSize != GiltFrameTheme.Note.fontSize)
                    _statusStyle = new GUIStyle(GiltFrameTheme.Note) { wordWrap = true };
                return _statusStyle;
            }
        }

        public PainterWindow(string name, float width, float designHeight)
        {
            _id = ("GuildyMcWarface_" + name).GetStableHashCode();
            _width = width;
            _designHeight = designHeight;
            _rect = new Rect(0f, 0f, width, designHeight);
        }

        public Rect Rect => _rect;

        /// <summary>Where it was left this session, or centred; then onto the screen.</summary>
        public void Open()
        {
            _bodyScroll = Vector2.zero;
            _rect.width = Mathf.Min(_width, Mathf.Max(200f, Screen.width));
            _rect.height = Mathf.Min(_designHeight, Mathf.Max(200f, Screen.height));
            if (!_placed)
            {
                _rect.x = (Screen.width - _rect.width) * 0.5f;
                _rect.y = (Screen.height - _rect.height) * 0.5f;
            }
            FitToScreen();
        }

        public static bool VanillaMenuOpen()
        {
            try { return InventoryGui.IsVisible() || Menu.IsVisible() || Minimap.IsOpen(); }
            catch { return false; }
        }

        public void Draw(string title, Action body, string status, Action buttons, string footer)
        {
            GiltFrameTheme.EnsureBuilt(GiltFrameTheme.Gold);
            _title = title;
            _body = body;
            _status = status;
            _buttons = buttons;
            _footer = footer;

            FitToScreen();
            Rect before = _rect;
            _rect = GUI.Window(_id, _rect, DrawWindow, GUIContent.none, GUIStyle.none);
            if (_rect.x != before.x || _rect.y != before.y)
            {
                FitToScreen();
                _placed = true;
            }
        }

        // The clear itself, as its own method like AwayFromHome's KeeperUIManager.BeginWindowTip, so the client autotest's D13 control can
        // skip it (the pre-fix path) and show that D13 can fail.
        internal static void BeginWindowTip() => GUI.tooltip = string.Empty;

        private void DrawWindow(int id)
        {
            // Menus schema rule 7 as amended 2026-12-13 (the owner: "Amend; Fatty now too"): GUI.tooltip is IMGUI's ONE global string,
            // not this window's. Cleared first, so a tip is drawn only when a control set it in this window's own pass, and a tip left by
            // another window (or by this one before it closed) is never drawn here with the mouse still. As AwayFromHome f164d54.
            BeginWindowTip();
            Rect win = new Rect(0f, 0f, _rect.width, _rect.height);
            GiltFrameTheme.DrawWindow(win, _title);

            Rect body = GiltFrameTheme.Body(win);
            GUILayout.BeginArea(body);
            GUILayout.BeginVertical();
            _bodyScroll = GUILayout.BeginScrollView(_bodyScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar,
                GUIStyle.none, GUILayout.ExpandHeight(true));
            try { _body?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogWarning($"GuildyMcWarface: painter window: {e.Message}"); }
            GUILayout.EndScrollView();
            GUI.enabled = true;   // a body that greyed out its last row must not grey out the buttons

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(4f);
                GUILayout.Label(_status, WrappedNote);
            }

            GUILayout.Space(6f);
            try { _buttons?.Invoke(); }
            catch (Exception e) { Plugin.Log.LogWarning($"GuildyMcWarface: painter window: {e.Message}"); }

            GUILayout.EndVertical();
            GUILayout.EndArea();

            if (!string.IsNullOrEmpty(_footer))
                GUI.Label(GiltFrameTheme.FooterLine(win), _footer, GiltFrameTheme.Footer);

            DrawFloatingTooltip(win);

            // LAST, over the whole window: only a press on empty panel (title, frame, labels, gaps) starts a drag.
            GUI.DragWindow(new Rect(0f, 0f, win.width, win.height));
        }

        private void FitToScreen()
        {
            _rect.width = Mathf.Min(_width, Mathf.Max(200f, Screen.width));
            _rect.height = Mathf.Min(_designHeight, Mathf.Max(200f, Screen.height));
            _rect.x = Mathf.Clamp(_rect.x, 0f, Mathf.Max(0f, Screen.width - _rect.width));
            _rect.y = Mathf.Clamp(_rect.y, 0f, Mathf.Max(0f, Screen.height - _rect.height));
        }

        // GUI.tooltip is only filled in the repaint pass AFTER the hovered control drew, so this runs last in the window.
        // LastTipDrawn / LastTipFrame: what the last repaint drew, for the client autotest (D12, D13).
        internal static string LastTipDrawn;
        internal static int LastTipFrame = -1;

        private static void DrawFloatingTooltip(Rect win)
        {
            if (string.IsNullOrEmpty(GUI.tooltip)) return;
            if (Event.current.type == EventType.Repaint) { LastTipDrawn = GUI.tooltip; LastTipFrame = Time.frameCount; }
            if (_tooltipStyle == null || _tooltipBg == null)
            {
                _tooltipBg = new Texture2D(1, 1);
                _tooltipBg.SetPixel(0, 0, new Color(0.10f, 0.08f, 0.05f, 0.97f));
                _tooltipBg.Apply();
                _tooltipStyle = new GUIStyle(GiltFrameTheme.Note)
                {
                    wordWrap = true,
                    padding = new RectOffset(9, 9, 7, 7),
                    normal = { background = _tooltipBg, textColor = new Color(0.92f, 0.87f, 0.74f, 1f) },
                };
            }
            var content = new GUIContent(GUI.tooltip);
            float width = Mathf.Min(300f, win.width - 24f);
            float height = _tooltipStyle.CalcHeight(content, width);
            Vector2 mouse = Event.current.mousePosition;
            var box = new Rect(mouse.x + 16f, mouse.y + 24f, width, height);
            if (box.xMax > win.width - 8f) box.x = Mathf.Max(8f, win.width - 8f - width);
            if (box.yMax > win.height - 8f) box.y = mouse.y - height - 10f;
            GUI.Label(box, content, _tooltipStyle);
        }
    }
}
