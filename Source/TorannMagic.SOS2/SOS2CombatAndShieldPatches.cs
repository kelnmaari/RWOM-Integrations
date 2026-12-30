using System.Collections.Generic;
using HarmonyLib;
using SaveOurShip2;
using TorannMagic.Odyssey;
using UnityEngine;
using Verse;

namespace TorannMagic.SOS2
{
    /// <summary>
    /// Stage 2: Combat & shield bridge between RWoM's Magical Combat Shield and SOS2's
    /// ship-to-ship projectiles / heat shields. Prevents double interception and guards
    /// heat generation against NaN/Infinity/negative values from modded magic projectiles.
    /// </summary>
    public sealed class SOS2ShieldProjectileAdapter : IMagicalShieldProjectileAdapter
    {
        public bool Matches(Projectile projectile) => projectile is Projectile_ExplosiveShip;

        public bool AlreadyIntercepted(Projectile projectile)
            => projectile == null || projectile.Destroyed || SOS2Bootstrap.WasInterceptedByMagicShield(projectile);

        public IMagicalShieldInterception Plan(
            Projectile projectile,
            MapComponent_MagicalCombat field,
            Vector3 crossing,
            List<Vector3> centers)
        {
            if (projectile is not Projectile_ExplosiveShip shipProj || shipProj.Destroyed)
                return null;

            float dmg = shipProj.DamageAmount;
            if (float.IsNaN(dmg) || float.IsInfinity(dmg) || dmg <= 0f)
                return null;

            return new Receipt(shipProj, dmg);
        }

        private sealed class Receipt : IMagicalShieldInterception
        {
            private readonly Projectile_ExplosiveShip projectile;
            private bool committed;

            public float Damage { get; }
            public bool CanCommit => !committed && projectile != null && !projectile.Destroyed && !SOS2Bootstrap.WasInterceptedByMagicShield(projectile);

            public Receipt(Projectile_ExplosiveShip projectile, float damage)
            {
                this.projectile = projectile;
                Damage = damage;
            }

            public void Commit()
            {
                if (committed || projectile == null) return;
                committed = true;
                SOS2Bootstrap.MarkInterceptedByMagicShield(projectile);
                if (!projectile.Destroyed)
                    projectile.Destroy(DestroyMode.Vanish);
            }
        }
    }

    [HarmonyPatch(typeof(CompShipHeatShield), nameof(CompShipHeatShield.HitShield))]
    public static class SOS2HeatShieldDedupPatch
    {
        public static bool Prefix(Projectile proj)
        {
            if (proj == null || proj.Destroyed || SOS2Bootstrap.WasInterceptedByMagicShield(proj))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(CompShipHeatShield), nameof(CompShipHeatShield.CalcHeatGenerated))]
    public static class SOS2HeatShieldCalcGuardPatch
    {
        public static void Postfix(ref float __result)
        {
            if (float.IsNaN(__result) || float.IsInfinity(__result) || __result < 0f)
                __result = 0f;
        }
    }
}
