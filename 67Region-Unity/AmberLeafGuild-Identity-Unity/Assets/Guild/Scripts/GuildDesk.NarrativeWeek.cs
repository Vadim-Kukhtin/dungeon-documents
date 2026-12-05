using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable] private sealed class NarrativeBook
        {
            public int edition, paidDays, registrations, errors, refusals, veyraNegotiationRefusals;
            public bool aldricNews, finished;
            public VaneStage vane;
            public bool curatedRequests;
            public List<string> achievements = new();
            public List<int> returnVisits; // Contract stamps from older shift saves.
            public WeekCastSave cast;
            public WeekDialogueSave dialogue;
        }

        private const string GuidingStarHonour = "Путеводная звезда";
        private NarrativeBook week;
        private bool NarrativeWeek => week?.edition == 3;
        private bool WeekAldricNewsHeard => NarrativeWeek && week.aldricNews;
        private static readonly string[][] WeekGuests =
        {
            new[] { "Тим", "Бруна", "Боб", "Бран" },
            new[] { "Боб", "Тим", "Руна", "Никса", "Альдрик Вальд" },
            new[] { "Бран", "Аурен", "Варден", "Боб", "Вейра" },
            new[] { "Мира", "Селин", "Боб", "Руна", "Бран", "Альдрик Вальд", "Никса" },
            new[] { "Тим", "Аурен", "Варден", "Боб", "Бруна", "Вейра", "Никса", "Руна", "Селин", "Бран", "Альдрик Вальд", "Мира" }
        };

        private void BeginNarrativeWeek()
        {
            week = new NarrativeBook { edition = 3, curatedRequests = true };
            PlanFangVisit(2, 4, new System.Random(Guid.NewGuid().GetHashCode()));
            RestoreWeekDialogue(null);
            InitWeekCast();
            BeginWeekQuestLedger();
            LoadDaySchedule();
        }

        private NarrativeBook CaptureNarrativeWeek()
        {
            if (!NarrativeWeek) return null;
            week.cast = CaptureWeekCast();
            week.dialogue = SaveWeekDialogue();
            // A checkpoint can remain in memory after play resumes. Freeze its lists and bookmarks.
            return JsonUtility.FromJson<NarrativeBook>(JsonUtility.ToJson(week));
        }

        private void RestoreNarrativeWeek(NarrativeBook saved)
        {
            week = saved?.edition == 3 ? JsonUtility.FromJson<NarrativeBook>(JsonUtility.ToJson(saved)) : null;
            if (!NarrativeWeek) return;
            week.achievements ??= new();
            if (week.achievements.Contains("С Новым годом!"))
                week.achievements = week.achievements.Select(name => name == "С Новым годом!" ? GuidingStarHonour : name).Distinct().ToList();
            ApplyWeekCastProfiles();
            RestoreWeekCast(week.cast);
            RestoreWeekDialogue(week.dialogue);
        }

        private Visitor[] WeekSchedule()
        {
            var names = WeekGuests[dayNumber - 1];
            var result = new List<Visitor>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                if (!visitorById.TryGetValue(names[i], out var template)) continue;
                DayPeriod period = i < (names.Length + 1) / 2 ? DayPeriod.Morning : DayPeriod.Day;
                if (dayNumber == 1) period = i < 3 ? DayPeriod.Morning : DayPeriod.Day;
                result.Add(template.AtPeriod(period));
            }
            if (dayNumber == 5 && week.vane == VaneStage.Delivered && chiefVisitor?.actor)
                result.Insert(0, chiefVisitor.AtPeriod(DayPeriod.Morning));
            return result.ToArray();
        }

        private bool NarrativeActorFree(string name)
        {
            if (name == "Аруен") name = "Аурен";
            return actorById.TryGetValue(name, out var actor) && !deceased.Contains(actor)
                && !outstanding.ContainsKey(actor) && !NarrativeEscorting(name);
        }

        private bool NarrativeQuestIssued(int number)
        {
            int stamp = 500 + number;
            return issuedToday.Values.Any(m => m.proof.stamp == stamp) ||
                outstanding.Values.Any(e => e.mission.proof.stamp == stamp) ||
                ledgerRows.Values.Any(rows => rows.Exists(r => r.contract == stamp && r.action == LedgerAction.Accepted));
        }

        private bool NarrativeQuestSucceeded(int number) =>
            completed.Any(m => NarrativeQuestNumber(m) == number) ||
            reportsToday.Values.Any(e => NarrativeQuestNumber(e.mission) == number && e.outcome == GuildMission.Outcome.Success);

        private IEnumerable<KeyValuePair<int, List<LedgerRow>>> WorkedByBob() =>
            ledgerRows.Where(page => page.Value.Exists(r => r.action == LedgerAction.Completed && r.name == bobVisitor.name));

        private void SettleWeekShift()
        {
            if (!NarrativeWeek || dayNumber > 5 || week.paidDays >= dayNumber) return;
            week.paidDays = dayNumber;
            week.registrations += totalRegistered;
            week.errors += proofErrors;
            if (signatureConfirmed) EarnAchievement("Первый рабочий день");
            if (FindMember(visitorById["Тим"].actor) != null) EarnAchievement("С чего-то нужно начинать");
            if (NarrativeQuestSucceeded(1)) EarnAchievement("Герой со шваброй");
            if (NarrativeQuestSucceeded(14)) EarnAchievement("Кошки-мышки");
            if (WorkedByBob().Count() >= 5) EarnAchievement("Боб одобряет");
            if (ledgerRows.Values.Sum(rows => rows.Count(r => (r.action == LedgerAction.Accepted || r.action == LedgerAction.Completed) && r.name == visitorById["Бруна"].name)) >= 3)
                EarnAchievement("Три искры, четыре проблемы");
            if (NarrativeQuestSucceeded(54) && WeekDialogueFlag("escort_agreed")) EarnAchievement("Железное сердце");
        }

        private string WeekMorningBrief()
        {
            string line = WeekMorningLine(dayNumber);
            if (dayNumber == 3 && week.vane == VaneStage.Broken)
                line += "\n\nВижу, Тим нашёл обе половинки. Я принесла заявку на ремонт. Повесь её на доску: сегодня зайдёт Бран.";
            if (NarrativeAldricFirstVisit > 0 && dayNumber == NarrativeAldricFirstVisit + 1)
            {
                line += "\n\nПостой, вчера приходил Альдрик Вальд? Он ведь пропал без вести пятьдесят три года назад! Если вернётся, спроси его, где он был.";
                week.aldricNews = true;
            }
            if (morningLosses.Count > 0)
                line += "\n\n" + string.Join("\n\n", morningLosses.Select(loss => "Из города сообщили о гибели " +
                    "авантюриста. В отчёте записано имя — " + loss.casualty.DisplayName + ". Заявку «" +
                    loss.mission.title + "» я снова положила в стопку." +
                    (loss.usedTotem ? " Тотем раскололся, но спасти жизнь не удалось." : "")));
            return line;
        }
    }
}
