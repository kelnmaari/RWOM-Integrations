using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.WorldDivine
{
    [StaticConstructorOnStartup]
    public static class WorldDivineBootstrap
    {
        public const string HarmonyId = "huginn.rwom.worlddivine";
        public const string RWoMPackageId = "torann.arimworldofmagic";

        public static readonly HashSet<string> NonPoliticalRWoMFactions = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_SkeletalFaction",
            "TM_ElementalFaction",
            "TM_SummonedFaction",
            "TM_DemonFaction"
        };

        public static readonly string[] ClassBookDefNames =
        {
            "BookOfApothecary",
            "BookOfArcanist",
            "BookOfBard",
            "BookOfBladedancer",
            "BookOfChaos",
            "BookOfChronomancer",
            "BookOfCommander",
            "BookOfDeathKnight",
            "BookOfDemons",
            "BookOfDruid",
            "BookOfEarth",
            "BookOfEmpathy",
            "BookOfEnchanter",
            "BookOfFaceless",
            "BookOfGladiator",
            "BookOfGolemancy",
            "BookOfHeartOfFrost",
            "BookOfHemomancy",
            "BookOfInnerFire",
            "BookOfMagitech",
            "BookOfMonk",
            "BookOfNecromancer",
            "BookOfPriest",
            "BookOfPsionic",
            "BookOfRanger",
            "BookOfShadow",
            "BookOfShamanism",
            "BookOfSniper",
            "BookOfStormBorn",
            "BookOfSummoner",
            "BookOfSuperSoldier",
            "BookOfTheSun",
            "BookOfValiant",
            "BookOfWeather"
        };

        private static bool initialized;

        static WorldDivineBootstrap()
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
                harmony.PatchAll(typeof(WorldDivineBootstrap).Assembly);
                Log.Message("[RWoM] Divine World (WorldDivine.Core) deep compatibility initialized.");
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] Failed to initialize Divine World compatibility: " + ex);
            }
        }

        public static bool IsRWoMDef(Def def)
        {
            if (def == null) return false;
            string pkg = def.modContentPack?.PackageIdPlayerFacing;
            if (!string.IsNullOrEmpty(pkg) && string.Equals(pkg, RWoMPackageId, StringComparison.OrdinalIgnoreCase))
                return true;
            string dn = def.defName;
            return !string.IsNullOrEmpty(dn) && dn.StartsWith("TM_", StringComparison.Ordinal);
        }

        public static bool IsRWoMThing(Thing thing) => thing != null && IsRWoMDef(thing.def);

        public static bool IsNonPoliticalRWoMFaction(Faction faction)
        {
            string dn = faction?.def?.defName;
            return !string.IsNullOrEmpty(dn) && NonPoliticalRWoMFactions.Contains(dn);
        }

        public static bool HasRWoMClass(Pawn pawn)
        {
            if (pawn == null) return false;
            try
            {
                return TM_Calc.IsMagicUser(pawn) || TM_Calc.IsMightUser(pawn);
            }
            catch
            {
                return false;
            }
        }

        public static int GetRWoMClassLevel(Pawn pawn)
        {
            if (pawn == null) return 0;
            int level = 0;
            try
            {
                var magic = pawn.GetCompAbilityUserMagic();
                if (magic != null && magic.IsMagicUser)
                    level = Math.Max(level, Math.Max(1, magic.MagicUserLevel));
                var might = pawn.GetCompAbilityUserMight();
                if (might != null && might.IsMightUser)
                    level = Math.Max(level, Math.Max(1, might.MightUserLevel));
            }
            catch
            {
            }
            return level;
        }
    }
}
