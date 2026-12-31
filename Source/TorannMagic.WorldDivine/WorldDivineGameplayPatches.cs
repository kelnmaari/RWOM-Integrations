using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using WD = WorldDivine;

namespace TorannMagic.WorldDivine
{
    /// <summary>
    /// Awakens a chance for RWoM mage/fighter recruits in villages with a Mage Tower or Arcane Sanctum.
    /// </summary>
    [HarmonyPatch(typeof(WD.Recruits), nameof(WD.Recruits.Renew))]
    public static class Patch_Recruits_Renew_RWoM
    {
        public static void Postfix(WD.Village village)
        {
            if (village?.candidates == null || village.candidates.Count == 0) return;

            var towerDef = DefDatabase<WD.StructureDef>.GetNamedSilentFail("TM_WD_MageTower");
            var sanctumDef = DefDatabase<WD.StructureDef>.GetNamedSilentFail("TM_WD_ArcaneSanctum");
            bool hasTower = towerDef != null && village.Count(towerDef) > 0;
            bool hasSanctum = sanctumDef != null && village.Count(sanctumDef) > 0;
            if (!hasTower && !hasSanctum) return;

            float chance = hasTower ? 0.45f : 0.25f;
            var pool = BuildClassTraitPool();
            if (pool.Count == 0) return;

            int awakened = 0;
            for (int i = 0; i < village.candidates.Count; i++)
            {
                Pawn candidate = village.candidates[i];
                if (!CanAwaken(candidate)) continue;
                if (Rand.Chance(chance) || (hasTower && awakened == 0 && i == village.candidates.Count - 1))
                {
                    if (TryGrantRandomClassTrait(candidate, pool))
                        awakened++;
                }
            }
        }

        private static bool CanAwaken(Pawn pawn)
        {
            if (pawn?.story?.traits == null || pawn.Dead || pawn.Destroyed) return false;
            if (WorldDivineBootstrap.HasRWoMClass(pawn)) return false;
            TraitDef manaAllergy = DefDatabase<TraitDef>.GetNamedSilentFail("TM_ManaAllergyTD");
            if (manaAllergy != null && pawn.story.traits.HasTrait(manaAllergy)) return false;
            return pawn.RaceProps?.Humanlike == true;
        }

        private static bool IsExcludedRecruitTrait(TraitDef trait)
        {
            if (trait == null) return true;
            string dn = trait.defName;
            return dn == "Undead" || dn == "Lich" || dn == "TM_Possessed" || dn == "TM_Possessor"
                || dn == "TM_Gifted" || dn == "PhysicalProdigy" || dn == "TM_Wanderer" || dn == "TM_Wayfarer";
        }

        private static List<TraitDef> BuildClassTraitPool()
        {
            var result = new List<TraitDef>();
            var magic = TM_Data.EnabledMagicTraits;
            if (magic != null)
            {
                for (int i = 0; i < magic.Count; i++)
                {
                    if (!IsExcludedRecruitTrait(magic[i]) && !result.Contains(magic[i]))
                        result.Add(magic[i]);
                }
            }
            var might = TM_Data.MightTraits;
            if (might != null)
            {
                for (int i = 0; i < might.Count; i++)
                {
                    if (!IsExcludedRecruitTrait(might[i]) && !result.Contains(might[i]))
                        result.Add(might[i]);
                }
            }
            return result;
        }

