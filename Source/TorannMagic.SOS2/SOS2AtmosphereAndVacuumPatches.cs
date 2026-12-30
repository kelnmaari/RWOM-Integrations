using HarmonyLib;
using RimWorld;
using SaveOurShip2;
using TorannMagic.AetherFlow;
using TorannMagic.Odyssey;
using Verse;

namespace TorannMagic.SOS2
{
    /// <summary>
    /// Stage 1: Space vacuum detection, SOS2 ship hull airtightness for Aether Flow,
    /// RWoM Magical Oxygen / Grand Atmosphere Dome supplying SOS2 life support,
    /// and vacuum/decompression/hypoxia immunity for magical constructs, undead, spirits,
    /// active Ether Shell wearers, and SOS2 holograms.
    /// </summary>
    [HarmonyPatch(typeof(ShipMapComp), nameof(ShipMapComp.VecHasLS))]
    public static class SOS2ShipMapCompVecHasLSPatch
    {
        public static void Postfix(ShipMapComp __instance, IntVec3 vec, ref bool __result)
        {
            if (__result || __instance?.map == null) return;
            if (SOS2Bootstrap.IsCoveredByMagicalAtmosphere(__instance.map, vec))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(WeatherEvent_VacuumDamage), nameof(WeatherEvent_VacuumDamage.DoPawnHypoxiaDamage))]
    public static class SOS2HypoxiaImmunityPatch
    {
        public static bool Prefix(Pawn pawn)
        {
            if (pawn == null) return true;
            if (SOS2Bootstrap.IsNaturallyMagicVacuumImmune(pawn)) return false;
            if (SOS2Bootstrap.IsProtectedByActiveEtherShell(pawn)) return false;
            if (pawn.Spawned && pawn.Map != null && SOS2Bootstrap.IsCoveredByMagicalAtmosphere(pawn.Map, pawn.Position))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(WeatherEvent_VacuumDamage), nameof(WeatherEvent_VacuumDamage.DoPawnDecompressionDamage))]
    public static class SOS2DecompressionImmunityPatch
    {
        public static bool Prefix(Pawn pawn)
        {
            if (pawn == null) return true;
            if (SOS2Bootstrap.IsNaturallyMagicVacuumImmune(pawn)) return false;
            if (SOS2Bootstrap.IsProtectedByActiveEtherShell(pawn)) return false;
            if (pawn.Spawned && pawn.Map != null && SOS2Bootstrap.IsCoveredByMagicalAtmosphere(pawn.Map, pawn.Position))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(MapComponent_AetherFlow), "SafeIsVacuumMap")]
    public static class SOS2AetherVacuumMapPatch
    {
        public static void Postfix(Map m, ref bool __result)
        {
            if (!__result && SOS2Bootstrap.IsSOS2SpaceMap(m))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(MapComponent_AetherFlow), nameof(MapComponent_AetherFlow.IsOdysseyShipHullWall))]
    public static class SOS2AetherHullWallPatch
    {
        public static void Postfix(ThingDef def, ref bool __result)
        {
            if (!__result && SOS2Bootstrap.IsSOS2ShipHullWallDef(def))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(MagicalCreatureVacuum), nameof(MagicalCreatureVacuum.IsNaturallyVacuumImmune))]
    public static class SOS2OdysseyVacuumImmunityBridgePatch
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result || pawn == null) return;
            if (SOS2Bootstrap.IsSOS2ActiveHologram(pawn))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(TravelEnvironmentSafety), nameof(TravelEnvironmentSafety.Evaluate))]
    public static class SOS2TravelEnvironmentSafetyPatch
    {
        public static void Postfix(Pawn pawn, Map map, IntVec3 cell, ref TravelEnvironmentResult __result)
        {
            if (pawn == null || map == null || !cell.IsValid || !cell.InBounds(map)) return;
            if (!SOS2Bootstrap.IsSOS2SpaceMap(map)) return;

            bool evaProtected = false;
            try
            {
                // Avoid calling CanSurviveVacuum directly because it references VehiclePawn from Vehicle Framework.
                evaProtected = SaveOurShip2.AccessExtensions.DecompressionResistance(pawn) >= 1f
                    && SaveOurShip2.AccessExtensions.HypoxiaResistance(pawn) >= 1f;
            }
            catch
            {
                evaProtected = false;
            }

            // If OuterSpaceBiome does not set inVacuum=true, RWoM's base evaluator did not check SOS2 vacuum.
            bool vacuumChecked = ModsConfig.OdysseyActive && map.Biome?.inVacuum == true;
            if (vacuumChecked)
            {
                if (evaProtected && !__result.ShellExpiring && (__result.Hazards & TravelEnvironmentHazard.Vacuum) != 0)
                {
                    var cleared = __result.Hazards & ~TravelEnvironmentHazard.Vacuum;
                    __result = new TravelEnvironmentResult(cleared, __result.ShellExpiring);
                }
                return;
            }

            if (evaProtected)
                return;

            if (SOS2Bootstrap.IsNaturallyMagicVacuumImmune(pawn) || SOS2Bootstrap.IsProtectedByActiveEtherShell(pawn))
                return;

            var shipComp = map.GetComponent<ShipMapComp>();
            if (shipComp != null && shipComp.VecHasLS(cell))
                return;

            if (SOS2Bootstrap.IsCoveredByMagicalAtmosphere(map, cell))
                return;

            if (pawn.RaceProps?.IsMechanoid == true)
                return;

            var hazards = __result.Hazards | TravelEnvironmentHazard.Vacuum;
            __result = new TravelEnvironmentResult(hazards, __result.ShellExpiring);
        }
    }

    [HarmonyPatch(typeof(RoomTempTracker), "EqualizeTemperature")]
    public static class SOS2RoomTempThermalGuardPatch
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(RoomTempTracker __instance, Room ___room)
        {
            if (___room?.Map == null || !SOS2Bootstrap.IsSOS2SpaceMap(___room.Map)) return;
            if (__instance.Temperature > -99.5f) return;
            if (___room.TouchesMapEdge || ___room.OpenRoofCount > 0) return;

            // If a sealed SOS2 room is actively covered by a RWoM Grand Atmosphere Dome or Thermal Shield,
            // keep it from being forced straight back down to -100C.
            if (SOS2Bootstrap.HasActiveThermalProtection(___room.Map))
            {
                foreach (IntVec3 c in ___room.Cells)
                {
                    if (SOS2Bootstrap.IsCoveredByMagicalAtmosphere(___room.Map, c))
                    {
                        __instance.Temperature = 21f;
                        return;
                    }
                }
            }
        }
    }
}
