using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Core;
using UnityEngine;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    [StaticConstructorOnStartup]
    public static class ArcaneAcademyStartup
    {
        private static bool initialized;
        private static Harmony harmony;

        static ArcaneAcademyStartup()
        {
            EnsureSubscribed();
        }

        public static void EnsureSubscribed()
        {
            if (initialized) return;
            initialized = true;

            RWoMEvents.ClassChanged += OnClassChanged;
            RWoMEvents.AtlasNodeChanged += OnAtlasNodeChanged;
            RWoMEvents.RelicResolved += OnRelicResolved;
            RWoMEvents.AetherSilenceDetonated += OnAetherSilenceDetonated;
            RWoMEvents.SpellCast += OnSpellCast;

            TryApplyHarmonyPatches();
        }

        private static void TryApplyHarmonyPatches()
        {
            if (harmony != null) return;
            try
            {
                harmony = new Harmony("huginn.rwom.arcaneacademy");
                harmony.PatchAll(typeof(ArcaneAcademyStartup).Assembly);
            }
            catch (Exception e)
            {
                Log.Warning("RWoM: Arcane Academy Harmony patch skipped: " + e.Message);
            }
        }

        private static void OnClassChanged(ClassChangedEvent ev)
        {
            if (ev.NewStage <= ev.OldStage || ev.Pawn == null) return;
            if (ev.Pawn.Map != null)
                CreditArchiveOnMap(ev.Pawn.Map);

            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) return;

            int deltaStage = Math.Max(1, (int)ev.NewStage - (int)ev.OldStage);
            gc.EarnInsights(deltaStage * 3, "class_stage");

            // #1 Advance Mentor–Apprentice bond when apprentice progresses a discipline.
            var bond = gc.GetBondForApprentice(ev.Pawn.thingIDNumber);
            if (bond != null && bond.stage != BondStage.Graduated)
            {
                bool sameOrGeneral = string.IsNullOrEmpty(bond.classId) || bond.classId == ev.ClassId;
                if (sameOrGeneral)
                {
                    bond.Advance(deltaStage * 4);
                    if (ev.NewStage >= DisciplineStage.Ascended)
                        gc.TryGraduateBond(ev.Pawn, out _);
                }
            }
        }

        private static void OnAtlasNodeChanged(AtlasNodeChangedEvent ev)
        {
            if (ev.NewLevel <= ev.OldLevel) return;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc != null)
            {
                int bonus = gc.HasCharter(AcademyCharters.LeylineTheorists) ? 5 : 3;
                gc.EarnInsights(bonus, "atlas_node");
            }

            if (Find.Maps == null) return;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                if (CreditArchiveOnMap(Find.Maps[i])) return;
            }
        }

        private static void OnRelicResolved(RelicResolvedEvent ev)
        {
            var gc = GameComponent_ArcaneAcademy.Current;
            if (ev.Backlashed)
            {
                gc?.AddTension(12);
                return;
            }

            if (gc != null)
            {
                int bonus = gc.HasCharter(AcademyCharters.RelicStewards) ? 6 : 4;
                gc.EarnInsights(bonus, "relic_resolved");
            }

            if (ev.Map != null)
                CreditArchiveOnMap(ev.Map);
        }

        private static void OnAetherSilenceDetonated(AetherSilenceDetonatedEvent ev)
        {
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) return;
            gc.AddTension(ev.IsVoidCollapse ? 18 : 10);
            if (ev.SilencedCount > 0 && gc.HasCharter(AcademyCharters.CounterSpellDrill))
                gc.EarnInsights(1, "counterspell_silence");
        }

        // O(1) early exit for non-bonded casters + per-bond cooldown throttle (zero hot-path overhead).
        private static void OnSpellCast(SpellCastEvent ev)
        {
            Pawn caster = ev.Caster;
            if (caster == null || caster.Faction != Faction.OfPlayer) return;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null || !gc.IsActiveApprentice(caster.thingIDNumber)) return;

            var bond = gc.GetBondForApprentice(caster.thingIDNumber);
            if (bond == null || bond.stage == BondStage.Graduated) return;
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now - bond.lastSpellCreditTick < 300) return;
            bond.lastSpellCreditTick = now;

            if (bond.progress < MentorBond.PracticeTarget)
            {
                bond.Advance(1);
                if (bond.stage == BondStage.Exam && caster.Map != null)
                {
                    Messages.Message("TM_AAc_BondExamReady".Translate(caster.LabelShortCap), caster, MessageTypeDefOf.PositiveEvent, false);
                }
            }
        }

        // Soft-reflection API used by RWoM: Aetheric Bestiary (signature must stay intact).
        public static bool CreditArchiveOnMap(Map map)
        {
            if (map?.listerThings == null) return false;
            AcademyDefs.EnsureInitialized();
            ThingDef archiveDef = AcademyDefs.ArchiveBookcase;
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

    /// <summary>
    /// #10 Memorial Codex spawn on colonist mage death + #8 tension buildup on colony loss.
    /// Early-returns immediately for non-player / non-humanlike pawns.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class Patch_PawnKill_MemorialCodex
    {
        public static void Postfix(Pawn __instance)
        {
            if (__instance == null || __instance.Faction != Faction.OfPlayer) return;
            if (__instance.RaceProps?.Humanlike != true) return;

            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) return;

            gc.AddTension(22);

            bool isGifted = false;
            var magic = __instance.GetCompAbilityUserMagic();
            var might = __instance.GetCompAbilityUserMight();
            if ((magic != null && magic.IsMagicUser) || (might != null && might.IsMightUser))
                isGifted = true;
            if (!isGifted && gc.HasAnyActiveBondParticipant(__instance.thingIDNumber))
                isGifted = true;
            if (!isGifted) return;

            if (!gc.TryMarkMemorialized(__instance.thingIDNumber)) return;

            Map map = __instance.MapHeld ?? Find.AnyPlayerHomeMap;
            if (map == null) return;

            AcademyDefs.EnsureInitialized();
            ThingDef codexDef = AcademyDefs.MemorialCodex;
            if (codexDef == null) return;

            float honestFraction = GameComponent_ArcaneAcademy.ComputeHonestProgressFraction(__instance, out string classId, out int stage);
            Thing codex = ThingMaker.MakeThing(codexDef);
            var comp = codex.TryGetComp<CompMemorialCodex>();
            if (comp != null)
            {
                comp.SetMemorial(__instance.LabelShortCap, classId, stage, honestFraction);
            }

            IntVec3 dropCell = __instance.PositionHeld;
            if (!dropCell.IsValid || !dropCell.InBounds(map))
            {
                Thing lectern = null;
                if (AcademyDefs.MentorLectern != null)
                {
                    var lecterns = map.listerThings.ThingsOfDef(AcademyDefs.MentorLectern);
                    if (lecterns.Count > 0) lectern = lecterns[0];
                }
                dropCell = lectern != null ? lectern.Position : map.Center;
            }

            GenPlace.TryPlaceThing(codex, dropCell, map, ThingPlaceMode.Near);
            Messages.Message(
                "TM_AAc_MemorialCreated".Translate(__instance.LabelShortCap, Math.Round(honestFraction * 100f)),
                codex, MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class Building_MentorLectern : Building
    {
        private const float LessonRadius = 5.5f;
        private const float LessonRadiusSq = LessonRadius * LessonRadius;
        private const int PulseTicks = 750;

        private int archiveBonusCount;
        private bool metamagicAspectNear;
        private bool relicNear;
        private bool bestiaryNear;
        private AcademyRoomRole cachedRole;
        private bool hasShortcut;

        public int ArchiveBonusCount => archiveBonusCount;
        public bool HasMetamagicSynergy => metamagicAspectNear;
        public bool HasRelicSynergy => relicNear;
        public bool HasBestiarySynergy => bestiaryNear;
        public AcademyRoomRole CurrentRoomRole => cachedRole;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            MapComponent_ArcaneAcademy.For(map)?.InvalidateRoom(this.GetRoom());
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Room room = this.GetRoom();
            Map oldMap = Map;
            base.DeSpawn(mode);
            MapComponent_ArcaneAcademy.For(oldMap)?.InvalidateRoom(room);
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null) return;
            if ((Find.TickManager.TicksGame + thingIDNumber) % PulseTicks != 0) return;

            AcademyDefs.EnsureInitialized();
            archiveBonusCount = CountNearbyDef(AcademyDefs.ArchiveBookcase);
            metamagicAspectNear = HasNearbyDef(AcademyDefs.MetamagicUnknownAspect);
            relicNear = HasNearbyAnyRelic();
            bestiaryNear = HasNearbyDef(AcademyDefs.BestiaryStand);

            var roomInfo = MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this);
            cachedRole = roomInfo?.Role ?? AcademyRoomRole.None;
            hasShortcut = roomInfo?.HasHiddenConduit ?? false;

            float roleBonus = cachedRole == AcademyRoomRole.StudyHall ? 0.06f : (cachedRole == AcademyRoomRole.SpecimenGallery ? 0.04f : 0f);
            float shortcutBonus = hasShortcut ? 0.04f : 0f;
            float severityAdd = 0.16f + Math.Min(archiveBonusCount, 2) * 0.05f + (metamagicAspectNear ? 0.04f : 0f) + roleBonus + shortcutBonus;
            float xpGain = 22f + Math.Min(archiveBonusCount, 2) * 8f + (relicNear ? 4f : 0f) + (bestiaryNear ? 4f : 0f)
                + (cachedRole == AcademyRoomRole.StudyHall ? 8f : 0f);

            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc != null && gc.HasCharter(AcademyCharters.LeylineTheorists))
                xpGain *= 1.2f;

            HediffDef lessonHd = AcademyDefs.LessonBuffHD;
            if (lessonHd == null) return;

            int listeners = 0;
            var pawns = Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;
                if (p.Position.DistanceToSquared(Position) > LessonRadiusSq) continue;

                listeners++;
                HealthUtility.AdjustSeverity(p, lessonHd, severityAdd);
                p.skills?.Learn(SkillDefOf.Intellectual, xpGain, false);

                // #1 Active apprentice near mentor earns accelerated XP + Theory bond progress!
                if (gc != null && gc.IsActiveApprentice(p.thingIDNumber))
                {
                    var bond = gc.GetBondForApprentice(p.thingIDNumber);
                    if (bond != null && bond.stage != BondStage.Graduated)
                    {
                        bool mentorNear = false;
                        Pawn mentor = GameComponent_ArcaneAcademy.FindSpawnedPawnById(Map, bond.mentorId);
                        if (mentor != null && mentor.Position.DistanceToSquared(Position) <= LessonRadiusSq)
                            mentorNear = true;

                        int classXp = mentorNear ? 35 : 15;
                        var magic = p.GetCompAbilityUserMagic();
                        if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                            magic.MagicData.MagicUserXP += classXp;
                        if (mentorNear)
                        {
                            bond.Advance(1);
                            if (mentor != null)
                                mentor.skills?.Learn(SkillDefOf.Intellectual, 14f, false);
                        }
                    }
                }
            }

            // #8 Track real lecture participation (capped tension/lecture counter, NO passive Insights regen!).
            if (gc != null && listeners >= 2)
                gc.lecturesHeldSinceSymposium = Math.Min(20, gc.lecturesHeldSinceSymposium + 1);
        }

        private int CountNearbyDef(ThingDef def)
        {
            if (def == null) return 0;
            int count = 0;
            var list = Map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= LessonRadiusSq)
                    count++;
            }
            return count;
        }

        private bool HasNearbyDef(ThingDef def)
        {
            if (def == null) return false;
            var list = Map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= LessonRadiusSq)
                    return true;
            }
            return false;
        }

        private bool HasNearbyAnyRelic()
        {
            var relics = AcademyDefs.RelicDefs;
            for (int i = 0; i < relics.Length; i++)
                if (HasNearbyDef(relics[i])) return true;
            return false;
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_LecternInspect".Translate(Math.Min(archiveBonusCount, 2), metamagicAspectNear ? "✓" : "—");
            if (relicNear || bestiaryNear)
                line += "\n" + "TM_AAc_LecternSynergies".Translate(relicNear ? "✓" : "—", bestiaryNear ? "✓" : "—");
            if (cachedRole != AcademyRoomRole.None)
                line += "\n" + "TM_AAc_RoomRoleLine".Translate(MapComponent_ArcaneAcademy.RoleLabelKey(cachedRole).Translate());
            if (hasShortcut)
                line += "\n" + "TM_AAc_ShortcutActive".Translate();
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc != null)
                line += "\n" + "TM_AAc_InsightsLine".Translate(gc.insights, gc.tensionScore);
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) yield break;

            yield return new Command_Action
            {
                defaultLabel = "TM_AAc_OpenLedgerLabel".Translate(),
                defaultDesc = "TM_AAc_OpenLedgerDesc".Translate(),
                icon = TexCommand.DesirePower,
                action = () => Find.WindowStack.Add(new Dialog_AcademyLedger(Map))
            };

            if (gc.pendingCharterOffers.Count > 0)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_PickCharterLabel".Translate(),
                    defaultDesc = "TM_AAc_PickCharterDesc".Translate(),
                    icon = TexCommand.Install,
                    action = () => Find.WindowStack.Add(new Dialog_FacultyCharter())
                };
            }

            if (Spawned && Map != null)
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                bool canSymp = gc.CanHostSymposium(now);
                var sympCmd = new Command_Action
                {
                    defaultLabel = "TM_AAc_SymposiumLabel".Translate(),
                    defaultDesc = "TM_AAc_SymposiumDesc".Translate(gc.tensionScore, gc.lecturesHeldSinceSymposium),
                    icon = TexCommand.Attack,
                    action = () => SymposiumManager.HostSymposium(this)
                };
                if (!canSymp)
                {
                    int hrs = Math.Max(1, (gc.symposiumCooldownTick - now) / 2500);
                    sympCmd.Disable("TM_AAc_CooldownHours".Translate(hrs));
                }
                yield return sympCmd;
            }
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.GetFloatMenuOptions(selPawn)) yield return opt;
            if (!Spawned || Map == null || selPawn == null || !selPawn.IsColonistPlayerControlled) yield break;

            var gc = GameComponent_ArcaneAcademy.Current;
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
                    if (apprentice == null || ReferenceEquals(apprentice, selPawn)) continue;

                    if (MentorInitiation.CanInitiate(selPawn, apprentice, classId))
                    {
                        Pawn target = apprentice;
                        string id = classId;
                        string label = discLabel;
                        yield return new FloatMenuOption(
                            "TM_AAc_InitiateApprentice".Translate(target.LabelShortCap, label),
                            () =>
                            {
                                if (gc != null && gc.requireBondRiteForInitiation && !gc.TrySpendInsights(3, false))
                                {
                                    Messages.Message("TM_AAc_NeedInsights".Translate(3), MessageTypeDefOf.RejectInput, false);
                                    return;
                                }
                                if (MentorInitiation.TryInitiate(selPawn, target, id))
                                {
                                    gc?.CreateOrRefreshBond(selPawn, target, id);
                                    Messages.Message(
                                        "TM_AAc_InitiatedMessage".Translate(selPawn.LabelShortCap, target.LabelShortCap, label),
                                        target, MessageTypeDefOf.PositiveEvent, false);
                                }
                            });
                    }
                    else if (gc != null && !gc.IsActiveApprentice(apprentice.thingIDNumber) && ClassIdentity.TryGetState(apprentice, out var appState))
                    {
                        var found = appState.Find(classId);
                        if (found != null && found.Stage < InitiationStage.Ascended)
                        {
                            Pawn target = apprentice;
                            string id = classId;
                            string label = discLabel;
                            yield return new FloatMenuOption(
                                "TM_AAc_FormBondOption".Translate(target.LabelShortCap, label),
                                () =>
                                {
                                    gc.CreateOrRefreshBond(selPawn, target, id);
                                    Messages.Message(
                                        "TM_AAc_BondFormedMessage".Translate(selPawn.LabelShortCap, target.LabelShortCap, label),
                                        target, MessageTypeDefOf.PositiveEvent, false);
                                });
                        }
                    }
                }
            }
        }
    }

    public class Building_ArchiveBookcase : Building
    {
        public const int EntriesRequired = 3;
        private int archiveProgress;
        private int lastAuthorId;
        private string lastAuthorName = string.Empty;
        private string lastClassId = "general";

        public int ArchiveProgress => archiveProgress;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            MapComponent_ArcaneAcademy.For(map)?.InvalidateRoom(this.GetRoom());
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Room room = this.GetRoom();
            Map oldMap = Map;
            base.DeSpawn(mode);
            MapComponent_ArcaneAcademy.For(oldMap)?.InvalidateRoom(room);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref archiveProgress, "archiveProgress", 0);
            Scribe_Values.Look(ref lastAuthorId, "aa_lastAuthorId", 0);
            Scribe_Values.Look(ref lastAuthorName, "aa_lastAuthorName", string.Empty);
            Scribe_Values.Look(ref lastClassId, "aa_lastClassId", "general");
        }

        public void AddArchiveEntry(int amount = 1)
        {
            if (amount <= 0) return;
            archiveProgress = Math.Min(EntriesRequired, archiveProgress + amount);
        }

        public Thing TranscribeHeirloom()
        {
            return TranscribeInternal(false, null);
        }

        public Thing TranscribeMasterFolio(Pawn author)
        {
            return TranscribeInternal(true, author);
        }

        private Thing TranscribeInternal(bool asMasterFolio, Pawn author)
        {
            if (!Spawned || Map == null || archiveProgress < EntriesRequired) return null;
            AcademyDefs.EnsureInitialized();
            var gc = GameComponent_ArcaneAcademy.Current;

            if (asMasterFolio && (gc == null || !gc.TrySpendInsights(8, false)))
            {
                Messages.Message("TM_AAc_NeedInsights".Translate(8), MessageTypeDefOf.RejectInput, false);
                return null;
            }

            ThingDef bookDef = asMasterFolio ? AcademyDefs.MasterFolio : AcademyDefs.HeirloomGrimoire;
            if (bookDef == null) return null;

            archiveProgress = 0;
            Thing book = ThingMaker.MakeThing(bookDef);

            string authorName = author?.LabelShortCap ?? (string.IsNullOrEmpty(lastAuthorName) ? "Colony Archive" : lastAuthorName);
            int authorId = author?.thingIDNumber ?? lastAuthorId;
            string classId = lastClassId;
            int stageValue = 1;
            int score = asMasterFolio ? 200 : 100;
            if (author != null)
            {
                score += (int)(author.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0) * 10;
                float frac = GameComponent_ArcaneAcademy.ComputeHonestProgressFraction(author, out string cid, out int st);
                if (!string.IsNullOrEmpty(cid)) classId = cid;
                stageValue = Math.Max(1, st);
                score += (int)(frac * 100f);
            }

            if (gc != null)
            {
                var roomInfo = MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this);
                if (roomInfo?.Role == AcademyRoomRole.Scriptorium) score += 25;
                if (roomInfo?.HasHiddenConduit == true) score += 15;
                if (gc.HasCharter(AcademyCharters.ScriptoriumGuild)) score += 30;

                var (beat, gen, streak) = gc.RecordLineageContribution(classId, authorId, authorName, stageValue, score);
                var lineageComp = book.TryGetComp<CompHeirloomGrimoire>();
                if (lineageComp != null)
                {
                    lineageComp.SetLineage(authorName, classId, gen, score, beat, streak);
                }

                if (beat)
                {
                    gc.EarnInsights(2, "lineage_record");
                    Messages.Message("TM_AAc_LineageRecordBeat".Translate(authorName, gen, score), book, MessageTypeDefOf.PositiveEvent, false);
                }
            }

            IntVec3 dropCell = InteractionCell.InBounds(Map) ? InteractionCell : Position;
            GenPlace.TryPlaceThing(book, dropCell, Map, ThingPlaceMode.Near);
            Messages.Message(
                (asMasterFolio ? "TM_AAc_MasterFolioTranscribed" : "TM_AAc_ArchiveTranscribed").Translate(),
                book, MessageTypeDefOf.PositiveEvent, false);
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

                var gc = GameComponent_ArcaneAcademy.Current;
                if (gc != null && AcademyDefs.MasterFolio != null)
                {
                    var mf = new Command_Action
                    {
                        defaultLabel = "TM_AAc_TranscribeMasterLabel".Translate(),
                        defaultDesc = "TM_AAc_TranscribeMasterDesc".Translate(8),
                        icon = TexCommand.DesirePower,
                        action = () =>
                        {
                            Pawn best = null;
                            int bestLvl = -1;
                            var pawns = Map.mapPawns.FreeColonistsSpawned;
                            for (int i = 0; i < pawns.Count; i++)
                            {
                                Pawn p = pawns[i];
                                int lvl = p?.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
                                if (p != null && lvl > bestLvl)
                                {
                                    bestLvl = lvl;
                                    best = p;
                                }
                            }
                            TranscribeMasterFolio(best);
                        }
                    };
                    if (gc.insights < 8)
                        mf.Disable("TM_AAc_NeedInsights".Translate(8));
                    yield return mf;
                }
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "TM_AAc_ArchiveInspect".Translate() + "\n" + "TM_AAc_ArchiveProgress".Translate(archiveProgress, EntriesRequired);
            var roomInfo = MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this);
            if (roomInfo != null && roomInfo.Role != AcademyRoomRole.None)
                line += "\n" + "TM_AAc_RoomRoleLine".Translate(MapComponent_ArcaneAcademy.RoleLabelKey(roomInfo.Role).Translate());
            return string.IsNullOrEmpty(baseStr) ? line : baseStr + "\n" + line;
        }
    }

    public class CompProperties_HeirloomGrimoire : CompProperties
    {
        public float intellectualXp = 1800f;
        public int classXp = 120;
        public bool isMasterFolio;
        public CompProperties_HeirloomGrimoire() => compClass = typeof(CompHeirloomGrimoire);
    }

    public class CompHeirloomGrimoire : ThingComp
    {
        public CompProperties_HeirloomGrimoire Props => (CompProperties_HeirloomGrimoire)props;

        private string authorName = string.Empty;
        private string classId = string.Empty;
        private int generation;
        private int recordScore;
        private bool beatPreviousRecord;
        private int streakCount = 1;

        public string AuthorName => authorName;
        public int Generation => generation;
        public int RecordScore => recordScore;
        public bool BeatPreviousRecord => beatPreviousRecord;

        public void SetLineage(string author, string clsId, int gen, int score, bool beat, int streak)
        {
            authorName = author ?? string.Empty;
            classId = clsId ?? string.Empty;
            generation = Math.Max(1, gen);
            recordScore = score;
            beatPreviousRecord = beat;
            streakCount = Math.Max(1, streak);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref authorName, "aa_authorName", string.Empty);
            Scribe_Values.Look(ref classId, "aa_classId", string.Empty);
            Scribe_Values.Look(ref generation, "aa_generation", 0);
            Scribe_Values.Look(ref recordScore, "aa_recordScore", 0);
            Scribe_Values.Look(ref beatPreviousRecord, "aa_beatRecord", false);
            Scribe_Values.Look(ref streakCount, "aa_streakCount", 1);
        }

        public bool Study(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health?.hediffSet == null) return false;
            AcademyDefs.EnsureInitialized();
            HediffDef insight = AcademyDefs.LegacyInsightHD;
            if (insight != null)
                HealthUtility.AdjustSeverity(pawn, insight, Props.isMasterFolio ? 1.0f : 0.85f);
            if (Props.isMasterFolio && AcademyDefs.GraduateSpikeHD != null)
                HealthUtility.AdjustSeverity(pawn, AcademyDefs.GraduateSpikeHD, 0.75f);

            float comboMult = 1f + Math.Min(streakCount - 1, 5) * 0.08f + (beatPreviousRecord ? 0.15f : 0f);
            pawn.skills?.Learn(SkillDefOf.Intellectual, Props.intellectualXp * comboMult, true);

            int classXpGain = (int)Math.Round(Props.classXp * comboMult);
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                magic.MagicData.MagicUserXP += classXpGain;
            var might = pawn.GetCompAbilityUserMight();
            if (might != null && might.IsMightUser && might.MightData != null)
                might.MightData.MightUserXP += classXpGain;

            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc != null && gc.IsActiveApprentice(pawn.thingIDNumber))
            {
                var bond = gc.GetBondForApprentice(pawn.thingIDNumber);
                if (bond != null) bond.Advance(Props.isMasterFolio ? 3 : 2);
            }

            parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            Messages.Message("TM_AAc_GrimoireStudied".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public override string CompInspectStringExtra()
        {
            if (generation <= 0) return string.Empty;
            string beatMark = beatPreviousRecord ? " ★" : string.Empty;
            return "TM_AAc_LineageInspect".Translate(
                string.IsNullOrEmpty(authorName) ? "?" : authorName,
                generation,
                recordScore,
                streakCount) + beatMark;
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
