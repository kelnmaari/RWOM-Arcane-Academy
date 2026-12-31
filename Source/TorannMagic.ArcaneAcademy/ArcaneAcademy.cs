using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Core;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    [StaticConstructorOnStartup]
    public static class ArcaneAcademyStartup
    {
        private static bool subscribed;

        static ArcaneAcademyStartup()
        {
            EnsureSubscribed();
        }

        public static void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            RWoMEvents.ClassChanged += OnClassChanged;
            RWoMEvents.AtlasNodeChanged += OnAtlasNodeChanged;
            RWoMEvents.RelicResolved += OnRelicResolved;
        }

        private static void OnClassChanged(ClassChangedEvent ev)
        {
            if (ev.NewStage <= ev.OldStage || ev.Pawn?.Map == null) return;
            CreditArchiveOnMap(ev.Pawn.Map);
        }

        private static void OnAtlasNodeChanged(AtlasNodeChangedEvent ev)
        {
            if (ev.NewLevel <= ev.OldLevel || Find.Maps == null) return;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                if (CreditArchiveOnMap(Find.Maps[i])) return;
            }
        }

        private static void OnRelicResolved(RelicResolvedEvent ev)
        {
            if (ev.Backlashed || ev.Map == null) return;
            CreditArchiveOnMap(ev.Map);
        }

        public static bool CreditArchiveOnMap(Map map)
        {
            if (map?.listerThings == null) return false;
            ThingDef archiveDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_ArchiveBookcase");
            if (archiveDef == null) return false;
            var list = map.listerThings.ThingsOfDef(archiveDef);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is Building_ArchiveBookcase bc && bc.Spawned && bc.ArchiveProgress < Building_ArchiveBookcase.EntriesRequired)
                {
                    bc.AddArchiveEntry(1);
                    return true;
                }
            }
            return false;
        }
    }

    public class Building_MentorLectern : Building
    {
        private const float LessonRadius = 5.5f;
        private const int PulseTicks = 750;
        private int archiveBonusCount;
        private bool metamagicAspectNear;
        private bool relicNear;
        private bool bestiaryNear;

        public int ArchiveBonusCount => archiveBonusCount;
        public bool HasMetamagicSynergy => metamagicAspectNear;
        public bool HasRelicSynergy => relicNear;
        public bool HasBestiarySynergy => bestiaryNear;

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null) return;
            if ((Find.TickManager.TicksGame + thingIDNumber) % PulseTicks != 0) return;

            archiveBonusCount = CountNearbyArchives();
            metamagicAspectNear = HasNearbyDef("TM_MM_UnknownAspect");
            relicNear = HasNearbyAnyRelic();
            bestiaryNear = HasNearbyDef("TM_AB_BestiaryStand");
            float severityAdd = 0.16f + Math.Min(archiveBonusCount, 2) * 0.05f + (metamagicAspectNear ? 0.04f : 0f);
            float xpGain = 22f + Math.Min(archiveBonusCount, 2) * 8f + (relicNear ? 4f : 0f) + (bestiaryNear ? 4f : 0f);

            HediffDef lessonHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_LessonBuffHD");
            if (lessonHd == null) return;

            float radSq = LessonRadius * LessonRadius;
            var pawns = Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;
                if (p.Position.DistanceToSquared(Position) > radSq) continue;
                HealthUtility.AdjustSeverity(p, lessonHd, severityAdd);
                p.skills?.Learn(SkillDefOf.Intellectual, xpGain, false);
            }
        }

        private int CountNearbyArchives()
        {
            int count = 0;
            ThingDef archiveDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_ArchiveBookcase");
            if (archiveDef == null) return 0;
            var list = Map.listerThings.ThingsOfDef(archiveDef);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= LessonRadius * LessonRadius)
                    count++;
            }
            return count;
        }

        private static readonly string[] RelicDefs =
        {
            "TM_AR_Relic_AshSeal",
            "TM_AR_Relic_SilenceHeart",
            "TM_AR_Relic_AnimaLantern",
            "TM_AR_Relic_BlightIdol"
        };

        private bool HasNearbyDef(string defName)
        {
            ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (d == null) return false;
            var list = Map.listerThings.ThingsOfDef(d);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= LessonRadius * LessonRadius)
                    return true;
            }
            return false;
        }

        private bool HasNearbyAnyRelic()
        {
            for (int i = 0; i < RelicDefs.Length; i++)
                if (HasNearbyDef(RelicDefs[i])) return true;
            return false;
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_LecternInspect".Translate(Math.Min(archiveBonusCount, 2), metamagicAspectNear ? "✓" : "—");
            if (relicNear || bestiaryNear)
                line += "\n" + "TM_AAc_LecternSynergies".Translate(relicNear ? "✓" : "—", bestiaryNear ? "✓" : "—");
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.GetFloatMenuOptions(selPawn)) yield return opt;
            if (!Spawned || Map == null || selPawn == null || !selPawn.IsColonistPlayerControlled) yield break;

            var disciplines = MentorInitiation.GetAscendedMagicDisciplines(selPawn);
            if (disciplines.Count == 0) yield break;

            var colonists = Map.mapPawns.FreeColonistsSpawned;
            for (int d = 0; d < disciplines.Count; d++)
            {
                string classId = disciplines[d];
                string discLabel = MentorInitiation.GetDisciplineLabel(classId);
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn apprentice = colonists[i];
                    if (!MentorInitiation.CanInitiate(selPawn, apprentice, classId)) continue;
                    Pawn target = apprentice;
                    string id = classId;
                    string label = discLabel;
                    yield return new FloatMenuOption(
                        "TM_AAc_InitiateApprentice".Translate(target.LabelShortCap, label),
                        () =>
                        {
                            if (MentorInitiation.TryInitiate(selPawn, target, id))
                            {
                                Messages.Message(
                                    "TM_AAc_InitiatedMessage".Translate(selPawn.LabelShortCap, target.LabelShortCap, label),
                                    target, MessageTypeDefOf.PositiveEvent, false);
                            }
                        });
                }
            }
        }
    }

    public class Building_ArchiveBookcase : Building
    {
        public const int EntriesRequired = 3;
        private int archiveProgress;

        public int ArchiveProgress => archiveProgress;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref archiveProgress, "archiveProgress", 0);
        }

        public void AddArchiveEntry(int amount = 1)
        {
            if (amount <= 0) return;
            archiveProgress = Math.Min(EntriesRequired, archiveProgress + amount);
        }

        public Thing TranscribeHeirloom()
        {
            if (!Spawned || Map == null || archiveProgress < EntriesRequired) return null;
            ThingDef grimoireDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AAc_HeirloomGrimoire");
            if (grimoireDef == null) return null;
            archiveProgress = 0;
            Thing book = ThingMaker.MakeThing(grimoireDef);
            IntVec3 dropCell = InteractionCell.InBounds(Map) ? InteractionCell : Position;
            GenPlace.TryPlaceThing(book, dropCell, Map, ThingPlaceMode.Near);
            Messages.Message("TM_AAc_ArchiveTranscribed".Translate(), book, MessageTypeDefOf.PositiveEvent, false);
            return book;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;
            if (archiveProgress >= EntriesRequired)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_TranscribeLabel".Translate(),
                    defaultDesc = "TM_AAc_TranscribeDesc".Translate(),
                    icon = TexCommand.Install,
                    action = () => TranscribeHeirloom()
                };
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_ArchiveInspect".Translate() + "\n" + "TM_AAc_ArchiveProgress".Translate(archiveProgress, EntriesRequired);
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }

    public class CompProperties_HeirloomGrimoire : CompProperties
    {
        public float intellectualXp = 1800f;
        public int classXp = 120;
        public CompProperties_HeirloomGrimoire() => compClass = typeof(CompHeirloomGrimoire);
    }

    public class CompHeirloomGrimoire : ThingComp
    {
        public CompProperties_HeirloomGrimoire Props => (CompProperties_HeirloomGrimoire)props;

        public bool Study(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health?.hediffSet == null) return false;
            HediffDef insight = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AAc_LegacyInsightHD");
            if (insight != null)
                HealthUtility.AdjustSeverity(pawn, insight, 1.0f);
            pawn.skills?.Learn(SkillDefOf.Intellectual, Props.intellectualXp, true);

            var magic = pawn.GetCompAbilityUserMagic();
            if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                magic.MagicData.MagicUserXP += Props.classXp;
            var might = pawn.GetCompAbilityUserMight();
            if (might != null && might.IsMightUser && might.MightData != null)
                might.MightData.MightUserXP += Props.classXp;

            parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            Messages.Message("TM_AAc_GrimoireStudied".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.CompFloatMenuOptions(selPawn)) yield return opt;
            if (selPawn != null && selPawn.IsColonistPlayerControlled)
            {
                yield return new FloatMenuOption("TM_AAc_StudyGrimoire".Translate(parent.LabelCap), () => Study(selPawn));
            }
        }
    }
}
