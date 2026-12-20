using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using TorannMagic;
using TorannMagic.AetherFlow;
using Verse;

namespace TorannMagic.Integrations
{
    public static class RimHUD_NeedMana
    {
        public static string GetTooltip(Pawn pawn)
        {
            if (pawn == null) return null;
            var comp = pawn.GetCompAbilityUserMagic();
            var mana = comp?.Mana;
            if (mana == null) return null;
            var sb = new StringBuilder();
            sb.Append(mana.GetTipString());
            if (mana.undeadControlUsedSlots > 0)
            {
                sb.AppendLine();
                sb.Append($"Undead control: {mana.undeadControlUsedSlots}/{mana.undeadControlCapSlots}");
                if (mana.undeadControlTaxMult > 1.01f)
                    sb.Append($" (×{mana.undeadControlTaxMult:0.#})");
            }
            return sb.ToString();
        }
    }

    public static class RimHUD_NeedStamina
    {
        public static string GetTooltip(Pawn pawn)
        {
            if (pawn == null) return null;
            var comp = pawn.GetCompAbilityUserMight();
            var stamina = comp?.Stamina;
            return stamina?.GetTipString();
        }
    }

    public static class RimHUD_Class
    {
        public static (string label, string value, Func<string> tooltip, Action onHover, Action onClick) GetParameters(Pawn pawn)
        {
            if (pawn == null) return (null, null, null, null, null);
            var magic = pawn.GetCompAbilityUserMagic();
            var might = pawn.GetCompAbilityUserMight();
            bool isMagic = magic != null && magic.IsMagicUser;
            bool isMight = might != null && might.IsMightUser;
            if (!isMagic && !isMight)
                return (null, null, null, null, null);

            var parts = new List<string>(2);
            var tipParts = new List<string>(4);

            if (isMagic)
            {
                string mName = GetFirstClassLabel(pawn, magic: true) ?? "Mage";
                parts.Add($"{mName} {magic.MagicUserLevel}");
                tipParts.Add($"Magic: {mName} (Lv {magic.MagicUserLevel})");
                if (magic.Mana != null)
                    tipParts.Add($"Mana: {magic.Mana.CurLevelPercentage * 100f:0}%");
            }
            if (isMight)
            {
                string fName = GetFirstClassLabel(pawn, magic: false) ?? "Fighter";
                parts.Add($"{fName} {might.MightUserLevel}");
                tipParts.Add($"Might: {fName} (Lv {might.MightUserLevel})");
                if (might.Stamina != null)
                    tipParts.Add($"Stamina: {might.Stamina.CurLevelPercentage * 100f:0}%");
            }

            string value = string.Join(" / ", parts);
            string tip = string.Join("\n", tipParts);
            return ("Class", value, () => tip, null, null);
        }

        private static string GetFirstClassLabel(Pawn pawn, bool magic)
        {
            if (pawn?.story?.traits == null) return null;
            var all = pawn.story.traits.allTraits;
            for (int i = 0; i < all.Count; i++)
            {
                var td = all[i]?.def;
                if (td == null) continue;
                bool isMagicClass = magic && (
                    td.defName == "TM_Gifted" || td.defName == "TM_Empath" || td.defName == "TM_Wanderer" ||
                    td.defName == "InnerFire" || td.defName == "HeartOfFrost" || td.defName == "StormBorn" ||
                    td.defName == "Arcanist" || td.defName == "Druid" || td.defName == "Paladin" ||
                    td.defName == "Summoner" || td.defName == "Necromancer" || td.defName == "Lich" ||
                    td.defName == "Priest" || td.defName == "TM_Bard" || td.defName == "Succubus" ||
                    td.defName == "Warlock" || td.defName == "Geomancer" || td.defName == "Technomancer" ||
                    td.defName == "BloodMage" || td.defName == "Enchanter" || td.defName == "Chronomancer" ||
                    td.defName == "ChaosMage" || td.defName == "TM_TheShadow" || td.defName == "TM_Brightmage" ||
                    td.defName == "TM_Shaman" || td.defName == "TM_Golemancer" || td.defName == "TM_Possessor");
                bool isMightClass = !magic && (
                    td.defName == "PhysicalProdigy" || td.defName == "TM_Wayfarer" || td.defName == "TM_Apothecary" ||
                    td.defName == "Gladiator" || td.defName == "Ranger" || td.defName == "TM_Sniper" ||
                    td.defName == "Bladedancer" || td.defName == "Faceless" || td.defName == "TM_Psionic" ||
                    td.defName == "DeathKnight" || td.defName == "TM_Monk" || td.defName == "TM_Commander" ||
                    td.defName == "TM_SuperSoldier");
                if (isMagicClass || isMightClass)
                    return all[i].LabelCap;
            }
            return null;
        }
    }

