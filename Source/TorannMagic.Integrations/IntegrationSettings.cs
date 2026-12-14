using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    public enum SpellLabelMode { Original, SpellName, SpellNameAndId }

    public partial class IntegrationSettings : ModSettings
    {
        public static IntegrationSettings Current = new IntegrationSettings();
        public SpellLabelMode labelMode;
        public bool searchSpellNames = true;
        public bool searchDefNames = true;

        public override void ExposeData()
        {
            ExposeWeaponCategories();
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
        {
            LegacyNameAlias.Install(new HarmonyLib.Harmony("huginn.rwom.integrations.legacy-name"));
            IntegrationSettings.Current = GetSettings<IntegrationSettings>();
        }

        public override string SettingsCategory() => "RWoM Integrations";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);
            list.Label("RWOMI_WeaponTitle".Translate());
            list.GapLine();
            list.Label("RWOMI_WeaponSettingsDescription".Translate());
            list.Gap();
            var openWeapons = list.GetRect(36f);
            if (Widgets.ButtonText(openWeapons, "RWOMI_WeaponOpen".Translate())) Window_WeaponSpecialization.Open();
            TooltipHandler.TipRegion(openWeapons, "RWOMI_WeaponOpenTip".Translate());
            list.Gap(20f);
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
            var finderLabel = list.GetRect(32f);
            if (Widgets.ButtonText(finderLabel, "RWOMI_FinderLabel".Translate() + ": " + LabelFor(settings.labelMode)))
            {
                var options = new List<FloatMenuOption>();
                foreach (SpellLabelMode mode in new[] { SpellLabelMode.Original, SpellLabelMode.SpellName, SpellLabelMode.SpellNameAndId })
                {
                    var selected = mode;
                    options.Add(new FloatMenuOption(LabelFor(mode), () => settings.labelMode = selected)
                    { tooltip = new TipSignal("RWOMI_FinderLabelTip".Translate()) });
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            TooltipHandler.TipRegion(finderLabel, "RWOMI_FinderLabelTip".Translate());
            list.Gap(4f);
            list.CheckboxLabeled("RWOMI_FinderSpellNames".Translate(), ref settings.searchSpellNames, "RWOMI_FinderSpellNamesTip".Translate());
            list.CheckboxLabeled("RWOMI_FinderDefNames".Translate(), ref settings.searchDefNames, "RWOMI_FinderDefNamesTip".Translate());
            list.Gap();
            list.Label("RWOMI_FinderSearchNote".Translate());
            list.End();
        }

        private static string LabelFor(SpellLabelMode mode) => ("RWOMI_FinderMode_" + mode).Translate();
    }
}
