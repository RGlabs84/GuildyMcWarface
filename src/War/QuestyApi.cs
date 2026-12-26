using System;
using System.Reflection;
using BepInEx.Bootstrap;

namespace GuildyMcWarface.War
{
    // QUESTYMCTREASUREFACE'S PUBLIC DOOR, QuestingQuestAPI (guid wubarrk.questymctreasureface, assembly QuestMod, 0.1.1), reached by reflection and
    // never compiled against (QuestieMcTreasure\docs\QUESTINGQUEST-API.md sections 7, 8 and 13; the members are the frozen contract,
    // docs\QUESTINGQUEST-API.contract.txt). Modelled on TerroritySmellatory's Integration\QuestBridge.cs, which reaches the same class the same way.
    //
    // Used here, all on the SERVER: Has, RegisterQuests, QuestsChanged and ReportProgress (contract lines
    // "method Boolean RegisterQuests(System.String, System.String, System.Func`1[System.String])", "method Boolean ReportProgress(System.String,
    // Int64, System.String, System.String, Int32)", "method Void QuestsChanged(System.String)").
    internal sealed class QuestyApi
    {
        internal const string Guid = "wubarrk.questymctreasureface";
        internal const string TypeName = "QuestMod.QuestingQuestAPI";

        private MethodInfo _register, _changed, _report, _has;
        internal string Version = "";

        /// <summary>Null, with the reason, when the quest mod is absent or lacks a member this plugin needs.</summary>
        internal static QuestyApi Find(out string why)
        {
            why = null;
            Assembly asm = null;
            var api = new QuestyApi();
            if (Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) && info.Instance != null)
            {
                asm = info.Instance.GetType().Assembly;
                api.Version = info.Metadata.Version.ToString();
            }
            if (asm == null) { why = "QuestyMcTreasureface is not installed"; return null; }
            Type t = asm.GetType(TypeName, false);
            if (t == null) { why = $"QuestyMcTreasureface {api.Version} has no {TypeName}"; return null; }
            api._register = t.GetMethod("RegisterQuests", new[] { typeof(string), typeof(string), typeof(Func<string>) });
            api._changed = t.GetMethod("QuestsChanged", new[] { typeof(string) });
            api._report = t.GetMethod("ReportProgress", new[] { typeof(string), typeof(long), typeof(string), typeof(string), typeof(int) });
            api._has = t.GetMethod("Has", new[] { typeof(string) });
            if (api._register == null || api._changed == null || api._report == null || api._has == null)
            {
                why = $"QuestyMcTreasureface {api.Version} lacks RegisterQuests, QuestsChanged, ReportProgress or Has";
                return null;
            }
            if (!api.Has("quests") || !api.Has("outside-tasks"))
            {
                why = $"QuestyMcTreasureface {api.Version} says it cannot take quests with outside steps (Has(\"quests\"), Has(\"outside-tasks\"))";
                return null;
            }
            return api;
        }

        internal bool Has(string feature) => (bool)_has.Invoke(null, new object[] { feature });

        internal bool Register(string owner, string prefix, Func<string> doc) => (bool)_register.Invoke(null, new object[] { owner, prefix, doc });

        internal void Changed(string owner) => _changed.Invoke(null, new object[] { owner });

        internal bool Report(string owner, long peerUid, string questId, string taskId, int amount) =>
            (bool)_report.Invoke(null, new object[] { owner, peerUid, questId, taskId, amount });
    }
}
