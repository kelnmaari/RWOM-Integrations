using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using SaveOurShip2;
using TorannMagic.Golems;
using TorannMagic.Odyssey;
using Verse;

namespace TorannMagic.SOS2
{
    [StaticConstructorOnStartup]
    public static class SOS2Bootstrap
    {
        public const string HarmonyId = "huginn.rwom.sos2";
        public const string OuterSpaceBiomeDefName = "OuterSpaceBiome";
        public const string EmptySpaceTerrainDefName = "EmptySpace";

        private static bool initialized;
        private static readonly ConditionalWeakTable<Projectile, object> interceptedByMagicShield = new ConditionalWeakTable<Projectile, object>();
        private static readonly HashSet<string> KnownHullWallDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Ship_Beam",
            "Ship_Beam_Unpowered",
            "Ship_Beam_Archotech",
            "Ship_Beam_Mech",
            "Ship_Beam_Salvage",
            "ShipAirlockBeam",
            "Ship_Corner_OneOne",
            "Ship_Corner_OneOneFlip",
            "Ship_Corner_OneTwo",
            "Ship_Corner_OneTwoFlip",
            "Ship_Corner_OneThree",
            "Ship_Corner_OneThreeFlip"
        };

        static SOS2Bootstrap()
        {
            Initialize();
        }

