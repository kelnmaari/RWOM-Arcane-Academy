using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public static class AcademyDefs
    {
        // Core Academy ThingDefs
        public static ThingDef MentorLectern;
        public static ThingDef ArchiveBookcase;
        public static ThingDef ThesisDesk;
        public static ThingDef TrialCircle;
        public static ThingDef AcademyBeacon;
        public static ThingDef HeirloomGrimoire;
        public static ThingDef MasterFolio;
        public static ThingDef MemorialCodex;
        public static ThingDef SealedManuscript;

        // Core Academy HediffDefs
        public static HediffDef LessonBuffHD;
        public static HediffDef LegacyInsightHD;
        public static HediffDef GraduateSpikeHD;
        public static HediffDef SymposiumGlowHD;
        public static HediffDef CatchupInsightHD;
        public static HediffDef ThesisStrainHD;

        // Soft-linked addon ThingDefs (nullable when addon not loaded)
        public static ThingDef MetamagicUnknownAspect;
        public static ThingDef MetamagicAltarOfAspects;
        public static ThingDef BestiaryStand;
        public static ThingDef RawMagicyte;
        public static ThingDef Manaweave;
        public static ThingDef AetherLeadCasket;
        public static ThingDef AetherStabilizationPod;
        public static ThingDef AetherBarrierPylon;
        public static ThingDef AetherContractBoard;
        public static ThingDef AetherFieldManaBeacon;
        public static ThingDef AetherAstralFinder;
        public static ThingDef AetherResonancePlanter;
        public static ThingDef AetherLightningRod;
        public static ThingDef HiTechResearchBench;

        public static readonly string[] RelicDefNames =
        {
            "TM_AR_Relic_AshSeal",
            "TM_AR_Relic_SilenceHeart",
            "TM_AR_Relic_AnimaLantern",
            "TM_AR_Relic_BlightIdol"
        };

        public static readonly string[] ElementalCrystalDefNames =
        {
            "TM_EA_Crystal_Fire",
            "TM_EA_Crystal_Frost",
            "TM_EA_Crystal_Lightning",
            "TM_EA_Crystal_Gale"
        };

        public static readonly string[] OptionalTradeItems =
        {
            "TM_AT_Canister_Pure",
            "TM_AT_Canister_Anima",
            "TM_AT_Canister_Wild"
        };

        public static readonly string[] OptionalMedicineItems =
        {
            "TM_AM_AnimaCompress",
            "TM_AM_AetherProphylaxis",
            "TM_AM_AmberStabilizer",
            "TM_AM_LightleafInfusion"
        };

        public static readonly string[] OptionalBestiaryRareItems =
        {
            "TM_AB_UnicornHorn",
            "TM_AB_PhoenixAsh",
            "TM_AB_HydraBlood",
            "TM_AB_VoidSilk",
            "TM_AB_MandrakePod"
        };

        public static ThingDef[] RelicDefs;
        public static ThingDef[] ElementalCrystalDefs;

        private static bool initialized;
        private static int lastDefCount = -1;

        public static void EnsureInitialized()
        {
            int currentCount = DefDatabase<ThingDef>.DefCount;
            if (initialized && lastDefCount == currentCount) return;
            initialized = true;
            lastDefCount = currentCount;

            MentorLectern = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_MentorLectern");
            ArchiveBookcase = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_ArchiveBookcase");
            ThesisDesk = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_ThesisDesk");
            TrialCircle = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_TrialCircle");
            AcademyBeacon = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_AcademyBeacon");
            HeirloomGrimoire = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_HeirloomGrimoire");
            MasterFolio = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_MasterFolio");
            MemorialCodex = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_MemorialCodex");
            SealedManuscript = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_SealedManuscript");

            LessonBuffHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_LessonBuffHD");
            LegacyInsightHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_LegacyInsightHD");
            GraduateSpikeHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_GraduateSpikeHD");
            SymposiumGlowHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_SymposiumGlowHD");
            CatchupInsightHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_CatchupInsightHD");
            ThesisStrainHD = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_ThesisStrainHD");

            MetamagicUnknownAspect = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MM_UnknownAspect");
            MetamagicAltarOfAspects = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MM_AltarOfAspects");
            BestiaryStand = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AB_BestiaryStand");
            RawMagicyte = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            Manaweave = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Manaweave");
            AetherLeadCasket = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AR_LeadCasket");
            AetherStabilizationPod = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AM_StabilizationPod");
            AetherBarrierPylon = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AB_BarrierPylon");
            AetherContractBoard = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AT_ContractBoard");
            AetherFieldManaBeacon = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AV_FieldManaBeacon");
            AetherAstralFinder = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AV_AstralDirectionFinder");
            AetherResonancePlanter = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AE_ResonancePlanter");
            AetherLightningRod = DefDatabase<ThingDef>.GetNamedSilentFail("TM_EA_LightningRod");
            HiTechResearchBench = DefDatabase<ThingDef>.GetNamedSilentFail("HiTechResearchBench");

            RelicDefs = ResolveArray(RelicDefNames);
            ElementalCrystalDefs = ResolveArray(ElementalCrystalDefNames);
        }

        public static void ResetCacheForTests()
        {
            initialized = false;
            lastDefCount = -1;
        }

        private static ThingDef[] ResolveArray(string[] names)
        {
            var list = new List<ThingDef>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(names[i]);
                if (d != null) list.Add(d);
            }
            return list.ToArray();
        }

        public static bool IsAcademyOrSynergyDef(ThingDef def)
        {
            if (def == null) return false;
            EnsureInitialized();
            if (def == MentorLectern || def == ArchiveBookcase || def == ThesisDesk || def == TrialCircle || def == AcademyBeacon)
                return true;
            if (def == MetamagicUnknownAspect || def == MetamagicAltarOfAspects || def == BestiaryStand)
                return true;
            if (def == AetherLeadCasket || def == AetherStabilizationPod || def == AetherBarrierPylon ||
                def == AetherContractBoard || def == AetherFieldManaBeacon || def == AetherAstralFinder ||
                def == AetherResonancePlanter || def == AetherLightningRod)
                return true;
            if (def == ThingDefOf.SimpleResearchBench || def == HiTechResearchBench)
                return true;
            for (int i = 0; i < RelicDefs.Length; i++)
                if (def == RelicDefs[i]) return true;
            return false;
        }

        public static ThingDef ResolveFirstAvailable(string[] names)
        {
            if (names == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(names[i]);
                if (d != null) return d;
            }
            return null;
        }
    }

    public static class AcademyCharters
    {
        public enum CharterCategory
        {
            Combat,
            Field,
            Flow
        }

        public readonly struct CharterDef
        {
            public readonly string Id;
            public readonly CharterCategory Category;
            public readonly string LabelKey;
            public readonly string DescKey;

            public CharterDef(string id, CharterCategory category, string labelKey, string descKey)
            {
                Id = id;
                Category = category;
                LabelKey = labelKey;
                DescKey = descKey;
            }
        }

        // Combat charters
        public const string DuelistCurriculum = "aa.charter.duelist";
        public const string VanguardDoctrine = "aa.charter.vanguard";
        public const string CounterSpellDrill = "aa.charter.counterspell";

        // Field charters
        public const string FieldArchivists = "aa.charter.archivists";
        public const string RelicStewards = "aa.charter.relics";
        public const string ExpeditionCartographers = "aa.charter.cartographers";

        // Flow charters
        public const string LeylineTheorists = "aa.charter.leyline";
        public const string ScriptoriumGuild = "aa.charter.scriptorium";
        public const string ElementalConclave = "aa.charter.elemental";

        public static readonly CharterDef[] All =
        {
            new CharterDef(DuelistCurriculum, CharterCategory.Combat, "TM_AAc_Charter_Duelist", "TM_AAc_Charter_DuelistDesc"),
            new CharterDef(VanguardDoctrine, CharterCategory.Combat, "TM_AAc_Charter_Vanguard", "TM_AAc_Charter_VanguardDesc"),
            new CharterDef(CounterSpellDrill, CharterCategory.Combat, "TM_AAc_Charter_Counter", "TM_AAc_Charter_CounterDesc"),

            new CharterDef(FieldArchivists, CharterCategory.Field, "TM_AAc_Charter_Archivists", "TM_AAc_Charter_ArchivistsDesc"),
            new CharterDef(RelicStewards, CharterCategory.Field, "TM_AAc_Charter_Relics", "TM_AAc_Charter_RelicsDesc"),
            new CharterDef(ExpeditionCartographers, CharterCategory.Field, "TM_AAc_Charter_Carto", "TM_AAc_Charter_CartoDesc"),

            new CharterDef(LeylineTheorists, CharterCategory.Flow, "TM_AAc_Charter_Leyline", "TM_AAc_Charter_LeylineDesc"),
            new CharterDef(ScriptoriumGuild, CharterCategory.Flow, "TM_AAc_Charter_Scriptorium", "TM_AAc_Charter_ScriptoriumDesc"),
            new CharterDef(ElementalConclave, CharterCategory.Flow, "TM_AAc_Charter_Elemental", "TM_AAc_Charter_ElementalDesc")
        };

        public static bool TryGet(string id, out CharterDef def)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                {
                    def = All[i];
                    return true;
                }
            }
            def = default;
            return false;
        }
    }
}
