using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Core;
using TorannMagic.DLC;
using UnityEngine;
using Verse;

namespace TorannMagic.Integrations
{
    /// <summary>
    /// Ecosystem mod integrations for Block 6:
    /// - RimHUD (Jaxe.RimHUD): Spirit Persona displayed skill-level projection + class/resource tooltip summary.
    /// - Numbers (Mehni.Numbers / telardo.Numbers): 4 custom PawnColumnDefs (Discipline, Stage, Level, Resource).
    /// - Deep Storage / Pick Up And Haul: third-party storage container scanner for Golem &amp; Circle planners.
    /// - Hospitality (Orion.Hospitality): non-hostile guest protection &amp; Bard/Empath guest entertainment joy boost.
    /// - Dubs Bad Hygiene (Dubwise.DubsBadHygiene): Rainmaker / FertileRain / FertileLands hygiene &amp; thirst replenishment.
    /// </summary>
    public static class EcosystemIntegrations
    {
        public const string ColDiscipline = "TM_Numbers_Discipline";
        public const string ColStage = "TM_Numbers_Stage";
        public const string ColClassLevel = "TM_Numbers_ClassLevel";
        public const string ColResource = "TM_Numbers_Resource";

        public static void Install(Harmony harmony)
        {
            InstallDeepStorageBridge();
            InstallDubsBadHygieneBridge();
            InstallHospitalityBridge(harmony);
            InstallRimHudBridge(harmony);
            if (IsNumbersActive())
                EnsureNumbersColumnsRegistered(injectIntoNumbersTable: true);
        }

        // ==================== SHARED PAWN CLASS / STAGE / LEVEL / RESOURCE QUERIES ====================

        public static string GetPawnDisciplineLabel(Pawn pawn)
        {
            if (pawn == null) return "-";

            if (ClassIdentity.TryGetState(pawn, out ClassProgressionState state) && state?.Disciplines != null && state.Disciplines.Count > 0)
            {
                var names = new List<string>(state.Disciplines.Count);
                for (int i = 0; i < state.Disciplines.Count; i++)
                {
                    DisciplineProgress dp = state.Disciplines[i];
                    if (dp == null || string.IsNullOrEmpty(dp.ClassId)) continue;
                    ClassDisciplineDef def = DefDatabase<ClassDisciplineDef>.AllDefsListForReading
                        .FirstOrDefault(d => d != null && string.Equals(d.profileId, dp.ClassId, StringComparison.Ordinal));
                    string label = def != null && !string.IsNullOrEmpty(def.label)
                        ? def.LabelCap.ToString()
                        : (def?.legacyTrait?.degreeDatas?.FirstOrDefault()?.LabelCap ?? dp.ClassId.Replace("rwom.", ""));
                    names.Add(label);
                }
                if (names.Count > 0)
                    return string.Join(" / ", names);
            }

            if (pawn.story?.traits?.allTraits != null)
            {
                var labels = new List<string>();
                for (int i = 0; i < pawn.story.traits.allTraits.Count; i++)
                {
                    Trait tr = pawn.story.traits.allTraits[i];
                    if (tr?.def == null) continue;
                    if (TM_ClassUtility.CustomClassTraitDefs.Contains(tr.def)
                        || TM_Data.MagicTraits.Contains(tr.def)
                        || TM_Data.MightTraits.Contains(tr.def))
                    {
                        string tLabel = tr.def.degreeDatas != null && tr.def.degreeDatas.Count > 0
                            ? tr.LabelCap
                            : (!string.IsNullOrEmpty(tr.def.label) ? tr.def.LabelCap.ToString() : tr.def.defName);
                        labels.Add(tLabel);
                    }
                }
                if (labels.Count > 0)
                    return string.Join(" / ", labels);
            }
            return "-";
        }

        public static int GetPawnStageRank(Pawn pawn, out string stageLabel)
        {
            stageLabel = "-";
            if (pawn == null) return -1;

            if (ClassIdentity.TryGetState(pawn, out ClassProgressionState state) && state?.Disciplines != null && state.Disciplines.Count > 0)
            {
                InitiationStage best = InitiationStage.Foundation;
                for (int i = 0; i < state.Disciplines.Count; i++)
                {
                    if (state.Disciplines[i] != null && state.Disciplines[i].Stage > best)
                        best = state.Disciplines[i].Stage;
                }
                stageLabel = best.ToString();
                return (int)best;
            }

            bool isMage = pawn.GetCompAbilityUserMagic()?.IsMagicUser == true;
            bool isFighter = pawn.GetCompAbilityUserMight()?.IsMightUser == true;
            if (isMage || isFighter)
            {
                stageLabel = "Classic";
                return 1;
            }
            return -1;
        }

