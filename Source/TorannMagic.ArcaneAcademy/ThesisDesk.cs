using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Core;
using UnityEngine;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public enum ThesisMode
    {
        Idle = 0,
        SafeLecture = 1,
        RiskyThesis = 2
    }

    /// <summary>
    /// #3 Experimental Thesis Desk (Risk & Reward + Press Your Luck).
    /// Safe route: slow steady 1x draft with zero backlash.
    /// Risky route: ~3x faster doubling draft (1 -> 2 -> 4 -> 8 -> 16) that the player
    /// MUST manually bank at any moment; pushing further raises visible backlash chance.
    /// Slipping destroys the unbanked draft and triggers strain/tension (#20 Systems Collide).
    /// </summary>
    public class Building_ThesisDesk : Building
    {
        private const int PulseTicks = 500;
        private const int MaxPushSteps = 5; // pot values: 1, 2, 4, 8, 16

        private ThesisMode mode;
        private int unbankedStep;
        private int stepTicksAccum;
        private int lastBacklashPercent;
        private int lastRunBestStep;
        private int activeScholarId;
        private bool lastAttemptFailed;

        public ThesisMode Mode => mode;
        public int UnbankedStep => unbankedStep;
        public int UnbankedPotValue => unbankedStep <= 0 ? 0 : (1 << Math.Min(unbankedStep - 1, MaxPushSteps - 1));
        public bool LastAttemptFailed => lastAttemptFailed;
        public int LastRunBestStep => lastRunBestStep;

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
            Scribe_Values.Look(ref mode, "aa_thesisMode", ThesisMode.Idle);
            Scribe_Values.Look(ref unbankedStep, "aa_unbankedStep", 0);
            Scribe_Values.Look(ref stepTicksAccum, "aa_stepTicksAccum", 0);
            Scribe_Values.Look(ref lastBacklashPercent, "aa_lastBacklashPct", 0);
            Scribe_Values.Look(ref lastRunBestStep, "aa_lastBestStep", 0);
            Scribe_Values.Look(ref activeScholarId, "aa_activeScholarId", 0);
            Scribe_Values.Look(ref lastAttemptFailed, "aa_lastFailed", false);
        }

        public int ComputeBacklashChancePercent(int targetStep)
        {
            if (mode != ThesisMode.RiskyThesis || targetStep <= 1) return 0;
            int raw = (targetStep - 1) * 18; // 18%, 36%, 54%, 72%
            var roomInfo = Spawned && Map != null ? MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this) : null;
            if (roomInfo?.Role == AcademyRoomRole.Scriptorium) raw -= 6;
            if (roomInfo?.HasHiddenConduit == true) raw -= 8;
            var gc = Verse.Current.Game != null ? GameComponent_ArcaneAcademy.Current : null;
            if (gc != null && gc.HasCharter(AcademyCharters.ScriptoriumGuild)) raw -= 5;
            return Math.Clamp(raw, 5, 85);
        }

        private int StepDurationTicks()
        {
            int baseTicks = mode == ThesisMode.SafeLecture ? 4500 : 1500; // Risky is 3x faster (#1)
            var roomInfo = Spawned && Map != null ? MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this) : null;
            if (roomInfo?.HasHiddenConduit == true)
                baseTicks = (int)(baseTicks * 0.85f); // #17 Hidden shortcut saves 15%
            return baseTicks;
        }

        public bool StartSafeLecture(Pawn scholar = null)
        {
            mode = ThesisMode.SafeLecture;
            unbankedStep = Math.Max(1, unbankedStep);
            stepTicksAccum = 0;
            lastAttemptFailed = false;
            lastBacklashPercent = 0;
            activeScholarId = scholar?.thingIDNumber ?? 0;
            return true;
        }

        public bool StartRiskyThesis(Pawn scholar = null)
        {
            mode = ThesisMode.RiskyThesis;
            unbankedStep = 1;
            stepTicksAccum = 0;
            lastAttemptFailed = false;
            lastBacklashPercent = ComputeBacklashChancePercent(2);
            activeScholarId = scholar?.thingIDNumber ?? 0;
            return true;
        }

        /// <summary>
        /// Press Your Luck step: explicitly pushes the draft one tier higher.
        /// Accepts an optional deterministic roll [0..99] for headless regression tests.
        /// </summary>
        public bool PushFurther(int? forcedRoll0to99 = null)
        {
            if (mode != ThesisMode.RiskyThesis || unbankedStep <= 0 || unbankedStep >= MaxPushSteps)
                return false;

            int nextStep = unbankedStep + 1;
            int backlashPct = ComputeBacklashChancePercent(nextStep);
            lastBacklashPercent = backlashPct;
            int roll = forcedRoll0to99 ?? Rand.Range(0, 100);

            if (roll < backlashPct)
            {
                TriggerBacklash();
                return false;
            }

            unbankedStep = nextStep;
            lastRunBestStep = Math.Max(lastRunBestStep, unbankedStep);
            if (Spawned && Map != null)
            {
                MoteMaker.ThrowText(DrawPos, Map, $"+{UnbankedPotValue}", new Color(0.45f, 0.9f, 1f), 2.5f);
            }
            return true;
        }

        /// <summary>
        /// Manual Bank button (#2 Press Your Luck rule: NEVER auto-bank!).
        /// </summary>
        public int BankDraft()
        {
            if (unbankedStep <= 0) return 0;
            int payout = mode == ThesisMode.SafeLecture ? Math.Max(1, unbankedStep) : UnbankedPotValue;
            lastRunBestStep = Math.Max(lastRunBestStep, unbankedStep);

            var gc = Verse.Current.Game != null ? GameComponent_ArcaneAcademy.Current : null;
            gc?.EarnInsights(payout, mode == ThesisMode.SafeLecture ? "thesis_safe" : "thesis_risky");

            // Bonus archive credit on strong risky drafts
            if (Spawned && Map != null && payout >= 4)
            {
                ArcaneAcademyStartup.CreditArchiveOnMap(Map);
            }

            if (Spawned && Map != null)
            {
                Pawn scholar = GameComponent_ArcaneAcademy.FindSpawnedPawnById(Map, activeScholarId);
                scholar?.skills?.Learn(SkillDefOf.Intellectual, payout * 180f, true);
                Messages.Message("TM_AAc_ThesisBanked".Translate(payout), this, MessageTypeDefOf.PositiveEvent, false);
            }

            unbankedStep = 0;
            stepTicksAccum = 0;
            mode = ThesisMode.Idle;
            lastBacklashPercent = 0;
            lastAttemptFailed = false;
            return payout;
        }

        private void TriggerBacklash()
        {
            int lostPot = UnbankedPotValue;
            lastRunBestStep = Math.Max(lastRunBestStep, unbankedStep);
            unbankedStep = 0;
            stepTicksAccum = 0;
            mode = ThesisMode.Idle;
            lastAttemptFailed = true;

            var gc = Verse.Current.Game != null ? GameComponent_ArcaneAcademy.Current : null;
            gc?.AddTension(15);

            if (Spawned && Map != null)
            {
                AcademyDefs.EnsureInitialized();
                Pawn scholar = GameComponent_ArcaneAcademy.FindSpawnedPawnById(Map, activeScholarId);
                if (scholar != null && AcademyDefs.ThesisStrainHD != null)
                {
                    // Soft mitigation if Aether Medicine Stabilization Pod is in the room/nearby
                    bool podNear = AcademyDefs.AetherStabilizationPod != null && HasNearbyDef(AcademyDefs.AetherStabilizationPod, 6f);
                    HealthUtility.AdjustSeverity(scholar, AcademyDefs.ThesisStrainHD, podNear ? 0.35f : 0.75f);
                }

                // Publish backlash pulse through RWoMEvents so Bastion/Medicine/other addons can react (#20).
                bool barrierNear = AcademyDefs.AetherBarrierPylon != null && HasNearbyDef(AcademyDefs.AetherBarrierPylon, 7f);
                if (!barrierNear)
                {
                    RWoMEvents.RaiseAetherSilenceDetonated(Map, Position, false, 3.2f, 0.25f, 0.12f, 0, Array.Empty<Pawn>());
                }

                Messages.Message("TM_AAc_ThesisBacklash".Translate(lostPot), this, MessageTypeDefOf.NegativeEvent, false);
            }
        }

        private bool HasNearbyDef(ThingDef def, float radius)
        {
            float radSq = radius * radius;
            var list = Map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < list.Count; i++)
                if (list[i].Spawned && list[i].Position.DistanceToSquared(Position) <= radSq)
                    return true;
            return false;
        }

        protected override void Tick()
        {
            base.Tick();
            if (mode == ThesisMode.Idle || !Spawned || Map == null) return;
            if ((Find.TickManager.TicksGame + thingIDNumber) % PulseTicks != 0) return;

            // Safe mode passively ticks up to 3 (slow, safe, predictable — never auto-banks!).
            if (mode == ThesisMode.SafeLecture && unbankedStep < 3)
            {
                stepTicksAccum += PulseTicks;
                if (stepTicksAccum >= StepDurationTicks())
                {
                    stepTicksAccum = 0;
                    unbankedStep++;
                    MoteMaker.ThrowText(DrawPos, Map, $"+{unbankedStep}", new Color(0.85f, 0.9f, 0.6f), 2.0f);
                }
            }
            else if (mode == ThesisMode.RiskyThesis)
            {
                // Risky draft grows fast up to step 1 automatically, then player chooses Push or Bank!
                lastBacklashPercent = ComputeBacklashChancePercent(Math.Min(unbankedStep + 1, MaxPushSteps));
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;

            if (mode == ThesisMode.Idle)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_ThesisSafeLabel".Translate(),
                    defaultDesc = "TM_AAc_ThesisSafeDesc".Translate(),
                    icon = TexCommand.Install,
                    action = () => StartSafeLecture()
                };
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_ThesisRiskyLabel".Translate(),
                    defaultDesc = "TM_AAc_ThesisRiskyDesc".Translate(ComputeBacklashChancePercent(2)),
                    icon = TexCommand.Attack,
                    action = () => StartRiskyThesis()
                };
                yield break;
            }

            yield return new Command_Action
            {
                defaultLabel = "TM_AAc_ThesisBankLabel".Translate(mode == ThesisMode.SafeLecture ? unbankedStep : UnbankedPotValue),
                defaultDesc = "TM_AAc_ThesisBankDesc".Translate(),
                icon = TexCommand.Install,
                action = () => BankDraft()
            };

            if (mode == ThesisMode.RiskyThesis && unbankedStep < MaxPushSteps)
            {
                int nextChance = ComputeBacklashChancePercent(unbankedStep + 1);
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_ThesisPushLabel".Translate(UnbankedPotValue * 2, nextChance),
                    defaultDesc = "TM_AAc_ThesisPushDesc".Translate(nextChance),
                    icon = TexCommand.Attack,
                    action = () => PushFurther()
                };
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string status;
            if (mode == ThesisMode.Idle)
            {
                status = lastAttemptFailed
                    ? "TM_AAc_ThesisInspectFailed".Translate(lastRunBestStep, MaxPushSteps)
                    : "TM_AAc_ThesisInspectIdle".Translate();
            }
            else
            {
                int pot = mode == ThesisMode.SafeLecture ? unbankedStep : UnbankedPotValue;
                status = "TM_AAc_ThesisInspectActive".Translate(
                    mode == ThesisMode.SafeLecture ? "Safe" : "Risky",
                    pot,
                    unbankedStep,
                    MaxPushSteps,
                    lastBacklashPercent);
            }
            var roomInfo = Spawned && Map != null ? MapComponent_ArcaneAcademy.For(Map)?.GetRoomInfo(this) : null;
            if (roomInfo != null && roomInfo.Role != AcademyRoomRole.None)
                status += "\n" + "TM_AAc_RoomRoleLine".Translate(MapComponent_ArcaneAcademy.RoleLabelKey(roomInfo.Role).Translate());
            return string.IsNullOrEmpty(baseStr) ? status : baseStr + "\n" + status;
        }
    }
}
