using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Core;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Reports external Harmony patches on key bill/work-menu methods inside the
    /// RWoM "Check workers" diagnostic dialog so modpack conflicts are visible
    /// without guessing or digging through truncated logs.
    /// </summary>
    public sealed class BenchDiagnosticsIntegration : IBenchHookReporter
    {
        private static BenchDiagnosticsIntegration instance;

        public string Id => "rwom.integrations.bill-hooks";

        public static void Install()
        {
            if (instance != null) return;
            instance = new BenchDiagnosticsIntegration();
            BenchWorkerDiagnostics.RegisterHookReporter(instance);
        }

        public void CollectHooks(Thing bench, List<string> lines)
        {
            AddHookLine(lines, "ForbidUtility.IsForbidden",
                AccessTools.Method(typeof(ForbidUtility), nameof(ForbidUtility.IsForbidden), new[] { typeof(Thing), typeof(Pawn) }));
            AddHookLine(lines, "BillStack.AnyShouldDoNow",
                AccessTools.PropertyGetter(typeof(BillStack), nameof(BillStack.AnyShouldDoNow)));
            AddHookLine(lines, "Building_WorkTable.UsableForBillsAfterFueling",
                AccessTools.Method(typeof(Building_WorkTable), nameof(Building_WorkTable.UsableForBillsAfterFueling)));
            AddHookLine(lines, "Bill.PawnAllowedToStartAnew",
                AccessTools.Method(typeof(Bill), nameof(Bill.PawnAllowedToStartAnew), new[] { typeof(Pawn) }));
            AddHookLine(lines, "WorkGiver_DoMagicBill.JobOnThing",
                AccessTools.Method(typeof(WorkGiver_DoMagicBill), nameof(WorkGiver_DoMagicBill.JobOnThing), new[] { typeof(Pawn), typeof(Thing), typeof(bool) }));
            AddHookLine(lines, "FloatMenuOptionProvider_WorkGivers.GetWorkGiverOption",
                AccessTools.Method(typeof(FloatMenuOptionProvider_WorkGivers), "GetWorkGiverOption"));
        }

        private static void AddHookLine(List<string> lines, string label, MethodBase method)
        {
            if (method == null) return;
            Patches info = Harmony.GetPatchInfo(method);
            if (info == null) return;

            var owners = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectOwners(info.Prefixes, owners);
            CollectOwners(info.Postfixes, owners);
            CollectOwners(info.Transpilers, owners);
            CollectOwners(info.Finalizers, owners);

            if (owners.Count > 0)
                lines.Add(label + ": " + string.Join(", ", owners));
        }

        private static void CollectOwners(ICollection<Patch> patches, SortedSet<string> owners)
        {
            if (patches == null) return;
            foreach (Patch p in patches)
            {
                if (!string.IsNullOrEmpty(p?.owner))
                    owners.Add(p.owner);
            }
        }
    }
}