        public static int GetPawnMaxClassLevel(Pawn pawn, out string levelLabel)
        {
            levelLabel = "-";
            if (pawn == null) return -1;

            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            CompAbilityUserMight might = pawn.GetCompAbilityUserMight();
            bool hasMagic = magic?.IsMagicUser == true && magic.MagicData != null;
            bool hasMight = might?.IsMightUser == true && might.MightData != null;

            if (hasMagic && hasMight)
            {
                int ml = magic.MagicData.MagicUserLevel;
                int fl = might.MightData.MightUserLevel;
                levelLabel = $"M{ml} / F{fl}";
                return Mathf.Max(ml, fl);
            }
            if (hasMagic)
            {
                int ml = magic.MagicData.MagicUserLevel;
                levelLabel = $"Lv {ml}";
                return ml;
            }
            if (hasMight)
            {
                int fl = might.MightData.MightUserLevel;
                levelLabel = $"Lv {fl}";
                return fl;
            }
            return -1;
        }

        public static float GetPawnPrimaryResourceRatio(Pawn pawn, out string resourceLabel)
        {
            resourceLabel = "-";
            if (pawn == null) return -1f;

            var snapshots = TMResource.GetAllResources(pawn);
            if (snapshots != null && snapshots.Count > 0)
            {
                var primary = snapshots[0];
                float pct = primary.Max > 0.001f ? Mathf.Clamp01(primary.Current / primary.Max) : 0f;
                string tag = primary.ResourceId switch
                {
                    "TM_Mana" => "MP",
                    "TM_Stamina" => "SP",
                    "TM_Spirit" => "Spirit",
                    "TM_BloodHD" => "Blood",
                    "TM_ChiHD" => "Chi",
                    "TM_PsionicHD" => "Psi",
                    _ => ""
                };
                resourceLabel = string.IsNullOrEmpty(tag)
                    ? $"{Mathf.RoundToInt(pct * 100f)}%"
                    : $"{Mathf.RoundToInt(pct * 100f)}% {tag}";
                return pct;
            }

            CompAbilityUserMagic magic = pawn.GetCompAbilityUserMagic();
            if (magic?.IsMagicUser == true && magic.Mana != null)
            {
                float pct = magic.Mana.CurLevelPercentage;
                resourceLabel = $"{Mathf.RoundToInt(pct * 100f)}% MP";
                return pct;
            }
            CompAbilityUserMight might = pawn.GetCompAbilityUserMight();
            if (might?.IsMightUser == true && might.Stamina != null)
            {
                float pct = might.Stamina.CurLevelPercentage;
                resourceLabel = $"{Mathf.RoundToInt(pct * 100f)}% SP";
                return pct;
            }
            return -1f;
        }

        public static string FormatPawnClassSummary(Pawn pawn)
        {
            if (pawn == null) return string.Empty;
            string disc = GetPawnDisciplineLabel(pawn);
            if (disc == "-") return string.Empty;
            GetPawnStageRank(pawn, out string stage);
            GetPawnMaxClassLevel(pawn, out string lvl);
            GetPawnPrimaryResourceRatio(pawn, out string res);
            return $"{disc} ({stage}, {lvl}{(res != "-" ? ", " + res : "")})";
        }

        // ==================== 1. RIMHUD INTEGRATION ====================

        public static int GetRimHudDisplayedSkillLevel(SkillRecord skill, bool includeAptitudes = true)
            => SpiritPersonaSkills.DisplayedLevel(skill, includeAptitudes);

