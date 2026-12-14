// GuildyMcWarface 0.3.0, D13 by SENTINEL (the lead's ruling, 2026-12-13): copied from AwayFromHome's tools\afh-autotest\src\TipChecks.cs
// (1.0.19, its U14/U14b, run 20261213-174101; ALICE did the same as U07, run 20261213-171613), with the painter's names.
//
// D13, a closed window's tip is not drawn by the next window: GUI.tooltip is IMGUI's one global string, so a tip left in it by a
// window that closed could be drawn by the next one. Here the driver puts the leftover there itself: a Priority.First prefix on
// PainterPanel.OnGUI writes the sentinel into GUI.tooltip in the same pass, just before the painter window draws, while nothing is
// hovered. With the fix (PainterWindow.BeginWindowTip empties GUI.tooltip first in the window) it is never drawn.
// D13b shows D13 can fail: a second prefix skips BeginWindowTip (the pre-fix path), and then the sentinel IS drawn.
// No pointer and no window focus are involved.
using GuildyMcWarface;
using HarmonyLib;
using UnityEngine;

namespace GMWAutoTest
{
    public partial class AutoTest
    {
        internal const string TipSentinel = "GMW-TIP-SENTINEL-4c1e";
        static string sTipSentinel;         // non-null: put this into GUI.tooltip before the painter window draws
        static bool sSkipBeginWindowTip;    // true: the pre-fix path (BeginWindowTip does nothing)
        static bool sTipSeams;

        static void TipSentinelPrefix()
        {
            if (sTipSentinel != null) GUI.tooltip = sTipSentinel;
        }
        static bool BeginWindowTipPrefix() => !sSkipBeginWindowTip;

        static void InstallTipSeams()
        {
            if (sTipSeams) return;
            sTipSeams = true;
            var h = new Harmony("wubarrk.gmwautotest.tips");
            h.Patch(AccessTools.Method(typeof(PainterPanel), "OnGUI"),
                prefix: new HarmonyMethod(typeof(AutoTest), nameof(TipSentinelPrefix)) { priority = Priority.First });
            h.Patch(AccessTools.Method(typeof(PainterWindow), "BeginWindowTip"),
                prefix: new HarmonyMethod(typeof(AutoTest), nameof(BeginWindowTipPrefix)) { priority = Priority.First });
        }
    }
}