        private static bool TryGrantRandomClassTrait(Pawn pawn, List<TraitDef> pool)
        {
            TraitDef chosen = pool.RandomElement();
            if (chosen?.degreeDatas == null || chosen.degreeDatas.Count == 0) return false;
            int degree = chosen.degreeDatas[0].degree;
            try
            {
                pawn.story.traits.GainTrait(new Trait(chosen, degree, forced: true));
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Adds balanced recruit silver pricing for RWoM-classed candidates.
    /// </summary>
    [HarmonyPatch(typeof(WD.Recruits), nameof(WD.Recruits.Price))]
    public static class Patch_Recruits_Price_RWoM
    {
        public static void Postfix(Pawn pawn, ref int __result)
        {
            if (pawn == null || !WorldDivineBootstrap.HasRWoMClass(pawn)) return;
            int level = Math.Max(1, WorldDivineBootstrap.GetRWoMClassLevel(pawn));
            __result += 200 + (level - 1) * 45;
        }
    }

    /// <summary>
    /// Adds arcane military strength to WarRoom.Muster for kingdoms operating Mage Towers / Arcane Sanctums.
    /// </summary>
    [HarmonyPatch(typeof(WD.WarRoom), nameof(WD.WarRoom.Muster))]
    public static class Patch_WarRoom_Muster_RWoM
    {
        public static void Postfix(Faction faction, ref float __result)
        {
            if (faction == null || __result <= 0f || Find.WorldObjects == null) return;
            var towerDef = DefDatabase<WD.StructureDef>.GetNamedSilentFail("TM_WD_MageTower");
            var sanctumDef = DefDatabase<WD.StructureDef>.GetNamedSilentFail("TM_WD_ArcaneSanctum");
            if (towerDef == null && sanctumDef == null) return;

            float bonus = 0f;
            var objects = Find.WorldObjects.AllWorldObjects;
            for (int i = 0; i < objects.Count; i++)
            {
                if (objects[i] is WD.Holding holding && holding.Faction == faction && holding.village != null)
                {
                    if (towerDef != null && holding.village.Count(towerDef) > 0)
                        bonus += 0.10f;
                    if (sanctumDef != null && holding.village.Count(sanctumDef) > 0)
                        bonus += 0.05f;
                }
            }
            if (bonus > 0f)
            {
                __result *= 1f + Math.Min(0.50f, bonus);
            }
        }
    }

    /// <summary>
    /// Injects RWoM magical loot (Raw Magicyte, Knowledge Wood, class tomes, mana crystals)
    /// into RWoM-themed WorldDivine secret bases.
    /// </summary>
    [HarmonyPatch(typeof(WD.SecretBases), "Reward")]
    public static class Patch_SecretBases_Reward_RWoM
    {
        public static void Postfix(WD.SecretBaseDef def, ref List<Thing> __result)
        {
            if (def == null || __result == null) return;
            string dn = def.defName;
            if (dn != "TM_WD_MageRuins" && dn != "TM_WD_LeylineVault" && dn != "TM_WD_DarkCovenCamp")
                return;

            TryAddStack(__result, "RawMagicyte", dn == "TM_WD_LeylineVault" ? 75 : 40);
            TryAddStack(__result, "TM_KnowledgeWood", dn == "TM_WD_LeylineVault" ? 60 : 30);

            if (dn == "TM_WD_MageRuins" || dn == "TM_WD_LeylineVault")
            {
                string bookName = WorldDivineBootstrap.ClassBookDefNames.RandomElement();
                TryAddStack(__result, bookName, 1);
            }
            if (dn == "TM_WD_LeylineVault")
            {
                TryAddStack(__result, "TM_ManaCrystal_Pure", 3);
            }
            if (dn == "TM_WD_DarkCovenCamp")
            {
                TryAddStack(__result, "TM_ManaCrystal_Necrotic", 2);
            }
        }

        private static void TryAddStack(List<Thing> list, string defName, int count)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (td == null || count <= 0) return;
            Thing t = ThingMaker.MakeThing(td, td.MadeFromStuff ? GenStuff.DefaultStuffFor(td) : null);
            t.stackCount = Math.Min(count, td.stackLimit);
            list.Add(t);
        }
    }

    /// <summary>
    /// Counts RWoM arcane implants toward the Spacer bionics era challenge.
    /// </summary>
    [HarmonyPatch(typeof(WD.Challenge_Implant), nameof(WD.Challenge_Implant.Amount))]
    public static class Patch_Challenge_Implant_RWoM
    {
        public static void Postfix(WD.EraChallengeDef def, ref float __result)
        {
            if (def == null || __result >= def.count || Find.Maps == null) return;
            int found = 0;
            var maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m].mapPawns?.FreeColonistsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    if (HasArcaneImplant(pawns[i]))
                        found++;
                }
            }
            if (found > __result)
                __result = found;
        }

        private static bool HasArcaneImplant(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                var h = hediffs[i];
                if (h?.def == null) continue;
                if (!WorldDivineBootstrap.IsRWoMDef(h.def)) continue;
                if (h is Hediff_AddedPart || (h.def.defName?.IndexOf("Implant", StringComparison.OrdinalIgnoreCase) >= 0))
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Counts high-tier RWoM armor (sharp armor >= 90% or spacer-tier) toward the Spacer power armor era challenge.
    /// </summary>
    [HarmonyPatch(typeof(WD.Challenge_Armor), nameof(WD.Challenge_Armor.Amount))]
    public static class Patch_Challenge_Armor_RWoM
    {
        public static void Postfix(WD.EraChallengeDef def, ref float __result)
        {
            if (def == null || __result >= def.count || Find.Maps == null) return;
            var maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                var pawns = maps[m].mapPawns?.FreeColonistsSpawned;
                if (pawns == null) continue;
                for (int i = 0; i < pawns.Count; i++)
                {
                    var worn = pawns[i]?.apparel?.WornApparel;
                    if (worn == null) continue;
                    for (int a = 0; a < worn.Count; a++)
                    {
                        var app = worn[a];
                        if (app == null || !WorldDivineBootstrap.IsRWoMThing(app)) continue;
                        if (app.GetStatValue(StatDefOf.ArmorRating_Sharp) >= 0.90f)
                        {
                            __result = Math.Max(__result, 1f);
                            return;
                        }
                    }
                }
            }
        }
    }
}
