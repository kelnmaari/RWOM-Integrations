using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.AetherFlow;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional zero-dependency bridge for One with Death (6224Y.OneWithDeath).
    /// Registers OWD undead mutants, hediffs, and summoned bone races so they receive
    /// Necrotic Aether mending and immunity without modifying global TM_Calc.IsUndead.
    /// </summary>
    public static class OneWithDeathAdapter
    {
        private static bool installed;

        private static readonly HashSet<string> HediffDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "OWD_Undead",
            "UndeadChampion",
            "UndeadOverseer",
            "OWD_UndeadCreature",
            "OWD_Hediff_LesserUndead"
        };

        private static readonly HashSet<string> MutantDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "OWD_Shambler",
            "OWD_Undead_Base",
            "OWD_Lich"
        };

        private static readonly HashSet<string> RaceDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "OWD_LesserUndead",
            "OWD_LesserUndead_Turret"
        };

        public static bool IsBound { get; private set; }

        public static void Install()
        {
            if (installed) return;
            installed = true;

            bool present = ModsConfig.IsActive("6224Y.OneWithDeath")
                || DefDatabase<HediffDef>.GetNamedSilentFail("OWD_Undead") != null
                || DefDatabase<MutantDef>.GetNamedSilentFail("OWD_Undead_Base") != null;
            if (!present) return;

            MapComponent_AetherFlow.RegisterExternalNecroticUndeadProvider(IsOneWithDeathUndead);
            IsBound = true;
            Log.Message("[RWoM Integrations] Linked Necrotic Aether mending with One with Death undead.");
        }

        public static bool IsOneWithDeathUndead(Pawn pawn)
        {
            if (pawn == null) return false;
            string mutantDef = pawn.mutant?.Def?.defName;
            if (mutantDef != null && MutantDefs.Contains(mutantDef)) return true;
            string raceDef = pawn.def?.defName;
            if (raceDef != null && RaceDefs.Contains(raceDef)) return true;
            var hediffs = pawn.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    string dn = hediffs[i]?.def?.defName;
                    if (dn != null && HediffDefs.Contains(dn))
                        return true;
                }
            }
            return false;
        }
    }
}