        private static void InstallRimHudBridge(Harmony harmony)
        {
            if (!ModsConfig.IsActive("Jaxe.RimHUD") || harmony == null) return;
            try
            {
                MethodInfo getLevelMethod = AccessTools.Method(typeof(SkillRecord), nameof(SkillRecord.GetLevel));
                HarmonyMethod transpiler = new HarmonyMethod(typeof(SpiritPersonaSkills), nameof(SpiritPersonaSkills.UseDisplayedLevel));

                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string asmName = asm.GetName().Name;
                    if (asmName == null || !asmName.StartsWith("RimHUD", StringComparison.OrdinalIgnoreCase)) continue;
                    Type[] types;
                    try { types = asm.GetTypes(); }
                    catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }

                    foreach (Type t in types)
                    {
                        if (t == null || t.FullName == null || t.FullName.IndexOf("Skill", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                        {
                            if (m.IsAbstract || m.IsGenericMethodDefinition || m.GetMethodBody() == null) continue;
                            try
                            {
                                var instructions = PatchProcessor.GetCurrentInstructions(m);
                                if (instructions != null && instructions.Any(ci => ci.Calls(getLevelMethod)))
                                {
                                    harmony.Patch(m, transpiler: transpiler);
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM Integrations] RimHUD skill projection skipped: " + ex.Message);
            }
        }

        // ==================== 2. NUMBERS MOD PAWNCOLUMNDEFS ====================

        private static bool IsNumbersActive()
            => ModsConfig.IsActive("Mehni.Numbers")
            || ModsConfig.IsActive("telardo.Numbers")
            || ModsConfig.IsActive("2002.Numbers");

        public static List<PawnColumnDef> EnsureNumbersColumnsRegistered(bool injectIntoNumbersTable = true)
        {
            var defs = new List<PawnColumnDef>(4)
            {
                GetOrAddColumn(ColDiscipline, "class / discipline", "Active RimWorld of Magic class or discipline.", typeof(PawnColumnWorker_TMDiscipline), 130),
                GetOrAddColumn(ColStage, "initiation", "RimWorld of Magic progression initiation stage.", typeof(PawnColumnWorker_TMStage), 86),
                GetOrAddColumn(ColClassLevel, "class lv.", "RimWorld of Magic class level.", typeof(PawnColumnWorker_TMClassLevel), 72),
                GetOrAddColumn(ColResource, "arcane pool", "Primary arcane or martial energy pool.", typeof(PawnColumnWorker_TMResource), 82)
            };

            if (injectIntoNumbersTable)
            {
                PawnTableDef numbersMain = DefDatabase<PawnTableDef>.GetNamedSilentFail("Numbers_MainTable");
                if (numbersMain != null)
                {
                    numbersMain.columns ??= new List<PawnColumnDef>();
                    for (int i = 0; i < defs.Count; i++)
                    {
                        if (!numbersMain.columns.Contains(defs[i]))
                            numbersMain.columns.Add(defs[i]);
                    }
                }

                Type numbersInitializer = AccessTools.TypeByName("Numbers.WorldComponent_Numbers")
                    ?? AccessTools.TypeByName("Numbers.Numbers");
                if (numbersInitializer != null)
                {
                    FieldInfo listField = AccessTools.Field(numbersInitializer, "PawnTableDef_Columns")
                        ?? AccessTools.Field(numbersInitializer, "impliedPawnColumns");
                    if (listField?.GetValue(null) is List<PawnColumnDef> implied)
                    {
                        for (int i = 0; i < defs.Count; i++)
                            if (!implied.Contains(defs[i])) implied.Add(defs[i]);
                    }
                }
            }

            return defs;
        }

        private static PawnColumnDef GetOrAddColumn(string defName, string label, string description, Type workerClass, int width)
        {
            PawnColumnDef existing = DefDatabase<PawnColumnDef>.GetNamedSilentFail(defName);
            if (existing != null) return existing;

            var col = new PawnColumnDef
            {
                defName = defName,
                label = label,
                description = description,
                workerClass = workerClass,
                sortable = true,
                widthPriority = width
            };
            DefDatabase<PawnColumnDef>.Add(col);
            return col;
        }

        // ==================== 3. DEEP STORAGE & PICK UP AND HAUL ====================

        private static void InstallDeepStorageBridge()
        {
            TM_MapStorageBridge.RegisterContainerPredicate(IsModdedStorageBuilding);
        }

        public static bool IsModdedStorageBuilding(Building b)
        {
            if (b == null || b.Destroyed || !b.Spawned) return false;
            if (b is Building_Storage && b is IThingHolder) return true;

            Type bt = b.GetType();
            string ns = bt.Namespace ?? string.Empty;
            if (ns.StartsWith("LWM.DeepStorage", StringComparison.OrdinalIgnoreCase)
                || ns.StartsWith("AdaptiveStorage", StringComparison.OrdinalIgnoreCase)
                || ns.StartsWith("NeatStorage", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var comps = (b as ThingWithComps)?.AllComps;
            if (comps != null && b is Building_Storage)
            {
                for (int i = 0; i < comps.Count; i++)
                    if (comps[i] is IThingHolder) return true;
            }
            return false;
        }

        // ==================== 4. HOSPITALITY GUEST PROTECTION & ENTERTAINMENT ====================

        private static bool SafeIsHostile(Pawn pawn, Faction fac)
        {
            if (pawn == null || fac == null || pawn.Faction == fac) return false;
            try
            {
                if (pawn.mindState != null && (pawn.Faction == null || pawn.Faction.RelationWith(fac, allowNull: true) != null))
                    return pawn.HostileTo(fac);
                return pawn.Faction != null && pawn.Faction != fac
                    && pawn.Faction.RelationWith(fac, allowNull: true)?.kind == FactionRelationKind.Hostile;
            }
            catch
            {
                return false;
            }
        }

        private static Faction SafePlayerFaction()
            => Current.Game?.World?.factionManager != null ? Faction.OfPlayerSilentFail : null;

        public static bool IsProtectedHospitalityGuest(Pawn pawn, Pawn caster = null)
        {
            if (pawn == null || pawn.Dead || pawn.Faction == null) return false;
            Faction refFaction = caster?.Faction ?? SafePlayerFaction();
            if (refFaction == null || pawn.Faction == refFaction || SafeIsHostile(pawn, refFaction))
                return false;
            if (pawn.IsPrisoner || pawn.IsSlave)
                return false;

            if (pawn.HostFaction == refFaction)
                return true;

            // Check Hospitality's CompGuest if loaded
            var comps = pawn.AllComps;
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] != null && comps[i].GetType().Name == "CompGuest")
                        return true;
                }
            }
            return false;
        }

        public static int ApplyGuestEntertainmentBoost(Pawn performer, Map map, float radius = 12f, float joyAmount = 0.18f)
        {
            if (performer == null || map?.mapPawns?.AllPawnsSpawned == null) return 0;
            int affected = 0;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn guest = pawns[i];
                if (!IsProtectedHospitalityGuest(guest, performer)) continue;
                if (performer.Position.IsValid && guest.Position.IsValid && performer.Position.DistanceTo(guest.Position) > radius)
                    continue;
                if (guest.needs?.joy != null)
                {
                    guest.needs.joy.CurLevel = Mathf.Min(1f, guest.needs.joy.CurLevel + joyAmount);
                    affected++;
                }
            }
            return affected;
        }

        private static void InstallHospitalityBridge(Harmony harmony)
        {
            if (!ModsConfig.IsActive("Orion.Hospitality") || harmony == null) return;
            MethodInfo entertainTryCast = AccessTools.Method("TorannMagic.Verb_Entertain:TryCastShot");
            if (entertainTryCast != null)
            {
                harmony.Patch(entertainTryCast, postfix: new HarmonyMethod(typeof(EcosystemIntegrations), nameof(EntertainPostfix)));
            }
        }

        private static void EntertainPostfix(Verb __instance, bool __result)
        {
            if (!__result || __instance?.CasterPawn?.Map == null) return;
            ApplyGuestEntertainmentBoost(__instance.CasterPawn, __instance.CasterPawn.Map, 14f, 0.18f);
        }

        // ==================== 5. DUBS BAD HYGIENE WATER / RAIN MAGIC BRIDGE ====================

        private static bool dbhSubscribed;

        private static void InstallDubsBadHygieneBridge()
        {
            if (dbhSubscribed) return;
            dbhSubscribed = true;
            TM_EcosystemHooks.OnWaterOrRainMagicApplied += OnWaterOrRainMagicApplied;
        }

        public static int ReplenishHygieneAndThirst(Map map, Pawn caster, IntVec3 center, float radius, float hygieneGain = 0.35f, float thirstGain = 0.25f)
        {
            if (map?.mapPawns?.AllPawnsSpawned == null) return 0;
            bool wholeMapRain = radius >= 500f || !center.IsValid;
            Faction casterFac = caster?.Faction ?? SafePlayerFaction();
            int affected = 0;

            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.needs?.AllNeeds == null) continue;
                if (casterFac != null && SafeIsHostile(p, casterFac)) continue;

                if (wholeMapRain)
                {
                    if (p.Position.IsValid && map.roofGrid != null && map.roofGrid.Roofed(p.Position))
                        continue;
                }
                else if (center.IsValid && p.Position.IsValid && p.Position.DistanceTo(center) > radius)
                {
                    continue;
                }

                bool touched = false;
                List<Need> needs = p.needs.AllNeeds;
                for (int n = 0; n < needs.Count; n++)
                {
                    Need need = needs[n];
                    string dn = need?.def?.defName;
                    if (string.IsNullOrEmpty(dn)) continue;
                    if (string.Equals(dn, "Hygiene", StringComparison.OrdinalIgnoreCase))
                    {
                        need.CurLevel = Mathf.Min(need.MaxLevel, need.CurLevel + hygieneGain);
                        touched = true;
                    }
                    else if (string.Equals(dn, "DBHThirst", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(dn, "Thirst", StringComparison.OrdinalIgnoreCase))
                    {
                        need.CurLevel = Mathf.Min(need.MaxLevel, need.CurLevel + thirstGain);
                        touched = true;
                    }
                }
                if (touched) affected++;
            }
            return affected;
        }

