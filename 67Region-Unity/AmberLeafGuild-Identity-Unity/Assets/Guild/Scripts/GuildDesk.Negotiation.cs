using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum Persuasion { Plan, Equipment }
        private GuildMission discussedMission;
        private string discussionLine;

        private bool CanDiscussHigherRank(Visitor visitor, GuildMission mission)
        {
            if (mission.rank != CommissionRank(visitor) + 1) return false;
            Talent skills = PartyTalents(visitor);
            if (IsBob(visitor))
                return !mission.canKill && mission.required != Talent.None && (mission.required & ~skills) == 0;
            if (IsVeyra(visitor))
                return (mission.required & (Talent.Trail | Talent.Investigation | Talent.Curses | Talent.Stealth)) != 0
                    && (mission.required & ~skills) == 0;
            if (IsNyxa(visitor))
                return !mission.canKill && (mission.required & (Talent.Trail | Talent.Investigation | Talent.Stealth)) != 0
                    && (mission.required & ~skills) == 0;
            return true;
        }

        private bool AcceptsHigherRank(Visitor visitor, GuildMission mission, Supply supply)
        {
            return CanDiscussHigherRank(visitor, mission) && !mission.canKill
                && !IsBob(visitor) && !IsVeyra(visitor) && !IsNyxa(visitor)
                && (mission.required & ~PartyTalents(visitor)) == 0
                && Estimate(visitor, mission, PartyStats(visitor), supply).Coverage >= .85;
        }

        private bool CanPersuade(Visitor visitor, GuildMission mission, Supply supply, Persuasion argument)
        {
            if (mission != discussedMission || !CanDiscussHigherRank(visitor, mission)) return false;
            GuildMission.Odds odds = Estimate(visitor, mission, PartyStats(visitor), supply);
            if (odds.DeathTenths > 120) return false;
            if (argument == Persuasion.Equipment)
                return supply != Supply.None && odds.Coverage >= .55;
            bool relevantSkills = mission.required == Talent.None || (mission.required & PartyTalents(visitor)) != 0;
            return relevantSkills && odds.Coverage >= .70;
        }

        private void DiscussHigherRank(Visitor visitor, GuildMission mission, Supply supply, Persuasion? argument)
        {
            if (IsVeyra(visitor)) veyraReply = OfferReply.TooDangerous;
            if (IsNyxa(visitor)) nyxaReply = OfferReply.TooDangerous;
            discussedMission = mission;
            discussionLine = !CanDiscussHigherRank(visitor, mission)
                ? $"Поручение «{mission.title}» выше моего ранга. Я за него не возьмусь. Есть что-нибудь другое?"
                : argument == Persuasion.Equipment && supply == Supply.None
                    ? "На доске пока не выбрано снаряжение. Покажи, что я возьму с собой."
                    : argument.HasValue ? "Этого мало. Я могу обсудить другой план или взять другое поручение."
                    : $"У поручения «{mission.title}» ранг {mission.rank}. Что поможет мне с ним справиться?";
            SetPanel(Panel.Visitor);
            ShowVisitorOrder(mission, false);
        }

        private void ClearCommissionDiscussion()
        {
            discussedMission = null;
            discussionLine = null;
        }

        private void DrawCommissionDiscussion(Visitor visitor, float width, float height)
        {
            var box = NovelBounds(width, height);
            GuildMission mission = discussedMission;
            GuildActor speaker = visitor.actor;
            if (NarrativeWeek)
            {
                WeekReaction reaction = WeekReactionFor(visitor, mission, true);
                if (reaction != null && reaction.text == discussionLine) speaker = WeekSpeaker(reaction.speaker, speaker);
            }
            DrawNovelLine(box, speaker, discussionLine);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                bool safeRoute = WeekSafeCellarPlan(visitor, mission);
                bool canDiscuss = !NarrativeWeek && CanDiscussHigherRank(visitor, mission);
                if (IsFang(visitor))
                {
                    BeginReplies(box, 3);
                    if (Reply(box, 0, "Вернуться к доске.")) OpenMissions();
                    else if (Reply(box, 1, "Вернуться к разговору.")) ClearCommissionDiscussion();
                    else if (Reply(box, 2, "На сегодня всё.")) DismissWithoutMission();
                    return;
                }
                BeginReplies(box, safeRoute ? 3 : canDiscuss ? 4 : 2);
                if (Reply(box, 0, "Вернуться к доске.")) { OpenMissions(); return; }
                if (safeRoute && Reply(box, 1, "Показать безопасный маршрут и выход из погребов.")) { OfferArgument(Persuasion.Plan); return; }
                if (canDiscuss)
                {
                    if (Reply(box, 1, "Убедить: разобрать план.")) { OfferArgument(Persuasion.Plan); return; }
                    if (Reply(box, 2, "Убедить: предложить снаряжение.")) { OfferArgument(Persuasion.Equipment); return; }
                }
                if (Reply(box, safeRoute ? 2 : canDiscuss ? 3 : 1, "Отпустить без поручения.")) { DismissWithoutMission(); return; }
            }
            if (NovelClose(box)) SetPanel(Panel.None);

            void OfferArgument(Persuasion argument) =>
                Dispatch(mission, Random.value, Random.value, Random.value, argument, RollSignaturePercent());
        }
    }
}
