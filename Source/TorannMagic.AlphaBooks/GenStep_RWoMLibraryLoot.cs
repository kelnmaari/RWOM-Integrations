using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace TorannMagic.AlphaBooks
{
    public enum LibraryLootPool
    {
        None,
        Scroll,
        TornClassBook,
        FullClassBook,
        RareTome
    }

    /// <summary>
    /// Adds RWoM spell/skill scrolls, torn/full class books, and rare tomes around
    /// Alpha Books ruined library bookcases and book piles.
    /// Kept separate from the vanilla Books category because RWoM scripts/scrolls
    /// are ThingWithComps items rather than Verse.Book instances (BookUtility.MakeBook
    /// would throw if they were placed in the Books category).
    /// TM_Grimoire and TM_CombatManual inherit BookBase/Books and already spawn in
    /// Alpha Books bookcases natively.
    /// </summary>
    public class GenStep_RWoMLibraryLoot : GenStep
    {
        private static readonly HashSet<string> LibraryAnchorDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "ABooks_RuinedBookcase_Filled",
            "ABooks_RuinedBookcase_Small_Filled",
            "ABooks_BookPlinth_ruins",
            "ABooks_BookPile",
            "ABooks_RuinedTable"
        };

        public override int SeedPart => 741928311;

        public override void Generate(Map map, GenStepParams parms)
        {
            if (map?.listerBuildings == null) return;

            float mult = ReadUsefulBookMultiplier();
            if (mult <= 0f) return;

            List<IntVec3> anchors = CollectLibraryAnchors(map);
            if (anchors.Count == 0) return;

            ThingCategoryDef skillBooksCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("TM_SkillBooks");
            ThingCategoryDef scrollsCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("TM_Scrolls");

            var scrolls = new List<ThingDef>();
            var tornBooks = new List<ThingDef>();
            var fullBooks = new List<ThingDef>();
            var rareTomes = new List<ThingDef>();

            var allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef def = allDefs[i];
                switch (ClassifyPool(def, skillBooksCat, scrollsCat))
                {
                    case LibraryLootPool.Scroll:
                        scrolls.Add(def);
                        break;
                    case LibraryLootPool.TornClassBook:
                        tornBooks.Add(def);
                        break;
                    case LibraryLootPool.FullClassBook:
                        fullBooks.Add(def);
                        break;
                    case LibraryLootPool.RareTome:
                        rareTomes.Add(def);
                        break;
                }
            }

            (int scrollCount, int classBookCount, int rareTomeCount) = RollLootCounts(mult);

            SpawnFromPool(map, anchors, scrolls, scrollCount);
            for (int i = 0; i < classBookCount; i++)
            {
                bool pickFull = fullBooks.Count > 0 && (tornBooks.Count == 0 || Rand.Chance(0.30f));
                List<ThingDef> pool = pickFull ? fullBooks : tornBooks;
                SpawnFromPool(map, anchors, pool, 1);
            }
            SpawnFromPool(map, anchors, rareTomes, rareTomeCount);
        }

        public static LibraryLootPool ClassifyPool(ThingDef def, ThingCategoryDef skillBooksCat, ThingCategoryDef scrollsCat)
        {
            if (def == null || string.IsNullOrEmpty(def.defName)) return LibraryLootPool.None;
            if (def.category != ThingCategory.Item) return LibraryLootPool.None;
            if (def.thingClass != null && typeof(Book).IsAssignableFrom(def.thingClass)) return LibraryLootPool.None;

            string name = def.defName;
            if (name == "BookOfQuestion" || name == "BookOfSuperSoldier") return LibraryLootPool.None;

            var cats = def.thingCategories;
            bool inSkillBooks = skillBooksCat != null && cats != null && cats.Contains(skillBooksCat);
            bool inScrolls = scrollsCat != null && cats != null && cats.Contains(scrollsCat);

            if (name == "TM_ScrollOfWildSummoning" || name.StartsWith("TM_CastScroll_", StringComparison.Ordinal))
                return LibraryLootPool.Scroll;

            if (inScrolls)
                return LibraryLootPool.Scroll;

            if (inSkillBooks)
            {
                if (name.StartsWith("Torn_BookOf", StringComparison.Ordinal))
                    return LibraryLootPool.TornClassBook;
                if (name.StartsWith("TM_MasterTome", StringComparison.Ordinal) || name == "TM_SelfWritingTome")
                    return LibraryLootPool.RareTome;
                if (name.StartsWith("BookOf", StringComparison.Ordinal))
                    return LibraryLootPool.FullClassBook;
            }

            return LibraryLootPool.None;
        }

        public static (int scrolls, int classBooks, int rareTomes) RollLootCounts(float multiplier)
        {
            if (multiplier <= 0f) return (0, 0, 0);
            float m = Math.Min(multiplier, 3f);
            int scrolls = Math.Min(8, Math.Max(1, (int)Math.Round(Rand.RangeInclusive(2, 4) * m)));
            int classBooks = Math.Min(4, Math.Max(1, (int)Math.Round(Rand.RangeInclusive(1, 2) * m)));
            float rareChance = Math.Min(0.85f, 0.25f * m);
            int rareTomes = Rand.Chance(rareChance) ? 1 : 0;
            return (scrolls, classBooks, rareTomes);
        }

        private static float ReadUsefulBookMultiplier()
        {
            try
            {
                Type modType = GenTypes.GetTypeInAnyAssembly("AlphaBooks.AlphaBooks_Mod");
                FieldInfo settingsField = modType?.GetField("settings", BindingFlags.Public | BindingFlags.Static);
                object settings = settingsField?.GetValue(null);
                if (settings == null) return 1f;
                FieldInfo multField = settings.GetType().GetField("ABooks_UsefulBookMultiplier", BindingFlags.Public | BindingFlags.Instance);
                if (multField?.GetValue(settings) is float f)
                    return Math.Max(0f, Math.Min(f, 3f));
            }
            catch
            {
                // Fall back to default multiplier if Alpha Books internals change.
            }
            return 1f;
        }

        private static List<IntVec3> CollectLibraryAnchors(Map map)
        {
            var result = new List<IntVec3>();
            var buildings = map.listerBuildings.allBuildingsNonColonist;
            if (buildings == null) return result;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (b?.def?.defName != null && LibraryAnchorDefNames.Contains(b.def.defName))
                    result.Add(b.Position);
            }
            return result;
        }

        private static void SpawnFromPool(Map map, List<IntVec3> anchors, List<ThingDef> pool, int count)
        {
            if (pool == null || pool.Count == 0 || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                ThingDef chosen = pool.RandomElement();
                IntVec3 anchor = anchors.RandomElement();
                if (!CellFinder.TryFindRandomCellNear(anchor, map, 2, c =>
                        c.InBounds(map) && c.Standable(map) && c.GetFirstItem(map) == null && c.GetEdifice(map) == null,
                    out IntVec3 dropCell))
                {
                    dropCell = anchor;
                }

                Thing item = ThingMaker.MakeThing(chosen);
                GenPlace.TryPlaceThing(item, dropCell, map, ThingPlaceMode.Near);
            }
        }
    }
}
