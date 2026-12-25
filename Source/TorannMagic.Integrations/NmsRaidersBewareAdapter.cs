using System;
using System.Linq.Expressions;
using HarmonyLib;
using TorannMagic.AetherFlow;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional zero-dependency bridge for NMS Raiders Beware: Wall-walks &amp; Embrasures
    /// (nms.raidersbeware.defences). Registers AlertMod.Building_ShutteredEmbrasure.IsOpen
    /// as a dynamic embrasure provider and marks cells dirty when UpdateShutter flips IsOpen.
    /// </summary>
    public static class NmsRaidersBewareAdapter
    {
        private static bool installed;
        private static Type shutterType;
        private static Func<object, bool> isOpenGetter;

        public static bool IsBound => isOpenGetter != null;

        public static void Install(Harmony harmony)
        {
            if (installed) return;
            installed = true;

            shutterType = AccessTools.TypeByName("AlertMod.Building_ShutteredEmbrasure");
            if (shutterType == null) return;

            var updateMethod = AccessTools.Method(shutterType, "UpdateShutter");
            var getOpen = AccessTools.PropertyGetter(shutterType, "IsOpen");
            if (getOpen == null) return;

            var param = Expression.Parameter(typeof(object), "b");
            var call = Expression.Call(Expression.Convert(param, shutterType), getOpen);
            isOpenGetter = Expression.Lambda<Func<object, bool>>(call, param).Compile();

            MapComponent_AetherFlow.RegisterExternalEmbrasureOpenProvider(QueryIsOpen);

            if (updateMethod != null && harmony != null)
            {
                harmony.Patch(
                    updateMethod,
                    prefix: new HarmonyMethod(typeof(NmsRaidersBewareAdapter), nameof(Prefix)),
                    postfix: new HarmonyMethod(typeof(NmsRaidersBewareAdapter), nameof(Postfix)));
            }

            Log.Message("[RWoM Integrations] Linked Aether Flow shuttered embrasures with NMS Raiders Beware.");
        }

        private static bool? QueryIsOpen(Building b)
        {
            if (b == null || shutterType == null || isOpenGetter == null) return null;
            return shutterType.IsInstanceOfType(b) ? (bool?)isOpenGetter(b) : null;
        }

        private static void Prefix(object __instance, out bool __state)
        {
            __state = __instance != null && isOpenGetter != null && isOpenGetter(__instance);
        }

        private static void Postfix(object __instance, bool __state)
        {
            if (__instance is not Building b || b.Map == null || isOpenGetter == null) return;
            if (isOpenGetter(__instance) != __state)
            {
                MapComponent_AetherFlow.For(b.Map)?.MarkRectDirty(b.OccupiedRect());
            }
        }
    }
}
