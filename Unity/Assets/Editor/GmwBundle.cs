// Step 4: build-menu icons, then ONE LZ4 bundle (shipped as a file beside the DLL), then a probe of the BUILT file.
// "All" runs materials, prefabs, the tents' fit test and this in one editor start.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Bundle
    {
        public const string Icons = "Assets/Outposts/Icons";
        public static string OutDir => Path.Combine(Kit.ProjectRoot, "AssetBundles");

        public static void All()
        {
            Report.FailedSteps = 0;
            Step("import", Import.Do);
            Step("materials", r => { Materials.Build(r); AssetDatabase.SaveAssets(); });
            Step("prefabs", Prefabs.Build);
            Step("fit", Fit.Check);
            Step("bundle", Build);
            if (Application.isBatchMode) EditorApplication.Exit(Report.FailedSteps > 0 ? 1 : 0);
        }

        private static void Step(string name, Action<Report> body)
        {
            var rep = new Report(name);
            try { body(rep); rep.Finish(false); }
            catch (Exception ex) { rep.Crash(ex, false); }
        }

        public static void Run()
        {
            var rep = new Report("bundle");
            try { Build(rep); rep.Finish(); }
            catch (Exception ex) { rep.Crash(ex); }
        }

        public static void Build(Report rep)
        {
            // ---- icons: 256 px, transparent, from two renders (black and white ground) ----
            Kit.EnsureFolder(Icons);
            var iconTiles = new List<Texture2D>();
            foreach (var a in Kit.Assets)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.Prefabs}/{a.name}.prefab");
                if (prefab == null) { rep.Check(false, $"{a.name}: prefab missing, no icon"); continue; }
                float pitch = a.height < 1.5f ? 32f : 16f;
                Action<GameObject> prep = g => Materials.Tint(g, Kit.Oxblood);
                Texture2D onBlack = Shots.Render(prefab, 210f, pitch, 256, Color.black, prep), onWhite = Shots.Render(prefab, 210f, pitch, 256, Color.white, prep);
                Color[] kb = onBlack.GetPixels(), kw = onWhite.GetPixels();
                var px = new Color[kb.Length];
                int solid = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    float alpha = Mathf.Clamp01(1f - Mathf.Max(kw[i].r - kb[i].r, Mathf.Max(kw[i].g - kb[i].g, kw[i].b - kb[i].b)));
                    px[i] = alpha > 0.004f ? new Color(kb[i].r / alpha, kb[i].g / alpha, kb[i].b / alpha, alpha) : new Color(0, 0, 0, 0);
                    if (alpha > 0.5f) solid++;
                }
                var icon = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                icon.SetPixels(px); icon.Apply();
                string path = $"{Icons}/icon_{a.name}.png";
                File.WriteAllBytes(Path.Combine(Kit.ProjectRoot, path), icon.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.sRGBTexture = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;      // crunch and block compression ruin small UI icons
                ti.SaveAndReimport();
                // the pennant line is a thin rope: about 2% of its frame; an empty or a flooded icon is what this catches
                rep.Check(solid > 256 * 256 * 0.01f && solid < 256 * 256 * 0.95f && AssetDatabase.LoadAssetAtPath<Sprite>(path) != null, $"{a.name}: icon drawn ({100f * solid / (256 * 256):0}% of the frame is the piece)");
                iconTiles.Add(onBlack);
            }
            Shots.Sheet(iconTiles, 6, Path.Combine(Kit.ReportDir, "icons_sheet.png"));

            // ---- build ----
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            var names = new List<string>();
            foreach (var a in Kit.Assets)
            {
                string p = $"{Kit.Prefabs}/{a.name}.prefab";
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                names.Add(p);
                names.Add($"{Icons}/icon_{a.name}.png");
            }
            AssetDatabase.Refresh();
            Directory.CreateDirectory(OutDir);
            string file = Path.Combine(OutDir, Kit.BundleName);
            if (File.Exists(file)) File.Delete(file);
            var build = new AssetBundleBuild { assetBundleName = Kit.BundleName, assetNames = names.ToArray() };
            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(OutDir, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
            rep.Check(manifest != null && manifest.GetAllAssetBundles().Contains(Kit.BundleName), "BuildAssetBundles returned a manifest that lists the bundle");
            long size = File.Exists(file) ? new FileInfo(file).Length : 0;
            rep.Check(size > 2 * 1024 * 1024 && size < 40 * 1024 * 1024, $"bundle file {Kit.BundleName}: {size / 1048576f:0.00} MB (expected 2 to 40 MB: 21 textures at up to 1024 px, 12 icons, 30,553 triangles)");
            string mf = file + ".manifest";
            string mfText = File.Exists(mf) ? File.ReadAllText(mf) : "";
            int listed = names.Count(n => mfText.Contains(n));
            rep.Check(listed == names.Count, $"manifest lists {listed} of {names.Count} assets (12 prefabs, 12 icons)");
            rep.Check(!mfText.Contains(".fbx"), "manifest names no FBX as an asset (the prefabs are unlinked copies)");
            // LZ4: the header of a UnityFS file carries the compression in its flags; BuildAssetBundles was asked for ChunkBasedCompression
            if (size > 0) rep.Line("first bytes: " + System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(file).Take(7).ToArray()));

            // ---- probe the BUILT file ----
            if (size == 0) { rep.Check(false, "no bundle to probe"); return; }
            AssetBundle.UnloadAllAssetBundles(true);
            AssetBundle ab = AssetBundle.LoadFromFile(file);
            if (ab == null) { rep.Check(false, "the built bundle does not load"); return; }
            try
            {
                string[] all = ab.GetAllAssetNames();
                rep.Line($"built bundle holds {all.Length} named assets");
                int tris = 0;
                foreach (var a in Kit.Assets)
                {
                    var go = ab.LoadAsset<GameObject>(a.name);
                    var icon = ab.LoadAsset<Sprite>("icon_" + a.name);
                    if (go == null) { rep.Check(false, $"{a.name}: NOT in the built bundle"); continue; }
                    var filters = go.GetComponentsInChildren<MeshFilter>(true);
                    var rends = go.GetComponentsInChildren<Renderer>(true);
                    var cols = go.GetComponentsInChildren<Collider>(true);
                    int nullMesh = filters.Count(f => f.sharedMesh == null);
                    int nullMat = rends.Sum(r => r.sharedMaterials.Count(m => m == null));
                    int nullTex = rends.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Sum(m => new[] { "_MainTex", "_BumpMap", "_MetallicGlossMap" }.Count(p => m.GetTexture(p) == null));
                    int badShader = rends.SelectMany(r => r.sharedMaterials).Where(m => m != null).Count(m => m.shader == null || m.shader.name != "Standard");
                    int nullCol = cols.Count(c => c is MeshCollider mc && (mc.sharedMesh == null || !mc.convex));
                    int t = filters.Where(f => f.sharedMesh != null).Sum(f => (int)(f.sharedMesh.GetIndexCount(0) / 3));
                    tris += t;
                    bool parts = go.transform.Find("model") != null && go.transform.Find("colliders") != null && go.transform.Find("markers") != null;
                    rep.Check(nullMesh == 0 && nullMat == 0 && nullTex == 0 && badShader == 0 && nullCol == 0 && t == a.tris && parts && icon != null && cols.Length > 0,
                        $"{a.name} in the BUILT bundle: {filters.Length} meshes ({nullMesh} null), {t} triangles (model {a.tris}), {rends.Length} renderers ({nullMat} null materials, {nullTex} null textures, {badShader} not Standard), {cols.Length} colliders ({nullCol} bad), model/colliders/markers {parts}, icon {(icon != null)}");
                }
                rep.Check(tris == Kit.Assets.Sum(a => a.tris), $"kit total in the built bundle: {tris} triangles (30,553 in the art audit)");
                var mats = Kit.Assets.Select(a => ab.LoadAsset<GameObject>(a.name)).Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
                rep.Check(mats.Count == Kit.Mats.Length && Kit.Mats.All(k => mats.Any(m => m.name == k.name && Mathf.Approximately(m.GetTextureScale("_MainTex").x, k.tiling) && m.IsKeywordEnabled("_NORMALMAP") && m.IsKeywordEnabled("_METALLICGLOSSMAP"))),
                    $"{Kit.Mats.Length} materials in the built bundle (the kit's nine and the rack's four), each with its tiling and both keywords ({string.Join(", ", mats.Select(m => m.name + " x" + m.GetTextureScale("_MainTex").x).OrderBy(s => s))})");

                // a render FROM the built bundle: what the file holds, not what the project holds
                var tiles = new List<Texture2D>();
                foreach (var a in Kit.Assets)
                {
                    var go = ab.LoadAsset<GameObject>(a.name);
                    if (go != null) tiles.Add(Shots.Render(go, 205f, 16f, 384, null, g => Materials.Tint(g, Kit.Oxblood)));
                }
                Shots.Sheet(tiles, 4, Path.Combine(Kit.ReportDir, "bundle_sheet.png"));
                rep.Line("render: Reports/bundle_sheet.png (the twelve prefabs loaded from the BUILT bundle, tinted slots oxblood); Reports/icons_sheet.png");
            }
            finally { ab.Unload(true); }
        }
    }
}
