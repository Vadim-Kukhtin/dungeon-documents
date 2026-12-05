using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private bool journalShowsExperience;
        private Vector2 experienceScroll;

        private static int MissionExperience(GuildRank rank) => 10 * ((int)rank + 1);
        private static int PromotionExperience(GuildRank rank) => 3 * MissionExperience(rank + 1);

        private const int ExperiencePerLevel = 30;
        private bool promotionOffered;

        private static int CareerExperience(GuildActor actor, GuildRank rank)
        {
            if (actor.CareerExperience >= 0) return actor.CareerExperience;
            // Established adventurers start with the experience needed to reach their existing rank.
            int experience = actor.RankExperience;
            for (GuildRank prior = GuildRank.F; prior < rank; prior++) experience += PromotionExperience(prior);
            return experience;
        }

        private bool FixedStoryRank(GuildActor actor) => NarrativeWeek &&
            (actor == bobVisitor?.actor || actor == nyxaVisitor?.actor || actor.Profile.name == "Руна");

        private bool CanSuggestPromotion => panel == Panel.Visitor && AtCounter && !promotionOffered &&
            !weekCast.compareDoubleCards && !weekCast.discussingDisappearance && !intakeRefundPending &&
            !cardReplyPending && !bobPaperLinePending && !misspelledCard.HasValue && discussedMission == null && weekInterlude == null &&
            visits[activeVisitor] is (VisitStatus.Visiting or VisitStatus.Reported) &&
            !outstanding.ContainsKey(visitors[activeVisitor].actor) && CanPromote(FindMember(visitors[activeVisitor].actor));

        private bool CanPromote(Member member)
        {
            if (member == null || member.historical || member.token.rank == GuildRank.S || deceased.Contains(member.actor)) return false;
            if (FixedStoryRank(member.actor)) return false;
            int required = PromotionExperience(member.token.rank);
            if (member.actor.RankExperience < required) return false;
            foreach (GuildActor companion in visitorById[member.actor.Profile.name].companions)
                if (!deceased.Contains(companion) && companion.RankExperience < required) return false;
            return true;
        }

        private void CreditMissionExperience(Expedition expedition)
        {
            int reward = MissionExperience(expedition.mission.rank);
            var visitor = expedition.visitor;
            GuildRank rank = CommissionRank(visitor);
            CreditActor(visitor.actor, rank, reward);
            foreach (GuildActor companion in visitor.companions)
                if (!deceased.Contains(companion)) CreditActor(companion, rank, reward);
        }

        private static void CreditActor(GuildActor actor, GuildRank rank, int reward)
        {
            int before = CareerExperience(actor, rank);
            actor.CareerExperience = before + reward;
            actor.TrainingPoints += actor.CareerExperience / ExperiencePerLevel - before / ExperiencePerLevel;
            actor.RankExperience += reward;
        }

        private void ApplyRankPromotion(Visitor visitor, GuildRank oldRank)
        {
            int cost = PromotionExperience(oldRank);
            visitor.actor.RankExperience -= cost;
            foreach (GuildActor companion in visitor.companions)
                if (!deceased.Contains(companion)) companion.RankExperience -= cost;
        }

        private void RestorePendingPromotion(Visitor visitor, GuildRank rank)
        {
            if (rank == GuildRank.S) return;
            int required = PromotionExperience(rank);
            visitor.actor.RankExperience = Mathf.Max(visitor.actor.RankExperience, required);
            foreach (GuildActor companion in visitor.companions)
                if (!deceased.Contains(companion)) companion.RankExperience = Mathf.Max(companion.RankExperience, required);
        }

        private void DrawExperienceJournal(Rect area)
        {
            const int rowHeight = 67;
            int rows = 0;
            foreach (Member member in registry)
            {
                if (member.historical) continue;
                rows += 1 + visitorById[member.actor.Profile.name].companions.Length;
            }
            bool showAldric = aldricVisitor?.actor && aldricVisitor.actor.RankExperience > 0;
            if (showAldric) rows++;
            if (rows == 0)
            {
                Label(area, "В журнале пока нет авантюристов.", body, 18, SoftInk);
                return;
            }
            float width = area.width;
            experienceScroll = GUI.BeginScrollView(area, experienceScroll,
                new Rect(0, 0, width, Mathf.Max(area.height, rows * rowHeight)),
                false, false, GUIStyle.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                int first = Mathf.Max(0, Mathf.FloorToInt(experienceScroll.y / rowHeight));
                int end = Mathf.CeilToInt((experienceScroll.y + area.height) / rowHeight);
                int index = 0;
                foreach (Member member in registry)
                {
                    if (index >= end) break;
                    if (member.historical) continue;
                    Visitor owner = visitorById[member.actor.Profile.name];
                    int next = index + 1 + owner.companions.Length;
                    if (next > first)
                    {
                        bool ready = CanPromote(member);
                        for (int i = Mathf.Max(index, first); i < Mathf.Min(next, end); i++)
                        {
                            GuildActor actor = i == index ? member.actor : owner.companions[i - index - 1];
                            DrawExperienceRow(new Rect(0, i * rowHeight, width, rowHeight), actor, member.token.rank,
                                ready, owner.companions.Length > 0 ? owner.name : null);
                        }
                    }
                    index = next;
                }
                if (showAldric && index >= first && index < end)
                    DrawExperienceRow(new Rect(0, index * rowHeight, width, rowHeight), aldricVisitor.actor, null, false, null);
            }
            GUI.EndScrollView();
        }

        private void DrawExperienceRow(Rect row, GuildActor actor, GuildRank? rank, bool ready, string party)
        {
            bool closed = deceased.Contains(actor);
            if (rank.HasValue) DrawRank(new Rect(row.x + 2, row.y + 6, 29, 29), rank.Value, 18);
            Label(new Rect(row.x + 43, row.y + 2, row.width - 225, 32), actor.DisplayName, heading, 23, Ink);
            if (party != null)
                Label(new Rect(row.xMax - 173, row.y + 4, 170, 28), party, caption, 14, SoftInk);
            string detail = actor.RankExperience + " опыта";
            if (closed) detail += "  ·  Запись закрыта";
            else if (!rank.HasValue) detail += "  ·  Без удостоверения";
            else if (rank.Value != GuildRank.S)
            {
                int need = PromotionExperience(rank.Value);
                GuildRank next = rank.Value + 1;
                detail = actor.RankExperience + " / " + need + " опыта  ·  " + (ready ? "Доступен ранг " : "До ранга ") + next;
                var track = new Rect(row.x + 43, row.y + 58, row.width - 51, 4);
                Fill(track, new Color32(213, 184, 145, 255));
                track.width *= Mathf.Clamp01(actor.RankExperience / (float)need);
                Fill(track, ready ? Moss : Burgundy);
            }
            if (actor.MissionEarnings > 0)
                detail += (party == null ? "  ·  Выплачено " : "  ·  Выплачено отряду ") + actor.MissionEarnings + " з.";
            Label(new Rect(row.x + 43, row.y + 31, row.width - 47, 24), detail, caption, 16, ready && !closed ? Moss : SoftInk);
        }
    }
}
