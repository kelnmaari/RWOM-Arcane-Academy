using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public enum TrialPhase
    {
        Idle = 0,
        WindUp = 1,
        Strike = 2,
        Recover = 3
    }

    public enum TrialAttackKind
    {
        ArcPulse = 0,
        SweepBeam = 1,
        NullBurst = 2
    }

    /// <summary>
    /// #4 Arcane Trial Circle (Telegraphed Danger + Instant Retry + Press Your Luck waves).
    /// Non-lethal practical exams: distinct wind-up / strike / recover rhythm, honest So Close
    /// progress fraction on failure, and one-click in-memory Instant Retry (no reload, no menu).
    /// </summary>
    public class Building_TrialCircle : Building
    {
        private const int WindUpTicks = 45;   // ~0.75s readable telegraph
        private const int StrikeTicks = 12;   // sharp strike window
        private const int RecoverTicks = 55;  // opening for the examinee
        private const int TargetWavesToPass = 3;

        private bool trialActive;
        private int examineeId;
        private int currentWave;
        private int waveProgress;
        private int bestWaveProgress;
        private int waveGoal = 3;
        private TrialPhase phase;
        private int phaseTicksLeft;
        private TrialAttackKind attackKind;
        private bool lastFailed;
        private int lastFailurePct;
        private int bestFailurePct;
        private bool bracedForStrike;

        public bool TrialActive => trialActive;
        public int CurrentWave => currentWave;
        public TrialPhase Phase => phase;
        public TrialAttackKind CurrentAttack => attackKind;
        public int LastFailurePercent => lastFailurePct;
        public int BestFailurePercent => bestFailurePct;
        public bool LastFailed => lastFailed;

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            MapComponent_ArcaneAcademy.For(Map)?.ReleaseTrialSlot(thingIDNumber);
            base.DeSpawn(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref trialActive, "aa_trialActive", false);
            Scribe_Values.Look(ref examineeId, "aa_examineeId", 0);
            Scribe_Values.Look(ref currentWave, "aa_currentWave", 0);
            Scribe_Values.Look(ref waveProgress, "aa_waveProgress", 0);
            Scribe_Values.Look(ref bestWaveProgress, "aa_bestWaveProgress", 0);
            Scribe_Values.Look(ref phase, "aa_trialPhase", TrialPhase.Idle);
            Scribe_Values.Look(ref phaseTicksLeft, "aa_phaseTicksLeft", 0);
            Scribe_Values.Look(ref attackKind, "aa_attackKind", TrialAttackKind.ArcPulse);
            Scribe_Values.Look(ref lastFailed, "aa_trialFailed", false);
            Scribe_Values.Look(ref lastFailurePct, "aa_trialFailPct", 0);
            Scribe_Values.Look(ref bestFailurePct, "aa_trialBestPct", 0);
            Scribe_Values.Look(ref bracedForStrike, "aa_braced", false);
        }

        public bool StartTrial(Pawn examinee)
        {
            if (examinee == null || examinee.Dead || examinee.Downed) return false;
            var mc = Spawned && Map != null ? MapComponent_ArcaneAcademy.For(Map) : null;
            if (mc != null && !mc.TryClaimTrialSlot(thingIDNumber))
            {
                Messages.Message("TM_AAc_TrialBusy".Translate(), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            // #14 Instant Retry: clean in-memory state reset, no menus, no reload.
            trialActive = true;
            examineeId = examinee.thingIDNumber;
            currentWave = 1;
            waveProgress = 0;
            waveGoal = 3;
            lastFailed = false;
            bracedForStrike = false;
            BeginWindUp(TrialAttackKind.ArcPulse);
            return true;
        }

        public void BraceOrCounter()
        {
            if (!trialActive) return;
            if (phase == TrialPhase.WindUp)
            {
                bracedForStrike = true;
                if (Spawned && Map != null)
                    MoteMaker.ThrowText(DrawPos, Map, "BRACE!", Color.cyan, 1.5f);
            }
            else if (phase == TrialPhase.Recover)
            {
                // Punish during recovery opening!
                AdvanceWaveProgress(1);
            }
        }

        private void BeginWindUp(TrialAttackKind kind)
        {
            phase = TrialPhase.WindUp;
            attackKind = kind;
            phaseTicksLeft = WindUpTicks;
            bracedForStrike = false;
            if (Spawned && Map != null)
            {
                string cue = kind switch
                {
                    TrialAttackKind.SweepBeam => "⚡ SWEEP!",
                    TrialAttackKind.NullBurst => "◆ NULL!",
                    _ => "● ARC!"
                };
                Color c = kind switch
                {
                    TrialAttackKind.SweepBeam => Color.yellow,
                    TrialAttackKind.NullBurst => new Color(0.75f, 0.45f, 1f),
                    _ => new Color(0.45f, 0.9f, 1f)
                };
                MoteMaker.ThrowText(DrawPos, Map, cue, c, 1.4f);
            }
        }

        public void AdvanceWaveProgress(int amount)
        {
            if (!trialActive || amount <= 0) return;
            waveProgress += amount;
            bestWaveProgress = Math.Max(bestWaveProgress, (currentWave - 1) * waveGoal + waveProgress);
            if (waveProgress >= waveGoal)
            {
                CompleteCurrentWave();
            }
        }

        private void CompleteCurrentWave()
        {
            int waveReward = currentWave * 2;
            var gc = GameComponent_ArcaneAcademy.Current;
            gc?.EarnInsights(waveReward, "trial_wave");

            Pawn examinee = Spawned && Map != null ? GameComponent_ArcaneAcademy.FindSpawnedPawnById(Map, examineeId) : null;
            if (examinee != null)
            {
                var magic = examinee.GetCompAbilityUserMagic();
                if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                    magic.MagicData.MagicUserXP += currentWave * 60;
                var might = examinee.GetCompAbilityUserMight();
                if (might != null && might.IsMightUser && might.MightData != null)
                    might.MightData.MightUserXP += currentWave * 60;

                if (gc != null && gc.IsActiveApprentice(examinee.thingIDNumber))
                {
                    var bond = gc.GetBondForApprentice(examinee.thingIDNumber);
                    if (bond != null)
                    {
                        bond.Advance(2);
                        if (currentWave >= TargetWavesToPass)
                            gc.TryGraduateBond(examinee, out _);
                    }
                }
            }

            if (currentWave >= TargetWavesToPass)
            {
                if (gc != null) gc.totalExamsPassed++;
                bestFailurePct = 100;
                EndTrial(false);
                if (Spawned && Map != null)
                    Messages.Message("TM_AAc_TrialPassed".Translate(waveReward), this, MessageTypeDefOf.PositiveEvent, false);
                return;
            }

            currentWave++;
            waveProgress = 0;
            TrialAttackKind nextKind = (TrialAttackKind)(currentWave % 3);
            BeginWindUp(nextKind);
        }

        public void FailTrial()
        {
            int totalSteps = TargetWavesToPass * waveGoal;
            int doneSteps = Math.Clamp((currentWave - 1) * waveGoal + waveProgress, 0, totalSteps);
            lastFailurePct = (int)Math.Round(doneSteps * 100f / Math.Max(1, totalSteps));
            bestFailurePct = Math.Max(bestFailurePct, lastFailurePct);
            lastFailed = true;
            EndTrial(true);

            if (Spawned && Map != null)
            {
                Messages.Message("TM_AAc_TrialFailedSoClose".Translate(lastFailurePct, bestFailurePct), this, MessageTypeDefOf.NeutralEvent, false);
            }
        }

        private void EndTrial(bool failed)
        {
            trialActive = false;
            phase = TrialPhase.Idle;
            phaseTicksLeft = 0;
            bracedForStrike = false;
            if (!failed) lastFailed = false;
            if (Spawned && Map != null)
                MapComponent_ArcaneAcademy.For(Map)?.ReleaseTrialSlot(thingIDNumber);
        }

        protected override void Tick()
        {
            base.Tick();
            if (!trialActive || !Spawned || Map == null) return;

            phaseTicksLeft--;
            if (phaseTicksLeft > 0) return;

            switch (phase)
            {
                case TrialPhase.WindUp:
                    phase = TrialPhase.Strike;
                    phaseTicksLeft = StrikeTicks;
                    if (bracedForStrike)
                    {
                        MoteMaker.ThrowText(DrawPos, Map, "BLOCKED!", Color.green, 1.4f);
                    }
                    else
                    {
                        FailTrial();
                    }
                    break;
                case TrialPhase.Strike:
                    phase = TrialPhase.Recover;
                    phaseTicksLeft = RecoverTicks;
                    MoteMaker.ThrowText(DrawPos, Map, "OPEN!", new Color(1f, 0.85f, 0.35f), 1.4f);
                    break;
                case TrialPhase.Recover:
                    // Cycle to a visibly distinct attack kind each turn (#9 rule).
                    TrialAttackKind next = (TrialAttackKind)(((int)attackKind + 1) % 3);
                    BeginWindUp(next);
                    break;
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;

            if (trialActive)
            {
                yield return new Command_Action
                {
                    defaultLabel = phase == TrialPhase.Recover ? "TM_AAc_TrialCounterLabel".Translate() : "TM_AAc_TrialBraceLabel".Translate(),
                    defaultDesc = "TM_AAc_TrialBraceDesc".Translate(),
                    icon = TexCommand.Attack,
                    action = BraceOrCounter
                };
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_TrialStopLabel".Translate(),
                    defaultDesc = "TM_AAc_TrialStopDesc".Translate(),
                    icon = TexCommand.ClearPrioritizedWork,
                    action = () => EndTrial(false)
                };
                yield break;
            }

            if (lastFailed && examineeId != 0)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AAc_TrialRetryLabel".Translate(),
                    defaultDesc = "TM_AAc_TrialRetryDesc".Translate(lastFailurePct, bestFailurePct),
                    icon = TexCommand.Install,
                    action = () =>
                    {
                        Pawn p = GameComponent_ArcaneAcademy.FindSpawnedPawnById(Map, examineeId);
                        if (p != null) StartTrial(p);
                    }
                };
            }
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.GetFloatMenuOptions(selPawn)) yield return opt;
            if (!Spawned || Map == null || selPawn == null || !selPawn.IsColonistPlayerControlled) yield break;
            if (trialActive) yield break;

            yield return new FloatMenuOption(
                "TM_AAc_StartTrialOption".Translate(selPawn.LabelShortCap),
                () => StartTrial(selPawn));
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string status;
            if (trialActive)
            {
                status = "TM_AAc_TrialInspectActive".Translate(currentWave, TargetWavesToPass, waveProgress, waveGoal, phase.ToString(), attackKind.ToString());
            }
            else if (lastFailed)
            {
                status = "TM_AAc_TrialInspectSoClose".Translate(lastFailurePct, bestFailurePct);
            }
            else
            {
                status = "TM_AAc_TrialInspectIdle".Translate(bestFailurePct);
            }
            return string.IsNullOrEmpty(baseStr) ? status : baseStr + "\n" + status;
        }
    }
}
