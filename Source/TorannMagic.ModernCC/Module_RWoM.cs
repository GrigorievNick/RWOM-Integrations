using System;
using System.Collections.Generic;
using System.Linq;
using MCE;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.GrimoireEditing;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations.ModernCCCompat
{
    public sealed class Module_RWoM : EditorModule
    {
        private sealed class ClassOption
        {
            public readonly TraitDef Trait;
            public readonly int Degree;
            public readonly string Label;
            public readonly bool IsMagic;
            public readonly bool IsMight;
            public readonly bool IsVocation;

            public ClassOption(TraitDef trait, int degree, string label, bool isMagic, bool isMight, bool isVocation = false)
            {
                Trait = trait;
                Degree = degree;
                Label = label;
                IsMagic = isMagic;
                IsMight = isMight;
                IsVocation = isVocation;
            }
        }

        private static List<ClassOption> cachedOptions;
        private string search = "";
        private int filterMode; // 0 = All, 1 = Magic, 2 = Might
        private Vector2 scroll;
        private string statusMessage = "";

        public override bool VisibleFor(Pawn pawn) => pawn?.story?.traits != null && !pawn.Dead;

        public override void OnPawnChanged(EditorSession session)
        {
            scroll = Vector2.zero;
            statusMessage = "";
        }

        public override string Badge(EditorSession session)
        {
            var pawn = session?.pawn;
            if (pawn?.story?.traits == null) return null;
            var summary = GrimoireEditorSummary.Read(pawn);
            if (!summary.HasMagic && !summary.HasMight) return null;
            if (summary.HasMagic && summary.HasMight) return $"M{summary.MagicLevel}/F{summary.MightLevel}";
            return summary.HasMagic ? $"M{summary.MagicLevel}" : $"F{summary.MightLevel}";
        }

        private static bool cachedOptionsBetaEnabled;

        private static List<ClassOption> Options()
        {
            bool betaEnabled = ClassProgressionFeature.Enabled;
            if (cachedOptions != null && cachedOptionsBetaEnabled == betaEnabled) return cachedOptions;
            var list = new List<ClassOption>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            void TryAdd(string defName, bool isMagic, bool isMight, bool isVocation = false)
            {
                if (!seen.Add(defName)) return;
                var def = DefDatabase<TraitDef>.GetNamedSilentFail(defName);
                if (def == null) return;
                var deg = def.degreeDatas?.FirstOrDefault();
                string label = (deg?.label ?? def.label ?? def.defName).CapitalizeFirst();
                list.Add(new ClassOption(def, deg?.degree ?? 0, label, isMagic, isMight, isVocation));
            }

            if (betaEnabled)
            {
                // Beta vocations first
                TryAdd("TM_VocationMage", true, false, true);
                TryAdd("TM_VocationWarrior", false, true, true);
                TryAdd("TM_VocationWarriorMage", true, true, true);
            }

            foreach (var entry in TM_ClassGroups.MagicEntriesField)
                TryAdd(entry.trait, true, false);
            foreach (var entry in TM_ClassGroups.MightEntriesField)
                TryAdd(entry.trait, false, true);

            if (TM_ClassUtility.CustomClasses != null)
            {
                foreach (var cls in TM_ClassUtility.CustomClasses)
                {
                    if (cls?.classTrait == null || cls.isAdvancedClass) continue;
                    if (!cls.isMage && !cls.isFighter) continue;
                    if (!seen.Add(cls.classTrait.defName)) continue;
                    var deg = cls.classTrait.degreeDatas?.FirstOrDefault(d => d.degree == cls.traitDegree)
                        ?? cls.classTrait.degreeDatas?.FirstOrDefault();
                    string label = (deg?.label ?? cls.classTrait.label ?? cls.classTrait.defName).CapitalizeFirst();
                    list.Add(new ClassOption(cls.classTrait, deg?.degree ?? cls.traitDegree, label, cls.isMage, cls.isFighter));
                }
            }

            cachedOptions = list.OrderByDescending(o => o.IsVocation)
                .ThenBy(o => o.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            cachedOptionsBetaEnabled = betaEnabled;
            return cachedOptions;
        }

        public override void Draw(Rect rect, EditorSession session)
        {
            var pawn = session?.pawn;
            if (pawn?.story?.traits == null) return;

            var summary = GrimoireEditorSummary.Read(pawn);
            bool hasAllergy = ManaAllergy.HasManaAllergy(pawn);

            float y = rect.y;

            // 1. Summary Card
            float summaryH = hasAllergy ? 142f : 116f;
            var summaryCard = new Rect(rect.x, y, rect.width, summaryH);
            MCEStyle.DrawCard(summaryCard);
            var sIn = summaryCard.ContractedBy(10f);
            float sy = sIn.y;

            MCEStyle.SectionHeader(sIn.x, ref sy, sIn.width, "TM_MCE_SummaryHeader".Translate());

            string classText = summary.ClassLabel.NullOrEmpty()
                ? "TM_EditorNoClass".Translate().ToString()
                : summary.ClassLabel;
            GUI.color = summary.HasMagic || summary.HasMight ? MCEStyle.Accent : MCEStyle.TextDim;
            Widgets.Label(new Rect(sIn.x, sy, sIn.width, 22f), classText);
            GUI.color = Color.white;
            sy += 22f;

            var statsParts = new List<string>();
            if (summary.HasMagic) statsParts.Add("TM_EditorMagicLevel".Translate() + ": " + summary.MagicLevel);
            if (summary.HasMight) statsParts.Add("TM_EditorMightLevel".Translate() + ": " + summary.MightLevel);
            statsParts.Add("TM_EditorLearnedCount".Translate(summary.LearnedCount));
            statsParts.Add((summary.Beta ? "TM_MCE_ModeBeta" : "TM_MCE_ModeClassic").Translate());
            Text.Font = GameFont.Tiny;
            GUI.color = MCEStyle.TextDim;
            Widgets.Label(new Rect(sIn.x, sy, sIn.width, 18f), string.Join(" · ", statsParts));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            sy += 22f;

            if (hasAllergy)
            {
                var allergyRect = new Rect(sIn.x, sy, sIn.width, 22f);
                Widgets.DrawBoxSolid(allergyRect, new Color(0.45f, 0.14f, 0.14f, 0.6f));
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = new Color(1f, 0.76f, 0.76f);
                Widgets.Label(allergyRect, "⚠ " + "TM_MCE_ManaAllergyWarn".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                sy += 26f;
            }

            // Action buttons row
            float bw = (sIn.width - 12f) / 3f;
            if (MCEStyle.GrayButton(new Rect(sIn.x, sy, bw, 26f), "TM_EditorOpen".Translate()))
            {
                Window_GrimoireEditor.OpenFor(pawn);
            }
            if (MCEStyle.GrayButton(new Rect(sIn.x + bw + 6f, sy, bw, 26f), "TM_MCE_OpenWiki".Translate()))
            {
                HarmonyLib.AccessTools.Method(typeof(Window_TMGrimoire), "OpenPathGuide")?.Invoke(null, new object[] { pawn });
            }
            if (MCEStyle.GrayButton(new Rect(sIn.x + (bw + 6f) * 2f, sy, bw, 26f), "TM_MCE_ClearClass".Translate()))
            {
                ClearClasses(session);
            }

            y = summaryCard.yMax + 8f;

            if (!string.IsNullOrEmpty(statusMessage))
            {
                Text.Font = GameFont.Tiny;
                GUI.color = MCEStyle.Warn;
                Widgets.Label(new Rect(rect.x + 4f, y, rect.width - 8f, 18f), statusMessage);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                y += 20f;
            }

            // 2. Quick Class Selector Card
            var selectorCard = new Rect(rect.x, y, rect.width, rect.yMax - y);
            MCEStyle.DrawCard(selectorCard);
            var cIn = selectorCard.ContractedBy(10f);
            float cy = cIn.y;

            MCEStyle.SectionHeader(cIn.x, ref cy, cIn.width, "TM_MCE_QuickClassHeader".Translate());

            // Search + Filter chips
            float searchW = cIn.width * 0.48f;
            search = MCEStyle.TextField(new Rect(cIn.x, cy, searchW, 24f), "rwom_class_search", search);
            float fx = cIn.x + searchW + 8f;
            float fw = (cIn.xMax - fx - 8f) / 3f;
            if (MCEStyle.Chip(new Rect(fx, cy, fw, 24f), "TM_MCE_FilterAll".Translate(), filterMode == 0)) filterMode = 0;
            if (MCEStyle.Chip(new Rect(fx + fw + 4f, cy, fw, 24f), "TM_MCE_FilterMagic".Translate(), filterMode == 1)) filterMode = 1;
            if (MCEStyle.Chip(new Rect(fx + (fw + 4f) * 2f, cy, fw, 24f), "TM_MCE_FilterMight".Translate(), filterMode == 2)) filterMode = 2;
            cy += 30f;

            string needle = (search ?? "").Trim();
            var filtered = Options().Where(o =>
            {
                if (o.IsVocation && !ClassProgressionFeature.Enabled) return false;
                if (filterMode == 1 && !o.IsMagic) return false;
                if (filterMode == 2 && !o.IsMight) return false;
                if (needle.Length > 0 && o.Label.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0
                    && o.Trait.defName.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0)
                    return false;
                return true;
            }).ToList();

            var listArea = new Rect(cIn.x, cy, cIn.width, cIn.yMax - cy);
            const float rowH = 30f;
            var view = new Rect(0f, 0f, listArea.width - 16f, filtered.Count * rowH);
            Widgets.BeginScrollView(listArea, ref scroll, view);
            try
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / rowH));
                int end = Mathf.Min(filtered.Count, Mathf.CeilToInt((scroll.y + listArea.height) / rowH) + 1);
                for (int i = first; i < end; i++)
                {
                    var opt = filtered[i];
                    var row = new Rect(0f, i * rowH, view.width, rowH - 2f);
                    bool active = pawn.story.traits.HasTrait(opt.Trait);
                    if (!active && !opt.IsVocation && ClassIdentity.TryGetState(pawn, out var betaState))
                    {
                        string pid = DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                            .FirstOrDefault(p => p.legacyTrait == opt.Trait)?.profileId
                            ?? CustomClassProgression.ProfileForTrait(opt.Trait)?.profileId;
                        if (pid == null && TM_ClassGroups.MightEntriesField.Any(e => e.trait == opt.Trait.defName))
                            pid = opt.Trait.defName == "Bladedancer" ? "rwom.bladedancer"
                                : opt.Trait.defName == "TM_Wayfarer" ? "rwom.wanderer"
                                : "rwom." + opt.Trait.defName.Replace("TM_", "").ToLowerInvariant();
                        active = pid != null && betaState.Find(pid) != null;
                    }
                    bool blocked = hasAllergy && opt.IsMagic;

                    MCEStyle.DrawRowBox(row);
                    if (active) MCEStyle.SelectedFill(row);
                    else if (Mouse.IsOver(row)) MCEStyle.HoverFill(row);

                    string tag = opt.IsVocation ? "TM_MCE_TagVocation".Translate().ToString()
                        : opt.IsMagic && opt.IsMight ? "TM_MCE_TagHybrid".Translate().ToString()
                        : opt.IsMagic ? "TM_MCE_FilterMagic".Translate().ToString()
                        : "TM_MCE_FilterMight".Translate().ToString();

                    GUI.color = blocked ? MCEStyle.Bad : active ? MCEStyle.Accent : MCEStyle.Body;
                    Widgets.Label(new Rect(row.x + 8f, row.y + 4f, row.width - 170f, 22f), opt.Label);

                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleRight;
                    GUI.color = blocked ? MCEStyle.Bad : active ? MCEStyle.Good : MCEStyle.TextDim;
                    string rightLabel = active ? "✓ " + tag : blocked ? "TM_MCE_Blocked".Translate().ToString() : tag;
                    Widgets.Label(new Rect(row.xMax - 156f, row.y + 3f, 148f, 22f), rightLabel);
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    GUI.color = Color.white;

                    if (!blocked && Widgets.ButtonInvisible(row))
                    {
                        AssignClass(session, opt);
                    }
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        private void AssignClass(EditorSession session, ClassOption opt)
        {
            var pawn = session.pawn;
            if (pawn?.story?.traits == null) return;
            session.PushUndo("rwom_class");
            var before = EditorClassChange.Capture(pawn);
            try
            {
                // Remove existing RWoM class traits to avoid conflicting trait pileup
                var existing = pawn.story.traits.allTraits.Where(EditorClassChange.IsClass).ToList();
                foreach (var t in existing) pawn.story.traits.RemoveTrait(t);
                pawn.story.traits.GainTrait(new Trait(opt.Trait, opt.Degree, false));

                if (!EditorClassChange.Apply(pawn, before, out var reason))
                {
                    statusMessage = "RWoM: " + reason;
                }
                else
                {
                    statusMessage = "";
                }
                session.NotifyChanged(graphics: false);
            }
            catch (Exception ex)
            {
                statusMessage = ex.Message;
                Log.Error("[RWoM Integrations] ModernCC AssignClass failed: " + ex);
            }
        }

        private void ClearClasses(EditorSession session)
        {
            var pawn = session.pawn;
            if (pawn?.story?.traits == null) return;
            var existing = pawn.story.traits.allTraits.Where(EditorClassChange.IsClass).ToList();
            if (existing.Count == 0) return;

            session.PushUndo("rwom_clear");
            var before = EditorClassChange.Capture(pawn);
            try
            {
                foreach (var t in existing) pawn.story.traits.RemoveTrait(t);
                EditorClassChange.Apply(pawn, before, out _);
                statusMessage = "";
                session.NotifyChanged(graphics: false);
            }
            catch (Exception ex)
            {
                statusMessage = ex.Message;
                Log.Error("[RWoM Integrations] ModernCC ClearClasses failed: " + ex);
            }
        }
    }
}