        private static void OnWaterOrRainMagicApplied(Map map, Pawn caster, IntVec3 center, float radius)
        {
            ReplenishHygieneAndThirst(map, caster, center, radius);
        }
    }

    // ==================== NUMBERS PAWN COLUMN WORKERS ====================

    public abstract class PawnColumnWorker_TMTextBase : PawnColumnWorker_Text
    {
        private readonly int minColWidth;

        protected PawnColumnWorker_TMTextBase(int minColWidth)
        {
            this.minColWidth = minColWidth;
        }

        public override int GetMinWidth(PawnTable table) => Mathf.Max(base.GetMinWidth(table), minColWidth);

        protected override string GetTip(Pawn pawn) => EcosystemIntegrations.FormatPawnClassSummary(pawn);
    }

    public sealed class PawnColumnWorker_TMDiscipline : PawnColumnWorker_TMTextBase
    {
        public PawnColumnWorker_TMDiscipline() : base(120) { }

        protected override string GetTextFor(Pawn pawn) => EcosystemIntegrations.GetPawnDisciplineLabel(pawn);

        public override int Compare(Pawn a, Pawn b)
            => string.Compare(GetTextFor(a), GetTextFor(b), StringComparison.CurrentCultureIgnoreCase);
    }

    public sealed class PawnColumnWorker_TMStage : PawnColumnWorker_TMTextBase
    {
        public PawnColumnWorker_TMStage() : base(80) { }