    public static class RimHUD_UndeadControl
    {
        public static (string label, string value, float pct, float[] thresholds, Func<string> tooltip, Action onHover, Action onClick) GetParameters(Pawn pawn)
        {
            if (pawn == null) return (null, null, 0f, null, null, null, null);
            var comp = pawn.GetCompAbilityUserMagic();
            if (comp == null || !comp.IsMagicUser)
                return (null, null, 0f, null, null, null, null);

            int used = NecroControlUtility.GetTotalUsedUndeadSlots(comp);
            int cap = NecroControlUtility.GetEffectiveUndeadCap(pawn, out int activeObelisks);
            if (used == 0 && activeObelisks == 0 && (comp.MagicData?.MagicPowerSkill_RaiseUndead?.Count ?? 0) == 0)
                return (null, null, 0f, null, null, null, null);

            float tax = NecroControlUtility.GetControlTaxMultiplier(used, cap);
            float pct = cap > 0 ? Math.Min(1f, (float)used / cap) : 1f;
            string val = tax > 1.01f ? $"{used}/{cap} (×{tax:0.#})" : $"{used}/{cap}";
            string tip = $"Undead control: {used}/{cap} slots\nBase limit: {NecroControlUtility.BaseUndeadSlotCap}\nActive obelisks: {activeObelisks}/{NecroControlUtility.MaxObelisksPerNecromancer} (+{activeObelisks * NecroControlUtility.SlotsPerObelisk})\nUpkeep tax: ×{tax:0.#}\nMonsters (BodySize 1.5+) count as 2 slots.";
            return ("Undead", val, pct, null, () => tip, null, null);
        }
    }

    public static class RimHUD_Aether
    {
        public static (string label, string value, float pct, float[] thresholds, Func<string> tooltip, Action onHover, Action onClick) GetParameters(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null)
                return (null, null, 0f, null, null, null, null);
            if (TorannMagic.ModOptions.Settings.Instance != null && !TorannMagic.ModOptions.Settings.Instance.enableAetherFlow)
                return (null, null, 0f, null, null, null, null);

            var flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow?.Solver == null || !flow.Solver.InBounds(pawn.Position.x, pawn.Position.z))
                return (null, null, 0f, null, null, null, null);

            var s = flow.Solver.SampleIndex(flow.Solver.CellToIndex(pawn.Position.x, pawn.Position.z));
            float pct = Math.Max(0f, Math.Min(1f, s.Density / 2.2f));
            int densityPct = (int)Math.Round(s.Density * 100f);

            string dom = "";
            float best = 0.15f;
            if (s.Impurity0 > best) { best = s.Impurity0; dom = " · Necrotic"; }
            if (s.Impurity1 > best) { best = s.Impurity1; dom = " · Wild"; }
            if (s.Impurity2 > best) { best = s.Impurity2; dom = " · Anima"; }
            if (s.Impurity3 > best) { best = s.Impurity3; dom = " · Void"; }

            string val = $"{densityPct}%{dom}";
            string tip = $"Local Aether density: {densityPct}%\nNecrotic Miasma: {s.Impurity0 * 100f:0}%\nWild Aether: {s.Impurity1 * 100f:0}%\nAnima Grace: {s.Impurity2 * 100f:0}%\nVoid Haze: {s.Impurity3 * 100f:0}%";
            return ("Aether", val, pct, new[] { 0.227f, 0.455f }, () => tip, null, null);
        }
    }
}
