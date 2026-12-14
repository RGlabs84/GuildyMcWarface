// GuildyMcWarface (the Outposts war-camp kit): shared helpers for the editor steps.
// Every step is run in batch mode WITH a graphics device (never -nographics: renders and bakes come back empty):
//   Unity.exe -batchmode -projectPath <Unity> -executeMethod Gmw.<Step>.Run -logFile <log>
// Each step writes Reports/<step>.txt, ends it with "VERDICT: PASS|FAIL (n failed of m checks)" and exits 0 or 1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Kit
    {
        public const string Models = "Assets/Outposts/Models";
        public const string Textures = "Assets/Outposts/Textures";
        public const string Materials = "Assets/Outposts/Materials";
        public const string Prefabs = "Assets/Outposts/Prefabs";
        public const string Generated = "Assets/Outposts/Generated";
        public const string BundleName = "guildymcwarface_kit";

        // name, size (x, depth, height) in metres from art/preview/final-v2/README.md, triangles from art/export/README.md
        public static readonly (string name, float x, float depth, float height, int tris)[] Assets =
        {
            ("OP_Standard", 1.81f, 1.46f, 6.05f, 2405), ("OP_PalisadeWall", 1.98f, 0.59f, 3.00f, 1302),
            ("OP_PalisadeGate", 4.03f, 1.07f, 3.67f, 3244), ("OP_WatchPlatform", 2.15f, 2.90f, 5.02f, 4636),
            ("OP_SpikeBarricade", 2.00f, 1.55f, 1.44f, 1156), ("OP_WarTent", 4.55f, 5.29f, 3.43f, 4324),
            ("OP_CommandTent", 6.45f, 5.31f, 4.71f, 6690), ("OP_Bedroll", 1.01f, 2.20f, 0.29f, 1022),
            ("OP_SupplyCache", 1.96f, 1.44f, 1.37f, 2482), ("OP_WeaponRack", 2.15f, 1.18f, 1.69f, 2238),     // 0.3.0: ASSET-010 v2 (art/PICKS.md), art/export-030/export.json
            ("OP_SignalBrazier", 0.84f, 0.85f, 2.84f, 1544), ("OP_PennantLine", 4.01f, 0.27f, 0.85f, 650),
        };

        // material, texture stem, Unity tiling (final-v2 README), tinted by code
        public static readonly (string name, string tex, float tiling, bool tinted)[] Mats =
        {
            ("OP_Timber", "op_timber", 1f, false), ("OP_TimberEnd", "op_timberend", 1f, false),
            ("OP_Canvas", "op_canvas", 0.5f, true), ("OP_Hide", "op_hide", 1f, false), ("OP_Rope", "op_rope", 1f, false),
            ("OP_Iron", "op_iron", 1f, false), ("OP_Bone", "op_bone", 1f, false),
            ("OP_ClothTint", "op_clothtint", 1f, true), ("OP_Banner", "op_banner", 1f, true),
            // 0.3.0: the weapon rack's own, battle-worn (final look B, "grimed and stained", picked 2026-12-13; art/blender/op_rack_textures.py)
            ("OP_RackTimber", "op_racktimber", 1f, false), ("OP_RackEnd", "op_rackend", 1f, false),
            ("OP_RackRope", "op_rackrope", 1f, false), ("OP_RackIron", "op_rackiron", 1f, false),
        };

        public static readonly Color Oxblood = new Color32(0x6E, 0x1F, 0x1C, 0xFF);

        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string ReportDir { get { string d = Path.Combine(ProjectRoot, "Reports"); Directory.CreateDirectory(d); return d; } }

        public static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }

        public static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static int Triangles(GameObject go) =>
            go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).Sum(f => f.sharedMesh.triangles.Length / 3);
    }

    /// <summary>One step's report: lines, checks with a denominator, a verdict, an exit code.</summary>
    public sealed class Report
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly string _name;
        public int Checks, Failed, NotAssessed;

        public Report(string name) { _name = name; Line($"# {name}  {DateTime.Now:yyyy-MM-dd HH:mm:ss}  Unity {Application.unityVersion}  graphics {SystemInfo.graphicsDeviceType}"); }
        public void Line(string s) { _sb.AppendLine(s); }
        public bool Check(bool ok, string what) { Checks++; if (!ok) Failed++; Line((ok ? "PASS  " : "FAIL  ") + what); return ok; }
        public void Skip(string what) { NotAssessed++; Line("NOT ASSESSED  " + what); }

        public static int FailedSteps;

        public void Finish(bool exit = true)
        {
            string v = Failed > 0 ? "FAIL" : "PASS";
            Line($"VERDICT: {v} ({Failed} failed of {Checks} checks; {NotAssessed} not assessed)");
            File.WriteAllText(Path.Combine(Kit.ReportDir, _name + ".txt"), _sb.ToString());
            Debug.Log(_sb.ToString());
            if (Failed > 0) FailedSteps++;
            if (exit && Application.isBatchMode) EditorApplication.Exit(FailedSteps > 0 ? 1 : 0);
        }

        public void Crash(Exception ex, bool exit = true)
        {
            Line("EXCEPTION: " + ex);
            Checks++; Failed++;
            Finish(exit);
        }
    }

    public static class Shots
    {
        /// <summary>Renders an instance of <paramref name="source"/> framed on its renderers. Yaw 0 looks along +Z (at the model's -Z face).</summary>
        public static Texture2D Render(GameObject source, float yaw, float pitch, int px, Color? background = null, Action<GameObject> prepare = null, bool ortho = false)
        {
            var pru = new PreviewRenderUtility();
            GameObject go = null;
            try
            {
                go = UnityEngine.Object.Instantiate(source);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                prepare?.Invoke(go);
                pru.AddSingleGO(go);
                Bounds b = Kit.RendererBounds(go);
                float radius = Mathf.Max(0.2f, b.extents.magnitude);
                pru.ambientColor = new Color(0.55f, 0.55f, 0.55f);
                pru.lights[0].intensity = 1.25f;
                pru.lights[0].transform.rotation = Quaternion.Euler(42f, yaw + 35f, 0f);
                pru.lights[1].intensity = 0.45f;
                pru.lights[1].transform.rotation = Quaternion.Euler(20f, yaw - 120f, 0f);
                Camera cam = pru.camera;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background ?? new Color(0.36f, 0.42f, 0.48f);
                cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 200f;
                if (ortho)
                {
                    cam.orthographic = true;
                    cam.orthographicSize = radius * 1.02f;
                    cam.transform.position = b.center - cam.transform.forward * (radius + 5f);
                }
                else
                {
                    cam.orthographic = false;
                    cam.fieldOfView = 30f;
                    float dist = radius / Mathf.Sin(15f * Mathf.Deg2Rad) * 1.02f;
                    cam.transform.position = b.center - cam.transform.forward * dist;
                }
                pru.BeginStaticPreview(new Rect(0, 0, px, px));
                cam.Render();
                return pru.EndStaticPreview();
            }
            finally
            {
                pru.Cleanup();
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>Tiles equal-sized square images into one sheet, row by row, and writes it as a PNG.</summary>
        public static void Sheet(IList<Texture2D> tiles, int columns, string file)
        {
            if (tiles.Count == 0) return;
            int px = tiles[0].width;
            int rows = (tiles.Count + columns - 1) / columns;
            var sheet = new Texture2D(px * columns, px * rows, TextureFormat.RGBA32, false);
            var fill = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(20, 20, 20, 255);
            sheet.SetPixels32(fill);
            for (int i = 0; i < tiles.Count; i++)
            {
                int cx = i % columns, cy = rows - 1 - i / columns;
                sheet.SetPixels(cx * px, cy * px, px, px, tiles[i].GetPixels());
            }
            sheet.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        public static float Coverage(Texture2D t, Color background)
        {
            var px = t.GetPixels32();
            Color32 bg = background;
            int n = 0;
            foreach (var p in px) if (Mathf.Abs(p.r - bg.r) + Mathf.Abs(p.g - bg.g) + Mathf.Abs(p.b - bg.b) > 12) n++;
            return n / (float)px.Length;
        }
    }
}
