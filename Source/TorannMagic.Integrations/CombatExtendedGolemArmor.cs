using System;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.Integrations
{
    internal static class CombatExtendedGolemArmor
    {
        internal static void Install()
        {
            if (ModsConfig.IsActive("CETeam.CombatExtended"))
                LongEventHandler.ExecuteWhenFinished(ConvertUpgradeArmor);
        }

        private static void ConvertUpgradeArmor()
        {
            var offsets = DefDatabase<TM_GolemUpgradeDef>.AllDefsListForReading
                .Where(upgrade => upgrade.modContentPack != null && upgrade.hediff != null &&
                    upgrade.modContentPack == upgrade.hediff.modContentPack &&
                    string.Equals(upgrade.modContentPack.PackageId, "torann.arimworldofmagic", StringComparison.OrdinalIgnoreCase))
                .Select(upgrade => upgrade.hediff).Distinct()
                .SelectMany(hediff => hediff.stages ?? Enumerable.Empty<HediffStage>())
                .SelectMany(stage => stage.statOffsets ?? Enumerable.Empty<StatModifier>()).Distinct();

            foreach (var offset in offsets)
            {
                // Use the slope of the same CE race armor curves as GolemCombat.xml for incremental protection.
                if (offset.stat == StatDefOf.ArmorRating_Sharp) offset.value *= 19f / 1.8f;
                if (offset.stat == StatDefOf.ArmorRating_Blunt) offset.value *= 38f / 1.8f;
            }
        }
    }
}
