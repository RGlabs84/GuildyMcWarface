using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace GmwProbe
{
    [BepInPlugin("wubarrk.gmwprobe", "GmwProbe", "0.0.1")]
    public class Probe : BaseUnityPlugin
    {
        private static string _out;
        private static bool _done;

        private static readonly string[] Prefabs =
        {
            "stake_wall", "wood_gate", "wood_door", "darkwood_gate", "wood_floor", "wood_floor_1x1", "wood_wall", "wood_wall_half",
            "wood_pole2", "wood_pole", "wood_beam", "woodwall", "wood_roof", "wood_stepladder", "wood_stair", "piece_sharpstakes",
            "bed", "piece_bed02", "piece_chest", "piece_chest_wood", "piece_brazierfloor01", "piece_brazierceiling01",
            "piece_groundtorch_wood", "piece_groundtorch", "fire_pit", "hearth", "piece_banner01", "sign_notext", "piece_workbench",
            "piece_table", "itemstandh", "ArmorStand", "stone_wall_2x1", "guard_stone", "portal_wood",
            "piece_cookingstation", "piece_cookingstation_iron", "piece_oven", "itemstand",                // 0.3.0: the camp spit's donor, the fuel-switch pattern, the rack's display
        };

        private static readonly string[] Items =
        {
            "SwordBronze", "MaceBronze", "AxeBronze", "AtgeirBronze", "SwordIron", "MaceIron", "AxeIron", "AtgeirIron", "SledgeIron",
            "Battleaxe", "SpearElderbark", "SwordSilver", "MaceSilver", "BowHuntsman", "ArrowIron", "ArrowFire", "Torch",
            "Wood", "RoundLog", "FineWood", "ElderBark", "DeerHide", "LeatherScraps", "Resin", "IronNails", "Iron", "Bronze", "BronzeNails",
            "Coal", "Stone", "TrophyDraugrElite", "TrophyDraugr", "TrophyTheElder", "TrophyBonemass", "TrophySkeleton", "TrophyTroll",
            "TrollHide", "BoneFragments", "Tar", "Chain", "Hammer",
        };

        private void Awake()
        {
            _out = Path.Combine(Paths.BepInExRootPath, "gmw-probe.txt");
            File.WriteAllText(_out, "# GmwProbe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            new Harmony("wubarrk.gmwprobe").PatchAll(typeof(Probe));
            Logger.LogInfo("GmwProbe loaded; writing " + _out);
        }

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        private static void ZNetScene_Awake() => TryDump();

        [HarmonyPatch(typeof(ObjectDB), "Awake")]
        [HarmonyPostfix]
        private static void ObjectDB_Awake() => TryDump();

        private static void TryDump()
        {
            if (_done || ZNetScene.instance == null || ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab("Wood") == null) return;
            _done = true;
            var sb = new StringBuilder();
            try
            {
                sb.AppendLine("unity " + Application.unityVersion + " game " + global::Version.GetVersionString());
                foreach (string name in Prefabs)
                {
                    GameObject go = ZNetScene.instance.GetPrefab(name);
                    sb.AppendLine();
                    sb.AppendLine("=== PREFAB " + name + (go == null ? " MISSING" : ""));
                    if (go != null) DumpTree(sb, go.transform, go.transform, 0);
                }
                foreach (string name in Items)
                {
                    GameObject go = ObjectDB.instance.GetItemPrefab(name);
                    sb.AppendLine();
                    sb.AppendLine("=== ITEM " + name + (go == null ? " MISSING" : ""));
                    ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                    if (drop == null) continue;
                    var s = drop.m_itemData.m_shared;
                    sb.AppendLine("  name " + s.m_name + " type " + s.m_itemType + " toolTier " + s.m_toolTier + " maxQuality " + s.m_maxQuality);
                    sb.AppendLine("  damages " + Val(s.m_damages, 0) + " perLevel " + Val(s.m_damagesPerLevel, 0));
                    if (s.m_attack != null) sb.AppendLine("  attack anim " + s.m_attack.m_attackAnimation + " chain " + s.m_attack.m_attackChainLevels + " stamina " + s.m_attack.m_attackStamina + " dmgMult " + s.m_attack.m_damageMultiplier + " lastChainDmgMult " + s.m_attack.m_lastChainDamageMultiplier + " speedFactor " + s.m_attack.m_speedFactor);
                    if (s.m_secondaryAttack != null) sb.AppendLine("  secondary anim " + s.m_secondaryAttack.m_attackAnimation + " stamina " + s.m_secondaryAttack.m_attackStamina + " dmgMult " + s.m_secondaryAttack.m_damageMultiplier);
                }
                GameObject hammer = ObjectDB.instance.GetItemPrefab("Hammer");
                PieceTable table = hammer != null ? hammer.GetComponent<ItemDrop>().m_itemData.m_shared.m_buildPieces : null;
                sb.AppendLine();
                sb.AppendLine("=== HAMMER TABLE");
                if (table != null)
                {
                    sb.AppendLine("  pieces " + table.m_pieces.Count + " categories [" + string.Join(", ", table.m_categories.Select(c => c.ToString()).ToArray()) + "] labels [" + string.Join(", ", table.m_categoryLabels.ToArray()) + "] hideAdvanced " + table.m_hideAdvancedMenu);
                    foreach (var grp in table.m_pieces.Where(p => p != null).Select(p => p.GetComponent<Piece>()).Where(p => p != null).GroupBy(p => p.m_category + " / " + p.m_usage).OrderBy(g => g.Key))
                        sb.AppendLine("  " + grp.Key + ": " + grp.Count());
                }
                sb.AppendLine();
                sb.AppendLine("=== LAYERS");
                for (int i = 0; i < 32; i++) { string ln = LayerMask.LayerToName(i); if (!string.IsNullOrEmpty(ln)) sb.AppendLine("  " + i + " " + ln); }
            }
            catch (Exception ex) { sb.AppendLine("EXCEPTION " + ex); }
            sb.AppendLine();
            sb.AppendLine("PROBE DONE");
            File.AppendAllText(_out, sb.ToString());
        }

        private static string Path2(Transform root, Transform t)
        {
            if (t == root) return "/";
            var parts = new List<string>();
            for (Transform c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
            parts.Reverse();
            return "/" + string.Join("/", parts.ToArray());
        }

        private static string V3(Vector3 v) => "(" + v.x.ToString("0.###") + ", " + v.y.ToString("0.###") + ", " + v.z.ToString("0.###") + ")";

        private static void DumpTree(StringBuilder sb, Transform root, Transform t, int depth)
        {
            string ind = new string(' ', 2 + depth * 2);
            Vector3 rp = root.InverseTransformPoint(t.position);
            sb.AppendLine(ind + "- " + Path2(root, t) + (t.gameObject.activeSelf ? "" : " [OFF]") + " lpos " + V3(t.localPosition) + " leul " + V3(t.localEulerAngles) + " lscale " + V3(t.localScale) + " rootpos " + V3(rp) + " layer " + LayerMask.LayerToName(t.gameObject.layer) + " tag " + t.gameObject.tag);
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.AppendLine(ind + "    * " + Describe(c));
            }
            if (depth >= 6) return;
            foreach (Transform child in t) DumpTree(sb, root, child, depth + 1);
        }

        private static string Describe(Component c)
        {
            switch (c)
            {
                case BoxCollider b: return "BoxCollider center " + V3(b.center) + " size " + V3(b.size) + " trigger " + b.isTrigger + " enabled " + b.enabled;
                case SphereCollider s: return "SphereCollider center " + V3(s.center) + " r " + s.radius + " trigger " + s.isTrigger;
                case CapsuleCollider k: return "CapsuleCollider center " + V3(k.center) + " r " + k.radius + " h " + k.height + " dir " + k.direction + " trigger " + k.isTrigger;
                case MeshCollider m: return "MeshCollider convex " + m.convex + " mesh " + (m.sharedMesh != null ? m.sharedMesh.name + " bounds c " + V3(m.sharedMesh.bounds.center) + " s " + V3(m.sharedMesh.bounds.size) : "null") + " trigger " + m.isTrigger;
                case MeshFilter f: return "MeshFilter " + (f.sharedMesh != null ? f.sharedMesh.name + " bounds c " + V3(f.sharedMesh.bounds.center) + " s " + V3(f.sharedMesh.bounds.size) : "null");
                case Renderer r: return r.GetType().Name + " enabled " + r.enabled + " mats [" + string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : m.name + ":" + (m.shader != null ? m.shader.name : "?")).ToArray()) + "]";
                case Light l: return "Light " + l.type + " range " + l.range + " intensity " + l.intensity + " color " + l.color;
                case Animator a:
                    string clips = a.runtimeAnimatorController != null ? string.Join(", ", a.runtimeAnimatorController.animationClips.Select(x => x.name + ":" + x.length.ToString("0.##") + "s").ToArray()) : "";
                    return "Animator controller " + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "null") + " culling " + a.cullingMode + " update " + a.updateMode + " clips [" + clips + "]";
                case ParticleSystem _: return "ParticleSystem";
                case AudioSource au: return "AudioSource clip " + (au.clip != null ? au.clip.name : "null") + " loop " + au.loop;
                case LODGroup lg: return "LODGroup lods " + lg.lodCount;
                case Rigidbody rb: return "Rigidbody kinematic " + rb.isKinematic;
            }
            if (c is MonoBehaviour)
            {
                var sb = new StringBuilder(c.GetType().Name + " {");
                foreach (FieldInfo f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.IsNotSerialized) continue;
                    object v;
                    try { v = f.GetValue(c); } catch { continue; }
                    string s = Val(v, 0);
                    if (s == null) continue;
                    sb.Append(" " + f.Name + "=" + s + ";");
                }
                return sb.Append(" }").ToString();
            }
            return c.GetType().Name;
        }

        private static string Val(object v, int depth)
        {
            if (v == null) return "null";
            if (v is string str) return "\"" + str + "\"";
            if (v is float fl) return fl.ToString("0.####");
            if (v is bool || v is int || v is long || v is double || v is uint || v.GetType().IsEnum) return v.ToString();
            if (v is Vector3 v3) return V3(v3);
            if (v is Vector2 || v is Color || v is Quaternion || v is Vector2Int) return v.ToString();
            if (v is UnityEngine.Object uo) return uo == null ? "null" : uo.GetType().Name + ":" + uo.name;
            if (v is EffectList el) return "fx[" + string.Join(", ", (el.m_effectPrefabs ?? new EffectList.EffectData[0]).Select(e => e.m_prefab != null ? e.m_prefab.name : "null").ToArray()) + "]";
            if (v is Piece.Requirement rq) return (rq.m_resItem != null ? rq.m_resItem.name : "null") + ":" + rq.m_amount + (rq.m_recover ? "" : ":norecover");
            if (v is IEnumerable en)
            {
                var parts = new List<string>();
                int n = 0;
                foreach (object o in en) { if (n++ >= 16) { parts.Add("..."); break; } parts.Add(Val(o, depth + 1) ?? "?"); }
                return "[" + string.Join(", ", parts.ToArray()) + "]";
            }
            if (depth >= 2) return v.GetType().Name;
            Type t = v.GetType();
            if (t.IsValueType || t.IsSerializable)
            {
                var parts = new List<string>();
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object o; try { o = f.GetValue(v); } catch { continue; }
                    parts.Add(f.Name + "=" + (Val(o, depth + 1) ?? "?"));
                }
                return "{" + string.Join(", ", parts.ToArray()) + "}";
            }
            return t.Name;
        }
    }
}
