using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface
{
    // 0.3.0 (A): the weapon rack holds real weapons and shields.
    //
    // Hard rule 3, the server decides. A player's game never writes the rack: it asks the server over its OWN connection
    // (ZNetPeer.m_rpc, the way ServerSync talks, so the request cannot claim to be from somebody else: libs-Tools
    // ROUTED-RPC-SENDER-AND-COMPANION-LINK-FACTS.md section 1), and the server checks reach, the slot, the item and access, then
    // writes the rack's ZDO and answers. Access is judged on the ZDOs, because a dedicated server holds no live ward
    // (IMPLEMENTATIONS/GetOffMyLawn.md, "why it has to be ZDO-only"): vanilla's ward rule (PrivateArea.CheckAccess, 1.0.32
    // PrivateArea.cs:425-484) and, when it is installed, TerroritySmellatory's own territory rule (its TerritoryIndex.Denying,
    // filled on the server too), asked by reflection with no assembly reference.
    //
    // No item is made or lost on the wire: a put takes the item out of the bag FIRST and holds it; the server's yes discards
    // it, a no (or no answer, with the slot not holding this request) gives it back. A take adds the item to the bag only on the
    // server's yes, or drops it at the player's feet when the bag is full. What a client may NOT be checked on: what is in its
    // bag. Valheim keeps the inventory on the player's own game, so the server checks the item it is sent (a real item prefab, a
    // weapon or shield that can be hung, one of it), not that the player had it.
    //
    // Saved per slot on the rack's ZDO (no other mod reads these): gmw_rack_<i> the item prefab's hash, _v variant, _q quality,
    // _d the item as vanilla saves an item (version byte 110 + ItemData.Save, ItemDrop.cs:465-519), _r the put request that
    // filled it.

    public static class RackKeys
    {
        public static readonly int[] Item = new int[WeaponRack.MaxSlots], Variant = new int[WeaponRack.MaxSlots], Quality = new int[WeaponRack.MaxSlots],
            Data = new int[WeaponRack.MaxSlots], Request = new int[WeaponRack.MaxSlots];

        static RackKeys()
        {
            for (int i = 0; i < WeaponRack.MaxSlots; i++)
            {
                Item[i] = ("gmw_rack_" + i).GetStableHashCode();
                Variant[i] = ("gmw_rack_" + i + "_v").GetStableHashCode();
                Quality[i] = ("gmw_rack_" + i + "_q").GetStableHashCode();
                Data[i] = ("gmw_rack_" + i + "_d").GetStableHashCode();
                Request[i] = ("gmw_rack_" + i + "_r").GetStableHashCode();
            }
        }
    }

    public class WeaponRack : MonoBehaviour, Hoverable, Interactable
    {
        public const int MaxSlots = 16;
        public const string SlotPrefix = "gmw_slot:";          // a child per slot: gmw_slot:<weapon|shield>:<n>
        public const float Reach = 6f;                          // the server's limit, metres from the player to the rack
        private const float AimTolerance = 0.45f;

        // The approved shape (round 3, heavy wear, picked by the owner 2026-12-13; art/preview/rack-shapes-v2-redo3/audit.json,
        // take C3; Unity frame, front is -z): double-sided, 8 weapon slots leaning on the ridge rail, a shield outside each end.
        // The layout used until a bundle with slot markers ships. Rotation: forward = the way the item faces (out), up = along the weapon.
        public static readonly (string kind, Vector3 pos, Vector3 axis, Vector3 outward)[] FallbackSlots =
        {
            ("weapon", new Vector3(-0.60f, 0.95f, -0.287f), new Vector3(0f, 0.965f, 0.263f), new Vector3(0f, 0.263f, -0.965f)),
            ("weapon", new Vector3(-0.27f, 0.95f, -0.287f), new Vector3(0f, 0.965f, 0.263f), new Vector3(0f, 0.263f, -0.965f)),
            ("weapon", new Vector3(0.27f, 0.95f, -0.287f), new Vector3(0f, 0.965f, 0.263f), new Vector3(0f, 0.263f, -0.965f)),
            ("weapon", new Vector3(0.60f, 0.95f, -0.287f), new Vector3(0f, 0.965f, 0.263f), new Vector3(0f, 0.263f, -0.965f)),
            ("weapon", new Vector3(-0.60f, 0.95f, 0.287f), new Vector3(0f, 0.965f, -0.263f), new Vector3(0f, 0.263f, 0.965f)),
            ("weapon", new Vector3(-0.27f, 0.95f, 0.287f), new Vector3(0f, 0.965f, -0.263f), new Vector3(0f, 0.263f, 0.965f)),
            ("weapon", new Vector3(0.27f, 0.95f, 0.287f), new Vector3(0f, 0.965f, -0.263f), new Vector3(0f, 0.263f, 0.965f)),
            ("weapon", new Vector3(0.60f, 0.95f, 0.287f), new Vector3(0f, 0.965f, -0.263f), new Vector3(0f, 0.263f, 0.965f)),
            ("shield", new Vector3(-0.988f, 0.98f, 0f), new Vector3(0f, 1f, 0f), new Vector3(-1f, 0f, 0f)),
            ("shield", new Vector3(0.988f, 0.98f, 0f), new Vector3(0f, 1f, 0f), new Vector3(1f, 0f, 0f)),
        };

        public static readonly ItemDrop.ItemData.ItemType[] WeaponTypes =
        {
            ItemDrop.ItemData.ItemType.OneHandedWeapon, ItemDrop.ItemData.ItemType.TwoHandedWeapon, ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft,
            ItemDrop.ItemData.ItemType.Bow, ItemDrop.ItemData.ItemType.Tool, ItemDrop.ItemData.ItemType.Torch,
        };

        // ── the prefab: slot children, built once at registration ──

        /// <summary>Makes one child per slot under the rack: from the bundle's "slot:&lt;kind&gt;:&lt;n&gt;" markers when there are any,
        /// otherwise from <see cref="FallbackSlots"/>. Children, not fields: a transform is always copied with the prefab.</summary>
        public void BuildSlots(Transform markers)
        {
            foreach (Transform old in transform.Cast<Transform>().Where(t => t.name.StartsWith(SlotPrefix, StringComparison.Ordinal)).ToList())
                DestroyImmediate(old.gameObject);
            int n = 0;
            if (markers != null)
                foreach (Transform m in markers)
                {
                    string[] parts = m.name.Split(':');
                    if (parts.Length != 3 || parts[0] != "slot" || (parts[1] != "weapon" && parts[1] != "shield") || n >= MaxSlots) continue;
                    AddSlot(parts[1], n++, m.localPosition, m.localRotation);
                }
            bool fallback = n == 0;
            if (fallback)
                foreach (var s in FallbackSlots)
                    AddSlot(s.kind, n++, s.pos, Quaternion.LookRotation(s.outward, s.axis));
            Plugin.Log.LogInfo($"GuildyMcWarface: weapon rack: {n} slots ({SlotKinds(gameObject).Count(k => k == "weapon")} weapon, {SlotKinds(gameObject).Count(k => k == "shield")} shield) "
                               + (fallback ? "from the built-in layout (the art bundle has no slot markers yet)." : "from the art bundle's markers."));
        }

        private void AddSlot(string kind, int n, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject($"{SlotPrefix}{kind}:{n}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
        }

        /// <summary>The slot kinds of a rack prefab or instance, in slot order. The server reads its registered prefab's.</summary>
        public static List<string> SlotKinds(GameObject rack)
        {
            var kinds = new List<string>();
            if (rack == null) return kinds;
            foreach (Transform t in rack.transform)
            {
                if (!t.name.StartsWith(SlotPrefix, StringComparison.Ordinal)) continue;
                string[] parts = t.name.Split(':');
                if (parts.Length == 3 && int.TryParse(parts[2], out int i) && i == kinds.Count) kinds.Add(parts[1]);
            }
            return kinds;
        }

        /// <summary>Whether an item of this prefab may hang in a slot of this kind: it must have an attach point (what makes an
        /// item stand able to show it, ItemStand.CanAttach, libs-Tools VANILLA-PIECE-INTEROP-FACTS.md 12b) and be a weapon, bow,
        /// tool or torch for a weapon slot, a shield for a shield slot.</summary>
        public static bool Fits(string kind, GameObject itemPrefab)
        {
            ItemDrop drop = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
            if (drop == null || ItemStand.GetAttachPrefab(itemPrefab) == null) return false;
            var shared = drop.m_itemData.m_shared;
            var type = shared.m_attachOverride != ItemDrop.ItemData.ItemType.None ? shared.m_attachOverride : shared.m_itemType;
            if (kind == "shield") return shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
            if (kind == "weapon") return Array.IndexOf(WeaponTypes, shared.m_itemType) >= 0 || type == ItemDrop.ItemData.ItemType.Attach_Atgeir;
            return false;
        }

        // ── an instance ──

        private ZNetView _nview;
        private Transform[] _slots = new Transform[0];
        private string[] _kinds = new string[0];
        private GameObject[] _shown = new GameObject[0];
        private int[] _shownHash = new int[0];
        private uint _seenRevision = uint.MaxValue;
        private float _nextLook;

        public ZNetView View => _nview;
        public int SlotCount => _slots.Length;
        public string KindOf(int slot) => slot >= 0 && slot < _kinds.Length ? _kinds[slot] : "";
        public Transform SlotTransform(int slot) => slot >= 0 && slot < _slots.Length ? _slots[slot] : null;
        public GameObject Shown(int slot) => slot >= 0 && slot < _shown.Length ? _shown[slot] : null;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _kinds = SlotKinds(gameObject).ToArray();
            _slots = new Transform[_kinds.Length];
            for (int i = 0; i < _kinds.Length; i++) _slots[i] = transform.Find($"{SlotPrefix}{_kinds[i]}:{i}");
            _shown = new GameObject[_kinds.Length];
            _shownHash = new int[_kinds.Length];
            if (_nview == null || _nview.GetZDO() == null) return;        // the placement ghost
            WearNTear wear = GetComponent<WearNTear>();
            if (wear != null) wear.m_onDestroyed = (Action)Delegate.Combine(wear.m_onDestroyed, new Action(OnDestroyed));
        }

        private void Update()
        {
            if (Kit.Headless || _nview == null || !_nview.IsValid() || Time.time < _nextLook) return;
            _nextLook = Time.time + 0.25f;
            ZDO zdo = _nview.GetZDO();
            if (zdo.DataRevision == _seenRevision) return;
            _seenRevision = zdo.DataRevision;
            for (int i = 0; i < _slots.Length; i++) Show(i, zdo.GetInt(RackKeys.Item[i]), zdo.GetInt(RackKeys.Variant[i]), zdo.GetInt(RackKeys.Quality[i], 1));
        }

        // Drawn the way ItemStand.SetVisualItem draws an item (ItemStand.cs:418-479): the item prefab's "attach" child (or its
        // "attachobj"), placed at the attach child's own offset under the slot, scaled for its quality.
        private void Show(int i, int hash, int variant, int quality)
        {
            if (_slots[i] == null || _shownHash[i] == hash) return;
            if (_shown[i] != null) Destroy(_shown[i]);
            _shown[i] = null;
            _shownHash[i] = hash;
            if (hash == 0) return;
            try
            {
                GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(hash) : null;
                GameObject attach = prefab != null ? ItemStand.GetAttachPrefab(prefab) : null;
                if (attach == null) { Plugin.Log.LogWarning($"GuildyMcWarface: weapon rack slot {i}: item {hash} has no attach point to show."); return; }
                // The item hangs under a holder turned the way the game's wall item stand turns its attach_other (local euler 270, 180, 0
                // in a frame whose +z points out of the wall; tools\probe\gmw-probe.txt, PREFAB itemstand). A slot's frame is the same kind:
                // +z out, +y up. Without the turn the items were drawn as on the ground stand (itemstandh, attach_other euler 0, 0, 0): flat
                // (client run 20261213-162123: weapons lying sideways, shields lying like table tops).
                var holder = new GameObject(HungName);
                holder.transform.SetParent(_slots[i], false);
                holder.transform.localRotation = WallAttachTurn;
                GameObject shown = Instantiate(ItemStand.GetAttachGameObject(attach), holder.transform);
                shown.transform.localPosition = attach.transform.localPosition;
                shown.transform.localRotation = attach.transform.localRotation;
                ItemDrop drop = prefab.GetComponent<ItemDrop>();
                shown.transform.localScale = Vector3.Scale(attach.transform.localScale, drop.m_itemData.GetScale(quality));
                // The item's own stand offsets, as ItemStand applies them (ItemStand.cs:458-468, GetOrientationSettings 568-584): the
                // first entry made for an upright stand (Orientation.Vertical), else none. Most items carry none.
                ItemStand.OrientationSettings o = drop.m_itemData.m_shared.m_itemStandOffsets?.FirstOrDefault(s => (s.m_orientations & ItemStand.Orientation.Vertical) != ItemStand.Orientation.None);
                if (o != null)
                {
                    shown.transform.localPosition += o.m_position;
                    shown.transform.localRotation *= Quaternion.Euler(o.m_rotation);
                    shown.transform.localScale = Vector3.Scale(shown.transform.localScale, o.m_scale);
                }
                // The quality glow: an item's ParticleIntensityScaler shows its particles and light only above quality 4, but only once
                // SetQuality is called (ParticleIntensityScaler.cs:139-162); its own Start calls it only under an ItemDrop, which a
                // drawn item has not. ItemStand calls it (ItemStand.cs:469-473); without it every hung item glowed at full strength
                // (client run 20261213-154027: a violet light and falling sparks on the rack).
                foreach (ParticleIntensityScaler s in shown.GetComponentsInChildren<ParticleIntensityScaler>(true)) s.SetQuality(quality);
                shown.GetComponentInChildren<IEquipmentVisual>()?.Setup(variant);
                Settle(i, holder, drop.m_itemData.m_shared);
                if (_kinds[i] == "shield") ClearPost(i, holder);
                _shown[i] = holder;
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: weapon rack slot {i} could not be drawn: {ex.Message}"); }
        }

        public const string HungName = "GMW_Hung";
        private static readonly Quaternion WallAttachTurn = Quaternion.Euler(270f, 180f, 0f);

        // Item models are not all made the same way round, so each drawn item is checked by its own shape in the slot's frame:
        // a weapon's longest side must run along the slot's up line, a shield's thinnest side along its outward line. If not, the holder
        // is turned a quarter about the slot's axes until it does. Then a weapon is centred on its slot's line and stood on the ground
        // (its lowest point 3 cm above the rack's foot), leaning on the rail; a shield is centred on its slot (ClearPost then moves it out).
        // How an item hangs (the owner, 2026-12-13: "short weapons need to hang from top down", then answer q01 "one-handed"):
        // one-handed weapons, tools, torches and left-hand weapons hang head down from the pegs of the top rail; spears (one-handed
        // in the game, but long) stand. Everything else in a weapon slot (two-handed, bows, crossbows, staffs) stands in the bay.
        public static bool HangsFromRail(ItemDrop.ItemData.SharedData shared)
        {
            if (shared == null || shared.m_skillType == Skills.SkillType.Spears) return false;
            if (shared.m_skillType == Skills.SkillType.Pickaxes) return true;    // q01 names the pickaxe, which the game types two-handed
            var t = shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.Tool || t == ItemDrop.ItemData.ItemType.Torch
                   || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft;
        }

        // The top rail of the approved shape (art/blender/op_assets_rack_v2.py, take C3, seed 37): its centre 1.57 m up, 0.17 m
        // thick, a pair of pegs at each weapon slot 0.085 m either side of it, standing out of the rail's face (Unity frame: y up,
        // the rail along x, its faces at z = +/-0.085). A hung item's top is just under the pegs, its grip between them.
        private const float RailHangTop = 1.62f, RailFace = 0.085f, SlotRoom = 0.30f;

        private void Settle(int i, GameObject holder, ItemDrop.ItemData.SharedData shared = null)
        {
            Transform slot = _slots[i];
            bool shield = _kinds[i] == "shield";
            for (int turn = 0; turn < 2; turn++)
            {
                Bounds b = BoundsIn(slot, holder);
                if (b.size == Vector3.zero) return;
                Vector3 s = b.size;
                Quaternion q = Quaternion.identity;
                if (shield)
                {
                    if (s.y < s.z && s.y <= s.x) q = Quaternion.Euler(90f, 0f, 0f);
                    else if (s.x < s.z && s.x < s.y) q = Quaternion.Euler(0f, 90f, 0f);
                }
                else
                {
                    if (s.x > s.y && s.x >= s.z) q = Quaternion.Euler(0f, 0f, 90f);
                    else if (s.z > s.y && s.z > s.x) q = Quaternion.Euler(90f, 0f, 0f);
                }
                if (q == Quaternion.identity) break;
                holder.transform.localRotation = q * holder.transform.localRotation;
            }
            if (!shield && HangsFromRail(shared) && HangFromRail(slot, holder)) return;
            Bounds c = BoundsIn(slot, holder);
            holder.transform.localPosition -= shield ? new Vector3(c.center.x, c.center.y, 0f) : new Vector3(c.center.x, 0f, c.center.z);
            // The floor under the item: the rack's own foot, or the terrain under the item's lowest point where that is higher (a rack on
            // a slope: client run 20261213-163737 had the back four weapons 8-10 cm into the rising ground and a tower shield 22 cm in;
            // ZoneSystem.GetGroundHeight, ZoneSystem.cs:2738). A weapon is stood on it; a shield is only lifted if it reaches into it.
            if (slot.up.y < 0.2f) return;
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 low = LowestPoint(holder);
                float floor = transform.position.y;
                if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(low, out float g)) floor = Mathf.Max(floor, g);
                float lift = floor + 0.03f - low.y;
                if (shield && lift <= 0f) break;
                holder.transform.position += slot.up * (lift / slot.up.y);
            }
        }

        // Head down from the rail: the flat side out, the grip end up (the holder's origin is where a stand holds the item, so the
        // end nearer it is the grip), straight down (the slot's lean taken off), on the rail's face at the slot's place along it.
        // False (and nothing moved) when the item is too long to hang clear of the ground: it then stands like a long weapon.
        private bool HangFromRail(Transform slot, GameObject holder)
        {
            Bounds sb = BoundsIn(slot, holder);
            if (sb.size == Vector3.zero || sb.size.y > RailHangTop - 0.12f) return false;
            Quaternion keep = holder.transform.localRotation; Vector3 keepAt = holder.transform.localPosition;
            if (sb.size.x < sb.size.z) holder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * holder.transform.localRotation;   // flat side out
            sb = BoundsIn(slot, holder);
            float grip = slot.InverseTransformPoint(holder.transform.position).y - sb.center.y;
            if (grip < 0f) holder.transform.localRotation = Quaternion.Euler(0f, 0f, 180f) * holder.transform.localRotation;        // grip end up
            holder.transform.rotation = Quaternion.FromToRotation(slot.up, transform.up) * holder.transform.rotation;              // no lean
            Bounds r = BoundsIn(transform, holder);
            // wider than the room between two slots on the rail (0.33 m apart; the lead: "must not swing through a neighbour"): the
            // item is turned a quarter about the vertical, so its width (a pickaxe's head) points out from the rail instead
            if (r.size.x > SlotRoom)
            {
                holder.transform.rotation = Quaternion.AngleAxis(90f, transform.up) * holder.transform.rotation;
                r = BoundsIn(transform, holder);
            }
            Vector3 sl = transform.InverseTransformPoint(slot.position);
            float side = sl.z >= 0f ? 1f : -1f;
            Vector3 want = new Vector3(sl.x, RailHangTop - r.extents.y, side * (RailFace + 0.03f + r.extents.z));
            holder.transform.position += transform.TransformVector(want - r.center);
            // the ground under it (a rack on a slope): if a hung item would reach into it, it stands instead
            Vector3 low = LowestPoint(holder);
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(low, out float g) && low.y < g + 0.03f)
            {
                holder.transform.localRotation = keep; holder.transform.localPosition = keepAt;
                return false;
            }
            return true;
        }

        private static Vector3 LowestPoint(GameObject g)
        {
            Vector3 best = g.transform.position; bool any = false;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null)
                    foreach (Vector3 c in Corners(mf.sharedMesh.bounds)) { Vector3 p = mf.transform.TransformPoint(c); if (!any || p.y < best.y) { best = p; any = true; } }
            foreach (SkinnedMeshRenderer sr in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (Vector3 c in Corners(sr.localBounds)) { Vector3 p = sr.transform.TransformPoint(c); if (!any || p.y < best.y) { best = p; any = true; } }
            return best;
        }

        private static Bounds BoundsIn(Transform space, GameObject g)
        {
            bool any = false; Bounds b = default;
            void Add(Transform t, Bounds local)
            {
                foreach (Vector3 c in Corners(local))
                {
                    Vector3 p = space.InverseTransformPoint(t.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() != null) Add(mf.transform, mf.sharedMesh.bounds);
            foreach (SkinnedMeshRenderer sr in g.GetComponentsInChildren<SkinnedMeshRenderer>()) Add(sr.transform, sr.localBounds);
            return any ? b : new Bounds(Vector3.zero, Vector3.zero);
        }

        // A shield hangs outside an end post, its face outward. Shields differ in size and in where their "attach" point sits: the
        // run of 2026-12-13 15:40 showed the round wood shield half inside the left post while the buckler cleared the right one. So the
        // drawn shield is moved out along its slot until its nearest point clears the rack's own model by 2 cm, whatever the shield.
        // Measured from the meshes' own bounds (a box per mesh, in the rack's frame), so the rack's turn on the ground does not matter.
        private float _postFace = -1f;
        private void ClearPost(int i, GameObject shown)
        {
            Transform slot = _slots[i];
            Vector3 outward = transform.InverseTransformDirection(slot.forward);
            if (_postFace < 0f)
            {
                _postFace = 0f;
                foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && !mf.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith(SlotPrefix, StringComparison.Ordinal)))
                        foreach (Vector3 c in Corners(mf.sharedMesh.bounds)) _postFace = Mathf.Max(_postFace, Mathf.Abs(Vector3.Dot(transform.InverseTransformPoint(mf.transform.TransformPoint(c)), outward)));
            }
            float near = float.MaxValue;
            foreach (MeshFilter mf in shown.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) foreach (Vector3 c in Corners(mf.sharedMesh.bounds)) near = Mathf.Min(near, Vector3.Dot(transform.InverseTransformPoint(mf.transform.TransformPoint(c)), outward));
            foreach (SkinnedMeshRenderer sr in shown.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (Vector3 c in Corners(sr.localBounds)) near = Mathf.Min(near, Vector3.Dot(transform.InverseTransformPoint(sr.transform.TransformPoint(c)), outward));
            if (near == float.MaxValue) return;
            float move = _postFace + 0.02f - near;
            if (move > 0f) shown.transform.position += slot.forward * move;
            LastShieldClear = (i, move, _postFace);
        }

        internal static (int slot, float moved, float postFace) LastShieldClear;

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int k = 0; k < 8; k++)
                yield return new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
        }

        // Vanilla's ArmorStand does the same (ArmorStand.cs:164-170): whoever owns the piece when it breaks drops what it held.
        private void OnDestroyed()
        {
            try
            {
                if (_nview == null || !_nview.IsValid() || !_nview.IsOwner()) return;
                ZDO zdo = _nview.GetZDO();
                int dropped = 0;
                for (int i = 0; i < _kinds.Length; i++)
                {
                    ItemDrop.ItemData item = RackItems.Read(zdo.GetByteArray(RackKeys.Data[i]), out _);
                    if (item == null) continue;
                    Vector3 at = (_slots[i] != null ? _slots[i].position : transform.position) + Vector3.up * 0.2f;
                    ItemDrop.DropItem(item, 1, at, Quaternion.identity);
                    RackItems.Clear(zdo, i);
                    dropped++;
                }
                if (dropped > 0) Plugin.Log.LogInfo($"GuildyMcWarface: a weapon rack broke and dropped the {dropped} item(s) it held.");
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: a broken weapon rack could not drop what it held: {ex.Message}"); }
        }

        // ── aiming, hover, use ──

        /// <summary>The slot the player is looking at: the slot point nearest the camera's line of sight, within 0.45 m of it.</summary>
        public int Aimed()
        {
            if (GameCamera.instance == null || _slots.Length == 0) return -1;
            Ray ray = new Ray(GameCamera.instance.transform.position, GameCamera.instance.transform.forward);
            int best = -1;
            float bestD = AimTolerance;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null) continue;
                Vector3 to = _slots[i].position - ray.origin;
                float along = Vector3.Dot(to, ray.direction);
                if (along < 0f) continue;
                float d = Vector3.Cross(ray.direction, to).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public string GetHoverName() => Localization.instance.Localize("$gmw_rack_name");

        public float GetHoverOffset() => 0f;      // vanilla's own default, as the painter's (Painter.cs)

        public string GetHoverText()
        {
            if (_nview == null || !_nview.IsValid()) return "";
            string text = "$gmw_rack_name";
            if (!PrivateArea.CheckAccess(transform.position, 0f, false)) return Localization.instance.Localize(text + "\n$piece_noaccess");
            int i = Aimed();
            if (i < 0) text += "\n$gmw_rack_hover_aim";
            else
            {
                int hash = _nview.GetZDO().GetInt(RackKeys.Item[i]);
                GameObject prefab = hash != 0 && ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(hash) : null;
                if (prefab != null)
                    text += $"\n{prefab.GetComponent<ItemDrop>().m_itemData.m_shared.m_name}\n[<color=yellow><b>$KEY_Use</b></color>] $gmw_rack_hover_take";
                else
                    text += $"\n{(_kinds[i] == "shield" ? "$gmw_rack_slot_shield" : "$gmw_rack_slot_weapon")}\n[<color=yellow><b>$KEY_Use</b></color>] $gmw_rack_hover_hang\n[<color=yellow><b>1-8</b></color>] $gmw_rack_hover_hotbar";
            }
            return Localization.instance.Localize(text);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || user != Player.m_localPlayer || _nview == null || !_nview.IsValid()) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;          // the ward's own refusal and flash, before asking
            int i = Aimed();
            if (i < 0) return false;
            if (_nview.GetZDO().GetInt(RackKeys.Item[i]) != 0) { RackNet.RequestTake(this, i); return true; }
            ItemDrop.ItemData item = _kinds[i] == "shield" ? user.LeftItem : user.RightItem;
            if (item == null || !Fits(_kinds[i], item.m_dropPrefab))
            {
                user.Message(MessageHud.MessageType.Center, _kinds[i] == "shield" ? "$gmw_rack_msg_no_shield" : "$gmw_rack_msg_no_weapon");
                return true;
            }
            RackNet.RequestPut(this, i, user, item);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (user != Player.m_localPlayer || _nview == null || !_nview.IsValid() || item == null) return false;
            int i = Aimed();
            if (i < 0 || _nview.GetZDO().GetInt(RackKeys.Item[i]) != 0) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            if (!Fits(_kinds[i], item.m_dropPrefab)) { user.Message(MessageHud.MessageType.Center, "$gmw_rack_msg_cant_hang"); return true; }
            RackNet.RequestPut(this, i, user, item);
            return true;
        }
    }

    /// <summary>An item as bytes and back, in vanilla's own form (ItemDrop.SaveToZDO / LoadFromZDO).</summary>
    public static class RackItems
    {
        public const byte Version = 110;     // what ItemDrop.SaveToZDO writes before an item (ItemDrop.cs:1824)

        public static byte[] Write(ItemDrop.ItemData item)
        {
            var pkg = new ZPackage();
            pkg.Write(Version);
            item.Save(pkg);
            return pkg.GetArray();
        }

        /// <summary>The item, with its prefab's shared data and drop prefab, or null when the bytes are not an item this game knows.</summary>
        public static ItemDrop.ItemData Read(byte[] bytes, out int prefabHash)
        {
            prefabHash = 0;
            if (bytes == null || bytes.Length < 3 || ObjectDB.instance == null) return null;
            try
            {
                var pkg = new ZPackage(bytes);
                var v = (global::Version.Item)pkg.ReadByte();
                var item = new ItemDrop.ItemData();
                prefabHash = ItemDrop.ItemData.Load(pkg, item, v);
                GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabHash);
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null) return null;
                item.m_shared = drop.m_itemData.m_shared;
                item.m_dropPrefab = prefab;
                item.m_stack = 1;
                item.m_equipped = false;
                item.m_gridPos = Vector2i.zero;
                return item;
            }
            catch (Exception) { return null; }
        }

        public static void Clear(ZDO zdo, int i)
        {
            zdo.Set(RackKeys.Item[i], 0);
            zdo.Set(RackKeys.Variant[i], 0);
            zdo.Set(RackKeys.Quality[i], 0);
            zdo.Set(RackKeys.Data[i], new byte[0]);
            zdo.Set(RackKeys.Request[i], 0L);
        }
    }

    /// <summary>The server's half: the rules and the write. Pure on a ZDO, so the server's self-test drives it with made-up players.</summary>
    public static class RackServer
    {
        public const string Ok = "";

        private static GameObject RackPrefab()
        {
            PieceDef def = Kit.Defs.FirstOrDefault(d => d.Prefab == "OP_WeaponRack");
            return def != null ? def.Clone : null;
        }

        private static string Common(ZDO rack, int slot, long playerId, Vector3 playerPos, out List<string> kinds)
        {
            kinds = null;
            GameObject prefab = RackPrefab();
            if (rack == null || prefab == null || rack.GetPrefab() != "OP_WeaponRack".GetStableHashCode()) return "$gmw_rack_msg_gone";
            kinds = WeaponRack.SlotKinds(prefab);
            if (slot < 0 || slot >= kinds.Count) return "$gmw_rack_msg_gone";
            if (playerId == 0L) return "$gmw_rack_msg_refused";
            if (Vector3.Distance(playerPos, rack.GetPosition()) > WeaponRack.Reach) return "$gmw_rack_msg_too_far";
            if (!RackAccess.Allowed(rack.GetPosition(), playerId, out string why))
            {
                Plugin.Log.LogInfo($"GuildyMcWarface: weapon rack at {rack.GetPosition():F0}: player {playerId} refused ({why}).");
                return "$piece_noaccess";
            }
            return Ok;
        }

        /// <summary>A put: the checks, then the write. Returns Ok or the refusal's message token.</summary>
        public static string Put(ZDO rack, int slot, long playerId, Vector3 playerPos, byte[] data, long request)
        {
            string no = Common(rack, slot, playerId, playerPos, out List<string> kinds);
            if (no != Ok) return no;
            if (rack.GetInt(RackKeys.Item[slot]) != 0) return "$gmw_rack_msg_taken";
            ItemDrop.ItemData item = RackItems.Read(data, out int hash);
            if (item == null || !WeaponRack.Fits(kinds[slot], item.m_dropPrefab)) return "$gmw_rack_msg_cant_hang";
            rack.Set(RackKeys.Item[slot], hash);
            rack.Set(RackKeys.Variant[slot], item.m_variant);
            rack.Set(RackKeys.Quality[slot], item.m_quality);
            rack.Set(RackKeys.Data[slot], RackItems.Write(item));         // the server's own clean copy, not the bytes it was sent
            rack.Set(RackKeys.Request[slot], request);
            Win(rack);
            Plugin.Log.LogInfo($"GuildyMcWarface: weapon rack at {rack.GetPosition():F0}: player {playerId} hung {item.m_dropPrefab.name} (quality {item.m_quality}) in slot {slot}.");
            return Ok;
        }

        /// <summary>A take: the checks, then the slot emptied. The item goes back in the answer.</summary>
        public static string Take(ZDO rack, int slot, long playerId, Vector3 playerPos, out byte[] data)
        {
            data = null;
            string no = Common(rack, slot, playerId, playerPos, out _);
            if (no != Ok) return no;
            if (rack.GetInt(RackKeys.Item[slot]) == 0) return "$gmw_rack_msg_empty";
            data = rack.GetByteArray(RackKeys.Data[slot]);
            RackItems.Clear(rack, slot);
            Win(rack);
            Plugin.Log.LogInfo($"GuildyMcWarface: weapon rack at {rack.GetPosition():F0}: player {playerId} took the item from slot {slot}.");
            return Ok;
        }

        // A player's game may own the rack (it simulates the piece) and write it (its health). The server's write must not lose to
        // an owner's older copy: ZDOMan.RPC_ZDOData keeps whichever side has the higher DataRevision (ZDOMan.cs:1161-1182), so
        // the server's write jumps ahead, as GetOffMyLawn's ownership hold does (IMPLEMENTATIONS/GetOffMyLawn.md 3).
        private static void Win(ZDO rack) => rack.DataRevision += 16;
    }

    /// <summary>Who may use a rack at a point, judged on the world's ZDOs (no live ward needed).</summary>
    public static class RackAccess
    {
        private static Dictionary<int, float> _wards;
        private static ZNetScene _for;
        private static readonly List<ZDO> Near = new List<ZDO>();
        private static bool _tsLooked;
        private static System.Reflection.MethodInfo _tsDenying;
        private static object _tsAccess;

        public static Dictionary<int, float> Wards()
        {
            if (_wards != null && _for == ZNetScene.instance) return _wards;
            _wards = new Dictionary<int, float>();
            _for = ZNetScene.instance;
            if (_for == null) return _wards;
            foreach (GameObject p in _for.m_prefabs)
            {
                PrivateArea area = p != null ? p.GetComponent<PrivateArea>() : null;
                if (area != null && area.m_ownerFaction == Character.Faction.Players) _wards[p.name.GetStableHashCode()] = area.m_radius;
            }
            return _wards;
        }

        public static bool Allowed(Vector3 point, long playerId, out string why)
        {
            why = "";
            // vanilla's rule, PrivateArea.CheckAccess without wardCheck: refused only when an enabled ward covers the point and
            // none of the covering wards lets this player in (its builder, or on its permitted list)
            Dictionary<int, float> wards = Wards();
            bool covered = false, granted = false;
            if (wards.Count > 0 && ZDOMan.instance != null)
            {
                Near.Clear();
                ZDOMan.instance.FindSectorObjects(ZoneSystem.GetZone(point), new SimulationDistance(1, 0, classic: true), Near);
                foreach (ZDO z in Near)
                {
                    if (!wards.TryGetValue(z.GetPrefab(), out float r) || !z.GetBool(ZDOVars.s_enabled) || Utils.DistanceXZ(z.GetPosition(), point) >= r) continue;
                    covered = true;
                    if (z.GetLong(ZDOVars.s_creator) == playerId) { granted = true; break; }
                    int n = z.GetInt(ZDOVars.s_permitted);
                    for (int i = 0; i < n && !granted; i++) granted = z.GetLong("pu_id" + i) == playerId;
                    if (granted) break;
                }
                Near.Clear();
            }
            if (covered && !granted) { why = "a ward covers it and this player is not on it"; return false; }

            // TerroritySmellatory's territories, when that mod is installed
            if (!_tsLooked)
            {
                _tsLooked = true;
                Type index = AccessTools.TypeByName("TerroritySmellatory.TerritoryIndex");
                Type flags = AccessTools.TypeByName("TerroritySmellatory.TerritoryFlags");
                if (index != null && flags != null)
                {
                    _tsDenying = AccessTools.Method(index, "Denying", new[] { typeof(Vector3), typeof(float), flags, typeof(long), typeof(bool) });
                    try { _tsAccess = Enum.Parse(flags, "AccessProtect"); } catch { _tsDenying = null; }
                }
                Plugin.Log.LogInfo(_tsDenying != null ? "GuildyMcWarface: weapon racks also follow TerroritySmellatory's territories (its AccessProtect rule)."
                                                      : "GuildyMcWarface: TerroritySmellatory is not installed: weapon racks follow vanilla wards only.");
            }
            if (_tsDenying != null)
            {
                try
                {
                    object denying = _tsDenying.Invoke(null, new object[] { point, 0f, _tsAccess, playerId, false });
                    if (denying != null) { why = "a TerroritySmellatory territory protects it"; return false; }
                }
                catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: asking TerroritySmellatory about a weapon rack failed (vanilla's wards still apply): {ex.Message}"); }
            }
            return true;
        }
    }

    /// <summary>The wire: a player's game asks over its own connection, the server answers on the same one.</summary>
    public static class RackNet
    {
        public const string AskRpc = "GMW_Rack", AnswerRpc = "GMW_RackAnswer";
        private const byte OpPut = 1, OpTake = 2;
        private const float Patience = 10f;

        private sealed class Pending
        {
            public byte Op;
            public ZDOID Rack;
            public int Slot;
            public ItemDrop.ItemData Held;      // a put's item, out of the bag until the server answers
            public float Since;
        }

        private static readonly Dictionary<long, Pending> Waiting = new Dictionary<long, Pending>();
        private static long _next = DateTime.UtcNow.Ticks;

        public static void Register(ZNetPeer peer)
        {
            if (ZNet.instance == null || peer == null || peer.m_rpc == null) return;
            if (ZNet.instance.IsServer()) peer.m_rpc.Register<ZPackage>(AskRpc, OnAsk);
            else peer.m_rpc.Register<ZPackage>(AnswerRpc, OnAnswer);
        }

        // ── the player's game ──

        public static void RequestPut(WeaponRack rack, int slot, Humanoid user, ItemDrop.ItemData item)
        {
            if (!user.GetInventory().ContainsItem(item)) return;
            ItemDrop.ItemData held = item.Clone();
            held.m_stack = 1;
            held.m_equipped = false;
            user.UnequipItem(item);
            user.GetInventory().RemoveOneItem(item);
            long id = ++_next;
            Waiting[id] = new Pending { Op = OpPut, Rack = rack.View.GetZDO().m_uid, Slot = slot, Held = held, Since = Time.time };
            var pkg = new ZPackage();
            pkg.Write(OpPut); pkg.Write(id); pkg.Write(rack.View.GetZDO().m_uid); pkg.Write(slot); pkg.Write(RackItems.Write(held));
            Send(pkg);
        }

        public static void RequestTake(WeaponRack rack, int slot)
        {
            long id = ++_next;
            Waiting[id] = new Pending { Op = OpTake, Rack = rack.View.GetZDO().m_uid, Slot = slot, Since = Time.time };
            var pkg = new ZPackage();
            pkg.Write(OpTake); pkg.Write(id); pkg.Write(rack.View.GetZDO().m_uid); pkg.Write(slot);
            Send(pkg);
        }

        private static void Send(ZPackage pkg)
        {
            if (ZNet.instance == null) return;
            if (ZNet.instance.IsServer())
            {
                // single player or a listen host: this game is the server, and the player is the local one
                Player p = Player.m_localPlayer;
                Answer(new ZPackage(pkg.GetArray()), p != null ? p.GetPlayerID() : 0L, p != null ? p.transform.position : Vector3.zero, OnAnswer, null);
                return;
            }
            ZRpc server = ZNet.instance.GetServerRPC();
            if (server != null) server.Invoke(AskRpc, pkg);
        }

        private static void OnAnswer(ZRpc rpc, ZPackage pkg)
        {
            try
            {
                byte op = pkg.ReadByte();
                long id = pkg.ReadLong();
                string no = pkg.ReadString();
                byte[] data = op == OpTake && no.Length == 0 ? pkg.ReadByteArray() : null;
                if (!Waiting.TryGetValue(id, out Pending w)) return;
                Waiting.Remove(id);
                Player p = Player.m_localPlayer;
                if (op == OpPut)
                {
                    if (no.Length > 0) { GiveBack(w.Held); Say(no); }
                }
                else if (no.Length > 0) Say(no);
                else
                {
                    ItemDrop.ItemData item = RackItems.Read(data, out _);
                    if (item != null && p != null && !p.GetInventory().AddItem(item))
                        ItemDrop.DropItem(item, 1, p.transform.position + p.transform.forward + Vector3.up, Quaternion.identity);
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: a weapon rack answer could not be read: {ex.Message}"); }
        }

        private static void GiveBack(ItemDrop.ItemData item)
        {
            Player p = Player.m_localPlayer;
            if (item == null || p == null) return;
            if (!p.GetInventory().AddItem(item)) ItemDrop.DropItem(item, 1, p.transform.position + Vector3.up, Quaternion.identity);
        }

        private static void Say(string token) => Player.m_localPlayer?.Message(MessageHud.MessageType.Center, token);

        /// <summary>Called every frame by the plugin: a put that got no answer is settled from what the rack's ZDO says.</summary>
        public static void Tick()
        {
            if (Waiting.Count == 0) return;
            foreach (long id in Waiting.Keys.ToList())
            {
                Pending w = Waiting[id];
                if (Time.time - w.Since < Patience) continue;
                Waiting.Remove(id);
                if (w.Op != OpPut) continue;
                ZDO rack = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(w.Rack) : null;
                bool hung = rack != null && rack.GetLong(RackKeys.Request[w.Slot]) == id;
                if (!hung) { GiveBack(w.Held); Say("$gmw_rack_msg_no_answer"); }
                Plugin.Log.LogInfo($"GuildyMcWarface: a weapon rack put had no answer after {Patience:0} s; the rack {(hung ? "holds it" : "does not hold it: the item went back to the bag")}.");
            }
        }

        // ── the server ──

        private static void OnAsk(ZRpc rpc, ZPackage pkg)
        {
            try
            {
                ZNetPeer peer = ZNet.instance.GetPeers().FirstOrDefault(p => p.m_rpc == rpc);
                ZDO character = peer != null ? ZDOMan.instance.GetZDO(peer.m_characterID) : null;
                long playerId = character != null ? character.GetLong(ZDOVars.s_playerID) : 0L;
                Vector3 at = character != null ? character.GetPosition() : Vector3.zero;
                Answer(pkg, playerId, at, null, rpc);
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"GuildyMcWarface: a weapon rack request could not be handled (nothing was changed): {ex.Message}"); }
        }

        private static void Answer(ZPackage pkg, long playerId, Vector3 at, Action<ZRpc, ZPackage> local, ZRpc rpc)
        {
            byte op = pkg.ReadByte();
            long id = pkg.ReadLong();
            ZDOID rackId = pkg.ReadZDOID();
            int slot = pkg.ReadInt();
            ZDO rack = ZDOMan.instance.GetZDO(rackId);
            var answer = new ZPackage();
            answer.Write(op);
            answer.Write(id);
            if (op == OpPut)
            {
                answer.Write(RackServer.Put(rack, slot, playerId, at, pkg.ReadByteArray(), id));
            }
            else
            {
                string no = RackServer.Take(rack, slot, playerId, at, out byte[] data);
                answer.Write(no);
                if (no.Length == 0) answer.Write(data ?? new byte[0]);
            }
            if (local != null) local(null, new ZPackage(answer.GetArray()));
            else rpc?.Invoke(AnswerRpc, answer);
        }
    }

    [HarmonyPatch]
    public static class RackNetPatches
    {
        [HarmonyPatch(typeof(ZNet), "OnNewConnection")]
        [HarmonyPostfix]
        public static void ZNet_OnNewConnection(ZNetPeer peer) => RackNet.Register(peer);
    }
}
