// Step 3b: art/blender/op_fit.py again, this time against the COLLIDERS (DESIGN.md B10, B14).
// The game's bed rule is copied from assembly_utils 1.0.32 (Cover.GetCoverForPoint / IsUnderRoof, read in
// libs-Tools/1.0/DECOMPILED/assembly_utils.decompiled.cs) and run with the same engine calls in the same Unity version:
// a 0.1 m sphere cast straight up for the roof, then 17 world-axis rays as a RaycastCommand batch, each starting
// 0.5 x its own un-normalised vector from the sleep point, 29.5 m long; a ray counts when its hit distance is > 0.
// A bed needs the roof and 14 of 17. The rays do not turn with the piece, so each tent is turned through 24 headings and
// the WORST is reported. The same test is also run against the model's own triangles, to show this port gives op_fit's numbers.
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Gmw
{
    public static class Fit
    {
        private static readonly Vector3[] Rays =
        {
            new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1),
            new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(-1, 1, 0),
            new Vector3(1, 1, 0), new Vector3(0, 1, 1), new Vector3(0, 1, -1), new Vector3(-1, 1, -1), new Vector3(1, 1, -1),
            new Vector3(-1, 1, 1), new Vector3(1, 1, 1),
        };
        private const int Need = 14;
        private const float PlayerR = 0.35f, PlayerH = 1.90f;
        private static readonly RaycastHit[] Hits = new RaycastHit[128];

        private struct Item { public string What; public float X, Y; public Vector3 Size; public bool Bed; }

        private sealed class Layout
        {
            public string Prefab, Name; public Item[] Items; public Vector2[] Players, Path; public float X0, X1, Y0, Y1;
            public int MeshA, MeshB;     // op_fit's worst-heading numbers for the two beds, cast against the model (final-v2 README)
        }

        // op_fit.layouts(), Blender frame (x, y; front is -y), sizes (x, y, z)
        private static Layout[] Layouts()
        {
            var bed = new Vector3(1.02f, 2.20f, 0.30f); var bedT = new Vector3(2.20f, 1.02f, 0.30f);
            var chest = new Vector3(0.80f, 1.50f, 0.80f); var cache = new Vector3(1.44f, 1.96f, 1.37f);
            // 0.3.0: the camp spit is vanilla's piece_cookingstation: its mesh measures 1.73 x 0.78 m and reaches 1.12 m from the floor
            // (tools/probe/gmw-probe.txt, lod0 bounds 1.734 x 1.282 x 0.775 centred 0.624 m up, mesh 0.163 m down); rounded up.
            var spit = new Vector3(1.74f, 0.78f, 1.12f); var spitT = new Vector3(0.78f, 1.74f, 1.12f);
            const float half = 1.75f, lh = 2.38f, wallIn = half - 0.14f, bx = wallIn - 1.02f / 2f;
            return new[]
            {
                new Layout { Prefab = "OP_WarTent", Name = "war tent", MeshA = 15, MeshB = 15,
                    Items = new[] { new Item { What = "bedroll A", X = -bx, Y = 0.90f, Size = bed, Bed = true }, new Item { What = "bedroll B", X = bx, Y = 0.90f, Size = bed, Bed = true },
                                    new Item { What = "large chest (stand-in)", X = -(wallIn - 0.40f), Y = -1.15f, Size = chest },
                                    new Item { What = "camp spit (0.3.0)", X = wallIn - 0.51f, Y = -1.15f, Size = spitT } },     // 12 cm in from the wall: the roof slab comes down to 1.14 m there
                    Players = new[] { new Vector2(0, -1.2f), new Vector2(0, -0.35f), new Vector2(0, 0.5f) },
                    Path = new[] { new Vector2(0, -lh - 1.3f), new Vector2(0, -lh), new Vector2(0, -1.2f) },
                    X0 = -half, X1 = half, Y0 = -lh + 0.08f, Y1 = lh - 0.08f },
                new Layout { Prefab = "OP_CommandTent", Name = "command tent", MeshA = 14, MeshB = 14,
                    Items = new[] { new Item { What = "bedroll A", X = 2.36f, Y = 1.27f, Size = bed, Bed = true }, new Item { What = "bedroll B", X = -1.75f, Y = -0.85f, Size = bedT, Bed = true },
                                    new Item { What = "supply cache", X = -2.10f, Y = 1.40f, Size = cache }, new Item { What = "large chest (stand-in)", X = 2.40f, Y = -0.65f, Size = chest },
                                    new Item { What = "camp spit (0.3.0)", X = 1.34f, Y = 1.50f, Size = spitT } },     // lengthwise between the map table (x <= 0.85) and bedroll A (x >= 1.85), behind the right roof pole (y 0.41..0.59)
                    Players = new[] { new Vector2(0, -0.75f), new Vector2(1.0f, -0.45f), new Vector2(-0.65f, 0.05f), new Vector2(0.25f, 0.35f) },
                    Path = new[] { new Vector2(0, -4.2f), new Vector2(0, -1.5f), new Vector2(0, -0.75f) },
                    X0 = -2.9f, X1 = 2.9f, Y0 = -1.4f, Y1 = 2.4f },
            };
        }

        public static void Run()
        {
            var rep = new Report("fit");
            try { Check(rep); rep.Finish(); }
            catch (Exception ex) { rep.Crash(ex); }
        }

        public static void Check(Report rep)
        {
            bool oldBack = Physics.queriesHitBackfaces;
            try
            {
                foreach (var lay in Layouts())
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit.Prefabs}/{lay.Prefab}.prefab");
                    if (prefab == null) { rep.Check(false, $"{lay.Name}: prefab missing"); continue; }

                    // --- A: the model's own triangles (what op_fit measured) ---
                    var mesh = UnityEngine.Object.Instantiate(prefab);
                    mesh.transform.position = Vector3.zero;
                    foreach (var c in mesh.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (var f in mesh.GetComponentsInChildren<MeshFilter>(true)) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
                    Physics.queriesHitBackfaces = true;          // a BVH ray hits either side of a triangle, as op_fit's did
                    var meshWorst = new List<int>();
                    foreach (var it in lay.Items.Where(i => i.Bed)) meshWorst.Add(Worst(mesh, Prefabs.V(it.X, it.Y, 0.5f), true, out _));
                    UnityEngine.Object.DestroyImmediate(mesh);
                    Physics.queriesHitBackfaces = oldBack;
                    rep.Line($"{lay.Name}: against the MODEL, this port counts {string.Join(" and ", meshWorst)} of 17 at the worst heading; op_fit.py counted {lay.MeshA} and {lay.MeshB}");
                    rep.Check(meshWorst.Count == 2 && meshWorst[0] == lay.MeshA && meshWorst[1] == lay.MeshB, $"{lay.Name}: the Unity port of the rule reproduces op_fit's numbers on the model");

                    // --- B: the colliders (what the game hits) ---
                    var go = UnityEngine.Object.Instantiate(prefab);
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.identity;
                    Physics.SyncTransforms();
                    int before = rep.Failed, c0 = rep.Checks;
                    var rects = new List<(string what, float x0, float y0, float x1, float y1)>();
                    foreach (var it in lay.Items)
                    {
                        Vector3 lo = Prefabs.V(it.X - it.Size.x / 2, it.Y - it.Size.y / 2, 0.06f), hi = Prefabs.V(it.X + it.Size.x / 2, it.Y + it.Size.y / 2, 0.06f + it.Size.z);
                        rep.Check(BoxFree(lo, hi), $"{lay.Name}: {it.What} fits ({it.Size.x:0.00} x {it.Size.y:0.00} x {it.Size.z:0.00} m, no collider touches it)");
                        rep.Check(Physics.Raycast(Prefabs.V(it.X, it.Y, it.Size.z + 0.1f), Vector3.up, 100f), $"{lay.Name}: {it.What} is under the roof");
                        if (it.Bed)
                        {
                            foreach (float h in new[] { 0.5f, Snaps.BedrollSleepHeight })
                            {
                                int worst = Worst(go, Prefabs.V(it.X, it.Y, h), false, out bool roofAll);
                                string which = h == 0.5f ? "at op_fit's 0.5 m" : $"at the bedroll's own sleep point, {h:0.00} m";
                                rep.Check(roofAll && worst >= Need, $"{lay.Name}: {it.What} can be slept in {which}: roof at every heading = {roofAll}, {worst} of 17 rays blocked at the worst of 24 headings ({Need} needed)");
                            }
                        }
                        rects.Add((it.What, it.X - it.Size.x / 2, it.Y - it.Size.y / 2, it.X + it.Size.x / 2, it.Y + it.Size.y / 2));
                    }
                    go.transform.rotation = Quaternion.identity;
                    Physics.SyncTransforms();
                    for (int i = 0; i < lay.Players.Length; i++)
                    {
                        Vector2 p = lay.Players[i];
                        rep.Check(PlayerFree(p.x, p.y), $"{lay.Name}: standing player {i + 1} at ({p.x:0.00}, {p.y:0.00}) stands clear (0.7 m wide, 1.9 m tall)");
                        rep.Check(Physics.Raycast(Prefabs.V(p.x, p.y, 1.0f), Vector3.up, 100f), $"{lay.Name}: standing player {i + 1} is under the roof");
                        rects.Add(($"player {i + 1}", p.x - PlayerR, p.y - PlayerR, p.x + PlayerR, p.y + PlayerR));
                    }
                    var clashes = new List<string>();
                    for (int i = 0; i < rects.Count; i++)
                        for (int j = i + 1; j < rects.Count; j++)
                            if (rects[i].x0 < rects[j].x1 && rects[j].x0 < rects[i].x1 && rects[i].y0 < rects[j].y1 && rects[j].y0 < rects[i].y1) clashes.Add(rects[i].what + " / " + rects[j].what);
                    rep.Check(clashes.Count == 0, $"{lay.Name}: nothing placed overlaps anything else{(clashes.Count > 0 ? " (" + string.Join("; ", clashes) + ")" : "")}");
                    int steps = 0; var blocked = new List<string>();
                    for (int s = 0; s + 1 < lay.Path.Length; s++)
                    {
                        Vector2 a = lay.Path[s], b = lay.Path[s + 1];
                        int n = Mathf.Max(1, (int)((b - a).magnitude / 0.2f));
                        for (int i = 0; i <= n; i++)
                        {
                            Vector2 q = Vector2.Lerp(a, b, i / (float)n);
                            steps++;
                            if (!PlayerFree(q.x, q.y)) blocked.Add($"({q.x:0.00}, {q.y:0.00})");
                        }
                    }
                    rep.Check(blocked.Count == 0, $"{lay.Name}: walking in through the door is clear over {steps} steps{(blocked.Count > 0 ? ", blocked at " + string.Join(" ", blocked.Take(6)) : "")}");

                    // how much floor takes a bed (0.25 m grid), at the bedroll's own sleep height
                    int cells = 0, ok = 0;
                    for (float x = lay.X0; x <= lay.X1 + 1e-4f; x += 0.25f)
                        for (float y = lay.Y0; y <= lay.Y1 + 1e-4f; y += 0.25f)
                        {
                            go.transform.rotation = Quaternion.identity; Physics.SyncTransforms();
                            if (!Roof(Prefabs.V(x, y, Snaps.BedrollSleepHeight))) continue;
                            cells++;
                            if (Worst(go, Prefabs.V(x, y, Snaps.BedrollSleepHeight), false, out bool r) >= Need && r) ok++;
                        }
                    rep.Line($"{lay.Name}: floor where a bedroll's sleep point meets the rule: {ok * 0.0625f:0.0} of {cells * 0.0625f:0.0} m2 under the roof (colliders, 0.25 m grid)");
                    rep.Line($"{lay.Name}: {rep.Checks - c0 - (rep.Failed - before)} pass of {rep.Checks - c0} collider checks");
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            finally { Physics.queriesHitBackfaces = oldBack; }
            rep.Line("limits: flat ground, nothing else around, one tent at a time; the chest and the player are op_fit's generous stand-ins; a bed also needs a fire in range, no enemies near and a dry player. Not tried in the game.");
        }

        private static bool BoxFree(Vector3 lo, Vector3 hi) => !Physics.CheckBox((lo + hi) * 0.5f, (hi - lo) * 0.5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

        private static bool PlayerFree(float x, float y) => BoxFree(Prefabs.V(x - PlayerR, y - PlayerR, 0.06f), Prefabs.V(x + PlayerR, y + PlayerR, PlayerH));

        /// <summary>Cover.IsUnderRoof: a 0.1 m sphere cast straight up, 100 m.</summary>
        private static bool Roof(Vector3 p) => Physics.SphereCastNonAlloc(p, 0.1f, Vector3.up, Hits, 100f, ~0, QueryTriggerInteraction.Ignore) > 0;

        /// <summary>Cover.GetCoverForPoint: how many of the 17 rays are blocked.</summary>
        private static int Cover(Vector3 p, bool backfaces)
        {
            var commands = new NativeArray<RaycastCommand>(Rays.Length, Allocator.TempJob);
            var results = new NativeArray<RaycastHit>(Rays.Length, Allocator.TempJob);
            try
            {
                var qp = new QueryParameters(~0, false, QueryTriggerInteraction.Ignore, backfaces);
                for (int i = 0; i < Rays.Length; i++) commands[i] = new RaycastCommand(p + Rays[i] * 0.5f, Rays[i], qp, 30f - 0.5f);
                RaycastCommand.ScheduleBatch(commands, results, 1).Complete();
                int n = 0;
                for (int i = 0; i < results.Length; i++) if (results[i].distance > 0f) n++;
                return n;
            }
            finally { commands.Dispose(); results.Dispose(); }
        }

        /// <summary>Turns the tent through 24 headings (the rays are fixed to the world) and returns the fewest rays blocked.</summary>
        private static int Worst(GameObject tent, Vector3 local, bool backfaces, out bool roofAll)
        {
            int worst = int.MaxValue;
            roofAll = true;
            for (int i = 0; i < 24; i++)
            {
                tent.transform.rotation = Quaternion.Euler(0f, 15f * i, 0f);
                Physics.SyncTransforms();
                Vector3 p = tent.transform.TransformPoint(local);
                if (!Roof(p)) roofAll = false;
                worst = Mathf.Min(worst, Cover(p, backfaces));
            }
            tent.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            return worst;
        }
    }
}
