using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using WD = WorldDivine;

namespace TorannMagic.WorldDivine
{
    /// <summary>
    /// Lifts WorldDivine's research lock on RWoM magic/aether projects when the world's
    /// configured max era is below the project's techLevel (e.g. Medieval-capped worlds).
    /// </summary>
    [HarmonyPatch(typeof(WD.ColonyEra), nameof(WD.ColonyEra.Locks))]
    public static class Patch_ColonyEra_Locks_RWoM
    {
        public static void Postfix(ResearchProjectDef project, ref bool __result)
        {
            if (!__result || project == null) return;
            if (!WorldDivineBootstrap.IsRWoMDef(project)) return;
            var settings = WD.WorldDivineMod.Settings;
            if (settings != null && project.techLevel > settings.maxEra)
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Keeps Magicyte ore veins and meteorites available across every era.
    /// </summary>
    [HarmonyPatch(typeof(WD.OreLimit), nameof(WD.OreLimit.Blocked))]
    public static class Patch_OreLimit_Blocked_RWoM
    {
        public static void Postfix(ThingDef rock, ref bool __result)
        {
            if (!__result || rock == null) return;
            if (rock.defName == "TM_MineableMagicyte"
                || rock.building?.mineableThing?.defName == "RawMagicyte"
                || WorldDivineBootstrap.IsRWoMDef(rock))
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Keeps RWoM non-political summon/monster/undead factions out of territory conquest and diplomacy.
    /// </summary>
    [HarmonyPatch(typeof(WD.Expansion), nameof(WD.Expansion.Plays))]
    public static class Patch_Expansion_Plays_RWoM
    {
        public static void Postfix(Faction faction, ref bool __result)
        {
            if (__result && WorldDivineBootstrap.IsNonPoliticalRWoMFaction(faction))
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Prevents WorldDivine from replacing RWoM weapons or disarming classed mages/fighters.
    /// </summary>
    [HarmonyPatch(typeof(WD.Patch_Weapon), "Postfix")]
    public static class Patch_Weapon_RWoM
    {
        public static bool Prefix(Pawn pawn)
        {
            if (pawn == null) return true;
            if (WorldDivineBootstrap.HasRWoMClass(pawn)) return false;
            var primary = pawn.equipment?.Primary;
            if (primary != null && WorldDivineBootstrap.IsRWoMThing(primary)) return false;
            return true;
        }
    }

    /// <summary>
    /// Preserves worn RWoM apparel/robes when WorldDivine strips out-of-era vanilla clothing.
    /// </summary>
    [HarmonyPatch(typeof(WD.Patch_Apparel), nameof(WD.Patch_Apparel.Strip))]
    public static class Patch_Apparel_Strip_RWoM
    {
        public static void Prefix(Pawn pawn, out List<Apparel> __state)
        {
            __state = null;
            var worn = pawn?.apparel?.WornApparel;
            if (worn == null || worn.Count == 0) return;
            for (int i = 0; i < worn.Count; i++)
            {
                var app = worn[i];
                if (app != null && WorldDivineBootstrap.IsRWoMThing(app))
                {
                    if (__state == null) __state = new List<Apparel>();
                    __state.Add(app);
                }
            }
        }

        public static void Postfix(Pawn pawn, List<Apparel> __state)
        {
            if (__state == null || pawn?.apparel == null) return;
            for (int i = 0; i < __state.Count; i++)
            {
                var app = __state[i];
                if (app != null && !app.Destroyed && app.Wearer != pawn)
                {
                    pawn.apparel.Wear(app, dropReplacedApparel: false);
                }
            }
        }
    }

    /// <summary>
    /// Allows RWoM arcane implants to be installed regardless of era restrictions.
    /// </summary>
    [HarmonyPatch(typeof(WD.Patch_Implants), "Prefix")]
    public static class Patch_Implants_RWoM
    {
        public static void Postfix(ThingDef partDef, ref bool __result)
        {
            if (!__result && WorldDivineBootstrap.IsRWoMDef(partDef))
            {
                __result = true;
            }
        }
    }
}
