using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static bool Tim(Visitor visitor) => visitor.actor.Profile.name == "Тим";
        private static bool IsEscortLead(string actor) => actor is "Аруен" or "Аурен" or "Варден";
        private bool NarrativeEscorting(string actor)
        {
            if (!IsEscortLead(actor)) return false;
            foreach (var report in outstanding.Values)
                if (NarrativeQuestNumber(report.mission) == 54 && report.visitor.actor.Profile.name != actor)
                    return true;
            return false;
        }

        private bool WeekCanAssign(Visitor visitor) => IsAldric(visitor) ? NarrativeAldricPermit :
            !NarrativeEscorting(visitor.actor.Profile.name) && FindMember(visitor.actor) != null;

        private bool IssueTimCleaning(Visitor visitor)
        {
            if (!NarrativeWeek || !AtCounter || visits[activeVisitor] != VisitStatus.Visiting || visitor != visitors[activeVisitor] ||
                !TimNeedsCleaning(visitor)) return false;
            int stamp = WeekStampBase + 1;
            if (!contractById.TryGetValue(stamp, out var job) || completed.Contains(job)) return false;
            // Irma can issue a fresh sheet even when the clerk crossed off the original.
            if (!WasPinned(job))
            {
                if (requestDecisions.TryGetValue(stamp, out var decision) && decision == RequestDecision.Discarded)
                    RowsForDay(dayNumber).Add(new LedgerRow { action = LedgerAction.New, contract = stamp,
                        title = job.title, signer = job.client });
                requestDecisions[stamp] = RequestDecision.Posted;
            }
            Dispatch(job, 0, 0, 1, signatureRoll: 99);
            return outstanding.ContainsKey(visitor.actor);
        }

        private void RecordWeekOfferRefusal(Visitor visitor, GuildMission mission)
        {
            JobKind kind = WeekJobFor(mission.proof.stamp).kind;
            if (visitor.actor.Profile.name == "Бран" && kind is JobKind.Hunt or JobKind.Duel or JobKind.Cellar)
                EarnAchievement("Это инструмент!");
            if (IsVeyra(visitor) && kind == JobKind.Talk && ++week.veyraNegotiationRefusals >= 3)
                EarnAchievement("Без комментариев");
        }

        private bool WeekSafeCellarPlan(Visitor visitor, GuildMission mission) =>
            NarrativeWeek && NarrativeQuestNumber(mission) == 10 && visitor.actor.Profile.name == "Бруна";

        private string WeekDecline(Visitor v, GuildMission m, Supply supply, Persuasion? argument)
        {
            int number = NarrativeQuestNumber(m);
            WeekJob job = WeekJobFor(m.proof.stamp);
            string person = v.actor.Profile.name;
            GuildRank rank = CommissionRank(v);
            if (dayNumber == 1 && IsBob(v) && week.vane == VaneStage.Missing && number != 56)
                return "Блоп-бип!";
            if (number == 56)
                return (week.vane == VaneStage.Missing && dayNumber == 1 && IsBob(v)) ||
                    (week.vane == VaneStage.TimNeeded && Tim(v)) ? null : "Оставим этот лист тому, кто возьмётся за поиски.";
            if (number == 57)
                return week.vane == VaneStage.Broken && person == "Бран" ? null : "Тонкая пайка? Тут нужен Бран. Покажи ему обе половинки.";
            string authored = WeekRefusalReaction(v, m);
            bool refusalStillApplies = number != 58 || !Tim(v) || rank < job.rank;
            if (authored != null && refusalStillApplies && !(WeekSafeCellarPlan(v, m) && argument == Persuasion.Plan)) return authored;
            if (job.rank > rank || (person is "Никса" or "Руна") && job.rank > GuildRank.F)
                return $"Для этого поручения нужен ранг {job.rank}. Моего допуска недостаточно.";
            if (number == 1 && !Tim(v)) return "Ирма уже предложила эту работу Тиму.";
            if (number == 13 && person != "Руна") return "Созвездие — работа для Руны. Она знает это заклинание.";
            if (number == 14 && person != "Никса") return "Поиски кошки госпожи Марты оставим Никсе.";
            if (number == 51 && person != "Вейра") return "По этому делу нужен следопыт Вейра.";
            if (number == 54 && (!IsEscortLead(person) || !WeekDialogueFlag("escort_agreed") ||
                !NarrativeActorFree(person == "Варден" ? "Аурен" : "Варден")))
                return "Дети ждут Аруена и Вардена. Оба сопровождающих должны согласиться и быть свободны.";
            if (number == 55 && !NarrativeQuestIssued(13)) return "Сперва договорись с Руной, кто зажжёт созвездие.";
            if (WeekSafeCellarPlan(v, m) && argument != Persuasion.Plan)
                return "Там тесно. Если покажешь безопасный маршрут и выход для Лиэль, мы обсудим.";
            AdventurerStats measured = number is 56 or 58 ? PartyStats(v) : WithSupply(PartyStats(v), supply);
            AdventurerStats min = WeekMinimum(number);
            for (int i = 0; i < AdventurerStats.Count; i++)
                if (measured.Value(i) < min.Value(i))
                    return $"Заказчик указал минимум: {AdventurerStats.Label(i)} — {min.Value(i)}. Боюсь, я не справлюсь.";
            Talent missing = m.needsAnyTalent ? m.MissingTalents(PartyTalents(v)) : WeekRequiredTalent(number) & ~PartyTalents(v);
            if (missing != Talent.None) return "Здесь нужен другой навык: " + GuildMission.TalentNames(missing, m.needsAnyTalent) + ".";
            bool cleaning = job.kind is JobKind.Clean or JobKind.Kitchen;
            bool combat = job.kind is JobKind.Hunt or JobKind.Duel or JobKind.Cellar;
            bool magic = job.kind is JobKind.Fire or JobKind.Runes or JobKind.Curse;
            bool refuses = person switch
            {
                "Тим" => combat || magic || job.kind == JobKind.Guard || m.canKill,
                "Бруна" => cleaning || job.number == 18,
                "Боб" => !cleaning,
                "Бран" => combat || magic || number == 11,
                "Никса" => cleaning,
                "Аруен" or "Аурен" => job.kind is JobKind.Hunt or JobKind.Duel || dayNumber >= 4 && job.hours >= 24,
                "Варден" => cleaning || job.kind is JobKind.Talk or JobKind.Runes,
                "Вейра" => job.kind == JobKind.Talk || number == 50,
                "Мира" => job.kind == JobKind.Craft || job.kind == JobKind.Runes,
                "Селин" => job.rank == GuildRank.F || m.canKill && v.companions.Length == 0,
                _ => false
            };
            return refuses ? "Мне такая работа не подходит. Есть другое поручение?" : null;
        }
    }
}
