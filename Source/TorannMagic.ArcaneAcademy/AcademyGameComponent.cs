using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.ClassProgression;
using TorannMagic.Core;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    public enum BondStage
    {
        Theory = 0,
        Practice = 1,
        Exam = 2,
        Graduated = 3
    }

    public sealed class MentorBond : IExposable
    {
        public int mentorId;
        public string mentorName = string.Empty;
        public int apprenticeId;
        public string apprenticeName = string.Empty;
        public string classId = string.Empty;
        public int progress;
        public BondStage stage;
        public int lastSpellCreditTick = -1000;
        public int createdTick;

        public const int TheoryTarget = 3;
        public const int PracticeTarget = 7;
        public const int ExamTarget = 10;

        public void ExposeData()
        {
            Scribe_Values.Look(ref mentorId, "mentorId", 0);
            Scribe_Values.Look(ref mentorName, "mentorName", string.Empty);
            Scribe_Values.Look(ref apprenticeId, "apprenticeId", 0);
            Scribe_Values.Look(ref apprenticeName, "apprenticeName", string.Empty);
            Scribe_Values.Look(ref classId, "classId", string.Empty);
            Scribe_Values.Look(ref progress, "progress", 0);
            Scribe_Values.Look(ref stage, "stage", BondStage.Theory);
            Scribe_Values.Look(ref lastSpellCreditTick, "lastSpellCreditTick", -1000);
            Scribe_Values.Look(ref createdTick, "createdTick", 0);
        }

        public bool Advance(int amount)
        {
            if (amount <= 0 || stage == BondStage.Graduated) return false;
            progress = Math.Min(ExamTarget, progress + amount);
            BondStage prev = stage;
            if (progress >= ExamTarget) stage = BondStage.Exam;
            else if (progress >= PracticeTarget) stage = BondStage.Practice;
            else if (progress >= TheoryTarget) stage = BondStage.Theory;
            else stage = BondStage.Theory;
            return stage != prev;
        }
    }

    public sealed class LineageRecord : IExposable
    {
        public string classId = string.Empty;
        public string bestAuthorName = string.Empty;
        public int bestAuthorId;
        public int bestScore;
        public int bestStage;
        public int generation;

        public void ExposeData()
        {
            Scribe_Values.Look(ref classId, "classId", string.Empty);
            Scribe_Values.Look(ref bestAuthorName, "bestAuthorName", string.Empty);
            Scribe_Values.Look(ref bestAuthorId, "bestAuthorId", 0);
            Scribe_Values.Look(ref bestScore, "bestScore", 0);
            Scribe_Values.Look(ref bestStage, "bestStage", 0);
            Scribe_Values.Look(ref generation, "generation", 0);
        }
    }

    /// <summary>
    /// Colony-wide persistent state for RWoM: Arcane Academy.
    /// Designed for O(1) runtime checks and zero passive per-tick overhead.
    /// </summary>
    public sealed class GameComponent_ArcaneAcademy : GameComponent
    {
        // #2 Academy Insights (One Resource, Two Uses — NO passive regeneration!)
        public int insights;
        public int totalInsightsEarned;
        public int insightsSpentSchool;
        public int insightsSpentExternal;

        // #1 Mentor-Apprentice Bonds
        public List<MentorBond> bonds = new List<MentorBond>();

        // #6 Living Chronicle / Lineage Records (Race Your Ghost + Generation Combo)
        public List<LineageRecord> lineageList = new List<LineageRecord>();
        public int globalComboStreak;
        public int lastComboAuthorId;
        public string lastComboClassId = string.Empty;
        public int totalGraduations;
        public int totalHeirloomsTranscribed;
        public int totalExamsPassed;

        // #5 Faculty Charters (Pick One of Three)
        public List<string> activeCharters = new List<string>();
        public List<string> pendingCharterOffers = new List<string>();
        public int chartersUnlockedCount;

        // #8 Tension & Release (Arcane Symposium)
        public int tensionScore;
        public int symposiumCooldownTick;

        // #9 Sealed Manuscripts pity & Academy Beacon cooldown
        public int sealedOpenedCount;
        public int sealedSinceJackpot;
        public int beaconCooldownTick;
        public int lecturesHeldSinceSymposium;

        // #10 Memorial Codex deduplication
        public List<int> memorializedPawnIds = new List<int>();

        // Settings-friendly toggle: fast free initiation vs bonded rite initiation
        public bool requireBondRiteForInitiation;

        // Fast O(1) runtime indices (rebuilt on Load/Mutate, never serialized)
        private readonly Dictionary<int, MentorBond> bondByApprenticeId = new Dictionary<int, MentorBond>();
        private readonly HashSet<int> activeMentorIds = new HashSet<int>();
        private readonly HashSet<int> activeApprenticeIds = new HashSet<int>();
        private readonly HashSet<string> activeCharterSet = new HashSet<string>();
        private readonly Dictionary<string, LineageRecord> lineageByClassId = new Dictionary<string, LineageRecord>();
        private readonly HashSet<int> memorializedSet = new HashSet<int>();

        public const int PityGuaranteeOpens = 20;
        public const float BaseJackpotChance = 0.05f;
        public const int SymposiumCooldownTicks = 60000 * 5; // 5 days
        public const int BeaconCooldownTicks = 60000 * 3;    // 3 days
        public const int MaxTensionScore = 100;

        // Charter threshold triggers (earned milestones, max 3 charters per colony)
        public const int FirstCharterInsights = 12;
        public const int SecondCharterInsights = 35;
        public const int ThirdCharterInsights = 75;

        public GameComponent_ArcaneAcademy(Game game)
        {
        }

        public static GameComponent_ArcaneAcademy Current =>
            Verse.Current.Game?.GetComponent<GameComponent_ArcaneAcademy>();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref insights, "aa_insights", 0);
            Scribe_Values.Look(ref totalInsightsEarned, "aa_totalInsightsEarned", 0);
            Scribe_Values.Look(ref insightsSpentSchool, "aa_insightsSpentSchool", 0);
            Scribe_Values.Look(ref insightsSpentExternal, "aa_insightsSpentExternal", 0);

            Scribe_Collections.Look(ref bonds, "aa_bonds", LookMode.Deep);
            Scribe_Collections.Look(ref lineageList, "aa_lineage", LookMode.Deep);
            Scribe_Values.Look(ref globalComboStreak, "aa_comboStreak", 0);
            Scribe_Values.Look(ref lastComboAuthorId, "aa_lastComboAuthorId", 0);
            Scribe_Values.Look(ref lastComboClassId, "aa_lastComboClassId", string.Empty);
            Scribe_Values.Look(ref totalGraduations, "aa_totalGraduations", 0);
            Scribe_Values.Look(ref totalHeirloomsTranscribed, "aa_totalHeirloomsTranscribed", 0);
            Scribe_Values.Look(ref totalExamsPassed, "aa_totalExamsPassed", 0);

            Scribe_Collections.Look(ref activeCharters, "aa_activeCharters", LookMode.Value);
            Scribe_Collections.Look(ref pendingCharterOffers, "aa_pendingCharterOffers", LookMode.Value);
            Scribe_Values.Look(ref chartersUnlockedCount, "aa_chartersUnlocked", 0);

            Scribe_Values.Look(ref tensionScore, "aa_tensionScore", 0);
            Scribe_Values.Look(ref symposiumCooldownTick, "aa_symposiumCooldownTick", 0);

            Scribe_Values.Look(ref sealedOpenedCount, "aa_sealedOpened", 0);
            Scribe_Values.Look(ref sealedSinceJackpot, "aa_sealedSinceJackpot", 0);
            Scribe_Values.Look(ref beaconCooldownTick, "aa_beaconCooldownTick", 0);
            Scribe_Values.Look(ref lecturesHeldSinceSymposium, "aa_lecturesSinceSymp", 0);

            Scribe_Collections.Look(ref memorializedPawnIds, "aa_memorializedIds", LookMode.Value);
            Scribe_Values.Look(ref requireBondRiteForInitiation, "aa_requireBondRite", false);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                bonds ??= new List<MentorBond>();
                lineageList ??= new List<LineageRecord>();
                activeCharters ??= new List<string>();
                pendingCharterOffers ??= new List<string>();
                memorializedPawnIds ??= new List<int>();
                RebuildIndices();
            }
        }

        public void RebuildIndices()
        {
            bondByApprenticeId.Clear();
            activeMentorIds.Clear();
            activeApprenticeIds.Clear();
            for (int i = 0; i < bonds.Count; i++)
            {
                var b = bonds[i];
                if (b == null || b.stage == BondStage.Graduated) continue;
                bondByApprenticeId[b.apprenticeId] = b;
                activeMentorIds.Add(b.mentorId);
                activeApprenticeIds.Add(b.apprenticeId);
            }

            activeCharterSet.Clear();
            for (int i = 0; i < activeCharters.Count; i++)
                if (!string.IsNullOrEmpty(activeCharters[i]))
                    activeCharterSet.Add(activeCharters[i]);

            lineageByClassId.Clear();
            for (int i = 0; i < lineageList.Count; i++)
            {
                var l = lineageList[i];
                if (l != null && !string.IsNullOrEmpty(l.classId))
                    lineageByClassId[l.classId] = l;
            }

            memorializedSet.Clear();
            for (int i = 0; i < memorializedPawnIds.Count; i++)
                memorializedSet.Add(memorializedPawnIds[i]);
        }

        // ── #2 Academy Insights (strictly earned, never passive regen) ───────────
        public void EarnInsights(int amount, string sourceTag = null)
        {
            if (amount <= 0) return;
            insights += amount;
            totalInsightsEarned += amount;
            TryUnlockCharterMilestone();
        }

        public bool TrySpendInsights(int cost, bool externalUse)
        {
            if (cost <= 0 || insights < cost) return false;
            insights -= cost;
            if (externalUse) insightsSpentExternal += cost;
            else insightsSpentSchool += cost;
            return true;
        }

        // ── #5 Faculty Charters ─────────────────────────────────────────────────
        public bool HasCharter(string charterId)
        {
            if (string.IsNullOrEmpty(charterId)) return false;
            return activeCharterSet.Contains(charterId);
        }

        public int ExpectedCharterTierCount()
        {
            int count = 0;
            if (totalInsightsEarned >= FirstCharterInsights) count++;
            if (totalInsightsEarned >= SecondCharterInsights) count++;
            if (totalInsightsEarned >= ThirdCharterInsights) count++;
            return count;
        }

        public bool TryUnlockCharterMilestone()
        {
            if (pendingCharterOffers.Count > 0) return false;
            if (chartersUnlockedCount >= ExpectedCharterTierCount()) return false;
            if (activeCharters.Count >= 3) return false;

            var offer = BuildThreeDistinctOffers();
            if (offer.Count == 0) return false;
            pendingCharterOffers.Clear();
            pendingCharterOffers.AddRange(offer);
            if (Verse.Current.Game != null && Find.TickManager != null)
            {
                Messages.Message("TM_AAc_CharterReadyMsg".Translate(), MessageTypeDefOf.PositiveEvent, false);
            }
            return true;
        }

        public List<string> BuildThreeDistinctOffers()
        {
            var result = new List<string>(3);
            var combatPool = new List<string>();
            var fieldPool = new List<string>();
            var flowPool = new List<string>();

            for (int i = 0; i < AcademyCharters.All.Length; i++)
            {
                var c = AcademyCharters.All[i];
                if (activeCharterSet.Contains(c.Id)) continue;
                switch (c.Category)
                {
                    case AcademyCharters.CharterCategory.Combat: combatPool.Add(c.Id); break;
                    case AcademyCharters.CharterCategory.Field: fieldPool.Add(c.Id); break;
                    case AcademyCharters.CharterCategory.Flow: flowPool.Add(c.Id); break;
                }
            }

            // Guarantee 1 of each category so the player never sees 3 of the same type (#5 rule).
            if (combatPool.Count > 0) result.Add(combatPool[Rand.Range(0, combatPool.Count)]);
            if (fieldPool.Count > 0) result.Add(fieldPool[Rand.Range(0, fieldPool.Count)]);
            if (flowPool.Count > 0) result.Add(flowPool[Rand.Range(0, flowPool.Count)]);
            return result;
        }

        public bool PickCharter(string charterId)
        {
            if (string.IsNullOrEmpty(charterId) || !pendingCharterOffers.Contains(charterId))
                return false;
            if (activeCharterSet.Contains(charterId)) return false;

            activeCharters.Add(charterId);
            activeCharterSet.Add(charterId);
            pendingCharterOffers.Clear();
            chartersUnlockedCount++;
            return true;
        }

        // ── #1 Mentor–Apprentice Bonds (O(1) hot queries) ───────────────────────
        public bool IsActiveApprentice(int pawnId) => activeApprenticeIds.Contains(pawnId);
        public bool IsActiveMentor(int pawnId) => activeMentorIds.Contains(pawnId);
        public bool HasAnyActiveBondParticipant(int pawnId) => activeApprenticeIds.Contains(pawnId) || activeMentorIds.Contains(pawnId);

        public MentorBond GetBondForApprentice(int apprenticeId)
        {
            bondByApprenticeId.TryGetValue(apprenticeId, out var b);
            return b;
        }

        public MentorBond CreateOrRefreshBond(Pawn mentor, Pawn apprentice, string classId)
        {
            if (mentor == null || apprentice == null || ReferenceEquals(mentor, apprentice) || string.IsNullOrEmpty(classId))
                return null;

            if (bondByApprenticeId.TryGetValue(apprentice.thingIDNumber, out var existing))
            {
                existing.mentorId = mentor.thingIDNumber;
                existing.mentorName = mentor.LabelShortCap;
                existing.classId = classId;
                RebuildIndices();
                return existing;
            }

            var bond = new MentorBond
            {
                mentorId = mentor.thingIDNumber,
                mentorName = mentor.LabelShortCap,
                apprenticeId = apprentice.thingIDNumber,
                apprenticeName = apprentice.LabelShortCap,
                classId = classId,
                progress = 0,
                stage = BondStage.Theory,
                createdTick = Verse.Current.Game != null ? (Find.TickManager?.TicksGame ?? 0) : 0
            };
            bonds.Add(bond);
            bondByApprenticeId[bond.apprenticeId] = bond;
            activeMentorIds.Add(bond.mentorId);
            activeApprenticeIds.Add(bond.apprenticeId);
            return bond;
        }

        public bool TryGraduateBond(Pawn apprentice, out MentorBond graduated)
        {
            graduated = null;
            if (apprentice == null) return false;
            if (!bondByApprenticeId.TryGetValue(apprentice.thingIDNumber, out var bond)) return false;
            if (bond.stage == BondStage.Graduated) return false;

            bond.stage = BondStage.Graduated;
            bond.progress = MentorBond.ExamTarget;
            totalGraduations++;
            RebuildIndices();
            EarnInsights(HasCharter(AcademyCharters.DuelistCurriculum) ? 10 : 7, "graduation");

            // Grant temporary Power Spike to both apprentice and mentor (if alive on map).
            AcademyDefs.EnsureInitialized();
            if (AcademyDefs.GraduateSpikeHD != null)
            {
                HealthUtility.AdjustSeverity(apprentice, AcademyDefs.GraduateSpikeHD, 1.0f);
                Pawn mentor = FindSpawnedPawnById(apprentice.Map, bond.mentorId);
                if (mentor != null)
                    HealthUtility.AdjustSeverity(mentor, AcademyDefs.GraduateSpikeHD, 0.85f);
            }

            graduated = bond;
            return true;
        }

        public static Pawn FindSpawnedPawnById(Map map, int thingId)
        {
            if (map?.mapPawns == null || thingId == 0) return null;
            var pawns = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
                if (pawns[i] != null && pawns[i].thingIDNumber == thingId)
                    return pawns[i];
            return null;
        }

        // ── #6 Lineage Records (Race Your Ghost + anti-spam combo) ──────────────
        public LineageRecord GetLineage(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            lineageByClassId.TryGetValue(classId, out var r);
            return r;
        }

        /// <summary>
        /// Records a completed heirloom/folio thesis for a class. Returns (beatRecord, newGeneration).
        /// Combo streak requires a different author OR different school (never lets 1 pawn spam forever).
        /// </summary>
        public (bool beatRecord, int generation, int streakBonus) RecordLineageContribution(
            string classId,
            int authorId,
            string authorName,
            int stageValue,
            int score)
        {
            if (string.IsNullOrEmpty(classId)) classId = "general";
            if (string.IsNullOrEmpty(authorName)) authorName = "Unknown";

            if (!lineageByClassId.TryGetValue(classId, out var rec))
            {
                rec = new LineageRecord { classId = classId };
                lineageList.Add(rec);
                lineageByClassId[classId] = rec;
            }

            bool beatRecord = score > rec.bestScore;
            if (beatRecord)
            {
                rec.bestScore = score;
                rec.bestAuthorId = authorId;
                rec.bestAuthorName = authorName;
                rec.bestStage = Math.Max(rec.bestStage, stageValue);
            }
            rec.generation++;

            // Combo rule (#3 common mistake guard): repeated same author + same school resets streak credit.
            if (authorId != lastComboAuthorId || classId != lastComboClassId)
            {
                globalComboStreak = Math.Min(10, globalComboStreak + 1);
                lastComboAuthorId = authorId;
                lastComboClassId = classId;
            }
            else if (globalComboStreak > 1)
            {
                globalComboStreak = 1;
            }

            totalHeirloomsTranscribed++;
            return (beatRecord, rec.generation, globalComboStreak);
        }

        // ── #8 Tension & Release ────────────────────────────────────────────────
        public void AddTension(int amount)
        {
            if (amount <= 0) return;
            tensionScore = Math.Min(MaxTensionScore, tensionScore + amount);
        }

        public bool CanHostSymposium(int currentTick) =>
            currentTick >= symposiumCooldownTick;

        public int ConsumeTensionForSymposium(int currentTick)
        {
            int consumed = tensionScore;
            tensionScore = 0;
            lecturesHeldSinceSymposium = 0;
            symposiumCooldownTick = currentTick + SymposiumCooldownTicks;
            return consumed;
        }

        // ── #9 Sealed Manuscripts (Pity timer) ──────────────────────────────────
        public bool RollSealedJackpot(float roll01)
        {
            sealedOpenedCount++;
            bool isJackpot = sealedSinceJackpot + 1 >= PityGuaranteeOpens || roll01 < BaseJackpotChance;
            if (isJackpot) sealedSinceJackpot = 0;
            else sealedSinceJackpot++;
            return isJackpot;
        }

        // ── #10 Memorial Codex deduplication ────────────────────────────────────
        public bool TryMarkMemorialized(int pawnId)
        {
            if (pawnId == 0 || memorializedSet.Contains(pawnId)) return false;
            memorializedSet.Add(pawnId);
            memorializedPawnIds.Add(pawnId);
            return true;
        }

        public static float ComputeHonestProgressFraction(Pawn pawn, out string bestClassId, out int bestStage)
        {
            bestClassId = string.Empty;
            bestStage = 0;
            if (pawn == null) return 0f;

            try
            {
                if (ClassIdentity.TryGetState(pawn, out var state) && state.Disciplines != null)
                {
                    foreach (var d in state.Disciplines)
                    {
                        if (d == null) continue;
                        int s = (int)d.Stage;
                        if (s >= bestStage)
                        {
                            bestStage = s;
                            bestClassId = d.ClassId ?? string.Empty;
                        }
                    }
                }
            }
            catch
            {
                // Keep safe fallback if class progression is unavailable.
            }

            float xpFrac = 0f;
            var magic = pawn.GetCompAbilityUserMagic();
            if (magic != null && magic.IsMagicUser && magic.MagicData != null)
            {
                xpFrac = Math.Clamp(magic.XPTillNextLevelPercent, 0f, 0.99f);
            }
            else
            {
                var might = pawn.GetCompAbilityUserMight();
                if (might != null && might.IsMightUser && might.MightData != null)
                {
                    xpFrac = Math.Clamp(might.XPTillNextLevelPercent, 0f, 0.99f);
                }
            }

            // Stage maps cleanly: Foundation(1)->0..33%, Adept(2)->33..67%, Master(3)->67..99%, Ascended(4)->100%.
            float total = bestStage >= 4
                ? 1f
                : Math.Clamp((Math.Max(0, bestStage - 1) + xpFrac) / 3f, 0.05f, 0.99f);
            return total;
        }
    }
}
