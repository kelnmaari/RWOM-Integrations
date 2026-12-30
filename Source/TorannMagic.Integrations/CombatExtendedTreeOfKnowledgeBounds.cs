using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TorannMagic.ColonyAtlas;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Ensures Combat Extended's BoundsInjector collects and pre-generates bounds for
    /// Plant_TreeOfKnowledge's custom static stage graphics (sprout and bush stages
    /// for both regular and Frost Trees of Knowledge). Without this, CE throws
    /// "Texture 'TreeOfKnowledge_Sprout' was not cached" during line-of-fire checks.
    /// </summary>
    internal static class CombatExtendedTreeOfKnowledgeBounds
    {
        private static readonly string[] TreeStageGraphicFields =
        {
            "sproutGraphic",
            "bushGraphic"
        };

        private static readonly string[] FrostStageGraphicFields =
        {
            "frostSproutGraphic",
            "frostBushGraphic"
        };

        private static Graphic[] treeGraphics;
        private static Graphic[] frostGraphics;
        private static MethodInfo collectGraphicMethod;
        private static MethodInfo boundMapMethod;
        private static object plantGraphicTypeValue;

        internal static void Install(Harmony harmony)
        {
            if (!ModsConfig.IsActive("CETeam.CombatExtended")) return;

            Type boundsInjector = AccessTools.TypeByName("CombatExtended.BoundsInjector");
            Type graphicTypeEnum = AccessTools.TypeByName("CombatExtended.BoundsInjector+GraphicType");
            if (boundsInjector == null || graphicTypeEnum == null) return;

            MethodInfo collectTextures = AccessTools.DeclaredMethod(
                boundsInjector,
                "CollectTextures",
                new[] { typeof(List<PawnKindDef>), typeof(List<ThingDef>) });
            MethodInfo injectPlants = AccessTools.DeclaredMethod(
                boundsInjector,
                "InjectPlants",
                new[] { typeof(ThingDef) });
            collectGraphicMethod = AccessTools.DeclaredMethod(
                boundsInjector,
                "CollectGraphic",
                new[] { typeof(Graphic), typeof(HashSet<Texture2D>) });
            boundMapMethod = AccessTools.DeclaredMethod(
                boundsInjector,
                "BoundMap",
                new[] { typeof(Graphic), graphicTypeEnum });

            if (collectTextures == null || injectPlants == null || collectGraphicMethod == null || boundMapMethod == null)
                return;

            plantGraphicTypeValue = Enum.Parse(graphicTypeEnum, "Plant");

            harmony.Patch(
                collectTextures,
                postfix: new HarmonyMethod(typeof(CombatExtendedTreeOfKnowledgeBounds), nameof(CollectTexturesPostfix)));
            harmony.Patch(
                injectPlants,
                postfix: new HarmonyMethod(typeof(CombatExtendedTreeOfKnowledgeBounds), nameof(InjectPlantsPostfix)));
        }

        private static void EnsureGraphicsCached()
        {
            if (treeGraphics == null)
                treeGraphics = ReadStaticGraphics(TreeStageGraphicFields);
            if (frostGraphics == null)
                frostGraphics = ReadStaticGraphics(FrostStageGraphicFields);
        }

        private static Graphic[] ReadStaticGraphics(string[] fieldNames)
        {
            var list = new List<Graphic>(fieldNames.Length);
            Type plantType = typeof(Plant_TreeOfKnowledge);
            for (int i = 0; i < fieldNames.Length; i++)
            {
                FieldInfo field = AccessTools.Field(plantType, fieldNames[i]);
                if (field?.GetValue(null) is Graphic g && g != BaseContent.BadGraphic)
                    list.Add(g);
            }
            return list.ToArray();
        }

        private static void CollectTexturesPostfix(List<ThingDef> plants, HashSet<Texture2D> __result)
        {
            if (__result == null || plants == null || collectGraphicMethod == null)
                return;

            bool hasTree = false;
            bool hasFrost = false;
            for (int i = 0; i < plants.Count; i++)
            {
                string defName = plants[i]?.defName;
                if (defName == Plant_TreeOfKnowledge.TreeDefName) hasTree = true;
                else if (defName == Plant_TreeOfKnowledge.FrostTreeDefName) hasFrost = true;
                if (hasTree && hasFrost) break;
            }
            if (!hasTree && !hasFrost)
                return;

            EnsureGraphicsCached();
            if (hasTree) CollectArray(treeGraphics, __result);
            if (hasFrost) CollectArray(frostGraphics, __result);
        }

        private static void CollectArray(Graphic[] graphics, HashSet<Texture2D> textures)
        {
            if (graphics == null) return;
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null)
                    collectGraphicMethod.Invoke(null, new object[] { graphics[i], textures });
            }
        }

        private static void InjectPlantsPostfix(ThingDef plantDef)
        {
            if (plantDef == null || boundMapMethod == null || plantGraphicTypeValue == null)
                return;

            Graphic[] graphics = null;
            if (plantDef.defName == Plant_TreeOfKnowledge.TreeDefName) graphics = treeGraphics;
            else if (plantDef.defName == Plant_TreeOfKnowledge.FrostTreeDefName) graphics = frostGraphics;
            if (graphics == null) return;

            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g == null) continue;
                try
                {
                    boundMapMethod.Invoke(null, new object[] { g, plantGraphicTypeValue });
                }
                catch (Exception ex)
                {
                    Log.Warning("[RWoM Integrations] Failed to pre-generate CE bounds for " + plantDef.defName + " (" + g.path + "): " + ex.Message);
                }
            }
        }
    }
}
