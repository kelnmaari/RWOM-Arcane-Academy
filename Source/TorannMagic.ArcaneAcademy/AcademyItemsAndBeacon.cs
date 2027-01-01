using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    /// <summary>
    /// #9 Academy Beacon (Tools That Open the World): reusable dispatch pylon that calls
    /// exchange shipments / Sealed Manuscripts and synergizes softly with Trade & Voyages.
    /// Zero Tick overhead (tickerType = Never).
    /// </summary>
    public class Building_AcademyBeacon : Building
    {
        public const int DispatchInsightCost = 6;

        public bool TryDispatchExchange(bool spendInsights = true)
        {
            if (!Spawned || Map == null) return false;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) return false;

            int now = Find.TickManager?.TicksGame ?? 0;
            if (now < gc.beaconCooldownTick)
            {
                int hrs = Math.Max(1, (gc.beaconCooldownTick - now) / 2500);
                Messages.Message("TM_AAc_CooldownHours".Translate(hrs), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (spendInsights && !gc.TrySpendInsights(DispatchInsightCost, true))
            {
                Messages.Message("TM_AAc_NeedInsights".Translate(DispatchInsightCost), this, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            gc.beaconCooldownTick = now + GameComponent_ArcaneAcademy.BeaconCooldownTicks;

            AcademyDefs.EnsureInitialized();
            ThingDef msDef = AcademyDefs.SealedManuscript;
            if (msDef != null)
            {
                Thing ms = ThingMaker.MakeThing(msDef);
                GenPlace.TryPlaceThing(ms, Position, Map, ThingPlaceMode.Near);
            }

            // Extra exchange bonus if Expedition Cartographers charter or Trade/Voyages addons present.
            if (gc.HasCharter(AcademyCharters.ExpeditionCartographers) || AcademyDefs.AetherContractBoard != null)
            {
                ThingDef bonusDef = AcademyDefs.ResolveFirstAvailable(AcademyDefs.OptionalTradeItems) ?? AcademyDefs.RawMagicyte;
                if (bonusDef != null)
                {
                    Thing bonus = ThingMaker.MakeThing(bonusDef);
                    bonus.stackCount = bonusDef == AcademyDefs.RawMagicyte ? 25 : 1;
                    GenPlace.TryPlaceThing(bonus, Position, Map, ThingPlaceMode.Near);
                }
            }

            Messages.Message("TM_AAc_BeaconDispatched".Translate(), this, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (var g in base.GetGizmos()) yield return g;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) yield break;

            int now = Find.TickManager?.TicksGame ?? 0;
            var cmd = new Command_Action
            {
                defaultLabel = "TM_AAc_BeaconDispatchLabel".Translate(DispatchInsightCost),
                defaultDesc = "TM_AAc_BeaconDispatchDesc".Translate(DispatchInsightCost),
                icon = TexCommand.DesirePower,
                action = () => TryDispatchExchange(true)
            };
            if (now < gc.beaconCooldownTick)
            {
                int hrs = Math.Max(1, (gc.beaconCooldownTick - now) / 2500);
                cmd.Disable("TM_AAc_CooldownHours".Translate(hrs));
            }
            else if (gc.insights < DispatchInsightCost)
            {
                cmd.Disable("TM_AAc_NeedInsights".Translate(DispatchInsightCost));
            }
            yield return cmd;
        }
    }

    /// <summary>
    /// #9 Sealed Manuscript (The Surprise Reward with soft pity guarantee).
    /// Always yields a useful base reward; ~5% jackpot chance, guaranteed at 20 opens.
    /// </summary>
    public class CompProperties_SealedManuscript : CompProperties
    {
        public CompProperties_SealedManuscript() => compClass = typeof(CompSealedManuscript);
    }

    public class CompSealedManuscript : ThingComp
    {
        public bool Unseal(Pawn pawn, float? forcedRoll01 = null)
        {
            if (pawn == null || pawn.Dead || pawn.Map == null) return false;
            var gc = GameComponent_ArcaneAcademy.Current;
            float roll = forcedRoll01 ?? Rand.Value;
            bool jackpot = gc != null ? gc.RollSealedJackpot(roll) : roll < GameComponent_ArcaneAcademy.BaseJackpotChance;

            AcademyDefs.EnsureInitialized();
            if (jackpot)
            {
                // Jackpot: rare addon item or Master Folio + big Insight/XP burst!
                ThingDef jackpotDef = AcademyDefs.MetamagicUnknownAspect
                    ?? AcademyDefs.ResolveFirstAvailable(AcademyDefs.OptionalBestiaryRareItems)
                    ?? AcademyDefs.MasterFolio
                    ?? AcademyDefs.HeirloomGrimoire;

                if (jackpotDef != null)
                {
                    Thing reward = ThingMaker.MakeThing(jackpotDef);
                    GenPlace.TryPlaceThing(reward, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                }

                pawn.skills?.Learn(SkillDefOf.Intellectual, 2600f, true);
                gc?.EarnInsights(6, "sealed_jackpot");
                Messages.Message("TM_AAc_SealedJackpot".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                // Always give a useful small reward (never empty!).
                ThingDef smallDef = AcademyDefs.ResolveFirstAvailable(AcademyDefs.OptionalMedicineItems)
                    ?? AcademyDefs.RawMagicyte;
                if (smallDef != null)
                {
                    Thing reward = ThingMaker.MakeThing(smallDef);
                    reward.stackCount = smallDef == AcademyDefs.RawMagicyte ? 20 : 1;
                    GenPlace.TryPlaceThing(reward, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                }

                pawn.skills?.Learn(SkillDefOf.Intellectual, 750f, true);
                gc?.EarnInsights(2, "sealed_common");
                Messages.Message("TM_AAc_SealedCommon".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent, false);
            }

            parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            return jackpot;
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.CompFloatMenuOptions(selPawn)) yield return opt;
            if (selPawn != null && selPawn.IsColonistPlayerControlled)
            {
                yield return new FloatMenuOption(
                    "TM_AAc_UnsealManuscript".Translate(parent.LabelCap),
                    () => Unseal(selPawn));
            }
        }
    }

    /// <summary>
    /// #10 Memorial Codex (The Comeback + So Close).
    /// Records the fallen colonist's honest progression fraction and accelerates a student
    /// ONLY while they remain below the lost mentor's tier (fades out once caught up).
    /// </summary>
    public class CompProperties_MemorialCodex : CompProperties
    {
        public CompProperties_MemorialCodex() => compClass = typeof(CompMemorialCodex);
    }

    public class CompMemorialCodex : ThingComp
    {
        private string fallenName = string.Empty;
        private string classId = string.Empty;
        private int fallenStage;
        private float honestFraction;

        public string FallenName => fallenName;
        public string ClassId => classId;
        public int FallenStage => fallenStage;
        public float HonestFraction => honestFraction;

        public void SetMemorial(string name, string clsId, int stage, float fraction)
        {
            fallenName = name ?? string.Empty;
            classId = clsId ?? string.Empty;
            fallenStage = Math.Max(0, stage);
            honestFraction = Math.Clamp(fraction, 0.05f, 1.0f);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref fallenName, "aa_fallenName", string.Empty);
            Scribe_Values.Look(ref classId, "aa_memClassId", string.Empty);
            Scribe_Values.Look(ref fallenStage, "aa_fallenStage", 0);
            Scribe_Values.Look(ref honestFraction, "aa_honestFraction", 0f);
        }

        public bool Study(Pawn student)
        {
            if (student == null || student.Dead || student.health?.hediffSet == null) return false;
            float studentFrac = GameComponent_ArcaneAcademy.ComputeHonestProgressFraction(student, out _, out int studentStage);

            // #11 Comeback rule: help fades smoothly as the student catches up; never weakens leaders.
            float gap = Math.Max(0f, honestFraction - studentFrac);
            if (fallenStage > 0 && studentStage >= fallenStage && gap < 0.05f)
            {
                gap = 0.05f;
            }

            float xpScale = Math.Clamp(gap * 2.5f, 0.15f, 2.0f);
            AcademyDefs.EnsureInitialized();
            if (AcademyDefs.CatchupInsightHD != null && gap > 0.05f)
            {
                HealthUtility.AdjustSeverity(student, AcademyDefs.CatchupInsightHD, Math.Clamp(gap * 1.4f, 0.25f, 1.0f));
            }

            student.skills?.Learn(SkillDefOf.Intellectual, 900f * xpScale, true);
            int classXp = (int)Math.Round(180f * xpScale);
            var magic = student.GetCompAbilityUserMagic();
            if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                magic.MagicData.MagicUserXP += classXp;
            var might = student.GetCompAbilityUserMight();
            if (might != null && might.IsMightUser && might.MightData != null)
                might.MightData.MightUserXP += classXp;

            Messages.Message(
                "TM_AAc_MemorialStudied".Translate(student.LabelShortCap, string.IsNullOrEmpty(fallenName) ? "?" : fallenName, Math.Round(honestFraction * 100f)),
                student, MessageTypeDefOf.PositiveEvent, false);
            parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            return true;
        }

        public override string CompInspectStringExtra()
        {
            int pct = (int)Math.Round(honestFraction * 100f);
            return "TM_AAc_MemorialInspect".Translate(string.IsNullOrEmpty(fallenName) ? "?" : fallenName, pct, fallenStage);
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.CompFloatMenuOptions(selPawn)) yield return opt;
            if (selPawn != null && selPawn.IsColonistPlayerControlled)
            {
                yield return new FloatMenuOption(
                    "TM_AAc_StudyMemorial".Translate(parent.LabelCap),
                    () => Study(selPawn));
            }
        }
    }
}
