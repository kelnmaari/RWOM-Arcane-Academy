using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ArcaneAcademy
{
    /// <summary>
    /// #8 Tension & Release: hosts a colony-wide Arcane Symposium converting accumulated
    /// tension (raids, deaths, silences, relic backlashes) into a memorable Power Spike & rest.
    /// </summary>
    public static class SymposiumManager
    {
        public static bool HostSymposium(Building_MentorLectern lectern)
        {
            if (lectern == null || !lectern.Spawned || lectern.Map == null) return false;
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null) return false;

            int now = Find.TickManager?.TicksGame ?? 0;
            if (!gc.CanHostSymposium(now)) return false;

            int lectures = gc.lecturesHeldSinceSymposium;
            int consumedTension = gc.ConsumeTensionForSymposium(now);
            float scale = 1f + Math.Min(consumedTension, 100) / 100f * 0.8f + Math.Min(lectures, 10) * 0.05f;

            AcademyDefs.EnsureInitialized();
            var pawns = lectern.Map.mapPawns.FreeColonistsSpawned;
            int attendees = 0;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.health?.hediffSet == null) continue;
                attendees++;
                if (AcademyDefs.SymposiumGlowHD != null)
                    HealthUtility.AdjustSeverity(p, AcademyDefs.SymposiumGlowHD, Math.Clamp(0.6f * scale, 0.5f, 1.0f));
                p.skills?.Learn(SkillDefOf.Intellectual, 260f * scale, true);
                if (p.needs?.joy != null)
                {
                    JoyKindDef studyJoy = DefDatabase<JoyKindDef>.GetNamedSilentFail("Study") ?? JoyKindDefOf.Meditative;
                    p.needs.joy.GainJoy(0.25f, studyJoy);
                }

                var magic = p.GetCompAbilityUserMagic();
                if (magic != null && magic.IsMagicUser && magic.MagicData != null)
                    magic.MagicData.MagicUserXP += (int)(75f * scale);
            }

            int insightReward = Math.Clamp(3 + attendees + (consumedTension / 25), 3, 14);
            gc.EarnInsights(insightReward, "symposium");
            Messages.Message(
                "TM_AAc_SymposiumHosted".Translate(attendees, insightReward, consumedTension),
                lectern, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }
    }

    /// <summary>
    /// #5 Pick One of Three: pauses the game and offers 3 distinct charters (Combat / Field / Flow).
    /// </summary>
    public class Dialog_FacultyCharter : Window
    {
        public override Vector2 InitialSize => new Vector2(760f, 360f);

        public Dialog_FacultyCharter()
        {
            doCloseX = true;
            absorbInputAroundWindow = true;
            forcePause = true; // #5 rule: pause the action so the player can think.
        }

        public override void DoWindowContents(Rect inRect)
        {
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null || gc.pendingCharterOffers.Count == 0)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "TM_AAc_CharterWindowTitle".Translate());
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, 34f, inRect.width, 24f), "TM_AAc_CharterWindowSubtitle".Translate());

            int count = gc.pendingCharterOffers.Count;
            float gap = 14f;
            float cardW = (inRect.width - gap * (count - 1)) / Math.Max(1, count);
            float cardY = 68f;
            float cardH = inRect.height - cardY - 12f;

            for (int i = 0; i < count; i++)
            {
                string id = gc.pendingCharterOffers[i];
                if (!AcademyCharters.TryGet(id, out var def)) continue;

                Rect card = new Rect(i * (cardW + gap), cardY, cardW, cardH);
                Widgets.DrawMenuSection(card);
                Rect inner = card.ContractedBy(12f);

                Text.Font = GameFont.Small;
                GUI.color = def.Category switch
                {
                    AcademyCharters.CharterCategory.Combat => new Color(1f, 0.58f, 0.5f),
                    AcademyCharters.CharterCategory.Field => new Color(0.55f, 0.92f, 0.65f),
                    _ => new Color(0.55f, 0.85f, 1f)
                };
                Widgets.Label(new Rect(inner.x, inner.y, inner.width, 22f), def.Category.ToString().ToUpperInvariant());
                GUI.color = Color.white;

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(inner.x, inner.y + 24f, inner.width, 30f), def.LabelKey.Translate());
                Text.Font = GameFont.Small;
                Widgets.Label(new Rect(inner.x, inner.y + 58f, inner.width, inner.height - 104f), def.DescKey.Translate());

                if (Widgets.ButtonText(new Rect(inner.x, inner.yMax - 36f, inner.width, 34f), "TM_AAc_CharterPickBtn".Translate()))
                {
                    gc.PickCharter(id);
                    Messages.Message("TM_AAc_CharterPickedMsg".Translate(def.LabelKey.Translate()), MessageTypeDefOf.PositiveEvent, false);
                    Close();
                    return;
                }
            }
        }
    }

    /// <summary>
    /// #2 Academy Ledger: central hub for Insights (One Resource, Two Uses),
    /// active Mentor–Apprentice bonds, Charters, Lineage Records, and initiation mode toggle.
    /// </summary>
    public class Dialog_AcademyLedger : Window
    {
        private readonly Map map;
        private Vector2 scrollPos;

        public override Vector2 InitialSize => new Vector2(680f, 520f);

        public Dialog_AcademyLedger(Map map)
        {
            this.map = map;
            doCloseX = true;
            closeOnClickedOutside = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            var gc = GameComponent_ArcaneAcademy.Current;
            if (gc == null)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "TM_AAc_LedgerTitle".Translate());
            Text.Font = GameFont.Small;

            float y = 38f;
            Widgets.Label(new Rect(0f, y, inRect.width, 24f),
                "TM_AAc_LedgerSummary".Translate(gc.insights, gc.totalInsightsEarned, gc.tensionScore, gc.globalComboStreak));
            y += 28f;

            // Two competing uses for Insights (#8): School vs External
            float btnW = (inRect.width - 12f) / 2f;
            if (Widgets.ButtonText(new Rect(0f, y, btnW, 32f), "TM_AAc_SpendSchoolBtn".Translate(5)))
            {
                if (gc.TrySpendInsights(5, false) && map != null)
                {
                    ArcaneAcademyStartup.CreditArchiveOnMap(map);
                    ArcaneAcademyStartup.CreditArchiveOnMap(map);
                    Messages.Message("TM_AAc_SpendSchoolDone".Translate(), MessageTypeDefOf.PositiveEvent, false);
                }
            }
            if (Widgets.ButtonText(new Rect(btnW + 12f, y, btnW, 32f), "TM_AAc_SpendExternalBtn".Translate(6)))
            {
                if (gc.TrySpendInsights(6, true) && map != null)
                {
                    AcademyDefs.EnsureInitialized();
                    if (AcademyDefs.SealedManuscript != null)
                    {
                        Thing ms = ThingMaker.MakeThing(AcademyDefs.SealedManuscript);
                        GenPlace.TryPlaceThing(ms, map.Center, map, ThingPlaceMode.Near);
                    }
                    Messages.Message("TM_AAc_SpendExternalDone".Translate(), MessageTypeDefOf.PositiveEvent, false);
                }
            }
            y += 40f;

            Widgets.CheckboxLabeled(
                new Rect(0f, y, inRect.width, 24f),
                "TM_AAc_RequireBondRiteToggle".Translate(),
                ref gc.requireBondRiteForInitiation);
            y += 30f;

            Rect viewOuter = new Rect(0f, y, inRect.width, inRect.height - y);
            Rect viewInner = new Rect(0f, 0f, inRect.width - 20f, Math.Max(320f, 180f + (gc.bonds.Count + gc.lineageList.Count + gc.activeCharters.Count) * 26f));
            Widgets.BeginScrollView(viewOuter, ref scrollPos, viewInner);

            float cy = 0f;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, cy, viewInner.width, 22f), "TM_AAc_SectionCharters".Translate());
            cy += 24f;
            if (gc.activeCharters.Count == 0)
            {
                Widgets.Label(new Rect(12f, cy, viewInner.width - 12f, 22f), "—");
                cy += 24f;
            }
            else
            {
                for (int i = 0; i < gc.activeCharters.Count; i++)
                {
                    if (AcademyCharters.TryGet(gc.activeCharters[i], out var def))
                    {
                        Widgets.Label(new Rect(12f, cy, viewInner.width - 12f, 22f), $"• {def.LabelKey.Translate()} ({def.Category})");
                        cy += 22f;
                    }
                }
            }

            cy += 8f;
            Widgets.Label(new Rect(0f, cy, viewInner.width, 22f), "TM_AAc_SectionBonds".Translate());
            cy += 24f;
            for (int i = 0; i < gc.bonds.Count; i++)
            {
                var b = gc.bonds[i];
                if (b == null) continue;
                Widgets.Label(new Rect(12f, cy, viewInner.width - 12f, 22f),
                    $"• {b.mentorName} → {b.apprenticeName} [{b.stage}] ({b.progress}/{MentorBond.ExamTarget})");
                cy += 22f;
            }

            cy += 8f;
            Widgets.Label(new Rect(0f, cy, viewInner.width, 22f), "TM_AAc_SectionLineage".Translate());
            cy += 24f;
            for (int i = 0; i < gc.lineageList.Count; i++)
            {
                var l = gc.lineageList[i];
                if (l == null) continue;
                Widgets.Label(new Rect(12f, cy, viewInner.width - 12f, 22f),
                    $"• {l.classId}: Gen {l.generation} • Best {l.bestScore} ({l.bestAuthorName})");
                cy += 22f;
            }

            Widgets.EndScrollView();
        }
    }
}
