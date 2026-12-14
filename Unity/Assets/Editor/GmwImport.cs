// Step 1: import the twelve FBX files and the textures, then check axis and scale by measurement and by a render.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Import
    {
        public static void Run()
        {
            var rep = new Report("import");
            try { Do(rep); rep.Finish(); }
            catch (Exception ex) { rep.Crash(ex); }
        }

        public static void Do(Report rep)
        {
            {
                if (PlayerSettings.colorSpace != ColorSpace.Linear)
                {
                    PlayerSettings.colorSpace = ColorSpace.Linear;      // Valheim renders in linear space
                    rep.Line("colour space set to Linear");
                }
                AssetDatabase.Refresh();

                // ---- textures ----
                int texOk = 0;
                foreach (var m in Kit.Mats)
                {
                    foreach (string suffix in new[] { "_d", "_n", "_m" })
                    {
                        string path = $"{Kit.Textures}/{m.tex}{suffix}.png";
                        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (ti == null) { rep.Check(false, $"texture {path} is missing"); continue; }
                        ti.textureType = suffix == "_n" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                        ti.sRGBTexture = suffix == "_d";                          // _n and _m are linear data
                        ti.alphaSource = TextureImporterAlphaSource.FromInput;     // _m: smoothness in A
                        ti.alphaIsTransparency = false;
                        ti.mipmapEnabled = true;
                        ti.wrapMode = m.name == "OP_Banner" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                        ti.anisoLevel = 4;
                        // Six of the nine _m maps are one flat value (final-v2 README: metallic 0, one smoothness): 64 px holds them.
                        bool flat = suffix == "_m" && m.name != "OP_Timber" && m.name != "OP_Hide" && m.name != "OP_Iron";
                        ti.maxTextureSize = flat ? 64 : 1024;
                        ti.textureCompression = suffix == "_d" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                        ti.isReadable = false;
                        ti.SaveAndReimport();
                        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                        if (t != null) { texOk++; rep.Line($"  {Path.GetFileName(path)} {t.width}x{t.height} {t.format} sRGB={ti.sRGBTexture} type={ti.textureType}"); }
                    }
                }
                rep.Check(texOk == Kit.Mats.Length * 3, $"{Kit.Mats.Length * 3} textures imported ({texOk} of {Kit.Mats.Length * 3}: three per material, the kit's nine and the rack's four)");

                // ---- models ----
                var tiles = new List<Texture2D>();
                foreach (var a in Kit.Assets)
                {
                    string path = $"{Kit.Models}/{a.name}.fbx";
                    var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (mi == null) { rep.Check(false, $"model {path} is missing"); continue; }
                    mi.globalScale = 1f;
                    mi.useFileScale = true;
                    mi.bakeAxisConversion = true;                 // no -90/180 node rotations left on the objects
                    mi.importCameras = false; mi.importLights = false; mi.importAnimation = false;
                    mi.animationType = ModelImporterAnimationType.None;
                    mi.importBlendShapes = false; mi.importVisibility = false;
                    mi.importNormals = ModelImporterNormals.Import;
                    mi.importTangents = ModelImporterTangents.CalculateMikk;
                    mi.meshCompression = ModelImporterMeshCompression.Off;
                    mi.isReadable = false;
                    mi.weldVertices = true;
                    mi.indexFormat = ModelImporterIndexFormat.UInt16;
                    mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // keeps the slot NAMES; real materials are assigned by name in step 2
                    mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                    mi.SaveAndReimport();

                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go == null) { rep.Check(false, $"{a.name}: no GameObject after import"); continue; }
                    Bounds b = Kit.RendererBounds(go);
                    int tris = Kit.Triangles(go);
                    var filters = go.GetComponentsInChildren<MeshFilter>(true);
                    bool unit = filters.All(f => (f.transform.lossyScale - Vector3.one).sqrMagnitude < 1e-8f);
                    bool unrot = filters.All(f => Quaternion.Angle(f.transform.rotation, Quaternion.identity) < 0.01f);
                    string mats = string.Join(", ", go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Select(m => m != null ? m.name : "NULL").Distinct().OrderBy(s => s));
                    rep.Line($"{a.name}: size x {b.size.x:0.000} y {b.size.y:0.000} z {b.size.z:0.000}; min ({b.min.x:0.000}, {b.min.y:0.000}, {b.min.z:0.000}) max ({b.max.x:0.000}, {b.max.y:0.000}, {b.max.z:0.000}); {tris} tris; {filters.Length} objects; materials: {mats}");
                    foreach (var f in filters.OrderBy(f => f.name))
                        rep.Line($"    {f.name}  pos ({f.transform.position.x:0.000}, {f.transform.position.y:0.000}, {f.transform.position.z:0.000})  verts {f.sharedMesh.vertexCount}  uv2 {(f.sharedMesh.uv2 != null && f.sharedMesh.uv2.Length > 0)}  slots {f.GetComponent<Renderer>().sharedMaterials.Length}");
                    rep.Check(Mathf.Abs(b.size.x - a.x) < 0.02f && Mathf.Abs(b.size.y - a.height) < 0.02f && Mathf.Abs(b.size.z - a.depth) < 0.02f,
                        $"{a.name}: Y is up and the scale is metres (x {b.size.x:0.00}/{a.x:0.00}, height {b.size.y:0.00}/{a.height:0.00}, depth {b.size.z:0.00}/{a.depth:0.00})");
                    // Logs and pegs are sunk up to 5 cm into the ground on purpose; the pennant line's origin is its rope ends (its card).
                    if (a.name == "OP_PennantLine") rep.Check(Mathf.Abs(b.max.y) < 0.06f, $"{a.name}: origin at the rope ends' height (max y {b.max.y:0.000})");
                    else rep.Check(b.min.y > -0.05f && b.min.y < 0.02f, $"{a.name}: lowest point within 5 cm below the origin (min y {b.min.y:0.000})");
                    rep.Check(tris == a.tris, $"{a.name}: {tris} triangles (export says {a.tris})");
                    rep.Check(unit && unrot, $"{a.name}: every object has scale 1 and no rotation (scale1={unit}, unrotated={unrot})");
                    rep.Check(filters.All(f => f.GetComponent<Renderer>().sharedMaterials.Length == 1 && f.name.EndsWith(f.GetComponent<Renderer>().sharedMaterial.name, StringComparison.Ordinal)),
                        $"{a.name}: each object carries the one material its name ends with");

                    tiles.Add(Shots.Render(go, 205f, 14f, 384));     // front three-quarter (the model's -Z and +X... read the sheet)
                    tiles.Add(Shots.Render(go, 25f, 14f, 384));      // back three-quarter
                }
                Shots.Sheet(tiles, 6, Path.Combine(Kit.ReportDir, "import_sheet.png"));
                rep.Line("render: Reports/import_sheet.png (per asset: yaw 205, then yaw 25; untextured import materials)");
                AssetDatabase.SaveAssets();
            }
        }
    }
}