        protected override string GetTextFor(Pawn pawn)
        {
            EcosystemIntegrations.GetPawnStageRank(pawn, out string label);
            return label;
        }

        public override int Compare(Pawn a, Pawn b)
            => EcosystemIntegrations.GetPawnStageRank(a, out _).CompareTo(EcosystemIntegrations.GetPawnStageRank(b, out _));
    }

    public sealed class PawnColumnWorker_TMClassLevel : PawnColumnWorker_TMTextBase
    {
        public PawnColumnWorker_TMClassLevel() : base(68) { }

        protected override string GetTextFor(Pawn pawn)
        {
            EcosystemIntegrations.GetPawnMaxClassLevel(pawn, out string label);
            return label;
        }

        public override int Compare(Pawn a, Pawn b)
            => EcosystemIntegrations.GetPawnMaxClassLevel(a, out _).CompareTo(EcosystemIntegrations.GetPawnMaxClassLevel(b, out _));
    }

    public sealed class PawnColumnWorker_TMResource : PawnColumnWorker_TMTextBase
    {
        public PawnColumnWorker_TMResource() : base(76) { }

        protected override string GetTextFor(Pawn pawn)
        {
            EcosystemIntegrations.GetPawnPrimaryResourceRatio(pawn, out string label);
            return label;
        }

        public override int Compare(Pawn a, Pawn b)
            => EcosystemIntegrations.GetPawnPrimaryResourceRatio(a, out _).CompareTo(EcosystemIntegrations.GetPawnPrimaryResourceRatio(b, out _));
    }
}
