using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional zero-dependency bridge for Vanilla Skills Expanded (vanillaexpanded.skills)
    /// and Alpha Skills (sarg.alphaskills). Preserves passion-tracking hediffs attached via
    /// VSE.Passions.PassionDef.hediffToAdd (and Alpha Skills' dynamic passion hediffs) during
    /// the Spirit Rebirth ritual instead of rejecting the corpse with TM_SpiritRitualUnsafeEffect.
    /// </summary>
    public static class VanillaSkillsExpandedAdapter
    {
        private const string VsePackageId = "vanillaexpanded.skills";
        private const string AlphaSkillsPackageId = "sarg.alphaskills";

        private static bool installed;
        private static readonly HashSet<HediffDef> PreservedPassionHediffs = new HashSet<HediffDef>();

        private static readonly HashSet<string> KnownAlphaSkillsPassionHediffs = new HashSet<string>(StringComparer.Ordinal)
        {
            "AS_NightPassion",
            "AS_YouthPassion",
            "AS_SanguinePassion",
            "AS_ToxicPassion",
            "AS_PainDrivenPassion",
            "AS_VengefulPassion_Hediff",
            "AS_ForbiddenPassion",
            "AS_NomadicPassion",
            "AS_MoodyPassion",
            "AS_DuncePassion",
            "AS_PsychicPassion",
            "AS_RainyDayPassion",
            "AS_CompetitivePassion",
            "AS_TraumaticPassion",
            "AS_NudistPassion",
            "AS_IntimatePassion_Hediff",
            "AS_IdeologicalPassion_Hediff",
            "AS_BlindPassion",
            "AS_TranshumanistPassion",
            "AS_DrunkPassion",
            "AS_StonedPassion"
        };

        public static bool IsBound { get; private set; }
        public static int TrackedHediffCount => PreservedPassionHediffs.Count;

        public static void Install(Harmony harmony)
        {
            if (installed) return;
            installed = true;

            bool vseActive = ModsConfig.IsActive(VsePackageId);
            bool alphaActive = ModsConfig.IsActive(AlphaSkillsPackageId);
            if (!vseActive && !alphaActive && AccessTools.TypeByName("VSE.Passions.PassionDef") == null)
                return;

            RefreshPreservedHediffs();
            if (PreservedPassionHediffs.Count == 0 && !vseActive && !alphaActive)
                return;

            if (!PatchHealthPlan(harmony))
                return;

            IsBound = true;
            Log.Message($"[RWoM Integrations] Linked Spirit Rebirth passion-hediff preservation with VSE/Alpha Skills ({PreservedPassionHediffs.Count} hediffs).");
        }

        internal static bool PatchHealthPlan(Harmony harmony)
        {
            var planType = AccessTools.TypeByName("TorannMagic.ClassProgression.SpiritRebirthHealthPlan");
            var target = planType != null
                ? AccessTools.Method(planType, "IsClassResourceMarker", new[] { typeof(Hediff) })
                : null;
            if (target == null)
            {
                Log.Warning("[RWoM Integrations] Could not find SpiritRebirthHealthPlan.IsClassResourceMarker for VSE/Alpha Skills bridge.");
                return false;
            }
            var postfix = AccessTools.Method(typeof(VanillaSkillsExpandedAdapter), nameof(IsClassResourceMarker_Postfix));
            harmony.Patch(target, postfix: new HarmonyMethod(postfix));
            return true;
        }

        public static void RefreshPreservedHediffs()
        {
            PreservedPassionHediffs.Clear();

            // 1. Dynamically discover any HediffDef referenced by VSE.Passions.PassionDef.hediffToAdd.
            //    Covers Vanilla Skills Expanded, Alpha Skills, and any third-party VSE passion addon.
            var passionDefType = AccessTools.TypeByName("VSE.Passions.PassionDef");
            if (passionDefType != null)
            {
                var hediffField = AccessTools.Field(passionDefType, "hediffToAdd");
                var getAll = AccessTools.Method(typeof(GenDefDatabase), nameof(GenDefDatabase.GetAllDefsInDatabaseForDef), new[] { typeof(Type) });
                if (hediffField != null && getAll != null)
                {
                    if (getAll.Invoke(null, new object[] { passionDefType }) is IEnumerable<Def> defs)
                    {
                        foreach (var def in defs)
                        {
                            if (def == null) continue;
                            if (hediffField.GetValue(def) is HediffDef hd && IsSafePassionTrackerDef(hd))
                                PreservedPassionHediffs.Add(hd);
                        }
                    }
                }
            }

            // 2. Fallback: include Alpha Skills' known passion-tracker hediffs verified by package ID.
            foreach (string defName in KnownAlphaSkillsPassionHediffs)
            {
                var hd = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
                if (hd == null || !IsSafePassionTrackerDef(hd)) continue;
                string pkg = hd.modContentPack?.PackageId;
                if (string.Equals(pkg, AlphaSkillsPackageId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(pkg, VsePackageId, StringComparison.OrdinalIgnoreCase))
                {
                    PreservedPassionHediffs.Add(hd);
                }
            }
        }

        private static bool IsSafePassionTrackerDef(HediffDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return false;
            if (def.hediffClass != typeof(HediffWithComps)) return false;
            if (def.forceRemoveOnResurrection || def.lethalSeverity > 0f) return false;
            return ReferenceEquals(DefDatabase<HediffDef>.GetNamedSilentFail(def.defName), def);
        }

        public static bool IsPreservedPassionHediff(Hediff effect)
        {
            if (effect == null || effect.Part != null || effect.def == null) return false;
            if (PreservedPassionHediffs.Count == 0) return false;
            if (!PreservedPassionHediffs.Contains(effect.def)) return false;
            return effect.GetType() == typeof(HediffWithComps) && IsSafePassionTrackerDef(effect.def);
        }

        public static void RegisterPassionHediffForTests(HediffDef def)
        {
            if (IsSafePassionTrackerDef(def))
                PreservedPassionHediffs.Add(def);
        }

        public static void ClearForTests()
        {
            PreservedPassionHediffs.Clear();
            installed = false;
            IsBound = false;
        }

        private static void IsClassResourceMarker_Postfix(Hediff effect, ref bool __result)
        {
            if (__result) return;
            if (IsPreservedPassionHediff(effect))
                __result = true;
        }
    }
}
