using HarmonyLib;
using RimWorld;
using TorannMagic.Ideology;
using Verse;

namespace TorannMagic.SOS2
{
    /// <summary>
    /// Stage 4: Hologram and Archotech Spore safety for RWoM rituals, class initiation,
    /// and necromantic/spirit effects. Disconnected holograms cannot receive bestowed classes
    /// or be soul-bound while offline.
    /// </summary>
    [HarmonyPatch(typeof(TM_RitualRoleGiftedInspired), nameof(TM_RitualRoleGiftedInspired.AppliesToPawn))]
    public static class SOS2RitualRoleHologramGuardPatch
    {
        public static void Postfix(Pawn p, ref bool __result, ref string reason, bool skipReason)
        {
            if (!__result || p == null) return;
            if (SOS2Bootstrap.IsSOS2HologramDisconnected(p))
            {
                __result = false;
                if (!skipReason)
                    reason = "TM_SOS2_DisconnectedHologram".Translate(p.LabelShort);
            }
        }
    }

    [HarmonyPatch(typeof(JobDriver_BestowClass), nameof(JobDriver_BestowClass.BestowClass))]
    public static class SOS2BestowClassHologramGuardPatch
    {
        public static bool Prefix(Pawn pawn)
        {
            if (pawn != null && SOS2Bootstrap.IsSOS2HologramDisconnected(pawn))
                return false;
            return true;
        }
    }
}
