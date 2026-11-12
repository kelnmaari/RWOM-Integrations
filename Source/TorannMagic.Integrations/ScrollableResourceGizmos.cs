using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    // Keep the existing resource renderer, but draw it in the gizmo's GUI group.
    // An ImmediateWindow is drawn later, outside the scroll transform and clip.
    [HarmonyPatch]
    internal static class ScrollableResourceGizmos
    {
        [ThreadStatic] internal static int Drawing;
        private static FieldInfo enabled;

        internal static bool Prepare()
        {
            if (!ModsConfig.IsActive("Blockdude.ScrollableGizmos")) return false;
            enabled = AccessTools.Field(AccessTools.TypeByName("ScrollableGizmos.ScrollableGizmoSettings"), "enabled");
            return enabled?.FieldType == typeof(bool);
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "TorannMagic.Gizmo_EnergyStatus", "TorannMagic.Gizmo_StatusBar" })
            {
                var method = AccessTools.Method(typeof(TMAbilityDef).Assembly.GetType(name), "GizmoOnGUI");
                if (method != null) yield return method;
            }
        }

        private static void Prefix(out bool __state)
        {
            __state = enabled?.GetValue(null) is true;
            if (__state) Drawing++;
        }

        private static void Finalizer(bool __state)
        {
            if (__state) Drawing--;
        }
    }

    [HarmonyPatch(typeof(WindowStack), nameof(WindowStack.ImmediateWindow))]
    internal static class ScrollableResourceWindow
    {
        private static bool Prepare() => ScrollableResourceGizmos.Prepare();

        private static bool Prefix(int ID, Rect rect, Action doWindowFunc, bool doBackground)
        {
            if (ScrollableResourceGizmos.Drawing == 0 || (ID != 984698 && ID != 984798)) return true;
            var font = Text.Font;
            var anchor = Text.Anchor;
            var color = GUI.color;
            GUI.BeginGroup(rect);
            try
            {
                if (doBackground) Widgets.DrawWindowBackground(rect.AtZero());
                doWindowFunc();
            }
            finally
            {
                Text.Font = font;
                Text.Anchor = anchor;
                GUI.color = color;
                GUI.EndGroup();
            }
            return false;
        }
    }
}
