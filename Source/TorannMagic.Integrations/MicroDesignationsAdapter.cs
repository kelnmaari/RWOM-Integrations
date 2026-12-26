using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional zero-dependency bridge for Micro Designations (avilmask.MicroDesignations).
    /// When Micro Designations issues a DoBill job for a recipe owned by WorkGiver_DoMagicBill
    /// (e.g. ArcaneForge_ChunkToMagicyte), enforce RWoM's spirit, mana, and skill requirements
    /// and block MagicRecipeDef rituals from bypassing JobDriver_DoMagicBill.
    /// </summary>
    public static class MicroDesignationsAdapter
    {
        private const string PackageId = "avilmask.MicroDesignations";
        private const float MinimumArcaneForgeMana = 0.5f;

        private static bool installed;
        private static Type microWorkGiverDefType;
        private static FieldInfo workGiverDefField;
        private static FieldInfo recipeDefField;

        public static bool IsBound { get; private set; }

        public static void Install(Harmony harmony)
        {
            if (installed || harmony == null) return;
            installed = true;

            if (!ModsConfig.IsActive(PackageId)) return;

            Type microRecipeGiverType = AccessTools.TypeByName("MicroDesignations.WorkGiver_MicroRecipe");
            Type defType = AccessTools.TypeByName("MicroDesignations.MicroWorkGiverDef");
            if (microRecipeGiverType == null || defType == null) return;

            FieldInfo wgField = AccessTools.Field(defType, "workGiverDef");
            FieldInfo recField = AccessTools.Field(defType, "recipeDef");
            MethodInfo hasJob = AccessTools.Method(microRecipeGiverType, "HasJobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            MethodInfo jobOnThing = AccessTools.Method(microRecipeGiverType, "JobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            if (wgField == null || recField == null || hasJob == null || jobOnThing == null)
            {
                Log.Warning("[RWoM Integrations] Micro Designations API changed; skipping Arcane Forge micro-designation guards.");
                return;
            }

            microWorkGiverDefType = defType;
            workGiverDefField = wgField;
            recipeDefField = recField;

            harmony.Patch(hasJob, prefix: new HarmonyMethod(typeof(MicroDesignationsAdapter), nameof(HasJobOnThingPrefix)));
            harmony.Patch(jobOnThing, prefix: new HarmonyMethod(typeof(MicroDesignationsAdapter), nameof(JobOnThingPrefix)));

            IsBound = true;
            Log.Message("[RWoM Integrations] Linked Micro Designations with Arcane Forge magic-bill rules.");
        }

        internal static bool CanPawnRunMagicMicroWorkGiver(WorkGiverDef sourceWorkGiverDef, RecipeDef recipeDef, Pawn pawn, bool forced)
        {
            if (!IsMagicBillWorkGiver(sourceWorkGiverDef))
                return true;

            if (recipeDef is MagicRecipeDef)
                return false;

            if (pawn == null || TM_Calc.IsSpirit(pawn))
                return false;

            CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
            if (compMagic?.Mana != null && compMagic.Mana.CurLevel < MinimumArcaneForgeMana)
            {
                if (forced)
                {
                    JobFailReason.Is("TM_InsufficientManaForJob".Translate((compMagic.Mana.CurLevel * 100f).ToString("0.##")));
                }
                return false;
            }

            SkillRequirement skillRequirement = recipeDef?.FirstSkillRequirementPawnDoesntSatisfy(pawn);
            if (skillRequirement != null)
            {
                if (forced)
                {
                    JobFailReason.Is("UnderRequiredSkill".Translate(skillRequirement.minLevel), recipeDef.LabelCap);
                }
                return false;
            }

            return true;
        }

        private static bool IsMagicBillWorkGiver(WorkGiverDef wgDef)
        {
            return wgDef != null
                && (wgDef.giverClass == typeof(WorkGiver_DoMagicBill) || wgDef.defName == "DoBillsArcaneForge");
        }

        private static bool CheckWorkGiver(WorkGiver instance, Pawn pawn, bool forced)
        {
            if (instance?.def == null || microWorkGiverDefType == null || !microWorkGiverDefType.IsInstanceOfType(instance.def))
                return true;

            WorkGiverDef sourceWg = workGiverDefField?.GetValue(instance.def) as WorkGiverDef;
            RecipeDef recipe = recipeDefField?.GetValue(instance.def) as RecipeDef;
            return CanPawnRunMagicMicroWorkGiver(sourceWg, recipe, pawn, forced);
        }

        private static bool HasJobOnThingPrefix(WorkGiver __instance, Pawn pawn, bool forced, ref bool __result)
        {
            if (!CheckWorkGiver(__instance, pawn, forced))
            {
                __result = false;
                return false;
            }
            return true;
        }

        private static bool JobOnThingPrefix(WorkGiver __instance, Pawn pawn, bool forced, ref Job __result)
        {
            if (!CheckWorkGiver(__instance, pawn, forced))
            {
                __result = null;
                return false;
            }
            return true;
        }
    }
}
