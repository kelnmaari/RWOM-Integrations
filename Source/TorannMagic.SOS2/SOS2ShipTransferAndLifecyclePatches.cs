using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using SaveOurShip2;
using TorannMagic.AetherFlow;
using TorannMagic.Odyssey;
using Verse;

namespace TorannMagic.SOS2
{
    /// <summary>
    /// Stage 3: Ship launch, ship-to-ship transfer, derelict removal, and New Game+ safety.
    /// Keeps RWoM comp caches, Aether Flow topology, and Mana Network caches coherent across
    /// map transitions without mutating saved class/progression/spirit ownership.
    /// </summary>
    public static class SOS2TransferSync
    {
        private static readonly MethodInfo MarkTopologyDirtyMethod =
            AccessTools.Method(typeof(MapComponent_AetherFlow), "MarkFullTopologyDirty");
        private static readonly FieldInfo LiveNodesField =
            AccessTools.Field(typeof(MapComponent_ManaNetwork), "liveNodes");

        public static void RefreshMapAfterShipTransfer(Map map)
        {
            if (map == null) return;
            try
            {
                var pawns = map.mapPawns?.AllPawnsSpawned;
                if (pawns != null)
                {
                    for (int i = 0; i < pawns.Count; i++)
                    {
                        Pawn p = pawns[i];
                        if (p != null)
                            TM_Calc.InvalidateCompCache(p);
                    }
                }

                var aether = map.GetComponent<MapComponent_AetherFlow>();
                if (aether != null)
                {
                    if (MarkTopologyDirtyMethod != null)
                        MarkTopologyDirtyMethod.Invoke(aether, null);
                }

                var manaNet = map.GetComponent<MapComponent_ManaNetwork>();
                if (manaNet != null && LiveNodesField != null)
                    LiveNodesField.SetValue(manaNet, null);
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(ShipInteriorMod2), nameof(ShipInteriorMod2.MoveShip))]
    public static class SOS2MoveShipPostfixPatch
    {
        public static void Postfix(Map targetMap)
        {
            SOS2TransferSync.RefreshMapAfterShipTransfer(targetMap);
        }
    }

    [HarmonyPatch(typeof(ShipInteriorMod2), nameof(ShipInteriorMod2.RemoveShipOrArea))]
    public static class SOS2RemoveShipOrAreaPrefixPatch
    {
        public static void Prefix(Map map)
        {
            if (map?.mapPawns?.AllPawnsSpawned == null) return;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null)
                    TM_Calc.InvalidateCompCache(p);
            }
        }
    }

    [HarmonyPatch(typeof(ShipWorldComp), nameof(ShipWorldComp.NotifyLaunch))]
    public static class SOS2NotifyLaunchPostfixPatch
    {
        public static void Postfix()
        {
            var maps = Find.Maps;
            if (maps == null) return;
            for (int i = 0; i < maps.Count; i++)
            {
                if (SOS2Bootstrap.IsSOS2SpaceMap(maps[i]))
                    SOS2TransferSync.RefreshMapAfterShipTransfer(maps[i]);
            }
        }
    }
}
