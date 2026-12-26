using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace GuildyMcWarface
{
    /// <summary>One piece of the kit: which vanilla piece lends it its components, and what it costs and takes.</summary>
    public sealed class PieceDef
    {
        public string Prefab;            // the registered name; no '(' and no space (ItemDrop.GetPrefabName cuts at them)
        public string Key;               // $gmw_<Key>_name / $gmw_<Key>_desc
        public string DisplayName;       // English, for logs and config sections
        public string Donor;             // the vanilla piece cloned for Piece + ZNetView + WearNTear (+ Door, Bed, Container, Fireplace)
        public float HealthMultiplier = 1.25f;   // default: health = the donor's health x this (B12). Every default is the first build's x 1.25 (the owner, 2026-12-06)
        public string DefaultCost;
        public bool IsStandard, Tinted, Roof, KeepComfort;
        // 0.3.0: the donor's own look, children and colliders are kept and no bundle art is hung under it (the camp spit).
        // Everything else (name, cost, health, workbench, hammer tab, server settings) is the kit's, as for any piece.
        public bool KeepVanillaLook;
        public Piece.PieceCategory FallbackCategory = Piece.PieceCategory.Misc;
        public Piece.UsageTagFlags Usage = Piece.UsageTagFlags.Misc;
        public string[] KeepChildren = new string[0];
        public Action<PieceDef, GameObject, Transform> Wire;      // def, the clone, the art's root under it
        public Action<Piece> Place;

        // filled at registration
        public GameObject Clone;
        public int Hash;
        public float DonorHealth;
        public string DonorCost = "";
    }

    // Registered WITHOUT Jotunn, the way AwayFromHome\KeeperStone.cs does it. Its three traps, kept:
    //   1. ZNetScene.m_prefabs is read once, in ZNetScene.Awake: m_namedPrefabs is written directly.
    //   2. A clone is instantiated straight INTO an inactive parent, or its ZNetView makes a live networked object.
    //   3. A duplicate hash in m_namedPrefabs bricks the scene: collisions are checked, never risked.
    // And it must run on the SERVER: a server that cannot resolve a prefab hash destroys the ZDO for good (B2).
    //
    // The art comes from one LZ4 bundle beside the DLL (B3). Each bundle prefab holds "model", "colliders" and
    // "markers" only. The game components come from a vanilla donor: the donor is cloned, emptied of its own look and
    // colliders, and the bundle prefab is hung under it. So the gate IS a vanilla Door, the bedroll a vanilla Bed, the
    // cache a vanilla Container and the brazier a vanilla Fireplace, with vanilla's effects and sounds (B9), and every
    // health and resistance starts from the donor's own numbers, read at this moment from the game (B12).
    public static class Kit
    {
        public const string BundleFile = "guildymcwarface_kit";
        public const string ArtChild = "OP";
        public const string HolderName = "GuildyMcWarface_PrefabContainer";

        // Saved on a piece's ZDO. TerroritySmellatory (or anything else) may rewrite TintKey on the server; every client
        // repaints within a second (ClothTint). Written on a STANDARD it recolours the whole outpost: every cloth piece
        // within OutpostRadius of it follows (OutpostColours, B16.1). Those keys, the five below them, and the prefab names
        // are the whole contract between the two mods (no assembly reference either way).
        public const string TintKey = "OP_tint";              // string, RRGGBB
        public const string DesignKey = "OP_design";          // string, a painter's design (B19); wins over TintKey on the same piece
        public const string GuildIdKey = "OP_guild";          // int, Guilds' Guild.General.id of the builder's guild
        public const string GuildNameKey = "OP_guildName";    // string

        // The capture rule's keys (TerroritySmellatory 0.7.0). Written ONLY by that mod's server, on the standard of an outpost
        // it manages; the kit reads them and never writes one (the server's word: a client cannot make itself a holder). The
        // ZDO keeps one table per type, so a writer must pass a value of the declared type: a long for the holder's id (an int
        // constant would land in the int table and read here as absent).
        public const string OutpostKey = "OP_outpost";            // int, the territory id this standard is the capture point of; 0 or absent = not an outpost's
        public const string HolderPlayerKey = "OP_holderPlayer";  // long, the holding player's id when the holder is a guildless player; else 0
        public const string HolderNameKey = "OP_holderName";      // string, the holder's name (a guild's, or the player's)
        public const string ShieldKey = "OP_shield";              // int, 1 while the standard takes no damage
        public const string ShieldWhyKey = "OP_shieldWhy";        // int, why: 1 = taken recently, 2 = its holders are away

        public static readonly PieceDef[] Defs =
        {
            new PieceDef { Prefab = "OP_Standard", Key = "standard", DisplayName = "Outpost Standard", Donor = "stake_wall", IsStandard = true, Tinted = true,
                DefaultCost = "RoundLog:20,Iron:10,LeatherScraps:10,TrophyDraugrElite:1", Usage = Piece.UsageTagFlags.Defense | Piece.UsageTagFlags.Decor,
                Wire = WireStandard, Place = p => { p.m_clipGround = true; p.m_noInWater = true; } },
            new PieceDef { Prefab = "OP_PalisadeWall", Key = "wall", DisplayName = "Palisade Wall", Donor = "stake_wall", HealthMultiplier = 1.25f,
                DefaultCost = "Wood:6,RoundLog:2,LeatherScraps:1", Usage = Piece.UsageTagFlags.Wall | Piece.UsageTagFlags.Defense,
                Place = p => p.m_clipGround = true },
            new PieceDef { Prefab = "OP_PalisadeGate", Key = "gate", DisplayName = "Palisade Gate", Donor = "wood_gate", HealthMultiplier = 3.125f,
                DefaultCost = "Wood:16,RoundLog:6,IronNails:8,LeatherScraps:2", Usage = Piece.UsageTagFlags.Doors | Piece.UsageTagFlags.Defense,
                Wire = WireGate, Place = p => p.m_clipGround = true },
            new PieceDef { Prefab = "OP_WatchPlatform", Key = "platform", DisplayName = "Watch Platform", Donor = "wood_floor", HealthMultiplier = 2.5f,
                DefaultCost = "Wood:12,RoundLog:8,LeatherScraps:4,Resin:2", Usage = Piece.UsageTagFlags.Building | Piece.UsageTagFlags.Defense,
                Wire = WirePlatform, Place = p => p.m_clipGround = true },
            new PieceDef { Prefab = "OP_SpikeBarricade", Key = "barricade", DisplayName = "Spike Barricade", Donor = "stake_wall", HealthMultiplier = 0.625f,
                DefaultCost = "Wood:6,RoundLog:3,LeatherScraps:2", Usage = Piece.UsageTagFlags.Defense,
                Place = p => p.m_clipGround = true },
            new PieceDef { Prefab = "OP_WarTent", Key = "wartent", DisplayName = "War Tent", Donor = "wood_roof", HealthMultiplier = 1.875f, Tinted = true, Roof = true,
                DefaultCost = "Wood:10,RoundLog:4,DeerHide:10,Resin:4", Usage = Piece.UsageTagFlags.Building | Piece.UsageTagFlags.Roof,
                FallbackCategory = Piece.PieceCategory.BuildingWorkbench, Place = p => { p.m_clipGround = true; p.m_noInWater = true; } },
            new PieceDef { Prefab = "OP_CommandTent", Key = "commandtent", DisplayName = "Command Tent", Donor = "wood_roof", HealthMultiplier = 3.125f, Tinted = true, Roof = true,
                DefaultCost = "Wood:16,RoundLog:8,DeerHide:20,IronNails:10", Usage = Piece.UsageTagFlags.Building | Piece.UsageTagFlags.Roof,
                FallbackCategory = Piece.PieceCategory.BuildingWorkbench, Place = p => { p.m_clipGround = true; p.m_noInWater = true; } },
            new PieceDef { Prefab = "OP_Bedroll", Key = "bedroll", DisplayName = "Bedroll", Donor = "bed", Tinted = true, KeepComfort = true,
                DefaultCost = "DeerHide:4,LeatherScraps:4,Wood:2", Usage = Piece.UsageTagFlags.Furniture, FallbackCategory = Piece.PieceCategory.Furniture,
                KeepChildren = new[] { "spawnpoint", "PlayerBase" }, Wire = WireBedroll },
            new PieceDef { Prefab = "OP_SupplyCache", Key = "cache", DisplayName = "Supply Cache", Donor = "piece_chest", Tinted = true,
                DefaultCost = "Wood:12,RoundLog:4,IronNails:8,DeerHide:2", Usage = Piece.UsageTagFlags.Furniture | Piece.UsageTagFlags.Storage,
                FallbackCategory = Piece.PieceCategory.Furniture, Wire = WireCache },
            new PieceDef { Prefab = "OP_WeaponRack", Key = "rack", DisplayName = "Weapon Rack", Donor = "sign_notext", HealthMultiplier = 2.5f,
                DefaultCost = "Wood:8,RoundLog:2,LeatherScraps:2,IronNails:4", Usage = Piece.UsageTagFlags.Decor | Piece.UsageTagFlags.Storage, FallbackCategory = Piece.PieceCategory.Furniture,
                Wire = WireRack, Place = p => p.m_noInWater = true },
            new PieceDef { Prefab = "OP_SignalBrazier", Key = "brazier", DisplayName = "Signal Brazier", Donor = "piece_brazierfloor01", HealthMultiplier = 2.5f, KeepComfort = true,
                DefaultCost = "RoundLog:3,IronNails:10,Resin:4,Wood:2", Usage = Piece.UsageTagFlags.Lighting, FallbackCategory = Piece.PieceCategory.Furniture,
                KeepChildren = new[] { "_enabled", "_enabled_high", "_enabled_low", "PlayerBase" }, Wire = WireBrazier },
            new PieceDef { Prefab = "OP_PennantLine", Key = "pennants", DisplayName = "Pennant Line", Donor = "piece_banner01", Tinted = true,
                DefaultCost = "LeatherScraps:4,Resin:1", Usage = Piece.UsageTagFlags.Decor, FallbackCategory = Piece.PieceCategory.Furniture },
            // 0.3.0. Vanilla piece_cookingstation (tools/probe/gmw-probe.txt: health 20, Wood:2) made to burn its own wood like vanilla's
            // piece_oven (requireFire false, useFuel, Wood, 10, 2000 s: the same probe), with a small fire of its own (WireCampSpit), so it
            // cooks under a tent's roof. (The armor rack planned for 0.3.0 is out of this version: the owner's answer of 2026-12-13, q03 "drop".)
            new PieceDef { Prefab = "OP_CampSpit", Key = "campspit", DisplayName = "Camp Spit", Donor = "piece_cookingstation", KeepVanillaLook = true,
                DefaultCost = "Stone:6,Wood:4,IronNails:2", Usage = Piece.UsageTagFlags.Crafting, FallbackCategory = Piece.PieceCategory.Crafting,
                Wire = WireCampSpit },
        };

        public const string WorkbenchPrefab = "piece_workbench";
        public const string LadderDonor = "wood_stepladder";     // lends AutoJumpLedge's vanilla settings

        private static GameObject _holder;
        private static AssetBundle _bundle;
        private static bool _bundleFailed;
        private static ZNetScene _saidFor;
        private static readonly Dictionary<string, string> CostSaid = new Dictionary<string, string>();

        public static bool IsAlive(UnityEngine.Object o) => !ReferenceEquals(o, null) && o != null;

        /// <summary>No graphics device: a dedicated server. Nothing visual is attempted there.</summary>
        public static bool Headless => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        public static AssetBundle Bundle => _bundle;

        // Inactive BEFORE anything is parented to it (trap 2).
        /// <summary>The inactive shelf every clone is made on (the two gates of two-sides mode too).</summary>
        internal static Transform Shelf => Holder.transform;

        private static GameObject Holder
        {
            get
            {
                if (IsAlive(_holder)) return _holder;
                _holder = new GameObject(HolderName);
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
                return _holder;
            }
        }

        // ---- the bundle: a file beside the DLL (B3) ----
        private static bool LoadBundle()
        {
            if (IsAlive(_bundle)) return true;
            if (_bundleFailed) return false;
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(Plugin.Instance.Info.Location), BundleFile);
                if (!File.Exists(path))
                {
                    _bundleFailed = true;
                    Plugin.Log.LogError($"GuildyMcWarface: the art bundle '{BundleFile}' is not beside the DLL ({path}). None of the {Defs.Length} pieces can be registered. Reinstall the mod: the bundle ships in the same folder.");
                    return false;
                }
                var watch = System.Diagnostics.Stopwatch.StartNew();
                _bundle = AssetBundle.LoadFromFile(path);
                if (!IsAlive(_bundle))
                {
                    _bundleFailed = true;
                    Plugin.Log.LogError($"GuildyMcWarface: the art bundle '{path}' did not load. None of the {Defs.Length} pieces can be registered.");
                    return false;
                }
                Plugin.Log.LogInfo($"GuildyMcWarface: art bundle opened in {watch.ElapsedMilliseconds} ms ({new FileInfo(path).Length / 1048576f:0.0} MB, {_bundle.GetAllAssetNames().Length} assets).");
                return true;
            }
            catch (Exception ex)
            {
                _bundleFailed = true;
                Plugin.Log.LogError($"GuildyMcWarface: opening the art bundle failed. None of the {Defs.Length} pieces can be registered. Reason: {ex}");
                return false;
            }
        }

        // ---- registration ----
        private static bool ObjectDbReady() => ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab("Wood") != null;

        // Re-entrant: ObjectDB.Awake and ZNetScene.Awake have no fixed order, so every hook calls this.
        public static void TryRegister()
        {
            try
            {
                if (ZNetScene.instance == null || !ObjectDbReady()) return;
                if (!LoadBundle()) return;

                int ok = 0;
                foreach (PieceDef def in Defs)
                {
                    try
                    {
                        if (!EnsureClone(def)) continue;
                        if (RegisterInZNetScene(def)) ok++;
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogError($"GuildyMcWarface: building {def.Prefab} failed (the other pieces carry on, this one will be missing). Reason: {ex}");
                    }
                }
                ApplySettings();
                AddToHammer();

                if (_saidFor != ZNetScene.instance)
                {
                    _saidFor = ZNetScene.instance;
                    string line = $"GuildyMcWarface: {ok} of {Defs.Length} pieces registered in ZNetScene.";
                    if (ok == Defs.Length) Plugin.Log.LogInfo(line); else Plugin.Log.LogError(line);
                    SelfTest.OnRegistered();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"GuildyMcWarface: registering the kit failed (the pieces will be missing). Reason: {ex}");
            }
        }

        private static bool EnsureClone(PieceDef def)
        {
            if (IsAlive(def.Clone)) return true;
            if (def.Prefab.IndexOf('(') >= 0 || def.Prefab.IndexOf(' ') >= 0)
            {
                Plugin.Log.LogError($"GuildyMcWarface: prefab name '{def.Prefab}' contains '(' or a space - refusing to register.");
                return false;
            }
            GameObject donor = ZNetScene.instance.GetPrefab(def.Donor);
            if (!IsAlive(donor))
            {
                Plugin.Log.LogError($"GuildyMcWarface: vanilla piece '{def.Donor}' not found - cannot build {def.Prefab}.");
                return false;
            }
            GameObject art = def.KeepVanillaLook ? null : _bundle.LoadAsset<GameObject>(def.Prefab);
            if (!def.KeepVanillaLook && !IsAlive(art))
            {
                Plugin.Log.LogError($"GuildyMcWarface: '{def.Prefab}' is not in the art bundle - cannot build it. The bundle and the DLL are from different builds.");
                return false;
            }

            // Straight into the inactive holder, so nothing wakes (trap 2). Renamed at once: the hash is the name's.
            GameObject clone = UnityEngine.Object.Instantiate(donor, Holder.transform, false);
            clone.name = def.Prefab;
            clone.transform.localPosition = Vector3.zero;       // vanilla prefab roots are not at the origin (stake_wall y 50, wood_gate y 501)
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;
            def.Hash = def.Prefab.GetStableHashCode();

            Piece piece = clone.GetComponent<Piece>();
            WearNTear wear = clone.GetComponent<WearNTear>();
            if (!IsAlive(piece) || !IsAlive(wear) || !IsAlive(clone.GetComponent<ZNetView>()))
            {
                Plugin.Log.LogError($"GuildyMcWarface: vanilla '{def.Donor}' has no Piece, WearNTear or ZNetView any more - cannot build {def.Prefab}.");
                UnityEngine.Object.DestroyImmediate(clone);
                return false;
            }
            def.DonorHealth = wear.m_health;
            def.DonorCost = DescribeCost(piece.m_resources);

            GameObject artGo = def.KeepVanillaLook ? null : HangArt(def, clone, art, wear);
            if (!def.KeepVanillaLook && artGo == null) return false;
            wear.m_noRoofWear = false;                   // true means "wears in the rain without a roof": a war camp stands outdoors

            piece.m_name = $"$gmw_{def.Key}_name";
            piece.m_description = $"$gmw_{def.Key}_desc";
            piece.m_enabled = true;
            piece.m_dlc = "";
            piece.m_category = def.FallbackCategory;
            piece.m_usage = def.Usage;
            piece.m_isUpgrade = false;
            piece.m_canRotate = true;
            piece.m_resources = new Piece.Requirement[0];       // filled by ApplySettings, never left empty
            if (!def.KeepComfort) { piece.m_comfort = 0; piece.m_comfortGroup = Piece.ComfortGroup.None; piece.m_comfortObject = null; }
            GameObject bench = ZNetScene.instance.GetPrefab(WorkbenchPrefab);
            piece.m_craftingStation = IsAlive(bench) ? bench.GetComponent<CraftingStation>() : piece.m_craftingStation;   // B5: built at a workbench
            Sprite icon = _bundle.LoadAsset<Sprite>("icon_" + def.Prefab);
            if (IsAlive(icon)) piece.m_icon = icon;
            else if (def.KeepVanillaLook) Plugin.Log.LogInfo($"GuildyMcWarface: {def.Prefab} keeps vanilla {def.Donor}'s look and icon.");
            else Plugin.Log.LogWarning($"GuildyMcWarface: no icon for {def.Prefab} in the bundle - it wears {def.Donor}'s.");
            def.Place?.Invoke(piece);

            def.Clone = clone;
            def.Wire?.Invoke(def, clone, artGo != null ? artGo.transform : null);
            if (def.Tinted)
            {
                clone.AddComponent<ClothTint>();
                OutpostColours.OnPrefab(def, clone);
                ClothPainter.OnPrefab(def, clone);
            }
            return true;
        }

        /// <summary>Empties the donor of its own look and colliders and hangs the bundle's art under it ("OP": model, colliders,
        /// markers). Null when the art is not usable (the clone is then destroyed).</summary>
        private static GameObject HangArt(PieceDef def, GameObject clone, GameObject art, WearNTear wear)
        {
            // Empty the donor: every child but the ones this piece's component needs, and any collider on the root.
            var doomed = new List<GameObject>();
            foreach (Transform child in clone.transform)
                if (Array.IndexOf(def.KeepChildren, child.name) < 0) doomed.Add(child.gameObject);
            foreach (GameObject go in doomed) UnityEngine.Object.DestroyImmediate(go);
            foreach (Collider c in clone.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);

            GameObject artGo = UnityEngine.Object.Instantiate(art, clone.transform, false);
            artGo.name = ArtChild;
            artGo.transform.localPosition = Vector3.zero;
            artGo.transform.localRotation = Quaternion.identity;
            Transform model = artGo.transform.Find("model"), colliders = artGo.transform.Find("colliders"), markers = artGo.transform.Find("markers");
            if (model == null || colliders == null || markers == null)
            {
                Plugin.Log.LogError($"GuildyMcWarface: '{def.Prefab}' in the bundle lacks model, colliders or markers - cannot build it.");
                UnityEngine.Object.DestroyImmediate(clone);
                return null;
            }

            int pieceLayer = LayerMask.NameToLayer("piece");
            foreach (Transform t in artGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = pieceLayer;
            // Vanilla tags a piece's colliders "leaky" unless they are a roof: Cover.IsUnderRoof skips them. Only the two
            // tents are roofs. (Without the tag a bedroll's own box, which the roof check starts inside, would be its roof.)
            if (!def.Roof)
                foreach (Collider c in artGo.GetComponentsInChildren<Collider>(true)) c.gameObject.tag = "leaky";

            // Snap points: positions built into the bundle from the game's own pieces (B8). Inactive, as vanilla's are.
            foreach (Transform marker in markers)
            {
                if (!marker.name.StartsWith("snap:", StringComparison.Ordinal)) continue;
                var snap = new GameObject(marker.name.Substring(5));
                snap.transform.SetParent(clone.transform, false);
                snap.transform.localPosition = marker.localPosition;
                snap.layer = pieceLayer;
                snap.tag = "snappoint";
                snap.SetActive(false);
            }

            // WearNTear: the donor's own numbers and effects stay; only what pointed at the donor's look is re-pointed.
            wear.m_new = model.gameObject;
            wear.m_worn = model.gameObject;
            wear.m_broken = model.gameObject;           // WearNTear copes with all three being one object
            wear.m_wet = null;
            wear.m_snow = null; wear.m_snowWorn = null; wear.m_snowBroken = null;
            wear.m_fragmentRoots = null;
            wear.m_nonSolidRenderers = new List<Renderer>();
            wear.m_comOffset = Vector3.zero;
            wear.m_roofCheckOffset = 0f;
            return artGo;
        }

        // ---- per-piece wiring ----
        private static void WireStandard(PieceDef def, GameObject clone, Transform art)
        {
            // B6 as the owner changed it (2026-12-06): the standard can be broken, and is tough against everything alike,
            // so an axe (chop is "weak" on wooden pieces) or fire arrows are no short cut.
            WearNTear wear = clone.GetComponent<WearNTear>();
            HitData.DamageModifiers d = wear.m_damages;
            d.m_blunt = HitData.DamageModifier.Normal;
            d.m_slash = HitData.DamageModifier.Normal;
            d.m_chop = HitData.DamageModifier.Normal;
            d.m_pierce = HitData.DamageModifier.Resistant;
            d.m_pickaxe = HitData.DamageModifier.Resistant;
            d.m_fire = HitData.DamageModifier.Resistant;
            d.m_frost = HitData.DamageModifier.Resistant;
            wear.m_damages = d;
            wear.m_burnable = false;
            wear.m_supports = false;
        }

        private static void WireGate(PieceDef def, GameObject clone, Transform art)
        {
            Door door = clone.GetComponent<Door>();
            if (IsAlive(door)) door.m_name = $"$gmw_{def.Key}_name";
            // The donor's Animator stays: Door reads its state machine to know whether the gate may be used. The clips
            // move a child this clone no longer has, so the two leaves are swung by GateSwing from the same ZDO state.
            Animator animator = clone.GetComponentInChildren<Animator>(true);
            if (IsAlive(animator)) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            else Plugin.Log.LogError("GuildyMcWarface: vanilla wood_gate has no Animator any more - the palisade gate cannot open.");
            foreach (string leaf in new[] { "LeafL", "LeafR" })
            {
                Transform t = art.Find("model/" + leaf);
                if (t == null) { Plugin.Log.LogError($"GuildyMcWarface: the gate's {leaf} is missing from the bundle."); continue; }
                Rigidbody body = t.gameObject.AddComponent<Rigidbody>();        // as vanilla's door leaf: a moving collider, not a support
                body.isKinematic = true;
                body.useGravity = false;
            }
            clone.AddComponent<GateSwing>();
        }

        private static void WirePlatform(PieceDef def, GameObject clone, Transform art)
        {
            Transform foot = art.Find("markers/jump_foot"), top = art.Find("markers/jump_top");
            if (foot == null || top == null) return;
            // Vanilla's ladder (wood_stepladder) carries AutoJumpLedge triggers on the character_trigger layer; this is one of
            // those at the ladder's foot, facing the deck. LadderLift sets its two speeds from the game's gravity.
            var go = new GameObject("jump_trigger");
            go.transform.SetParent(clone.transform, false);
            go.transform.localPosition = foot.localPosition + Vector3.up * 0.6f;
            Vector3 flat = top.localPosition - foot.localPosition; flat.y = 0f;
            go.transform.localRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            go.layer = LayerMask.NameToLayer("character_trigger");
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.9f, 1.2f, 0.7f);
            AutoJumpLedge ledge = go.AddComponent<AutoJumpLedge>();
            ledge.m_forwardOnly = true;
            LadderLift.Set(ledge, top.localPosition.y - foot.localPosition.y, flat.magnitude);
        }

        private static void WireBedroll(PieceDef def, GameObject clone, Transform art)
        {
            Bed bed = clone.GetComponent<Bed>();
            Transform sleep = art.Find("markers/sleep");
            if (!IsAlive(bed) || sleep == null) { Plugin.Log.LogError("GuildyMcWarface: the bedroll has no Bed or no sleep point - it cannot be slept in."); return; }
            Transform spawn = clone.transform.Find("spawnpoint");
            if (spawn == null) { spawn = new GameObject("spawnpoint").transform; spawn.SetParent(clone.transform, false); }
            spawn.localPosition = sleep.localPosition;
            spawn.localRotation = Quaternion.identity;
            bed.m_spawnPoint = spawn;
        }

        private static void WireCache(PieceDef def, GameObject clone, Transform art)
        {
            Container box = clone.GetComponent<Container>();
            if (!IsAlive(box)) { Plugin.Log.LogError("GuildyMcWarface: vanilla piece_chest has no Container any more - the supply cache cannot hold anything."); return; }
            box.m_name = $"$gmw_{def.Key}_name";
            box.m_open = null;        // the cache has no lid to swing; Container checks both before using them
            box.m_closed = null;
        }

        private static void WireBrazier(PieceDef def, GameObject clone, Transform art)
        {
            Fireplace fire = clone.GetComponent<Fireplace>();
            Transform at = art.Find("markers/fire");
            if (!IsAlive(fire) || at == null) { Plugin.Log.LogError("GuildyMcWarface: the brazier has no Fireplace or no fire point - it cannot burn."); return; }
            fire.m_name = $"$gmw_{def.Key}_name";
            // The donor's coals, flames, light, warmth and smoke, lifted from its bowl into this basket.
            foreach (string name in new[] { "_enabled", "_enabled_high", "_enabled_low" })
            {
                Transform t = clone.transform.Find(name);
                if (t != null) t.localPosition = at.localPosition;
            }
            fire.m_coverCheckOffset = at.localPosition.y + 0.3f;     // rain and roof are judged at the basket, not at the feet
        }

        // 0.3.0 (A): the rack holds weapons and shields. Its slots are the bundle's "slot:<kind>:<n>" markers; a bundle from
        // before 0.3.0 has none, and the rack then uses WeaponRack.FallbackSlots (said in the log).
        private static void WireRack(PieceDef def, GameObject clone, Transform art)
        {
            WeaponRack rack = clone.AddComponent<WeaponRack>();
            rack.BuildSlots(art != null ? art.Find("markers") : null);
        }


        public const string SpitFuelSwitch = "GMW_FuelSwitch";      // a child's name, not a text token

        // 0.3.0 (C): vanilla's cooking station, made to burn its own wood the way vanilla's oven does, so it needs no fire
        // under it and cooks under a tent's roof (a Fireplace there fails its smoke and roof checks, Fireplace.cs:211-249).
        // The donor has no fuel switch (m_addFuelSwitch null, tools/probe/gmw-probe.txt), so one is added below the grill:
        // a Switch with a box on piece_nonsolid, the layer of the donor's own interact box.
        private static void WireCampSpit(PieceDef def, GameObject clone, Transform art)
        {
            CookingStation spit = clone.GetComponent<CookingStation>();
            ObjectDB db = ObjectDB.instance;
            ItemDrop wood = db != null && IsAlive(db.GetItemPrefab("Wood")) ? db.GetItemPrefab("Wood").GetComponent<ItemDrop>() : null;
            if (!IsAlive(spit) || !IsAlive(wood)) { Plugin.Log.LogError("GuildyMcWarface: vanilla piece_cookingstation has no CookingStation, or the game has no Wood - the camp spit cannot cook."); return; }
            spit.m_name = $"$gmw_{def.Key}_name";
            spit.m_requireFire = false;
            spit.m_useFuel = true;
            spit.m_useFueldWhileEmpty = true;           // a fire that warms and counts for resting burns while it has wood, like a campfire (q02)
            spit.m_fuelItem = wood;
            ApplySpitFuel(spit);

            Transform old = clone.transform.Find(SpitFuelSwitch);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(SpitFuelSwitch);
            go.transform.SetParent(clone.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, 0f);       // under the grill, between the two fire slots (slot1 x 0.29, slot2 x -0.32, y 0.63)
            go.layer = LayerMask.NameToLayer("piece_nonsolid");
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.9f, 0.36f, 0.5f);
            Switch sw = go.AddComponent<Switch>();
            sw.m_name = $"$gmw_{def.Key}_name";
            sw.m_holdRepeatInterval = 0.2f;              // as the oven's add_fuel (probe)
            spit.m_addFuelSwitch = sw;
            AddSpitFire(spit, clone);
        }

        public const string SpitFire = "GMW_Fire";                  // a child's name, not a text token

        // The camp spit's own small fire (the owner, 2026-12-13: "fire need flame to cook, maybe some thing very low burning no smoke",
        // then answer q02 "small-fire": it warms and counts as a fire for resting, like a campfire, with no smoke and no harm to the tent).
        // Vanilla fire_pit's "_enabled_high" child cloned under the spit at half size (tools/probe/gmw-probe.txt, PREFAB fire_pit): its
        // flames, glow, light, sound, FireWarmth (an EffectArea of type Heat|Fire: EffectArea.CustomFixedUpdate calls OnNearFire
        // for a Heat area, EffectArea.cs:152-155, and Player's rest and warmth read that, Player.cs:2220-2264, 4411-4414) and FireBurn
        // (a Burning area and an Aoe of fire 10 a second, m_hitCharacters true, m_hitProps FALSE: it burns a player who steps into the
        // flames, as a campfire does, and never a piece, so never the tent; the lead's rule, "like a campfire" unless a hazard in a tent).
        // Taken out: SmokeSpawner and every smoke particle (no smoke) and the path blocker. There is no Fireplace, so no roof or smoke rule
        // puts it out. The CookingStation lights it while it burns wood (m_haveFireObject, CookingStation.cs:360-366); the fuel is the
        // server's, as for any cooking station.
        private static void AddSpitFire(CookingStation spit, GameObject clone)
        {
            Transform old = clone.transform.Find(SpitFire);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            GameObject pit = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("fire_pit") : null;
            Transform src = pit != null ? pit.transform.Find("_enabled_high") : null;
            if (src == null) { Plugin.Log.LogError("GuildyMcWarface: vanilla fire_pit has no _enabled_high any more - the camp spit has no fire to show (it still cooks on its wood)."); return; }
            GameObject fire = UnityEngine.Object.Instantiate(src.gameObject, clone.transform, false);
            fire.name = SpitFire;
            fire.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            fire.transform.localRotation = Quaternion.identity;
            fire.transform.localScale = Vector3.one * 0.35f;                   // a low fire (the owner: "very low burning"): flames and the warmth's 8 m sphere at about a third (2.8 m)
            var gone = new List<GameObject>();
            foreach (Transform t in fire.GetComponentsInChildren<Transform>(true))
            {
                if (t == fire.transform) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("smoke") || n.Contains("pathfinding")) gone.Add(t.gameObject);
            }
            foreach (GameObject g in gone) if (g != null) UnityEngine.Object.DestroyImmediate(g);
            foreach (SmokeSpawner sm in fire.GetComponentsInChildren<SmokeSpawner>(true)) UnityEngine.Object.DestroyImmediate(sm);
            foreach (Aoe aoe in fire.GetComponentsInChildren<Aoe>(true)) aoe.m_hitProps = false;   // as vanilla's already: never a piece
            foreach (Light l in fire.GetComponentsInChildren<Light>(true)) { l.range = 3f; l.intensity = Mathf.Min(l.intensity, 0.8f); }
            LowerFlames(fire);
            fire.SetActive(false);
            spit.m_haveFireObject = fire;
        }

        // A LOW flame (the owner: "very low burning"; the lead: the flame's top below the meat). Scaling the fire's parent did not shrink
        // it (run 20261213-181420, at 0.35): the particle systems draw at their own size. fire_pit's live ones (tools/probe/gmw-probe.txt;
        // libs-Tools RENDERING-AND-VEGETATION-SHADER-FACTS.md section 3) are flare (the glow), sparcs (1) (cinders) and flames (1) with
        // its child (the flame itself); low_flames, flames and smoke are off. Each one is made to ignore its parents' scale
        // (main.scalingMode Local) and is scaled itself: startSize, startSpeed and gravity by FlameScale, its lifetime by FlameLife (a
        // shorter rise), its emitter shape by FlameScale, and the velocity and force modules by FlameScale. Its position under the
        // spit still comes from the scaled parent, so it starts low.
        private const float FlameScale = 0.3f, FlameLife = 0.7f;
        internal static string LowerFlames(GameObject fire)
        {
            var done = new List<string>();
            foreach (ParticleSystem ps in fire.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Local;
                main.startSizeMultiplier *= FlameScale;
                main.startSpeedMultiplier *= FlameScale;
                main.gravityModifierMultiplier *= FlameScale;
                main.startLifetimeMultiplier *= FlameLife;
                var shape = ps.shape;
                if (shape.enabled) { shape.radius *= FlameScale; shape.scale *= FlameScale; }
                var vel = ps.velocityOverLifetime;
                if (vel.enabled) { vel.xMultiplier *= FlameScale; vel.yMultiplier *= FlameScale; vel.zMultiplier *= FlameScale; }
                var force = ps.forceOverLifetime;
                if (force.enabled) { force.xMultiplier *= FlameScale; force.yMultiplier *= FlameScale; force.zMultiplier *= FlameScale; }
                done.Add(ps.name);
            }
            return string.Join(", ", done.ToArray());
        }

        /// <summary>The server's fuel numbers (synced) onto the camp spit's prefab and every one standing.</summary>
        public static void ApplySpitFuel(CookingStation spit)
        {
            if (!IsAlive(spit)) return;
            spit.m_maxFuel = Configuration.spitMaxWood != null ? Configuration.spitMaxWood.Value : 10;
            spit.m_secPerFuel = Configuration.spitSecondsPerWood != null ? Configuration.spitSecondsPerWood.Value : 2000;
        }

        // ---- ZNetScene and the hammer ----
        private static bool RegisterInZNetScene(PieceDef def)
        {
            ZNetScene zs = ZNetScene.instance;
            if (zs == null || zs.m_namedPrefabs == null) return false;
            if (zs.m_namedPrefabs.TryGetValue(def.Hash, out GameObject existing))
            {
                if (IsAlive(existing) && existing != def.Clone)
                {
                    Plugin.Log.LogError($"GuildyMcWarface: prefab hash collision on '{def.Prefab}' - another mod or vanilla object owns it. Refusing to overwrite.");
                    return false;
                }
                if (existing == def.Clone) return true;
            }
            zs.m_namedPrefabs[def.Hash] = def.Clone;
            if (!zs.m_prefabs.Contains(def.Clone)) zs.m_prefabs.Add(def.Clone);
            return true;
        }

        public static PieceTable HammerTable()
        {
            GameObject hammer = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Hammer") : null;
            return IsAlive(hammer) ? hammer.GetComponent<ItemDrop>()?.m_itemData?.m_shared?.m_buildPieces : null;
        }

        private static void AddToHammer()
        {
            PieceTable table = HammerTable();
            if (table == null) return;
            foreach (PieceDef def in Defs)
                if (IsAlive(def.Clone) && !table.m_pieces.Contains(def.Clone)) table.m_pieces.Add(def.Clone);
            HammerTab.Apply();
        }

        // ---- the server's numbers (B12, B13): applied at registration and every time a synced value changes ----
        public static void ApplySettings()
        {
            try
            {
                if (!ObjectDbReady()) return;
                foreach (PieceDef def in Defs)
                {
                    if (!IsAlive(def.Clone)) continue;
                    Piece piece = def.Clone.GetComponent<Piece>();
                    WearNTear wear = def.Clone.GetComponent<WearNTear>();

                    float health = def.IsStandard
                        ? (Configuration.standardHealth != null ? Configuration.standardHealth.Value : Configuration.DefaultStandardHealth)
                        : def.DonorHealth * (Configuration.HealthMultiplier.TryGetValue(def.Prefab, out var m) ? m.Value : def.HealthMultiplier);
                    health = Mathf.Max(1f, health);
                    wear.m_health = health;

                    if (def.Prefab == "OP_CampSpit")
                        foreach (CookingStation spit in Resources.FindObjectsOfTypeAll<CookingStation>())
                            if (spit.gameObject == def.Clone || Utils.GetPrefabName(spit.gameObject) == def.Prefab) ApplySpitFuel(spit);

                    string text = Configuration.Cost.TryGetValue(def.Prefab, out var c) ? c.Value : def.DefaultCost;
                    var problems = new List<string>();
                    Piece.Requirement[] reqs = BuildCost(text, problems);
                    bool fellBack = reqs.Length == 0;
                    if (fellBack) reqs = BuildCost(def.DefaultCost, null);
                    piece.m_resources = reqs;
                    if (def.IsStandard) piece.m_enabled = Configuration.playersMayBuildStandard == null || Configuration.playersMayBuildStandard.Value;

                    // Pieces already standing carry their own copies, taken when they were instantiated.
                    int standing = 0;
                    foreach (Piece p in Piece.s_allPieces)
                    {
                        if (!IsAlive(p) || p == piece || Utils.GetPrefabName(p.gameObject) != def.Prefab) continue;
                        p.m_resources = reqs;
                        WearNTear w = p.GetComponent<WearNTear>();
                        if (IsAlive(w)) w.m_health = health;
                        standing++;
                    }

                    string said = $"{health:0.#}|{DescribeCost(reqs)}|{piece.m_enabled}|{string.Join(";", problems.ToArray())}";
                    if (CostSaid.TryGetValue(def.Prefab, out string before) && before == said) continue;
                    CostSaid[def.Prefab] = said;
                    foreach (string problem in problems) Plugin.Log.LogWarning($"GuildyMcWarface: {def.DisplayName} cost: {problem}.");
                    if (fellBack) Plugin.Log.LogWarning($"GuildyMcWarface: {def.DisplayName} cost '{text}' has no usable entry - charging the default instead ({DescribeCost(reqs)}).");
                    Plugin.Log.LogInfo($"GuildyMcWarface: {def.Prefab}: health {health:0.#} (vanilla {def.Donor} {def.DonorHealth:0.#}), cost {DescribeCost(reqs)} (vanilla {def.Donor}: {def.DonorCost})"
                                       + (def.IsStandard ? $", players may build it: {piece.m_enabled}" : "") + (standing > 0 ? $"; {standing} standing updated." : "."));
                }
                LadderLift.Refresh();
                HammerTab.Apply();
                ClothTint.RefreshAll();
                if (Player.m_localPlayer != null) Player.m_localPlayer.UpdateKnownRecipesList();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"GuildyMcWarface: applying the server's settings failed (the pieces keep what they had). Reason: {ex}");
            }
        }

        // ---- cost text, as AwayFromHome's KeeperStoneCost reads it ----
        public const int MaxCostEntries = 4;         // the build panel draws four materials; a fifth would be charged unseen
        private const int MaxCostAmount = 999;

        public static List<KeyValuePair<string, int>> ParseCost(string text, List<string> problems)
        {
            var parts = new List<KeyValuePair<string, int>>();
            if (string.IsNullOrWhiteSpace(text)) return parts;
            foreach (string raw in text.Split(','))
            {
                string entry = raw.Trim();
                if (entry.Length == 0) continue;
                int colon = entry.LastIndexOf(':');
                string name = colon > 0 ? entry.Substring(0, colon).Trim() : "";
                string count = colon > 0 ? entry.Substring(colon + 1).Trim() : "";
                if (name.Length == 0 || !int.TryParse(count, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int amount))
                { problems?.Add($"'{entry}' is not written Name:amount"); continue; }
                if (amount < 1) { problems?.Add($"'{entry}' has an amount below 1"); continue; }
                if (parts.Any(p => string.Equals(p.Key, name, StringComparison.Ordinal))) { problems?.Add($"'{name}' is listed twice (the first one counts)"); continue; }
                if (parts.Count >= MaxCostEntries) { problems?.Add($"'{entry}' is past the {MaxCostEntries} items the build panel can show"); continue; }
                if (amount > MaxCostAmount) { problems?.Add($"'{entry}' is over {MaxCostAmount} (charged as {MaxCostAmount})"); amount = MaxCostAmount; }
                parts.Add(new KeyValuePair<string, int>(name, amount));
            }
            return parts;
        }

        private static Piece.Requirement[] BuildCost(string text, List<string> problems)
        {
            var reqs = new List<Piece.Requirement>();
            foreach (KeyValuePair<string, int> part in ParseCost(text, problems))
            {
                GameObject prefab = ObjectDB.instance.GetItemPrefab(part.Key);
                ItemDrop drop = IsAlive(prefab) ? prefab.GetComponent<ItemDrop>() : null;
                if (!IsAlive(drop)) { problems?.Add($"'{part.Key}' is not an item this game knows (prefab names are case-sensitive)"); continue; }
                reqs.Add(new Piece.Requirement { m_resItem = drop, m_amount = part.Value, m_recover = true });
            }
            return reqs.ToArray();
        }

        public static string DescribeCost(Piece.Requirement[] reqs) =>
            reqs == null || reqs.Length == 0 ? "nothing" : string.Join(", ", reqs.Where(r => r != null && r.m_resItem != null).Select(r => $"{r.m_amount} {r.m_resItem.gameObject.name}").ToArray());
    }

    /// <summary>The watch platform's ladder: one vanilla AutoJumpLedge whose speeds are worked out from the game's gravity.</summary>
    public static class LadderLift
    {
        private static float _rise, _run;
        private static string _said;

        public static void Set(AutoJumpLedge ledge, float rise, float run)
        {
            _rise = rise; _run = run;
            Apply(ledge);
        }

        private static void Apply(AutoJumpLedge ledge)
        {
            float boost = Configuration.ladderBoost != null ? Configuration.ladderBoost.Value : 1f;
            float g = Mathf.Max(1f, Mathf.Abs(Physics.gravity.y));
            const float clear = 0.45f;                                   // how far above the deck the jump tops out
            float up = Mathf.Sqrt(2f * g * (_rise + clear));
            float airtime = up / g + Mathf.Sqrt(2f * clear / g);          // up to the top, then down onto the deck
            ledge.m_upVel = up * boost;
            ledge.m_forwardVel = _run / airtime * boost;
            ledge.enabled = boost > 0f;
        }

        public static void Refresh()
        {
            foreach (PieceDef def in Kit.Defs)
            {
                if (def.Prefab != "OP_WatchPlatform" || !Kit.IsAlive(def.Clone)) continue;
                AutoJumpLedge ledge = def.Clone.GetComponentInChildren<AutoJumpLedge>(true);
                if (!Kit.IsAlive(ledge) || _rise <= 0f) continue;
                Apply(ledge);
                string said = $"{ledge.m_upVel:0.##}|{ledge.m_forwardVel:0.##}|{ledge.enabled}";
                if (said == _said) continue;
                _said = said;
                Plugin.Log.LogInfo($"GuildyMcWarface: watch platform ladder: gravity {Mathf.Abs(Physics.gravity.y):0.##}, rise {_rise:0.##} m, run {_run:0.##} m -> up {ledge.m_upVel:0.##} m/s, forward {ledge.m_forwardVel:0.##} m/s (not yet tried by a player).");
            }
        }
    }

    // ObjectDB.Awake fires first for the main-menu DB (no items), so nothing latches on it; CopyOtherDB is the joining
    // client's path and re-runs the registers.
    [HarmonyPatch]
    public static class KitRegistrationPatch
    {
        [HarmonyPatch(typeof(ObjectDB), "Awake")]
        [HarmonyPostfix]
        public static void ObjectDB_Awake_Postfix() => Kit.TryRegister();

        [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
        [HarmonyPostfix]
        public static void ObjectDB_CopyOtherDB_Postfix() => Kit.TryRegister();

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        public static void ZNetScene_Awake_Postfix() => Kit.TryRegister();
    }
}