        public static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            try
            {
                var harmony = new Harmony(HarmonyId);
                harmony.PatchAll(typeof(SOS2Bootstrap).Assembly);
                MagicalShieldProjectileAdapters.Register(new SOS2ShieldProjectileAdapter());
                Log.Message("[RWoM] Save Our Ship 2 (2.9) compatibility initialized.");
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] Failed to initialize Save Our Ship 2 compatibility: " + ex);
            }
        }

        public static void MarkInterceptedByMagicShield(Projectile projectile)
        {
            if (projectile == null) return;
            interceptedByMagicShield.Remove(projectile);
            interceptedByMagicShield.Add(projectile, BooleanTrue);
        }

        public static bool WasInterceptedByMagicShield(Projectile projectile)
            => projectile != null && interceptedByMagicShield.TryGetValue(projectile, out _);

        private static readonly object BooleanTrue = new object();

        public static bool IsSOS2SpaceMap(Map map)
        {
            if (map == null) return false;
            try
            {
                if (map.Biome?.defName == OuterSpaceBiomeDefName) return true;
                if (map.terrainGrid != null && map.Size.x > 0 && map.Size.z > 0)
                {
                    TerrainDef corner = map.terrainGrid.TerrainAt(IntVec3.Zero);
                    if (corner?.defName == EmptySpaceTerrainDefName) return true;
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsSOS2ShipHullWallDef(ThingDef def)
        {
            if (def == null) return false;
            string dn = def.defName ?? string.Empty;
            if (KnownHullWallDefNames.Contains(dn)) return true;

            if (def.building != null
                && def.building.isAirtight
                && def.passability == Traversability.Impassable
                && (def.thingClass == null || !typeof(Building_Door).IsAssignableFrom(def.thingClass))
                && def.comps != null)
            {
                for (int i = 0; i < def.comps.Count; i++)
                {
                    if (def.comps[i] is CompProps_ShipCachePart)
                        return true;
                }
            }
            return false;
        }

        public static bool IsCoveredByMagicalAtmosphere(Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map)) return false;
            try
            {
                var dome = map.GetComponent<MapComponent_GrandAtmosphereDome>();
                if (dome != null && dome.HasActiveSources && dome.EffectiveVacuum(cell, 1f) < 0.5f)
                    return true;
                var atmo = map.GetComponent<MapComponent_MagicalAtmosphere>();
                if (atmo != null && atmo.HasActiveCoverage && atmo.EffectiveVacuum(cell, 1f) < 0.5f)
                    return true;
            }
            catch
            {
            }
            return false;
        }

        public static bool IsProtectedByActiveEtherShell(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i]?.def?.defName == EtherShell.HediffName)
                    return true;
            }
            return false;
        }

        private static readonly MethodInfo IsEtherealMethod =
            AccessTools.Method("TorannMagic.ClassProgression.SpiritRebirthFormPolicy:IsEthereal", new[] { typeof(Pawn) });
        private static readonly PropertyInfo ReanimatedHostProp =
            AccessTools.Property(typeof(HediffComp_SpiritPossession), "ReanimatedHost");
        private static readonly MethodInfo TryGetPossessingSpiritMethod =
            AccessTools.Method("TorannMagic.ClassProgression.SpiritRebirthState:TryGetPossessingSpirit");
        private static readonly FieldInfo ThermalEffectsField =
            AccessTools.Field(typeof(MapComponent_MagicalThermal), "effects");

        public static bool HasActiveThermalProtection(Map map)
        {
            if (map == null || ThermalEffectsField == null) return false;
            try
            {
                var thermal = map.GetComponent<MapComponent_MagicalThermal>();
                if (thermal == null) return false;
                return ThermalEffectsField.GetValue(thermal) is System.Collections.ICollection col && col.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsSOS2ActiveHologram(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return false;
            try
            {
                return IsSOS2AnyHologram(pawn) && !IsSOS2HologramDisconnected(pawn);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsSOS2AnyHologram(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var h = hediffs[i];
                if (h == null) continue;
                string dn = h.def?.defName;
                if (dn == "SoSHologram" || dn == "SoSHologramMachine" || dn == "SoSHologramArchotech" || dn == "HologramDisconnected")
                    return true;
                if (h.GetType().FullName == "SaveOurShip2.HediffPawnIsHologram")
                    return true;
            }
            return false;
        }

        public static bool IsSOS2HologramDisconnected(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i]?.def?.defName == "HologramDisconnected")
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Mirrors MagicalCreatureVacuum.IsNaturallyVacuumImmune without gating on OdysseyActive,
        /// so golems, undead, liches, spirits, ethereal rebirth pawns and immune summons survive SOS2 space.
        /// </summary>
        public static bool IsNaturallyMagicVacuumImmune(Pawn pawn)
        {
            if (pawn == null) return false;
            if (IsSOS2ActiveHologram(pawn)) return true;
            if (IsEtherealMethod != null && (bool)IsEtherealMethod.Invoke(null, new object[] { pawn })) return true;
            if (pawn is TMPawnGolem) return true;
            if (MagicalCreatureVacuum.IsVacuumImmuneSummon(pawn)) return true;
            if (pawn.def != null && pawn.def == TorannMagicDefOf.TM_SpiritTD) return true;

            var hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var hediff = hediffs[i];
                if (hediff?.def == null) continue;
                if (hediff.def == TorannMagicDefOf.TM_UndeadHD
                    || hediff.def == TorannMagicDefOf.TM_UndeadAnimalHD
                    || hediff.def == TorannMagicDefOf.TM_LichHD
                    || hediff.def == TorannMagicDefOf.TM_SpiritPossessorHD)
                    return true;

                if (hediff.def != TorannMagicDefOf.TM_SpiritPossessionHD) continue;
                var possession = hediff.TryGetComp<HediffComp_SpiritPossession>();
                var spirit = possession?.SpiritPawn;
                if (spirit == null || spirit.holdingOwner != possession.GetDirectlyHeldThings()) continue;
                if (ReanimatedHostProp != null && (bool)ReanimatedHostProp.GetValue(possession) && TryGetPossessingSpiritMethod != null)
                {
                    object[] args = new object[] { pawn, null };
                    if ((bool)TryGetPossessingSpiritMethod.Invoke(null, args) && ReferenceEquals(args[1], spirit))
                        return true;
                }
                var state = spirit.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_SpiritPossessorHD) as Hediff_Possessor;
                if (state != null && state.wasDead) return true;
            }
            return false;
        }
    }
}
