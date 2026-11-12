using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    public enum SpellLabelMode { Original, SpellName, SpellNameAndId }

    public class IntegrationSettings : ModSettings
    {
        public static IntegrationSettings Current = new IntegrationSettings();
        public SpellLabelMode labelMode;
        public bool searchSpellNames = true;
        public bool searchDefNames = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref labelMode, "gizmoFinderLabelMode", SpellLabelMode.Original);
            Scribe_Values.Look(ref searchSpellNames, "gizmoFinderSearchSpellNames", true);
            Scribe_Values.Look(ref searchDefNames, "gizmoFinderSearchDefNames", true);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && (labelMode < SpellLabelMode.Original || labelMode > SpellLabelMode.SpellNameAndId))
                labelMode = SpellLabelMode.Original;
        }
    }

    public class IntegrationMod : Mod
    {
        public IntegrationMod(ModContentPack content) : base(content)
            => IntegrationSettings.Current = GetSettings<IntegrationSettings>();

        public override string SettingsCategory() => "RWoM Integrations";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.Label("Gizmo Finder");
            list.GapLine();
            if (!GizmoFinderAdapter.Available())
            {
                list.Label("RWOMI_FinderUnavailable".Translate());
                list.End();
                return;
            }
            var settings = IntegrationSettings.Current;
            list.Label("RWOMI_FinderDescription".Translate());
            list.Gap();
            if (list.ButtonText("RWOMI_FinderLabel".Translate() + ": " + LabelFor(settings.labelMode)))
            {
                var options = new List<FloatMenuOption>();
                foreach (SpellLabelMode mode in new[] { SpellLabelMode.Original, SpellLabelMode.SpellName, SpellLabelMode.SpellNameAndId })
                {
                    var selected = mode;
                    options.Add(new FloatMenuOption(LabelFor(mode), () => settings.labelMode = selected));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            list.CheckboxLabeled("RWOMI_FinderSpellNames".Translate(), ref settings.searchSpellNames);
            list.CheckboxLabeled("RWOMI_FinderDefNames".Translate(), ref settings.searchDefNames);
            list.Gap();
            list.Label("RWOMI_FinderSearchNote".Translate());
            list.End();
        }

        private static string LabelFor(SpellLabelMode mode) => ("RWOMI_FinderMode_" + mode).Translate();
    }
}
