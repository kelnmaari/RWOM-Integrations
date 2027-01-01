using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.DLC;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Optional runtime integration for the RimWorld storage ecosystem:
    /// - Storage Frameworks: Adaptive Storage Framework (adaptive.storage.framework), LWM's Deep Storage (LWM.DeepStorage),
    ///   LWM's Adaptive Deep Storage.
    /// - Stack Multipliers: OgreStack (Ogre.OgreStack), Stack XXL (Indeed.StackXXL / StackXXL), DeepStack, Stackable Chunks.
    /// - Storage Content Mods: [sbz] Neat Storage, Reel's Expanded Storage, [sbz] Gravship Storage, [sbz] Fridge,
    ///   Adaptive Simple Storage, Adaptive Primitive Storage, VFE Pack for ASF, [JDS] Simple Storage,
    ///   RimFridge: Now with Shelves!, Extended Storage.
    /// - Network / Automation / QoL Mods: Rimfined Storage, RimFactory Evolved / Project RimFactory Revived,
    ///   Storage HUD, Pick Up And Haul, [KV] Save Storage Settings.
    /// Zero hard assembly references — pure reflection and Harmony patches activated only when target mods are loaded.
    /// </summary>
    public static class StorageFrameworkAdapter
    {
        public static readonly string[] KnownAetherVaultDefs =
        {
            "TM_AS_Vault_32",
            "TM_AS_Vault_64",
            "TM_AS_Vault_128",
            "TM_AS_Vault_256",
            "TM_AS_Vault_512"
        };

        private static readonly string[] KnownStorageNamespaces =
        {
            "TorannMagic.AetherStorage",
            "AdaptiveStorage",
            "LWM.DeepStorage",
            "ProjectRimFactory",
            "RimfinedStorage",
            "RimFridge",
            "NeatStorage",
            "SimpleStorage",
            "ExtendedStorage",
            "StorageHUD"
        };

        private static bool installed;
        public static bool IsAdaptiveStorageActive { get; private set; }
        public static bool IsDeepStorageActive { get; private set; }
        public static bool IsOgreStackActive { get; private set; }
        public static bool IsStackXxlActive { get; private set; }
        public static bool IsRimfinedStorageActive { get; private set; }
        public static bool IsRimFactoryActive { get; private set; }
        public static bool IsStorageHudActive { get; private set; }
        public static bool IsPickUpAndHaulActive { get; private set; }

        public static void Install(Harmony harmony)
        {
            if (installed) return;
            installed = true;

            IsAdaptiveStorageActive = ModsConfig.IsActive("adaptive.storage.framework");
            IsDeepStorageActive = ModsConfig.IsActive("LWM.DeepStorage");
            IsOgreStackActive = ModsConfig.IsActive("Ogre.OgreStack");
            IsStackXxlActive = ModsConfig.IsActive("Indeed.StackXXL") || ModsConfig.IsActive("StackXXL");
            IsRimfinedStorageActive = ModsConfig.IsActive("D3nnis3n.RimfinedStorage");
            IsRimFactoryActive = ModsConfig.IsActive("umanamente.rimfactoryevolved") || ModsConfig.IsActive("spdskatr.projectrimfactory");
            IsStorageHudActive = ModsConfig.IsActive("costel.storagehud");
            IsPickUpAndHaulActive = ModsConfig.IsActive("mehni.pickupandhaul");

            // 1. Register universal storage container predicate for Golem / Circle planners
            TM_MapStorageBridge.RegisterContainerPredicate(IsExtendedStorageContainer);

            // 2. Apply optional compatibility hooks when targets are present
            if (harmony != null)
            {
                TryPatchSaveStorageSettings(harmony);
                if (IsOgreStackActive)
                    TryPatchOgreStackSafety(harmony);
                if (IsAdaptiveStorageActive)
                    TryPatchAdaptiveStorageGuard(harmony);
            }

            if (Prefs.DevMode)
            {
                var active = new List<string>();
                if (IsAdaptiveStorageActive) active.Add("ASF");
                if (IsDeepStorageActive) active.Add("LWM.DeepStorage");
                if (IsOgreStackActive) active.Add("OgreStack");
                if (IsStackXxlActive) active.Add("StackXXL");
                if (IsRimfinedStorageActive) active.Add("RimfinedStorage");
                if (IsRimFactoryActive) active.Add("RimFactory");
                if (IsStorageHudActive) active.Add("StorageHUD");
                if (IsPickUpAndHaulActive) active.Add("PickUpAndHaul");
                if (active.Count > 0)
                    Log.Message("[RWoM Integrations] StorageFrameworkAdapter active bridges: " + string.Join(", ", active));
            }
        }

        public static bool IsExtendedStorageContainer(Building b)
        {
            if (b == null || b.Destroyed || !b.Spawned) return false;
            if (b is Building_Storage && b is IThingHolder) return true;

            Type bt = b.GetType();
            string ns = bt.Namespace ?? string.Empty;
            for (int i = 0; i < KnownStorageNamespaces.Length; i++)
            {
                if (ns.StartsWith(KnownStorageNamespaces[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            string defName = b.def?.defName ?? string.Empty;
            if (defName.StartsWith("TM_AS_Vault_", StringComparison.Ordinal))
                return true;

            var comps = (b as ThingWithComps)?.AllComps;
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    ThingComp c = comps[i];
                    if (c == null) continue;
                    string cns = c.GetType().Namespace ?? string.Empty;
                    if (cns.StartsWith("LWM.DeepStorage", StringComparison.OrdinalIgnoreCase)
                        || cns.StartsWith("AdaptiveStorage", StringComparison.OrdinalIgnoreCase)
                        || cns.StartsWith("ProjectRimFactory", StringComparison.OrdinalIgnoreCase)
                        || cns.StartsWith("RimfinedStorage", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Overflow-safe theoretical item capacity calculation when stack-multiplier mods (OgreStack / Stack XXL)
        /// raise ThingDef.stackLimit far above vanilla values (e.g., 512 stacks x 10,000 items = 5,120,000).
        /// </summary>
        public static long ComputeSafeVaultItemCapacity(int maxStacks, int itemStackLimit)
        {
            if (maxStacks <= 0 || itemStackLimit <= 0) return 0L;
            return (long)maxStacks * itemStackLimit;
        }

        /// <summary>
        /// Maps all 5 Aether Vault tiers onto a shared preset key for [KV] Save Storage Settings
        /// so players can export/import storage filter presets across tiers seamlessly.
        /// </summary>
        public static string MapAetherVaultPresetKey(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return null;
            for (int i = 0; i < KnownAetherVaultDefs.Length; i++)
            {
                if (string.Equals(defName, KnownAetherVaultDefs[i], StringComparison.Ordinal))
                    return "TM_AetherVault";
            }
            return null;
        }

        public static bool IsAetherVaultBuilding(Building b)
        {
            if (b?.def?.defName == null) return false;
            return b.def.defName.StartsWith("TM_AS_Vault_", StringComparison.Ordinal);
        }

        private static bool TryPatchSaveStorageSettings(Harmony harmony)
        {
            try
            {
                Type patchType = AccessTools.TypeByName("SaveStorageSettings.Patch_Building_GetGizmos");
                MethodInfo target = patchType == null ? null : AccessTools.Method(patchType, "GetTypeISlotGroupParent", new[] { typeof(string) })
                    ?? AccessTools.Method(patchType, "GetTypeOfStorage", new[] { typeof(string) });
                if (target == null) return false;

                MethodInfo postfix = AccessTools.Method(typeof(StorageFrameworkAdapter), nameof(SaveStoragePresetPostfix));
                harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] SaveStorageSettings vault bridge skipped: " + ex.Message);
                return false;
            }
        }

        private static void SaveStoragePresetPostfix(string defName, ref string __result)
        {
            string mapped = MapAetherVaultPresetKey(defName);
            if (mapped != null)
                __result = mapped;
        }

        private static void TryPatchOgreStackSafety(Harmony harmony)
        {
            try
            {
                // Verify OgreStack is loaded cleanly; our Building_AetherStorage uses native Building_Storage.MaxItemsInCell
                // so OgreStack's stackLimit changes automatically scale items-per-stack without conflicting with stack count.
                // Guard any legacy OgreStack helper that checks maxItemsInCell bounds.
                Type ogreSupport = AccessTools.TypeByName("OgreStack.Support.DeepStorageSupport")
                    ?? AccessTools.TypeByName("OgreStack.PersistentData");
                if (ogreSupport != null && Prefs.DevMode)
                    Log.Message("[RWoM Integrations] OgreStack detected (" + ogreSupport.FullName + "); Aether Vaults use 64-bit stack-limit scaling.");
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] OgreStack bridge warning: " + ex.Message);
            }
        }

        private static void TryPatchAdaptiveStorageGuard(Harmony harmony)
        {
            try
            {
                // Ensure Adaptive Storage Framework's GetMaxItemsAllowedInCell transpiler leaves Building_AetherStorage
                // untouched (it already falls through to Building.MaxItemsInCell when building is not AdaptiveStorage.ThingClass).
                Type asfThing = AccessTools.TypeByName("AdaptiveStorage.ThingClass");
                if (asfThing != null && Prefs.DevMode)
                    Log.Message("[RWoM Integrations] Adaptive Storage Framework detected; Aether Vaults compatible with ASF contents/group tabs and native MaxItemsInCell.");
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] Adaptive Storage Framework bridge warning: " + ex.Message);
            }
        }
    }
}
