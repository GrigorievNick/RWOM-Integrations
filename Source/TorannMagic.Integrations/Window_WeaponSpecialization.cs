using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using TorannMagic.ClassProgression;
using TorannMagic.Utils;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    // Definition-only browser. Only explicit category/reset actions write settings;
    // simulation controls never create things, touch pawns, or save game data.
    public sealed class Window_WeaponSpecialization : Window
    {
        private string search = "";
        private string modId;
        private WeaponSpecializationEntry selected;
        private string school = "TM_PistolSpec";
        private int rank;
        private int verbIndex;
        private readonly List<WeaponSpecializationEntry> entries;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private float detailHeight = 1200f;
        private static readonly Color Gold = TMIsekaiUI.LabelGold;
        private static readonly Color Border = TMIsekaiUI.HeaderGold;
        private static readonly string[] Schools = { "TM_PistolSpec", "TM_RifleSpec", "TM_ShotgunSpec" };

        public override Vector2 InitialSize => new Vector2(
            Mathf.Max(1f, Mathf.Min(1180f, UI.screenWidth - 24f)),
            Mathf.Max(1f, Mathf.Min(850f, UI.screenHeight - 24f)));

        public Window_WeaponSpecialization()
        {
            doCloseX = false;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnAccept = false;
            closeOnCancel = true;
            entries = WeaponSpecializationCatalog.Entries();
            selected = entries.FirstOrDefault();
            rank = SuperSoldierWeapons.MaxPowerRank(school);
            SelectVerb();
        }

        public static void Open()
        {
            if (!Find.WindowStack.Windows.OfType<Window_WeaponSpecialization>().Any())
                Find.WindowStack.Add(new Window_WeaponSpecialization());
        }

        public override void DoWindowContents(Rect rect)
        {
            var font = Text.Font;
            var anchor = Text.Anchor;
            var wrap = Text.WordWrap;
            var color = GUI.color;
            var enabled = GUI.enabled;
            try
            {
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = true;
                Panel(rect);
                Text.Font = GameFont.Medium;
                GoldLabel(new Rect(16f, 10f, rect.width - 32f, 36f), "RWOMI_WeaponTitle".Translate());
                Text.Font = GameFont.Small;
                string intro = "RWOMI_WeaponWindowDescription".Translate();
                float introHeight = Text.CalcHeight(intro, rect.width - 32f);
                Widgets.Label(new Rect(16f, 52f, rect.width - 32f, introHeight), intro);
                float top = 62f + introHeight;
                float side = Mathf.Clamp(rect.width * .32f, 260f, 350f);
                float bodyHeight = Mathf.Max(50f, rect.height - top - 58f);
                DrawCatalog(new Rect(12f, top, side, bodyHeight));
                DrawDetails(new Rect(side + 24f, top, Mathf.Max(1f, rect.width - side - 36f), bodyHeight));
                var close = new Rect(rect.width - 156f, rect.height - 43f, 140f, 30f);
                if (Widgets.ButtonText(close, "Close".Translate())) Close();
                TooltipHandler.TipRegion(close, "RWOMI_WeaponCloseTip".Translate());
            }
            finally
            {
                GUI.enabled = enabled;
                GUI.color = color;
                Text.Font = font;
                Text.Anchor = anchor;
                Text.WordWrap = wrap;
            }
        }

        private static void Panel(Rect rect)
        {
            TMIsekaiUI.Panel(rect, Border, Gold);
        }

        private static void GoldLabel(Rect rect, string text)
        {
            var color = GUI.color;
            GUI.color = Gold;
            Widgets.Label(rect, text);
            GUI.color = color;
        }

        private static bool Button(Rect rect, string text, string tip, bool enabled = true)
        {
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && enabled;
                clicked = Widgets.ButtonText(rect, text);
            }
            finally { GUI.enabled = previous; }
            TooltipHandler.TipRegion(rect, tip);
            return clicked;
        }

        private static FloatMenuOption Option(string label, Action action, string tip)
        {
            return new FloatMenuOption(label, action) { tooltip = new TipSignal(tip) };
        }

        private void DrawCatalog(Rect rect)
        {
            Panel(rect);
            rect = rect.ContractedBy(10f);
            GoldLabel(new Rect(rect.x, rect.y, rect.width, 24f), "RWOMI_WeaponSearch".Translate());
            var searchRect = new Rect(rect.x, rect.y + 28f, rect.width, 30f);
            string nextSearch = Widgets.TextField(searchRect, search);
            TooltipHandler.TipRegion(searchRect, "RWOMI_WeaponSearchTip".Translate());
            if (search != nextSearch) { search = nextSearch; listScroll = Vector2.zero; }
            string modLabel = modId == null ? "RWOMI_WeaponAllMods".Translate().ToString()
                : entries.FirstOrDefault(e => e.ModId == modId)?.ModName ?? modId;
            var modRect = new Rect(rect.x, rect.y + 64f, rect.width, 32f);
            if (Button(modRect, "RWOMI_WeaponMod".Translate() + ": " + modLabel.Truncate(rect.width - 70f),
                "RWOMI_WeaponModTip".Translate() + "\n" + modLabel))
            {
                var options = new List<FloatMenuOption>
                {
                    Option("RWOMI_WeaponAllMods".Translate(), () => ChangeMod(null), "RWOMI_WeaponModTip".Translate())
                };
                foreach (var mod in entries.GroupBy(e => e.ModId).Select(g => g.First()).OrderBy(e => e.ModName))
                {
                    string id = mod.ModId;
                    options.Add(Option(mod.ModName, () => ChangeMod(id), mod.ModName + "\n" + mod.ModId));
                }
                Find.WindowStack.Add(new FloatMenu(options));
            }
            var filtered = WeaponSpecializationCatalog.Filter(entries, search, modId);
            if (selected == null || !filtered.Contains(selected))
            {
                selected = filtered.FirstOrDefault();
                detailScroll = Vector2.zero;
                SelectVerb();
            }
            Widgets.Label(new Rect(rect.x, rect.y + 104f, rect.width, 25f), "RWOMI_WeaponCount".Translate(filtered.Count));
            var viewport = new Rect(rect.x, rect.y + 135f, rect.width, Mathf.Max(1f, rect.height - 135f));
            var view = new Rect(0f, 0f, Mathf.Max(1f, viewport.width - 18f), Mathf.Max(viewport.height, filtered.Count * 54f));
            TooltipHandler.TipRegion(viewport, "RWOMI_WeaponListTip".Translate());
            Widgets.BeginScrollView(viewport, ref listScroll, view);
            try
            {
                if (filtered.Count == 0)
                    Widgets.Label(new Rect(4f, 4f, view.width - 8f, 80f), "RWOMI_WeaponNoResults".Translate());
                for (int i = 0; i < filtered.Count; i++)
                {
                    var entry = filtered[i];
                    var row = new Rect(0f, i * 54f, view.width, 50f);
                    if (entry == selected) Widgets.DrawBoxSolid(row, new Color(.24f, .19f, .10f, .8f));
                    Widgets.DrawHighlightIfMouseover(row);
                    Widgets.Label(new Rect(6f, row.y + 2f, row.width - 12f, 24f), entry.Label.Truncate(row.width - 12f));
                    var font = Text.Font;
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(new Rect(6f, row.y + 26f, row.width - 12f, 22f), entry.ModName.Truncate(row.width - 12f));
                    Text.Font = font;
                    if (Widgets.ButtonInvisible(row))
                    {
                        selected = entry;
                        detailScroll = Vector2.zero;
                        SelectVerb();
                    }
                    TooltipHandler.TipRegion(row, entry.Label + "\n" + entry.DefName + "\n" + entry.ModName + " (" + entry.ModId + ")\n\n" + "RWOMI_WeaponSelectTip".Translate());
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        private void ChangeMod(string id)
        {
            modId = id;
            listScroll = Vector2.zero;
        }

        private List<int> VerbIndices()
        {
            var verbs = selected?.Definition?.Verbs;
            var indices = new List<int>();
            if (verbs != null)
                for (int i = 0; i < verbs.Count; i++)
                    if (verbs[i]?.verbClass != null && !verbs[i].IsMeleeAttack) indices.Add(i);
            return indices;
        }

        private void SelectVerb()
        {
            verbIndex = VerbIndices().FirstOrDefault();
        }

        private string VerbLabel(int index)
        {
            var verbs = selected?.Definition?.Verbs;
            if (verbs == null || index < 0 || index >= verbs.Count) return "RWOMI_WeaponNoVerb".Translate();
            var verb = verbs[index];
            string label = verb.label.NullOrEmpty() ? verb.verbClass?.Name ?? "RWOMI_WeaponNoVerb".Translate().ToString() : verb.label;
            return "RWOMI_WeaponVerbName".Translate(index + 1, label);
        }

        private void DrawDetails(Rect rect)
        {
            Panel(rect);
            rect = rect.ContractedBy(10f);
            if (selected == null)
            {
                Widgets.Label(rect, "RWOMI_WeaponNoSelection".Translate());
                return;
            }
            var viewport = rect;
            var view = new Rect(0f, 0f, Mathf.Max(1f, viewport.width - 18f), Mathf.Max(viewport.height, detailHeight));
            TooltipHandler.TipRegion(viewport, "RWOMI_WeaponDetailsTip".Translate());
            Widgets.BeginScrollView(viewport, ref detailScroll, view);
            try
            {
                float y = 0f;
                float width = view.width;
                var title = new Rect(0f, y, width, Text.CalcHeight(selected.Label, width));
                GoldLabel(title, selected.Label);
                TooltipHandler.TipRegion(title, selected.Definition.description ?? selected.DefName);
                y += title.height + 5f;
                Paragraph(ref y, width, selected.DefName + "\n" + selected.ModName + " (" + selected.ModId + ")");
                bool locked = MultiplayerEditingLocked();
                Paragraph(ref y, width, (locked ? "RWOMI_WeaponMultiplayerLocked" : "RWOMI_WeaponMultiplayerNote").Translate());
                var category = WeaponSpecializationSettings.Get(selected.DefName);
                var categoryRect = new Rect(0f, y, width, 32f);
                if (Button(categoryRect, "RWOMI_WeaponCategory".Translate() + ": " + CategoryLabel(category),
                    "RWOMI_WeaponCategoryTip".Translate(), !locked))
                {
                    string target = selected.DefName;
                    var options = new List<FloatMenuOption>();
                    foreach (SuperSoldierWeaponCategory choice in new[] { SuperSoldierWeaponCategory.Auto, SuperSoldierWeaponCategory.Disabled,
                        SuperSoldierWeaponCategory.Pistol, SuperSoldierWeaponCategory.Rifle, SuperSoldierWeaponCategory.Shotgun })
                    {
                        var value = choice;
                        options.Add(Option(CategoryLabel(choice), () =>
                        {
                            if (!MultiplayerEditingLocked() && WeaponSpecializationSettings.Set(target, value)) SaveSettings();
                        }, ("RWOMI_WeaponCategoryTip_" + choice).Translate()));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                y += 39f;
                var matches = Schools.Where(id => SuperSoldierWeapons.Matches(selected.Definition, id)).Select(SchoolLabel).ToList();
                string recognized = matches.Count == 0 ? "RWOMI_WeaponUnrecognized".Translate().ToString() : string.Join(", ", matches);
                Paragraph(ref y, width, "RWOMI_WeaponRecognized".Translate(recognized));
                // Stack the reset actions so long Russian labels remain readable.
                if (Button(new Rect(0f, y, width, 30f), "RWOMI_WeaponResetSelected".Translate(),
                    "RWOMI_WeaponResetSelectedTip".Translate(), !locked && category != SuperSoldierWeaponCategory.Auto))
                {
                    if (!MultiplayerEditingLocked() && WeaponSpecializationSettings.Reset(selected.DefName)) SaveSettings();
                }
                y += 36f;
                if (Button(new Rect(0f, y, width, 30f), "RWOMI_WeaponResetAll".Translate(),
                    "RWOMI_WeaponResetAllTip".Translate(), !locked && IntegrationSettings.Current.weaponCategories?.Count > 0))
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RWOMI_WeaponResetAllConfirm".Translate(), () =>
                    {
                        if (!MultiplayerEditingLocked() && WeaponSpecializationSettings.ResetAll()) SaveSettings();
                    }));
                }
                y += 43f;
                GoldLabel(new Rect(0f, y, width, 25f), "RWOMI_WeaponSimulator".Translate());
                y += 31f;
                if (Button(new Rect(0f, y, width, 32f), "RWOMI_WeaponSchool".Translate() + ": " + SchoolLabel(school),
                    "RWOMI_WeaponSchoolTip".Translate()))
                {
                    var options = new List<FloatMenuOption>();
                    foreach (string value in Schools)
                    {
                        string id = value;
                        options.Add(Option(SchoolLabel(id), () =>
                        {
                            school = id;
                            rank = Mathf.Clamp(rank, 0, SuperSoldierWeapons.MaxPowerRank(school));
                        }, "RWOMI_WeaponSchoolTip".Translate()));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                y += 39f;
                int max = Mathf.Max(0, SuperSoldierWeapons.MaxPowerRank(school));
                rank = Mathf.Clamp(rank, 0, max);
                var power = new Rect(0f, y, width, 25f);
                Widgets.Label(power, "RWOMI_WeaponPower".Translate(rank, max));
                TooltipHandler.TipRegion(power, "RWOMI_WeaponPowerTip".Translate());
                y += 27f;
                var slider = new Rect(4f, y, width - 8f, 24f);
                if (max > 0) rank = Mathf.Clamp(Mathf.RoundToInt(Widgets.HorizontalSlider(slider, rank, 0f, max, false, null, "0", max.ToString(), 1f)), 0, max);
                else Widgets.Label(slider, "0");
                TooltipHandler.TipRegion(slider, "RWOMI_WeaponPowerTip".Translate());
                y += 38f;
                var indices = VerbIndices();
                if (indices.Count > 0 && !indices.Contains(verbIndex)) verbIndex = indices[0];
                string verbName = VerbLabel(verbIndex);
                if (Button(new Rect(0f, y, width, 32f), verbName.Truncate(width - 20f),
                    "RWOMI_WeaponVerbTip".Translate() + "\n" + verbName, indices.Count > 1))
                {
                    var options = new List<FloatMenuOption>();
                    foreach (int index in indices)
                    {
                        int value = index;
                        options.Add(Option(VerbLabel(index), () => verbIndex = value,
                            "RWOMI_WeaponVerbTip".Translate() + "\n" + VerbLabel(index)));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                y += 40f;
                var preview = WeaponSpecializationPreview.Build(selected.Definition, school, rank, verbIndex);
                Paragraph(ref y, width, (preview.Reason.NullOrEmpty() ? "RWOMI_WeaponReason_None" : preview.Reason).Translate());
                if (preview.Unsupported && preview.Reason != "RWOMI_WeaponReason_Unsupported")
                    Paragraph(ref y, width, "RWOMI_WeaponReason_Unsupported".Translate());
                DrawComparison(ref y, width, preview);
                if (preview.RoundedBurst) Paragraph(ref y, width, "RWOMI_WeaponRoundedBurst".Translate());
                if (preview.RoundedInterval) Paragraph(ref y, width, "RWOMI_WeaponRoundedInterval".Translate());
                Paragraph(ref y, width, "RWOMI_WeaponForecast".Translate());
                detailHeight = y + 8f;
            }
            finally { Widgets.EndScrollView(); }
        }

        private static void Paragraph(ref float y, float width, string text)
        {
            float height = Text.CalcHeight(text, width);
            Widgets.Label(new Rect(0f, y, width, height), text);
            y += height + 10f;
        }

        private static void DrawComparison(ref float y, float width, WeaponSpecializationPreview preview)
        {
            float labelWidth = width * .43f;
            float valueWidth = (width - labelWidth) / 3f;
            string[] headers = { "RWOMI_WeaponBaseline", "RWOMI_WeaponEnhanced", "RWOMI_WeaponDelta" };
            float headerHeight = headers.Max(key => Text.CalcHeight(key.Translate(), valueWidth - 8f));
            GoldLabel(new Rect(0f, y, labelWidth - 5f, headerHeight), "RWOMI_WeaponParameter".Translate());
            for (int i = 0; i < 3; i++)
                GoldLabel(new Rect(labelWidth + i * valueWidth + 4f, y, valueWidth - 8f, headerHeight), headers[i].Translate());
            y += headerHeight + 8f;
            int index = 0;
            foreach (var row in preview.Rows)
            {
                string label = row.Key.Translate();
                bool lower = row.Key == "RWOMI_WeaponStat_Cooldown" || row.Key == "RWOMI_WeaponStat_Warmup" || row.Key == "RWOMI_WeaponStat_Interval";
                float height = Mathf.Max(35f, Text.CalcHeight(label, labelWidth - 8f) + 8f);
                var rect = new Rect(0f, y, width, height);
                if (index++ % 2 == 0) Widgets.DrawBoxSolid(rect, new Color(.14f, .13f, .10f, .75f));
                Widgets.Label(new Rect(4f, y + 4f, labelWidth - 8f, height - 4f), label);
                bool unknown = preview.Unsupported && preview.Reason == "RWOMI_WeaponReason_Unsupported";
                string[] values = { FormatValue(row.Key, row.Before, row.Integer, false),
                    unknown ? "—" : FormatValue(row.Key, row.After, row.Integer, false),
                    unknown ? "—" : FormatValue(row.Key, row.After - row.Before, row.Integer, true) };
                for (int i = 0; i < values.Length; i++)
                    Widgets.Label(new Rect(labelWidth + i * valueWidth + 4f, y + 4f, valueWidth - 8f, height - 4f), values[i]);
                TooltipHandler.TipRegion(rect, label + "\n" + (lower ? "RWOMI_WeaponLowerBetter" : "RWOMI_WeaponHigherBetter").Translate()
                    + "\n" + "RWOMI_WeaponComparisonTip".Translate());
                y += height;
            }
            y += 12f;
            Paragraph(ref y, width, "RWOMI_WeaponUnitsNote".Translate());
        }

        private static string FormatValue(string key, double value, bool integer, bool delta)
        {
            bool accuracy = key == "RWOMI_WeaponStat_Touch" || key == "RWOMI_WeaponStat_Short" || key == "RWOMI_WeaponStat_Medium" || key == "RWOMI_WeaponStat_Long";
            if (accuracy) value *= 100d;
            string result = value.ToString(integer ? "0" : "0.##", CultureInfo.CurrentCulture);
            if (delta && value > 0d) result = "+" + result;
            if (accuracy) return result + (delta ? "RWOMI_WeaponUnit_PercentagePoints" : "RWOMI_WeaponUnit_Percent").Translate();
            if (key == "RWOMI_WeaponStat_Damage") return result + "RWOMI_WeaponUnit_Multiplier".Translate();
            return result;
        }

        private static string CategoryLabel(SuperSoldierWeaponCategory category) => ("RWOMI_WeaponCategory_" + category).Translate();
        private static string SchoolLabel(string id) => ("RWOMI_WeaponSchool_" + id).Translate();

        private static bool MultiplayerEditingLocked()
        {
            var type = AccessTools.TypeByName("Multiplayer.API.MP");
            if (type == null)
                return LoadedModManager.RunningModsListForReading.Any(pack =>
                    string.Equals(pack.PackageId, "zetrith.multiplayer", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(pack.PackageId, "rwmt.multiplayer", StringComparison.OrdinalIgnoreCase));
            try
            {
                var getter = AccessTools.PropertyGetter(type, "IsInMultiplayer");
                // An installed but incompatible API must not silently permit combat-setting edits.
                return getter == null || getter.Invoke(null, null) is not bool active || active;
            }
            catch { return true; }
        }

        private static void SaveSettings()
        {
            LoadedModManager.GetMod<IntegrationMod>().WriteSettings();
        }
    }
}
