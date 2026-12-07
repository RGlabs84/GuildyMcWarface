// Step 2: the nine materials, by NAME, with the tiling from art/preview/final-v2/README.md.
// Unity Standard (metallic workflow): _MainTex albedo (sRGB), _BumpMap normal (linear), _MetallicGlossMap with metallic in R
// and smoothness in A. Keywords are baked in here, because a MaterialPropertyBlock cannot switch one on at runtime.
// OP_Canvas, OP_ClothTint and OP_Banner stay white: the plugin tints them per piece (DESIGN.md B15).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Materials
    {
        public static Material Find(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Kit.Materials}/{name}.mat");

        public static void Run()
        {
            var rep = new Report("materials");
            try
            {
                Build(rep);
                AssetDatabase.SaveAssets();

                // the look, on the real models: every asset from the front three-quarter, tinted slots in oxblood as the plugin will
                var tiles = new List<Texture2D>();
                foreach (var a in Kit.Assets)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.Models}/{a.name}.fbx");
                    if (go == null) { rep.Check(false, $"{a.name}: model missing"); continue; }
                    int assigned = 0, total = 0;
                    Action<GameObject> prep = inst => { Assign(inst, out assigned, out total); Tint(inst, Kit.Oxblood); };
                    tiles.Add(Shots.Render(go, 205f, 14f, 448, null, prep));
                    rep.Check(assigned == total && total > 0, $"{a.name}: {assigned} of {total} renderers took a kit material by name");
                }
                Shots.Sheet(tiles, 4, Path.Combine(Kit.ReportDir, "materials_sheet.png"));
                rep.Line("render: Reports/materials_sheet.png (textured, tinted slots oxblood, yaw 205)");
                rep.Finish();
            }
            catch (Exception ex) { rep.Crash(ex); }
        }

        public static void Build(Report rep)
        {
            Kit.EnsureFolder(Kit.Materials);
            Shader standard = Shader.Find("Standard");
            rep.Check(standard != null, "the Standard shader is available");
            foreach (var m in Kit.Mats)
            {
                string path = $"{Kit.Materials}/{m.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(standard) { name = m.name }; AssetDatabase.CreateAsset(mat, path); }
                mat.shader = standard;
                var d = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit.Textures}/{m.tex}_d.png");
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit.Textures}/{m.tex}_n.png");
                var g = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Kit.Textures}/{m.tex}_m.png");
                mat.SetTexture("_MainTex", d);
                mat.SetTexture("_BumpMap", n);
                mat.SetTexture("_MetallicGlossMap", g);
                mat.SetFloat("_BumpScale", 1f);
                mat.SetFloat("_GlossMapScale", 1f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);          // 0 = the metallic map's alpha
                mat.SetFloat("_Mode", 0f);                               // opaque
                mat.SetColor("_Color", Color.white);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                var tiling = new Vector2(m.tiling, m.tiling);
                mat.SetTextureScale("_MainTex", tiling);                 // Standard samples every primary map with _MainTex's tiling
                mat.SetTextureOffset("_MainTex", Vector2.zero);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);

                var ni = AssetImporter.GetAtPath($"{Kit.Textures}/{m.tex}_n.png") as TextureImporter;
                var gi = AssetImporter.GetAtPath($"{Kit.Textures}/{m.tex}_m.png") as TextureImporter;
                bool ok = d != null && n != null && g != null && ni != null && ni.textureType == TextureImporterType.NormalMap && gi != null && !gi.sRGBTexture
                          && mat.IsKeywordEnabled("_NORMALMAP") && mat.IsKeywordEnabled("_METALLICGLOSSMAP") && Mathf.Approximately(mat.GetTextureScale("_MainTex").x, m.tiling);
                rep.Check(ok, $"{m.name}: albedo {(d ? d.name : "-")}, normal {(n ? n.name : "-")} (linear normal map), metallic/smoothness {(g ? g.name : "-")} (linear), tiling {m.tiling}, keywords {string.Join(" ", mat.shaderKeywords)}");
            }
        }

        /// <summary>Gives every renderer the kit material named like the one it imported with. Never by slot index.</summary>
        public static void Assign(GameObject root, out int assigned, out int total)
        {
            assigned = 0; total = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                {
                    total++;
                    string name = src[i] != null ? src[i].name : "";
                    Material kit = Kit.Mats.Any(m => m.name == name) ? Find(name) : null;
                    if (kit == null)
                    {
                        // fall back on the object's own name, which ends with its slot (OP_<Asset>[_<Part>]_<Slot>)
                        var hit = Kit.Mats.Where(m => r.name.EndsWith(m.name, StringComparison.Ordinal)).OrderByDescending(m => m.name.Length).FirstOrDefault();
                        if (hit.name != null) kit = Find(hit.name);
                    }
                    dst[i] = kit != null ? kit : src[i];
                    if (kit != null) assigned++;
                }
                r.sharedMaterials = dst;
            }
        }

        /// <summary>Preview only: what the plugin does per piece at runtime.</summary>
        public static void Tint(GameObject root, Color c)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null || !Kit.Mats.Any(m => m.tinted && m.name == r.sharedMaterial.name)) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }
    }
}
