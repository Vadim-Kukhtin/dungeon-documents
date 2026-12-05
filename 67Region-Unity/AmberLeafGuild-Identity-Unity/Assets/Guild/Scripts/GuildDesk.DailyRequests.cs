using System;
using System.Collections.Generic;
using System.Linq;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const int FirstDailyStamp = 1000;
        private const int RequestsPerDelivery = 3;
        private const int FirstVeteranDay = 5;
        private const int FirstVeteranStamp = 1_000_000;
        private readonly List<int> incomingRequests = new();
        private readonly List<Expedition> morningLosses = new();
        private bool morningBriefingHeard, openingReminder;

        [Serializable] private sealed class ReportNotice
        {
            public int dueDay, contract;
            public bool reopen, foreignFiled;
            public string line;
        }

        private readonly List<ReportNotice> reportNotices = new();
        private ReportNotice DueReportNotice => reportNotices.Count > 0 && reportNotices[0].dueDay <= dayNumber
            ? reportNotices[0] : null;

        private void QueueReportNotice(Expedition report)
        {
            if ((!report.requiresReceipt && !report.ItemProof) || report.outcome == GuildMission.Outcome.Death) return;
            bool workDone = report.outcome == GuildMission.Outcome.Success;
            if (report.Credited == workDone) return;
            string title = "«" + report.mission.title + "»";
            string name = report.visitor.name;
            string line = workDone
                ? "Помнишь поручение " + title + "? В книге исполнителем значится " + name +
                    ". Заказчик подтвердил, что работа выполнена. Зря мы отказали в зачёте. Второй раз заказчик платить не будет."
                : "Пришла жалоба по поручению " + title + ". В журнале исполнителем значится " + name +
                    ". Заказчик пишет, что работа до сих пор не сделана. Просит объяснить, почему мы зачли поручение.";
            reportNotices.Add(new ReportNotice { dueDay = dayNumber + 1, line = line,
                contract = report.mission.proof.stamp, reopen = !workDone });
        }

        private void QueueFangNotice(GuildMission mission)
        {
            string line = "Вчера ты выдала Ренару поручение «" + mission.title +
                "». Он всё выполнил, но отчёт отнёс в свою гильдию, «Серебряный клык». Поэтому к нашей стойке он не вернулся. " +
                "В следующий раз посмотри, кем выдано удостоверение, и сверь имя с нашей книгой.";
            reportNotices.Add(new ReportNotice { dueDay = dayNumber + 1, contract = mission.proof.stamp,
                foreignFiled = true, line = line });
        }

        private void AcknowledgeReportNotice()
        {
            ReportNotice notice = DueReportNotice;
            if (notice == null) return;
            reportNotices.RemoveAt(0);
            if (notice.foreignFiled && contractById.TryGetValue(notice.contract, out GuildMission mission))
            {
                // The other guild took the report. Irma records its confirmation without a second settlement.
                completed.Add(mission);
                AppendLedgerRow(dayNumber, mission, LedgerAction.Completed, FangName, MentorName);
                campaignNews.Add(("День " + dayNumber + " · Отчёт сдан в «Серебряный клык» · " + FangName + " · " + mission.title, null));
            }
            if (notice.reopen || notice.foreignFiled) RefreshMissionOfficeBoard();
            ResetNovel();
        }

        private static readonly string[] Districts =
        {
            "Западный рынок", "Гончарная улица", "Сад за мельницей", "Восточная застава",
            "Старый причал", "Квартал ткачей", "Северный водовод"
        };

        private sealed class Notice
        {
            internal readonly string title, client, brief, success, failure, proof;
            internal readonly Talent talents;
            internal readonly AdventurerStats needs;
            internal readonly GuildRank rank;
            internal readonly int fee, danger;

            internal Notice(string title, string client, string brief, Talent talents, AdventurerStats needs,
                GuildRank rank, int fee, string success, string failure, string proof, int danger = 0)
            {
                this.title = title;
                this.client = client;
                this.brief = brief;
                this.talents = talents;
                this.needs = needs;
                this.rank = rank;
                this.fee = fee;
                this.success = success;
                this.failure = failure;
                this.proof = proof;
                this.danger = danger;
            }
        }

        // Each delivery includes a beginner job, a specialist job and a request for an experienced member.
        private static readonly Notice[] DailyNotices =
        {
            new("Письмо для дежурного", "Городская почта", "До смены караула доставь письмо к служебному входу и получи подпись дежурного.",
                Talent.Trail, new(1, 4, 0, 5, 2, 2), GuildRank.F, 10, "Письмо доставили до смены караула.",
                "Дежурный ушёл на обход. Письмо вернули на почту.", "Подписанный корешок"),
            new("Пропавшая связка бирок", "Смотритель складов", "На утреннем обходе потерялись бирки. Найди связку с круглой медной пластинкой. Замки со склада снимать не надо.",
                Talent.Trail, new(1, 5, 0, 6, 2, 2), GuildRank.F, 11, "Бирки нашли на крючке под навесом и вернули смотрителю.",
                "После разгрузки приметы места потерялись. Смотритель выпустит запасные бирки.", "Отметка смотрителя"),
            new("Убрать следы ярмарки", "Распорядитель лавок", "Под навесами остались бумага, шелуха и засохший сироп. Собери мусор и отмой плиты до следующей разгрузки.",
                Talent.Cleaning, new(1, 3, 0, 4, 5, 1), GuildRank.F, 12, "Навесы готовы к разгрузке. Распорядитель проверил плиты.",
                "Привезли товар раньше срока. Дальние плиты остались грязными.", "Расписка распорядителя"),
            new("Проверить ночные отметки", "Городская картографка", "На дверях появились одинаковые метки. Сравни их с планом обхода и узнай, какие нанесли этой ночью.",
                Talent.Trail | Talent.Investigation, new(2, 5, 0, 7, 4, 3), GuildRank.E, 19,
                "Свежие отметки обвели на плане. Дозор изменил маршрут.", "Утром дождь смыл краску. Пришлось ждать новых следов.", "План обхода"),
            new("Осмотреть запор на шлюзе", "Городской водовод", "Рычаг заедает под нагрузкой. Осмотри крепления и составь опись деталей. Пуск воды отложили до проверки.",
                Talent.Craft, new(4, 3, 0, 6, 6, 2), GuildRank.E, 20, "Дефект нашли в креплении. Водовод заказал детали по описи.",
                "Рычаг не удалось снять до подъёма воды. Шлюз оставили закрытым.", "Опись деталей"),
            new("Остывшая охранная руна", "Канцелярия архива", "Свет на старой печати погас. Сделай оттиск и выясни, можно ли восстановить защиту. Печать до осмотра не трогать.",
                Talent.Runes, new(1, 3, 6, 7, 3, 2), GuildRank.D, 24, "По оттиску нашли пропущенный знак. Архив получил точную копию.",
                "Печать раскрошилась по краю. Понадобится старый чертёж.", "Копия руны"),
            new("Караул у аварийного входа", "Городской дозор", "Перекрой подход к подвалу с просевшим сводом и проведи жильцов к выходу. Нижний коридор может обрушиться.",
                Talent.Guard, new(6, 5, 0, 7, 8, 4), GuildRank.C, 33, "Жильцов вывели через запасной проход. Дозор опечатал вход.",
                "Свод просел прежде, чем удалось освободить проход. Дозор вызвал подкрепление.", "Ведомость эвакуации", danger: 4),
            new("Знак на дальней опоре", "Картографическая палата", "Нужно сверить старый знак на опоре с копией на плане. Иди по наружной галерее, отметь лестницы и вернись до темноты.",
                Talent.Trail | Talent.Runes, new(3, 7, 7, 8, 6, 2), GuildRank.C, 31, "На плане появилась новая отметка. Палата закрыла ложный проход.",
                "Из-за тумана знак не удалось прочитать. План вернули с отметкой о погоде.", "Копия знака и план"),
            new("Сопроводить ремонтную бригаду", "Старший мостовщик", "Проведи бригаду к опоре и страхуй лестницу до конца осмотра. Под настилом идут обвалы.",
                Talent.Guard | Talent.Trail, new(7, 6, 0, 6, 8, 3), GuildRank.C, 35,
                "Бригада вернулась в полном составе и сдала размеры опоры.",
                "Под настилом сорвалась балка. Осмотр пришлось остановить.", "Акт мостовщика", danger: 5)
        };

        private static readonly Notice[] VeteranNotices =
        {
            new("Проверить сигнальные башни", "Начальница дозора",
                "Поднимись на две башни по старым лестницам. Восстанови линию сигнала и передай дозору отметки о повреждениях.",
                Talent.Trail | Talent.Guard, new(6, 7, 0, 8, 8, 4), GuildRank.B, 43,
                "Башни снова видят сигналы друг друга.", "Дозор закрыл ветхую лестницу и отложил проверку.", "Журнал караула", danger: 4),
            new("Восстановить защиту водовода", "Канцелярия архива",
                "Сверь повреждённые руны с планом и поставь временную защиту до прибытия мастеров.",
                Talent.Runes | Talent.Craft, new(5, 7, 8, 9, 8, 4), GuildRank.A, 54,
                "Защиту восстановили. Мастера приняли план и оттиски.", "Печать затихла. Мастера остановили работы.", "План защитных печатей", danger: 5),
            new("Открыть безопасный путь через разлом", "Городская картографка",
                "Разведай путь вдоль каменного разлома, закрепи контрольные метки и проверь, выдержит ли тропа спасательный отряд.",
                Talent.Trail | Talent.Runes | Talent.Guard, new(8, 9, 9, 9, 9, 5), GuildRank.S, 68,
                "Спасатели приняли маршрут и прошли к дальнему выходу.", "Камень осыпался. Отряд вернулся к первой метке.", "Подписанный маршрут", danger: 6)
        };

        private static int VeteranRotation(int day) => (day - FirstVeteranDay) % (VeteranNotices.Length + 1);
        private static bool IsDailyRequest(int id) => IsWeekStamp(id) || id >= FirstDailyStamp
            && (id < FirstVeteranStamp || VeteranRotation(DeliveryDay(id)) < VeteranNotices.Length);
        private static int DeliveryDay(int id) => IsWeekStamp(id) ? WeekJobFor(id).day : id >= FirstVeteranStamp
            ? FirstVeteranDay + (id - FirstVeteranStamp)
            : 2 + (id - FirstDailyStamp) / RequestsPerDelivery;

        private static GuildMission CreateDailyRequest(int id)
        {
            if (IsWeekStamp(id)) return CreateWeekRequest(id);
            int day = DeliveryDay(id);
            int district = (day - 2) % Districts.Length;
            Notice notice;
            if (id >= FirstVeteranStamp) notice = VeteranNotices[VeteranRotation(day)];
            else
            {
                int slot = (id - FirstDailyStamp) % RequestsPerDelivery;
                int variant = (day - 2 + (day - 2) / Districts.Length + slot) % 3;
                notice = DailyNotices[slot * 3 + variant];
            }
            return new GuildMission
            {
                title = notice.title + " · " + Districts[district],
                client = notice.client, brief = notice.brief, delivery = notice.proof,
                required = notice.talents, Requirements = notice.needs, rank = notice.rank,
                fee = notice.fee, danger = notice.danger, canKill = notice.danger > 0,
                success = notice.success, failure = notice.failure,
                proof = new GuildProof
                {
                    kind = GuildProof.Kind.Document, name = notice.proof, stamp = id,
                    claim = "Вот что я принёс с работы. Сверь отметки на бумагах."
                }
            };
        }

        private void RegisterDailyRequests(IEnumerable<int> ids)
        {
            var added = new List<GuildMission>();
            foreach (int id in ids)
            {
                if (!IsDailyRequest(id) || contractById.ContainsKey(id)) continue;
                GuildMission mission = CreateDailyRequest(id);
                added.Add(mission);
                contractById.Add(id, mission);
            }
            if (added.Count == 0) return;
            int end = missions.Length;
            Array.Resize(ref missions, end + added.Count);
            added.CopyTo(missions, end);
        }

        private void DeliverMorningRequests()
        {
            int[] today;
            if (NarrativeWeek)
            {
                today = NarrativeDayRequests(dayNumber);
                // Return declined story sheets with the next delivery until somebody takes them.
                foreach (int story in new[] { WeekStampBase + 13, WeekStampBase + 14 })
                {
                    if (!requestDecisions.TryGetValue(story, out var decision) || decision != RequestDecision.Discarded ||
                        NarrativeQuestIssued(story - WeekStampBase)) continue;
                    requestDecisions.Remove(story);
                    incomingRequests.Add(story);
                    RecordNewRequest(contractById[story], dayNumber, reissued: true);
                }
            }
            else
            {
                int first = FirstDailyStamp + (dayNumber - 2) * RequestsPerDelivery;
                today = new int[RequestsPerDelivery];
                for (int slot = 0; slot < today.Length; slot++) today[slot] = first + slot;
                if (dayNumber >= FirstVeteranDay && VeteranRotation(dayNumber) < VeteranNotices.Length)
                    today[^1] = FirstVeteranStamp + dayNumber - FirstVeteranDay;
            }
            RegisterDailyRequests(today);
            foreach (int id in today) RecordNewRequest(contractById[id], dayNumber);
            // Today's delivery sits on top of any sheets left on the counter.
            incomingRequests.InsertRange(0, today);
            IncludeMorningNote();
            foreach (Expedition loss in morningLosses)
            {
                AppendLedgerRow(dayNumber, loss.mission, LedgerAction.Died, loss.casualty.DisplayName, MentorName);
                campaignNews.Add(("День " + dayNumber + " · Гибель · " + loss.casualty.DisplayName + " · " + loss.mission.title,
                    loss.casualty == loss.visitor.actor ? loss : null));
                int id = loss.mission.proof.stamp;
                if (incomingRequests.Contains(id)) continue;
                requestDecisions.Remove(id);
                incomingRequests.Insert(0, id);
                RecordNewRequest(loss.mission, dayNumber, reissued: true);
            }
            missionOffice.SetStack(incomingRequests.Count);
            PlayPaperPlace();
            RefreshMissionOfficeBoard();
        }

        private void IncludeMorningNote()
        {
            if (!NarrativeWeek) return;
            var note = GuildSortingPaper.MorningNote(dayNumber);
            if (note == null) return;
            int id = note.sheet.proof.stamp;
            if (!requestDecisions.ContainsKey(id) && !incomingRequests.Contains(id))
                incomingRequests.Insert(Math.Min(1, incomingRequests.Count), id);
        }

        private string MorningDeliveryLine()
        {
            if (NarrativeWeek && !morningBriefingHeard) return WeekMorningBrief();
            if (morningBriefingHeard || morningLosses.Count == 0)
            {
                if (incomingRequests.Count == 0) return "Все заявки разобраны. Я побуду здесь. Скажи, когда открыть гильдию.";
                return morningBriefingHeard ? "На столе ещё есть заявки. Продолжим разбор или тебе нужно что-нибудь заказать?" : MorningGreeting;
            }
            string losses = string.Join("\n\n", morningLosses.Select(loss => "У меня плохие вести о поручении «" +
                loss.mission.title + "». В донесении о гибели указано имя " + loss.casualty.DisplayName +
                (loss.usedTotem ? ". Тотем раскололся, но спасти жизнь не удалось." : ".") +
                " Я внесла запись в журнал и снова положила лист в стопку."));
            return losses + "\n\n" + (incomingRequests.Count == 0 ? "Все заявки разобраны. Скажи, когда открыть гильдию." :
                "Ещё я принесла новые заявки. Их тоже нужно разобрать перед открытием.");
        }

        private void BeginMorningDelivery()
        {
            shopLine = null;
            morningBriefingHeard = false;
            mentor.transform.position = outside.position;
            mentor.gameObject.SetActive(true);
            mentor.SetOpacity(0);
            tutorialStep = TutorialStep.Entering;
            SetPanel(Panel.Tutorial);
        }

        private void FinishMorningBriefing(bool reviewNow)
        {
            if (panel != Panel.Tutorial || tutorialStep is not (TutorialStep.Reviewing or TutorialStep.MorningBriefing or TutorialStep.Signed)) return;
            if (NarrativeWeek && dayNumber == 4 && week.vane == VaneStage.Repaired) return;
            if (tutorialStep == TutorialStep.MorningBriefing && (CreatureClipDue || DueReportNotice != null)) return;
            look = UnityEngine.Vector2.zero;
            if (reviewNow)
            {
                if (tutorialStep == TutorialStep.MorningBriefing) morningBriefingHeard = true;
                OpenIncomingRequests();
                return;
            }
            if (RequestStackCount > 0)
            {
                openingReminder = true;
                if (tutorialStep == TutorialStep.MorningBriefing) morningBriefingHeard = true;
                ResetNovel();
                return;
            }
            tutorialStep = TutorialStep.OpeningFarewell;
            morningLosses.Clear();
            ResetNovel();
        }
    }
}
