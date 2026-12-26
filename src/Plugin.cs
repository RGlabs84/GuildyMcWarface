using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace GuildyMcWarface
{
    // GuildyMcWarface: the war-camp kit of DESIGN.md part B (the folder was named Outposts until 2026-12-06). Pure BepInEx, no Jotunn.
    // Twelve pieces whose prefab names start OP_; TerroritySmellatory finds the standard by that name and the two mods share
    // nothing else but the keys written on the standard's ZDO (Kit.TintKey and the capture rule's family, see Kit.cs): no
    // assembly reference either way (B4). The capture rule is TerroritySmellatory 0.7.0's and optional.
    //
    // Guilds (Smoothbrain) gives the cloth its colour. It is a dependency of the PACKAGE (the owner, 2026-12-06), and a
    // soft one here: it is reached by reflection, and without it every cloth is the server's default colour.
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(GuildColours.GuildsGuid, BepInDependency.DependencyFlags.SoftDependency)]
    // 0.4.0, the war quests (src/War): both optional, read by name on the server only
    [BepInDependency(War.TerritoryHooks.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(War.QuestyApi.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGUID = "wubarrk.guildymcwarface";
        public const string PluginName = "GuildyMcWarface";
        public const string PluginVersion = "0.4.0";

        private readonly Harmony _harmony = new Harmony(PluginGUID);

        private static readonly Type[] PatchTypes =
        {
            typeof(KitRegistrationPatch),
            typeof(ClothTintPatches),
            typeof(GmwLocalizationPatches),
            typeof(HammerTabPatches),
            typeof(OutpostColoursPatches),
            typeof(PainterPatches),
            typeof(RackNetPatches),
            typeof(Sides.SideGatesPatches),
            typeof(Sides.SidesServerPatches),
            typeof(Sides.SidesCommands),
            typeof(Sides.SidePlateScope),
            typeof(Sides.SidePlate),
            typeof(Sides.SideHome),
        };

        public static Plugin Instance;
        public static ManualLogSource Log;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            Configuration.Init(Config);
            Configuration.Changed += Kit.ApplySettings;      // the server's values arriving at login, or an admin's live edit
            GmwLocalization.Setup();         // the words first: the SetupLanguage postfix needs them the first time it runs
            ApplyPatches();
            ClothPainter.Init();
            int windows = Sides.SidesClient.PatchWindows(_harmony);
            if (windows > 0) Log.LogInfo($"GuildyMcWarface: {windows} of 5 places in Guilds' windows follow two-sides mode.");

            Log.LogInfo($"{PluginName} v{PluginVersion} loaded successfully. {Kit.Defs.Length} war-camp pieces; every setting is the server's.");
        }

        private void Update()
        {
            RackNet.Tick();       // a weapon-rack put that got no answer is settled here
            // 0.4.0, both off unless the server switches them on (DESIGN.md part C)
            Sides.SidesServer.Tick();
            if (!Kit.Headless) { Sides.SidesClient.Tick(); Sides.SidesClient.HidePortals(); }
            War.WarServer.Tick();
        }

        private void ApplyPatches()
        {
            foreach (Type patchType in PatchTypes)
            {
                try
                {
                    _harmony.PatchAll(patchType);
                    Log.LogInfo($"GuildyMcWarface: patched {patchType.Name} successfully.");
                }
                catch (Exception ex)
                {
                    Log.LogError($"GuildyMcWarface: failed to patch {patchType.Name} - related feature(s) will be disabled. Reason: {ex}");
                }
            }
        }
    }
}
