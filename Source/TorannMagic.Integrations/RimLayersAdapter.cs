using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional compatibility adapter for RimLayers (packageId: rimlayers.core).
    /// 1. Normalizes partial-fill impassable cover buildings (modded embrasures without
    ///    RimLayers' CoverHeightExtension) to a 1.0m window-sill height instead of
    ///    fillPercent * 3.0m (~2.25m, which exceeded pawn muzzle height and blocked all shots).
    /// 2. Allows shooters (colonists and turrets) standing immediately behind adjacent
    ///    non-full-fillage cover (sandbags, barricades, embrasures) on their own floor
    ///    to lean over / fire through that adjacent cover toward lower or upper floors,
    ///    while preserving full 3D cover protection against incoming fire from other floors.
    /// </summary>
    public static class RimLayersAdapter
    {
        public const float DefaultEmbrasureSillHeight = 1.0f;

        private static Type coverHeightExtType;
        private static FieldInfo sceneOwnerField;
        private static FieldInfo sceneIgnoredField;
        private static FieldInfo sceneIncludeCoverField;
        private static MethodInfo sceneCellMethod;
        private static MethodInfo ownerTryDecodeMethod;
        private static MethodInfo ownerElevationMethod;
        private static PropertyInfo layerCellLayerIdProp;
        private static PropertyInfo layerCellXProp;
        private static PropertyInfo layerCellZProp;
        private static Func<Map> getQueryGeometryCurrentMap;
        private static Action<Map> setQueryGeometryCurrentMap;
        private static Func<Map, object> getLayerMapCompFor;

        public static bool IsInstalled { get; private set; }
        public static bool MagicBillScopeInstalled { get; private set; }

        public static void Install(Harmony harmony)
        {
            if (harmony == null)
                return;

            Type layerMapCompType = AccessTools.TypeByName("RimLayers.Core.LayerMapComponent");
            InstallMagicBillQueryScope(harmony, layerMapCompType);

            Type shotProfilesType = AccessTools.TypeByName("RimLayers.Combat.ShotProfiles");
            Type shotSceneType = AccessTools.TypeByName("RimLayers.Combat.LayerShotScene");
            Type layerCellType = AccessTools.TypeByName("RimLayers.Layout.LayerCell");
            if (shotProfilesType == null || shotSceneType == null || layerMapCompType == null || layerCellType == null)
                return;

            coverHeightExtType = AccessTools.TypeByName("RimLayers.Combat.CoverHeightExtension");
            sceneOwnerField = AccessTools.Field(shotSceneType, "owner");
            sceneIgnoredField = AccessTools.Field(shotSceneType, "ignored");
            sceneIncludeCoverField = AccessTools.Field(shotSceneType, "includeCover");
            sceneCellMethod = AccessTools.Method(shotSceneType, "Cell", new[] { typeof(int), typeof(int), typeof(int), typeof(IntVec3).MakeByRefType() });

            ownerTryDecodeMethod = AccessTools.Method(layerMapCompType, "TryDecode", new[] { typeof(IntVec3), layerCellType.MakeByRefType() });
            ownerElevationMethod = AccessTools.Method(layerMapCompType, "Elevation", new[] { typeof(int) });

            layerCellLayerIdProp = AccessTools.Property(layerCellType, "LayerId");
            layerCellXProp = AccessTools.Property(layerCellType, "X");
            layerCellZProp = AccessTools.Property(layerCellType, "Z");

            MethodInfo coverHeightMethod = AccessTools.Method(shotProfilesType, "CoverHeight", new[] { typeof(Thing) });
            if (coverHeightMethod != null)
            {
                harmony.Patch(
                    coverHeightMethod,
                    postfix: new HarmonyMethod(typeof(RimLayersAdapter), nameof(CoverHeight_Postfix)));
            }

            MethodInfo solidMethod = AccessTools.Method(shotSceneType, "Solid", new[] { typeof(int), typeof(int), typeof(int) });
            if (solidMethod != null
                && sceneOwnerField != null
                && sceneIgnoredField != null
                && sceneIncludeCoverField != null
                && sceneCellMethod != null
                && ownerTryDecodeMethod != null
                && ownerElevationMethod != null
                && layerCellLayerIdProp != null
                && layerCellXProp != null
                && layerCellZProp != null)
            {
                harmony.Patch(
                    solidMethod,
                    postfix: new HarmonyMethod(typeof(RimLayersAdapter), nameof(LayerShotScene_Solid_Postfix)));
                IsInstalled = true;
            }
        }

        private static void InstallMagicBillQueryScope(Harmony harmony, Type layerMapCompType)
        {
            if (layerMapCompType == null)
                return;

            Type queryGeometryType = AccessTools.TypeByName("RimLayers.Work.QueryGeometry");
            Type magicBillType = AccessTools.TypeByName("TorannMagic.WorkGiver_DoMagicBill");
            if (queryGeometryType == null || magicBillType == null)
                return;

            PropertyInfo currentMapProp = AccessTools.Property(queryGeometryType, "CurrentMap");
            MethodInfo forMethod = AccessTools.Method(layerMapCompType, "For", new[] { typeof(Map) });
            MethodInfo jobOnThingMethod = AccessTools.Method(magicBillType, "JobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            MethodInfo getMethod = currentMapProp?.GetGetMethod(true);
            MethodInfo setMethod = currentMapProp?.GetSetMethod(true);
            if (getMethod == null || setMethod == null || forMethod == null || jobOnThingMethod == null)
                return;

            try
            {
                getQueryGeometryCurrentMap = (Func<Map>)Delegate.CreateDelegate(typeof(Func<Map>), getMethod);
                setQueryGeometryCurrentMap = (Action<Map>)Delegate.CreateDelegate(typeof(Action<Map>), setMethod);
                getLayerMapCompFor = (Func<Map, object>)Delegate.CreateDelegate(typeof(Func<Map, object>), forMethod);
                harmony.Patch(
                    jobOnThingMethod,
                    prefix: new HarmonyMethod(typeof(RimLayersAdapter), nameof(MagicBill_JobOnThing_Prefix)),
                    finalizer: new HarmonyMethod(typeof(RimLayersAdapter), nameof(MagicBill_JobOnThing_Finalizer)));
                MagicBillScopeInstalled = true;
            }
            catch
            {
                getQueryGeometryCurrentMap = null;
                setQueryGeometryCurrentMap = null;
                getLayerMapCompFor = null;
            }
        }

        public static Map ComputeScopedQueryMap(Map pawnMap, bool pawnSpawned, bool hasLayerMapComponent)
        {
            return pawnSpawned && pawnMap != null && hasLayerMapComponent ? pawnMap : null;
        }

        private static void MagicBill_JobOnThing_Prefix(Pawn pawn, out Map __state)
        {
            __state = getQueryGeometryCurrentMap?.Invoke();
            if (setQueryGeometryCurrentMap == null)
                return;

            Map pawnMap = pawn?.Map;
            bool hasLayerComp = pawn != null && pawn.Spawned && pawnMap != null && getLayerMapCompFor?.Invoke(pawnMap) != null;
            setQueryGeometryCurrentMap(ComputeScopedQueryMap(pawnMap, pawn != null && pawn.Spawned, hasLayerComp));
        }

        private static Exception MagicBill_JobOnThing_Finalizer(Exception __exception, Map __state)
        {
            setQueryGeometryCurrentMap?.Invoke(__state);
            return __exception;
        }

        public static bool IsEmbrasureLikeCoverWithoutExplicitExtension(Thing thing, Type explicitExtensionType = null)
        {
            ThingDef def = thing?.def;
            if (def == null)
                return false;
            if (def.Fillage == FillCategory.Full)
                return false;
            if (def.passability != Traversability.Impassable || def.IsDoor)
                return false;
            if (def.fillPercent <= 0.2f || def.fillPercent >= 0.99f)
                return false;

            Type extType = explicitExtensionType ?? coverHeightExtType;
            if (extType != null && def.modExtensions != null)
            {
                for (int i = 0; i < def.modExtensions.Count; i++)
                {
                    if (def.modExtensions[i] != null && extType.IsInstanceOfType(def.modExtensions[i]))
                        return false;
                }
            }
            return true;
        }

        public static float NormalizeCoverHeight(Thing thing, float currentHeight, Type explicitExtensionType = null)
        {
            if (currentHeight > DefaultEmbrasureSillHeight && IsEmbrasureLikeCoverWithoutExplicitExtension(thing, explicitExtensionType))
            {
                return DefaultEmbrasureSillHeight;
            }
            return currentHeight;
        }

        public static bool ShouldShooterLeanOverAdjacentCover(
            int shooterElevation,
            int shooterX,
            int shooterZ,
            int cellElevation,
            int cellX,
            int cellZ,
            bool cellHasFullWallOrClosedDoor)
        {
            if (cellHasFullWallOrClosedDoor || shooterElevation != cellElevation)
                return false;
            int dx = Math.Abs(cellX - shooterX);
            int dz = Math.Abs(cellZ - shooterZ);
            int chebyshev = Math.Max(dx, dz);
            return chebyshev == 1;
        }

        private static void CoverHeight_Postfix(Thing thing, ref float __result)
        {
            __result = NormalizeCoverHeight(thing, __result, coverHeightExtType);
        }

        private static void LayerShotScene_Solid_Postfix(object __instance, int layer, int x, int z, ref (double Height, int ThingKey) __result)
        {
            if (__instance == null || __result.Height <= 0.0 || __result.Height >= 2.99)
                return;

            try
            {
                if (!(sceneIncludeCoverField.GetValue(__instance) is bool includeCover) || !includeCover)
                    return;

                if (!(sceneIgnoredField.GetValue(__instance) is Thing shooter) || !shooter.Spawned)
                    return;

                if (!(shooter is Pawn) && !(shooter is Building_Turret))
                    return;

                object owner = sceneOwnerField.GetValue(__instance);
                if (!(owner is MapComponent mapComp) || mapComp.map == null || shooter.Map != mapComp.map)
                    return;

                object[] decodeArgs = new object[] { shooter.Position, null };
                if (!(ownerTryDecodeMethod.Invoke(owner, decodeArgs) is bool decoded) || !decoded || decodeArgs[1] == null)
                    return;

                object shooterLogical = decodeArgs[1];
                int shooterLayerId = (int)layerCellLayerIdProp.GetValue(shooterLogical);
                int shooterX = (int)layerCellXProp.GetValue(shooterLogical);
                int shooterZ = (int)layerCellZProp.GetValue(shooterLogical);
                int shooterElevation = (int)ownerElevationMethod.Invoke(owner, new object[] { shooterLayerId });

                if (shooterElevation != layer)
                    return;

                int chebyshev = Math.Max(Math.Abs(x - shooterX), Math.Abs(z - shooterZ));
                if (chebyshev != 1)
                    return;

                object[] cellArgs = new object[] { layer, x, z, IntVec3.Invalid };
                if (!(sceneCellMethod.Invoke(__instance, cellArgs) is bool validCell) || !validCell)
                    return;

                IntVec3 storageCell = (IntVec3)cellArgs[3];
                bool hasFullObstruction = CellHasFullFillageObstruction(mapComp.map, storageCell, shooter);
                if (ShouldShooterLeanOverAdjacentCover(shooterElevation, shooterX, shooterZ, layer, x, z, hasFullObstruction))
                {
                    __result = default;
                }
            }
            catch
            {
                // Degrade gracefully without disrupting RimLayers raycasts if internals shift.
            }
        }

        private static bool CellHasFullFillageObstruction(Map map, IntVec3 cell, Thing ignored)
        {
            if (map == null || !cell.InBounds(map))
                return true;
            List<Thing> things = cell.GetThingList(map);
            if (things == null)
                return false;
            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t == null || t == ignored || t is Pawn || t.def == null)
                    continue;
                if (t is Building_Door door && door.Open)
                    continue;
                if (t.def.Fillage == FillCategory.Full)
                    return true;
            }
            return false;
        }
    }
}
