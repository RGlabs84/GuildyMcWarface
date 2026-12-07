using System;
using System.Reflection;
using HarmonyLib;

namespace GuildyMcWarface
{
    // The kit's own place in the hammer (DESIGN.md B17; the owner, 2026-12-06: "Their own tab").
    //
    // In 1.0.32 the hammer's menu (BuildUi) no longer shows the old category tabs. Its "Categories" list is the USAGE
    // TAGS: ByUsagePieceList reads every value of Piece.UsageTagFlags with its DisplayName once, in its constructor, and
    // lists a tag when any available piece carries it. (Seen in the first client autotest, 2026-12-06: a tab added to
    // Hud.m_pieceCategoryTabs was never drawn.) So the kit's "tab" is one more entry in that list: a tag bit vanilla does
    // not use, given to the kit's pieces, and appended to the list's two arrays when the game builds the list.
    //
    // The pieces keep their vanilla tags as well (Walls, Defense, Roofing, ...) and their vanilla categories, so they are
    // also where a player would look for them. With OwnHammerTab off, or if the list could not be extended, they carry no
    // extra bit and nothing else changes. Vanilla ignores a bit it does not know (Piece's tag statistics walk the real
    // enum's values only).
    public static class HammerTab
    {
        public const string Label = "$gmw_tab";

        /// <summary>A usage bit far above vanilla's twenty (the highest is Seasonal, 0x80000).</summary>
        public const Piece.UsageTagFlags Tag = (Piece.UsageTagFlags)(1 << 28);

        /// <summary>The menu's tag list holds the kit's entry on this game. Never true on a dedicated server: it has no menu.</summary>
        public static bool Ready { get; private set; }

        public static bool Wanted => Configuration.ownHammerTab == null || Configuration.ownHammerTab.Value;

        /// <summary>Gives the kit's pieces the tag, or takes it off, as the server's OwnHammerTab says.</summary>
        public static void Apply()
        {
            try
            {
                bool own = Wanted;
                foreach (PieceDef def in Kit.Defs)
                {
                    if (!Kit.IsAlive(def.Clone)) continue;
                    Piece piece = def.Clone.GetComponent<Piece>();
                    if (piece == null) continue;
                    piece.m_usage = own ? def.Usage | Tag : def.Usage;
                    piece.m_category = def.FallbackCategory;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"GuildyMcWarface: arranging the pieces in the hammer failed (non-fatal): {ex.Message}");
            }
        }

        /// <summary>The game has just built the menu's by-usage list: append the kit's tag and its label.</summary>
        public static void OnList(ByUsagePieceList list)
        {
            try
            {
                FieldInfo tagsField = AccessTools.Field(typeof(ByUsagePieceList), "m_usageTags");
                FieldInfo namesField = AccessTools.Field(typeof(ByUsagePieceList), "m_usageTagDisplayNames");
                var tags = tagsField?.GetValue(list) as Piece.UsageTagFlags[];
                var names = namesField?.GetValue(list) as string[];
                if (tags == null || names == null || tags.Length != names.Length)
                    throw new InvalidOperationException("the menu's tag list is not the one this mod knows (ByUsagePieceList.m_usageTags / m_usageTagDisplayNames)");
                if (Array.IndexOf(tags, Tag) >= 0) { Ready = true; return; }

                var newTags = new Piece.UsageTagFlags[tags.Length + 1];
                var newNames = new string[names.Length + 1];
                Array.Copy(tags, newTags, tags.Length);
                Array.Copy(names, newNames, names.Length);
                newTags[tags.Length] = Tag;
                newNames[names.Length] = Label;
                tagsField.SetValue(list, newTags);          // both are readonly: reflection, not assignment
                namesField.SetValue(list, newNames);
                Ready = true;
                Plugin.Log.LogInfo($"GuildyMcWarface: the hammer's Categories list has {tags.Length} tags; added the War Camp entry as number {tags.Length + 1}.");
            }
            catch (Exception ex)
            {
                Ready = false;
                Plugin.Log.LogWarning($"GuildyMcWarface: could not add the War Camp entry to the hammer's list (the pieces are still under their usual tags): {ex.Message}");
            }
        }
    }

    [HarmonyPatch]
    public static class HammerTabPatches
    {
        [HarmonyPatch(typeof(ByUsagePieceList), MethodType.Constructor, new[] { typeof(string) })]
        [HarmonyPostfix]
        public static void ByUsagePieceList_Ctor_Postfix(ByUsagePieceList __instance) => HammerTab.OnList(__instance);
    }
}
