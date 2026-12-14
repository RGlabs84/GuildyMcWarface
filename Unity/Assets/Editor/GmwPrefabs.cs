// Step 3: one prefab per piece: "model" (the FBX's objects, unlinked, kit materials by name), "colliders" (boxes and
// convex prisms ONLY: the game's placement ghost needs convex colliders) and "markers" (snap points, the fire point,
// the sleep point). Game components are NOT in the bundle: the plugin clones a vanilla donor and hangs this under it.
//
// Collider numbers are written in the BLENDER frame of art/blender/op_assets_*.py (x, y, z up; front is -y) and go
// through V(): Unity (x, y up, z) = Blender (x, z, y). Step 1 measured that mapping (the gate's left leaf imports at
// x = -1.5, the standard's braces at z -0.95..0.51, the ladder at +z).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Prefabs
    {
        public static Vector3 V(float x, float y, float z) => new Vector3(x, z, y);

        private sealed class Ctx
        {
            public string Name;
            public GameObject Root, Model, Cols, Markers;
            public Vector3 Inside;      // a point inside the piece: slabs and prisms grow towards it
        }

        // ---- collider helpers -------------------------------------------------------------------------------------------
        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        /// <summary>An axis-aligned box from two Blender-frame corners. A name ending _nonsolid is put on the piece_nonsolid layer by the plugin.</summary>
        private static void Box(Ctx c, string name, float x0, float y0, float z0, float x1, float y1, float z1, GameObject parent = null)
        {
            Vector3 a = V(x0, y0, z0), b = V(x1, y1, z1);
            var go = Child(parent ?? c.Cols, name);
            go.transform.position = (parent ?? c.Cols).transform.TransformPoint((a + b) * 0.5f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y), Mathf.Abs(b.z - a.z));
        }

        /// <summary>A box lying on the quad p00-p10-p01, its outer face 1 cm outside the quad and the rest towards the inside.</summary>
        private static void Slab(Ctx c, string name, Vector3 p00, Vector3 p10, Vector3 p01, float thickness)
        {
            Vector3 u = p10 - p00, v = p01 - p00;
            v -= Vector3.Project(v, u);
            Vector3 n = Vector3.Cross(u, v).normalized;
            Vector3 centre = p00 + u * 0.5f + v * 0.5f;
            if (Vector3.Dot(n, centre - c.Inside) < 0f) n = -n;
            var go = Child(c.Cols, name);
            go.transform.position = centre - n * (thickness * 0.5f - 0.01f);
            go.transform.rotation = Quaternion.LookRotation(n, v.normalized);
            // LookRotation: z = n, y = v, x = the remaining axis, which is +-u
            go.AddComponent<BoxCollider>().size = new Vector3(u.magnitude, v.magnitude, thickness);
        }

        /// <summary>A square-section box along the segment a-b (a pole, a leaning trunk).</summary>
        private static void Beam(Ctx c, string name, Vector3 a, Vector3 b, float width)
        {
            var go = Child(c.Cols, name);
            go.transform.position = (a + b) * 0.5f;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            go.AddComponent<BoxCollider>().size = new Vector3(width, (b - a).magnitude, width);
        }

        /// <summary>A convex prism: the planar polygon pushed <paramref name="outer"/> outwards and <paramref name="inner"/> towards the inside.</summary>
        private static void Prism(Ctx c, string name, Vector3[] poly, float outer, float inner)
        {
            Vector3 n = Vector3.zero, centre = Vector3.zero;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector3 a = poly[i], b = poly[(i + 1) % poly.Length];
                n += new Vector3((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y));   // Newell
                centre += a;
            }
            n.Normalize();
            centre /= poly.Length;
            if (Vector3.Dot(n, centre - c.Inside) < 0f) n = -n;
            int k = poly.Length;
            var verts = new Vector3[k * 2];
            for (int i = 0; i < k; i++) { verts[i] = poly[i] + n * outer; verts[k + i] = poly[i] - n * inner; }
            var tris = new List<int>();
            for (int i = 1; i < k - 1; i++) { tris.AddRange(new[] { 0, i, i + 1 }); tris.AddRange(new[] { k, k + i + 1, k + i }); }
            for (int i = 0; i < k; i++) { int j = (i + 1) % k; tris.AddRange(new[] { i, k + i, j, j, k + i, k + j }); }
            var mesh = new Mesh { name = $"col_{c.Name}_{name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string path = $"{Kit.Generated}/{mesh.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = Child(c.Cols, name);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
        }

        private static Vector3[] PolyAtY(float y, params float[] xz)
        {
            var pts = new Vector3[xz.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = V(xz[i * 2], y, xz[i * 2 + 1]);
            return pts;
        }

        private static void Marker(Ctx c, string name, Vector3 at)
        {
            Child(c.Markers, name).transform.position = at;
        }

        // 0.3.0: a marker with a direction, in the Unity frame (the weapon rack's slots: WeaponRack.BuildSlots reads "slot:<kind>:<n>")
        private static void SlotMarker(Ctx c, string name, Vector3 at, Vector3 up, Vector3 forward)
        {
            var t = Child(c.Markers, name).transform;
            t.localPosition = at;
            t.localRotation = Quaternion.LookRotation(forward, up);
        }

        // ---- the twelve pieces ------------------------------------------------------------------------------------------
        private static void Spec(Ctx c)
        {
            switch (c.Name)
            {
                case "OP_Standard":
                    Box(c, "base", -0.50f, -0.55f, 0f, 0.50f, 0.45f, 1.25f);
                    Beam(c, "trunk", V(0.05f, 0.016f, 1.25f), V(0.222f, 0.074f, 5.60f), 0.30f);
                    Marker(c, "cloth", V(0.19f, -0.25f, 3.9f));
                    break;

                case "OP_PalisadeWall":
                    Box(c, "wall", -1.0f, -0.19f, 0f, 1.0f, 0.23f, 2.70f);
                    foreach (var s in Snaps.Wall) Marker(c, s.name, s.at);
                    break;

                case "OP_PalisadeGate":
                    Box(c, "post_l", -2.0f, -0.22f, 0f, -1.56f, 0.22f, 3.30f);
                    Box(c, "post_r", 1.56f, -0.22f, 0f, 2.0f, 0.22f, 3.30f);
                    Box(c, "lintel", -2.0f, -0.475f, 2.91f, 2.0f, -0.215f, 3.18f);
                    // each leaf's box hangs from its hinge pivot, so it swings with the leaf
                    Box(c, "leaf", 0f, -0.15f, 0.06f, 1.5f, 0.15f, 2.90f, c.Model.transform.Find("LeafL").gameObject);
                    Box(c, "leaf", -1.5f, -0.15f, 0.06f, 0f, 0.15f, 2.90f, c.Model.transform.Find("LeafR").gameObject);
                    foreach (var s in Snaps.Gate) Marker(c, s.name, s.at);
                    break;

                case "OP_WatchPlatform":
                    foreach (int sx in new[] { -1, 1 })
                        foreach (int sy in new[] { -1, 1 })
                            Beam(c, $"leg_{(sx < 0 ? "l" : "r")}{(sy < 0 ? "f" : "b")}", V(sx * 0.95f, sy * 0.95f, 0f), V(sx * 0.80f, sy * 0.80f, 5.0f), 0.17f);
                    Box(c, "deck", -0.92f, -0.95f, 3.90f, 0.92f, 0.95f, 4.00f);
                    Box(c, "rail_front", -0.87f, -0.87f, 4.00f, 0.87f, -0.77f, 4.95f);
                    Box(c, "rail_left", -0.87f, -0.87f, 4.00f, -0.77f, 0.87f, 4.95f);
                    Box(c, "rail_right", 0.77f, -0.87f, 4.00f, 0.87f, 0.87f, 4.95f);
                    // The ladder stands at 80 degrees: nobody walks up that, and a box per rung (the card) would only be a wall of
                    // 6 cm ledges. Vanilla's own ladder (wood_stepladder, read by tools/probe) lifts the player with AutoJumpLedge
                    // triggers; so one solid slab for the ladder, and two markers the plugin turns into one such trigger:
                    // the foot, where the player walks in, and the spot on the deck where they should come down.
                    c.Inside = V(0f, 0f, 2f);
                    Slab(c, "ladder", V(-0.33f, 1.80f, 0f), V(0.33f, 1.80f, 0f), V(-0.33f, 0.96f, 4.0f), 0.08f);
                    Marker(c, "jump_foot", V(0f, 2.15f, 0f));
                    Marker(c, "jump_top", V(0f, 0.45f, 4.0f));
                    foreach (var s in Snaps.Platform) Marker(c, s.name, s.at);
                    break;

                case "OP_SpikeBarricade":
                    Box(c, "body", -1.0f, -0.55f, 0f, 1.0f, 0.55f, 1.00f);      // lower than the spike tips (1.40): arrows pass over
                    break;

                case "OP_WarTent": WarTent(c); break;
                case "OP_CommandTent": CommandTent(c); break;

                case "OP_Bedroll":
                    Box(c, "roll", -0.50f, -1.05f, 0f, 0.50f, 1.05f, 0.20f);
                    Marker(c, "sleep", V(0f, 0f, Snaps.BedrollSleepHeight));
                    break;

                case "OP_SupplyCache":
                    Box(c, "base", -0.86f, -0.45f, 0f, 0.86f, 0.45f, 0.72f);
                    Box(c, "crate_top", -0.66f, -0.27f, 0.72f, -0.06f, 0.31f, 1.15f);
                    Box(c, "barrel_top", 0.20f, -0.30f, 0.72f, 0.80f, 0.30f, 1.00f);
                    break;

                case "OP_WeaponRack":
                    // 0.3.0 (ASSET-010 v2, the owner's picks 2026-12-13): double-sided, three A-frames under a ridge rail. One box for the
                    // whole rack (placement and support; the plugin picks a slot by the player's line of sight, not by a collider), and
                    // the ten slots from art/export-030/slots.json, Unity frame: forward = the way an item faces, up = along it.
                    Box(c, "rack", -1.07f, -0.58f, 0f, 1.07f, 0.58f, 1.68f);
                    SlotMarker(c, "slot:weapon:0", new Vector3(-0.6f, 0.95f, -0.287f), new Vector3(0.0f, 0.965f, 0.263f), new Vector3(0.0f, 0.263f, -0.965f));
                    SlotMarker(c, "slot:weapon:1", new Vector3(-0.27f, 0.95f, -0.287f), new Vector3(0.0f, 0.965f, 0.263f), new Vector3(0.0f, 0.263f, -0.965f));
                    SlotMarker(c, "slot:weapon:2", new Vector3(0.27f, 0.95f, -0.287f), new Vector3(0.0f, 0.965f, 0.263f), new Vector3(0.0f, 0.263f, -0.965f));
                    SlotMarker(c, "slot:weapon:3", new Vector3(0.6f, 0.95f, -0.287f), new Vector3(0.0f, 0.965f, 0.263f), new Vector3(0.0f, 0.263f, -0.965f));
                    SlotMarker(c, "slot:weapon:4", new Vector3(-0.6f, 0.95f, 0.287f), new Vector3(0.0f, 0.965f, -0.263f), new Vector3(0.0f, 0.263f, 0.965f));
                    SlotMarker(c, "slot:weapon:5", new Vector3(-0.27f, 0.95f, 0.287f), new Vector3(0.0f, 0.965f, -0.263f), new Vector3(0.0f, 0.263f, 0.965f));
                    SlotMarker(c, "slot:weapon:6", new Vector3(0.27f, 0.95f, 0.287f), new Vector3(0.0f, 0.965f, -0.263f), new Vector3(0.0f, 0.263f, 0.965f));
                    SlotMarker(c, "slot:weapon:7", new Vector3(0.6f, 0.95f, 0.287f), new Vector3(0.0f, 0.965f, -0.263f), new Vector3(0.0f, 0.263f, 0.965f));
                    SlotMarker(c, "slot:shield:8", new Vector3(-0.988f, 0.98f, 0.0f), new Vector3(0.0f, 1.0f, 0.0f), new Vector3(-1.0f, 0.0f, 0.0f));
                    SlotMarker(c, "slot:shield:9", new Vector3(0.988f, 0.98f, 0.0f), new Vector3(0.0f, 1.0f, 0.0f), new Vector3(1.0f, 0.0f, 0.0f));
                    break;

                case "OP_SignalBrazier":
                    Box(c, "tripod", -0.20f, -0.20f, 0f, 0.20f, 0.20f, 2.08f);
                    Box(c, "basket", -0.33f, -0.33f, 2.06f, 0.33f, 0.33f, 2.64f);
                    // Where the donor brazier's "_enabled" objects go. In piece_brazierfloor01 they sit 0.34 m below its bowl's rim
                    // (tools/probe); this basket's rim is at 2.62 m.
                    Marker(c, "fire", V(0f, 0f, 2.28f));
                    break;

                case "OP_PennantLine":
                    // Nothing that blocks (the card), but the placement ghost and the support check both need real colliders:
                    // a 12 cm box at each rope end, as vanilla's banner carries one small beam (piece_banner01, tools/probe).
                    Box(c, "end_l", -2.02f, -0.06f, -0.06f, -1.90f, 0.06f, 0.06f);
                    Box(c, "end_r", 1.90f, -0.06f, -0.06f, 2.02f, 0.06f, 0.06f);
                    Marker(c, "snap:$hud_snappoint_edge 1", V(-2f, 0f, 0f));
                    Marker(c, "snap:$hud_snappoint_edge 2", V(2f, 0f, 0f));
                    break;
            }
        }

        // ASSET-006 (op_assets_b.war_tent): APEX 3.05, HALF 1.75, WALL 1.15, LH 2.38, FOOT 1.55, CROSS 2.87.
        private static void WarTent(Ctx c)
        {
            const float APEX = 3.05f, HALF = 1.75f, WALL = 1.15f, LH = 2.38f, FOOT = 1.55f, CROSS = 2.87f;
            c.Inside = V(0f, 0f, 1.2f);
            float yf = -LH - 0.02f, yb = LH + 0.02f;
            // upright walls: the canvas runs from HALF (-3 cm) out to HALF + 9 cm (bulge), hem to eave
            Box(c, "wall_l", -HALF - 0.10f, yf, 0f, -HALF + 0.02f, yb, WALL);
            Box(c, "wall_r", HALF - 0.02f, yf, 0f, HALF + 0.10f, yb, WALL);
            // roof slopes, ridge to eave; the canvas sags up to 16 cm below the straight line
            Slab(c, "roof_l", V(0f, yf, APEX), V(0f, yb, APEX), V(-HALF - 0.02f, yf, WALL - 0.014f), 0.18f);
            Slab(c, "roof_r", V(0f, yf, APEX), V(0f, yb, APEX), V(HALF + 0.02f, yf, WALL - 0.014f), 0.18f);
            // the back: closed, laced; folds stand up to 9 cm out
            Prism(c, "back", PolyAtY(yb, -HALF, 0f, HALF, 0f, HALF, WALL, 0f, APEX, -HALF, WALL), 0.11f, 0.01f);
            // the front: the left flap hangs (drawn aside), the right one is tied back to its pole
            Prism(c, "flap_l", PolyAtY(yf, -1.72f, 0f, -1.17f, 0f, 0f, 3.04f, -1.72f, 1.18f), 0.13f, 0.01f);
            Prism(c, "flap_r_top", PolyAtY(yf, 1.72f, 1.17f, 0f, 3.04f, 0.67f, 1.80f, 1.42f, 1.00f), 0.22f, 0.01f);
            Prism(c, "flap_r_low", PolyAtY(yf, 1.72f, 0f, 1.72f, 1.17f, 1.42f, 1.00f), 0.13f, 0.01f);
            // the crossed gable poles (they stood in the fit test, and block rays there)
            float yg = LH - 0.15f;
            foreach (int sy in new[] { -1, 1 })
                foreach (int sx in new[] { -1, 1 })
                {
                    float y = sy * yg + (sx < 0 ? 0.07f : -0.07f);
                    Vector3 foot = V(sx * FOOT, y, 0f), cross = V(0f, y, CROSS);
                    Beam(c, $"pole_{(sy < 0 ? "f" : "b")}{(sx < 0 ? "l" : "r")}", foot, cross + (cross - foot).normalized * 0.46f, 0.13f);
                }
        }

        // ASSET-007 (op_assets_b.command_tent): x -3..3, y -1.5 (front) .. 2.5, eave 2.10, ridge y 0.5, x -1.2..1.2, apex 3.58.
        private static void CommandTent(Ctx c)
        {
            const float X1 = 3.0f, Y0 = -1.5f, Y1 = 2.5f, EAVE = 2.10f, RY = 0.5f, RX = 1.2f, RZ = 3.60f, EZ = 2.07f;
            c.Inside = V(0f, 0.5f, 1.2f);
            // walls: canvas panels fold up to 9 cm out and 3 cm in; the back's hide door hangs closed
            Box(c, "wall_l", -X1 - 0.10f, Y0 - 0.02f, 0f, -X1 + 0.04f, Y1 + 0.02f, EAVE);
            Box(c, "wall_r", X1 - 0.04f, Y0 - 0.02f, 0f, X1 + 0.10f, Y1 + 0.02f, EAVE);
            Box(c, "wall_back", -X1, Y1 - 0.04f, 0f, X1, Y1 + 0.10f, EAVE);
            Box(c, "wall_front_l", -X1, Y0 - 0.12f, 0f, -1.5f, Y0 + 0.04f, EAVE);
            Box(c, "wall_front_r", 1.5f, Y0 - 0.12f, 0f, X1, Y0 + 0.04f, EAVE);
            // door drapes, tied back to the door posts
            foreach (int s in new[] { -1, 1 })
            {
                string side = s < 0 ? "l" : "r";
                Prism(c, $"drape_{side}_top", PolyAtY(Y0 - 0.04f, s * 1.5f, 2.05f, s * 0.95f, 2.05f, s * 1.34f, 1.05f), 0.05f, 0.03f);
                Prism(c, $"drape_{side}_low", PolyAtY(Y0 - 0.04f, s * 1.5f, 0f, s * 1.5f, 2.05f, s * 1.34f, 1.05f, s * 1.28f, 0f), 0.05f, 0.03f);
            }
            // the hipped roof: ridge R(x) at y 0.5; edge 18 cm outside the walls; the canvas sags up to 22 cm below the straight line
            Func<float, Vector3> R = x => V(x, RY, RZ);
            float ex = X1 + 0.18f, ef = Y0 - 0.18f, eb = Y1 + 0.18f, ea = Y0 - 1.04f, az = 2.27f;
            const float T = 0.25f;
            Prism(c, "roof_back", new[] { R(-RX), R(RX), V(ex, eb, EZ), V(-ex, eb, EZ) }, 0.01f, T);
            Prism(c, "roof_l", new[] { R(-RX), V(-ex, eb, EZ), V(-ex, ef, EZ) }, 0.01f, T);
            Prism(c, "roof_r", new[] { R(RX), V(ex, ef, EZ), V(ex, eb, EZ) }, 0.01f, T);
            Prism(c, "roof_front_l", new[] { R(-RX), R(-0.72f), V(-1.8f, ef, EZ), V(-ex, ef, EZ) }, 0.01f, T);
            Prism(c, "roof_front_r", new[] { R(0.72f), R(RX), V(ex, ef, EZ), V(1.8f, ef, EZ) }, 0.01f, T);
            Prism(c, "awning", new[] { R(-0.52f), R(0.52f), V(1.3f, ea, az), V(-1.3f, ea, az) }, 0.01f, T);       // the front, lifted over the door
            foreach (int s in new[] { -1, 1 })
            {
                string side = s < 0 ? "l" : "r";
                Prism(c, $"awning_{side}_a", new[] { R(s * 0.52f), R(s * 0.72f), V(s * 1.8f, ef, EZ) }, 0.01f, T);
                Prism(c, $"awning_{side}_b", new[] { R(s * 0.52f), V(s * 1.8f, ef, EZ), V(s * 1.3f, ea, az) }, 0.01f, T);
                Box(c, $"pole_{side}", s * RX - 0.09f, RY - 0.09f, 0f, s * RX + 0.09f, RY + 0.09f, 3.90f);
                Box(c, $"spear_{side}", s * 1.36f - 0.04f, Y0 - 1.05f, 0f, s * 1.36f + 0.04f, Y0 - 0.97f, 2.70f);
            }
            Box(c, "table", -0.85f, 0.95f, 0f, 0.85f, 1.75f, 0.89f);
        }

        // ---- build ------------------------------------------------------------------------------------------------------
        public static void Run()
        {
            var rep = new Report("prefabs");
            try { Build(rep); rep.Finish(); }
            catch (Exception ex) { rep.Crash(ex); }
        }

        public static void Build(Report rep)
        {
            Kit.EnsureFolder(Kit.Prefabs);
            Kit.EnsureFolder(Kit.Generated);
            var kitMats = new HashSet<string>(Kit.Mats.Select(m => m.name));
            var tiles = new List<Texture2D>();
            foreach (var a in Kit.Assets)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.Models}/{a.name}.fbx");
                if (src == null) { rep.Check(false, $"{a.name}: model missing"); continue; }

                var c = new Ctx { Name = a.name, Root = new GameObject(a.name) };
                c.Model = UnityEngine.Object.Instantiate(src);          // a plain copy: no link back to the FBX
                c.Model.name = "model";
                c.Model.transform.SetParent(c.Root.transform, false);
                c.Model.transform.localPosition = Vector3.zero;
                c.Model.transform.localRotation = Quaternion.identity;
                Materials.Assign(c.Model, out int assigned, out int total);
                if (a.name == "OP_PalisadeGate")
                {
                    foreach (string leaf in new[] { "LeafL", "LeafR" })
                    {
                        var parts = c.Model.transform.Cast<Transform>().Where(t => t.name.Contains("_" + leaf + "_")).ToList();
                        var pivot = Child(c.Model, leaf);
                        pivot.transform.position = parts[0].position;              // the hinge line (op_export keeps each leaf's origin there)
                        foreach (var t in parts) t.SetParent(pivot.transform, true);
                    }
                }
                c.Cols = Child(c.Root, "colliders");
                c.Markers = Child(c.Root, "markers");
                c.Inside = Kit.RendererBounds(c.Model).center;
                Spec(c);

                string path = $"{Kit.Prefabs}/{a.name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(c.Root, path, out bool saved);
                UnityEngine.Object.DestroyImmediate(c.Root);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!saved || prefab == null) { rep.Check(false, $"{a.name}: prefab not saved"); continue; }

                var cols = prefab.GetComponentsInChildren<Collider>(true);
                int boxes = cols.Count(x => x is BoxCollider), prisms = cols.Count(x => x is MeshCollider mc && mc.convex && mc.sharedMesh != null);
                var mats = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).ToList();
                Bounds mb = Kit.RendererBounds(prefab);
                mb.Expand(0.45f);
                bool inside = cols.All(x => mb.Contains(ColliderCentre(x)));
                string markers = string.Join(", ", prefab.transform.Find("markers").Cast<Transform>().Select(t => $"{t.name} ({t.localPosition.x:0.##}, {t.localPosition.y:0.##}, {t.localPosition.z:0.##})"));
                rep.Line($"{a.name}: {boxes} boxes, {prisms} convex prisms; markers: {(markers.Length > 0 ? markers : "none")}");
                rep.Check(cols.Length > 0 && boxes + prisms == cols.Length, $"{a.name}: every collider is a box or a convex mesh ({boxes} + {prisms} of {cols.Length})");
                rep.Check(inside, $"{a.name}: every collider sits within the model's bounds (+ 22 cm)");
                rep.Check(assigned == total && mats.All(m => m != null && kitMats.Contains(m.name)), $"{a.name}: every renderer uses a kit material, by name ({assigned} of {total})");
                rep.Check(Kit.Triangles(prefab) == a.tris && prefab.GetComponentsInChildren<MeshFilter>(true).All(f => f.sharedMesh != null), $"{a.name}: {Kit.Triangles(prefab)} triangles, no missing mesh");

                tiles.Add(Shots.Render(prefab, 205f, 18f, 384, null, g => Materials.Tint(g, Kit.Oxblood)));
                tiles.Add(Shots.Render(prefab, 205f, 18f, 384, null, ShowColliders));
            }
            Shots.Sheet(tiles, 6, Path.Combine(Kit.ReportDir, "prefabs_sheet.png"));
            rep.Line("render: Reports/prefabs_sheet.png (per piece: the model, then its colliders alone, same camera, yaw 205)");

            // the two tents again, colliders alone from four sides and above
            var tent = new List<Texture2D>();
            foreach (string n in new[] { "OP_WarTent", "OP_CommandTent" })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.Prefabs}/{n}.prefab");
                if (p == null) continue;
                tent.Add(Shots.Render(p, 0f, 10f, 448, null, g => Materials.Tint(g, Kit.Oxblood)));     // camera in front (-z), looking in at the door
                tent.Add(Shots.Render(p, 0f, 10f, 448, null, ShowColliders));
                tent.Add(Shots.Render(p, 140f, 25f, 448, null, ShowColliders));
                tent.Add(Shots.Render(p, 0f, 89f, 448, null, ShowColliders, true));
            }
            Shots.Sheet(tent, 4, Path.Combine(Kit.ReportDir, "tent_colliders.png"));
            rep.Line("render: Reports/tent_colliders.png (per tent: model from the front, colliders from the front, from behind, from above)");
            AssetDatabase.SaveAssets();
        }

        private static Vector3 ColliderCentre(Collider x) =>
            x is BoxCollider b ? b.transform.TransformPoint(b.center) : x is MeshCollider m && m.sharedMesh != null ? m.transform.TransformPoint(m.sharedMesh.bounds.center) : x.transform.position;

        /// <summary>Hides the model and draws every collider as a solid, so a render shows what the game will hit.</summary>
        public static void ShowColliders(GameObject inst)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var solid = new Material(Shader.Find("Standard")) { color = new Color(0.85f, 0.45f, 0.25f) };
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            {
                var go = new GameObject("viz");
                go.transform.SetParent(col.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                if (col is BoxCollider b) { mf.sharedMesh = cube; go.transform.localPosition = b.center; go.transform.localScale = b.size; }
                else if (col is MeshCollider m) mf.sharedMesh = m.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = solid;
            }
        }
    }

    /// <summary>Snap points and the bedroll's sleep height, READ from the game's own pieces (tools/probe/gmw-probe.txt), not guessed.</summary>
    /// Marker names start "snap:"; the plugin makes each a child tagged "snappoint" carrying the rest as its name, which is
    /// the game's own label for the snapping HUD. Positions are in Unity's frame.
    public static class Snaps
    {
        // stake_wall (2 m wide, the wall's nearest vanilla piece): bottom 1/2 at (-1|1, 0, 0), mid 1/2 at (-1|1, 2, 0).
        public static (string name, Vector3 at)[] Wall =
        {
            ("snap:$hud_snappoint_bottom 1", new Vector3(-1f, 0f, 0f)), ("snap:$hud_snappoint_bottom 2", new Vector3(1f, 0f, 0f)),
            ("snap:$hud_snappoint_mid 1", new Vector3(-1f, 2f, 0f)), ("snap:$hud_snappoint_mid 2", new Vector3(1f, 2f, 0f)),
        };

        // The gate is two wall modules wide, so it carries the stake wall's four points at its own ends (x = -2 and 2).
        // Vanilla's wood_gate is a 2 m single leaf (snaps at x = -1 and 1), so its points do not fit a 4 m frame.
        public static (string name, Vector3 at)[] Gate =
        {
            ("snap:$hud_snappoint_bottom 1", new Vector3(-2f, 0f, 0f)), ("snap:$hud_snappoint_bottom 2", new Vector3(2f, 0f, 0f)),
            ("snap:$hud_snappoint_mid 1", new Vector3(-2f, 2f, 0f)), ("snap:$hud_snappoint_mid 2", new Vector3(2f, 2f, 0f)),
        };

        // wood_floor (2 x 2 m): corners 1..4 at (1,0,-1), (-1,0,-1), (1,0,1), (-1,0,1). The same four at the feet and at the deck (4 m).
        public static (string name, Vector3 at)[] Platform =
        {
            ("snap:$hud_snappoint_corner 1", new Vector3(1f, 0f, -1f)), ("snap:$hud_snappoint_corner 2", new Vector3(-1f, 0f, -1f)),
            ("snap:$hud_snappoint_corner 3", new Vector3(1f, 0f, 1f)), ("snap:$hud_snappoint_corner 4", new Vector3(-1f, 0f, 1f)),
            ("snap:$hud_snappoint_top 1", new Vector3(1f, 4f, -1f)), ("snap:$hud_snappoint_top 2", new Vector3(-1f, 4f, -1f)),
            ("snap:$hud_snappoint_top 3", new Vector3(1f, 4f, 1f)), ("snap:$hud_snappoint_top 4", new Vector3(-1f, 4f, 1f)),
        };

        // Vanilla's bed keeps its spawnpoint at the bed's centre, 0.437 m up (the mattress top). The bedroll's fur lies at
        // 0.11 to 0.16 m, so the sleeper's point is the centre at 0.20 m.
        public static float BedrollSleepHeight = 0.20f;
    }
}
