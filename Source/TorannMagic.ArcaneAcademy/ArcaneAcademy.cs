using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public class Building_MentorLectern : Building
    {
        private const float LessonRadius = 5.5f;
        private const int PulseTicks = 750;
        private int archiveBonusCount;
        private bool metamagicAspectNear;

        public int ArchiveBonusCount => archiveBonusCount;
        public bool HasMetamagicSynergy => metamagicAspectNear;

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null) return;
            if ((Find.TickManager.TicksGame + thingIDNumber) % PulseTicks != 0) return;

            archiveBonusCount = CountNearbyArchives();
            metamagicAspectNear = HasNearbyUnknownAspect();
            float severityAdd = 0.16f + Math.Min(archiveBonusCount, 2) * 0.05f + (metamagicAspectNear ? 0.04f : 0f);
            float xpGain = 22f + Math.Min(archiveBonusCount, 2) * 8f;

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

        private bool HasNearbyUnknownAspect()
        {
            ThingDef aspectDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MM_UnknownAspect");
            if (aspectDef == null) return false;
            var list = Map.listerThings.ThingsOfDef(aspectDef);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= LessonRadius * LessonRadius)
                    return true;
            }
            return false;
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_LecternInspect".Translate(Math.Min(archiveBonusCount, 2), metamagicAspectNear ? "✓" : "—");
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
        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_ArchiveInspect".Translate();
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }

    public class CompProperties_HeirloomGrimoire : CompProperties
    {
        public float intellectualXp = 1800f;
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
