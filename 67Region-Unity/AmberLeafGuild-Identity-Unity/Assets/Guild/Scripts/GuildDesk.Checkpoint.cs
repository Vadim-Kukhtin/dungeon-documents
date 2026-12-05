using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable] private sealed class SavedActor
        {
            public string id, inscription;
            public GuildIntakeForm intake;
            public AdventurerStats stats;
            public int number, rank, approval, rankExperience, missionEarnings;
            public int missionEarningsFifths = 0; // Read only when loading the fractional payout prototype.
            public bool promotion, dead;
            public bool hasLevelData;
            public int careerExperience, trainingPoints;
        }

        [Serializable] private sealed class StrokeData { public Vector2[] points; }
        [Serializable] private sealed class SavedGain { public string name; public int stat, previous; }

        [Serializable] private sealed class SavedReport
        {
            public string visitor, casualty;
            public int contract, issuedDay, returnDay, returnMinute, edge, altered, marked, good;
            public bool secondJob, openToSecondJob;
            public bool resolved, shown, unpacked, rescueKit, payOnCompletion;
            public bool requiresReceipt, receiptChecked, receiptMatches;
            public int returnVisitDay;
            public bool forgotClientSignature;
            public int receiptSourceDay;
            public Supply supply;
            public Evidence evidence;
            public Verdict verdict, receiptRuling;
            public GuildMission.Outcome outcome;
            public AdventurerStats stats, requirements;
            public Vector2 boundary, landing;
            public double coverage;
            public bool hasRegistryChance, usedTotem;
            public int registryChanceTenths;
            public float deathOnMiss;
            public SavedGain[] gains;
        }

        [Serializable] private sealed class SavedNews { public string text; public SavedReport report; public bool hasReport; }
        [Serializable] private sealed class SavedRequest { public int contract; public RequestDecision decision; }
        [Serializable] private sealed class DayBook
        {
            public int version, day, nextToken, reserve, paperStock;
            public int fangVisitDay, fangSlotSeed;
            public int ravenDay, ravenBooksSold, guildStudyBooks;
            public bool ravenVisited, ravenTotemSold, resurrectionTotem;
            public int reserveFifths = 0; // Legacy fractional balance.
            public bool orbHintSeen, veyraHeard, veyraCompared, nyxaTrusted, nyxaArchiveChecked, aldricDecisionMade;
            public bool applicationGuideSeen, learnedCardRegister, creatureClipReceived, hasCreatureLanguageState, bobLanguageKnown;
            public bool elvishKnown, infernalKnown;
            public bool classicRicochet;
            public SavedLoosePaper[] loosePapers;
            public Vector2[] cipherRotations;
            public int bobFirstVisitDay;
            public long generation;
            public StrokeData[] signature;
            public SavedActor[] actors;
            public int[] completed, incoming, postedRequests;
            public int[] supplies;
            public SavedReport[] active;
            public SavedNews[] news;
            public SavedRequest[] requests;
            public LedgerPage[] ledger;
            public SavedReport[] morningLosses;
            public ReportNotice[] reportNotices;
            public NarrativeBook week;
            public SavedShift shift;
            public string shiftOpening;
        }
        [Serializable] private sealed class Envelope { public string data, digest; }

        private DayBook checkpoint;
        private string checkpointMessage;
        private string saveFolder;
        private readonly Dictionary<string, GuildActor> actorById = new Dictionary<string, GuildActor>();
        private readonly Dictionary<string, Visitor> visitorById = new Dictionary<string, Visitor>();
        private readonly Dictionary<int, GuildMission> contractById = new Dictionary<int, GuildMission>();

        private void PrepareCheckpoint()
        {
            saveFolder = Path.Combine(Application.persistentDataPath, "ShiftBook");
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Older Windows releases used the previous product title in LocalLow.
            string oldBook = Path.Combine(Path.GetDirectoryName(Application.persistentDataPath), "Amber Leaf Guild", "ShiftBook");
            if (!Directory.Exists(saveFolder) && Directory.Exists(oldBook)) saveFolder = oldBook;
#endif
            foreach (DaySchedule day in schedule)
            foreach (Visitor visitor in day.visits)
            {
                visitorById[visitor.actor.Profile.name] = visitor;
                actorById[visitor.actor.Profile.name] = visitor.actor;
                foreach (GuildActor member in visitor.companions) actorById[member.Profile.name] = member;
            }
            if (bobVisitor?.actor)
            {
                visitorById[bobVisitor.actor.Profile.name] = bobVisitor;
                actorById[bobVisitor.actor.Profile.name] = bobVisitor.actor;
            }
            if (veyraVisitor?.actor)
            {
                visitorById[VeyraName] = veyraVisitor;
                actorById[VeyraName] = veyraVisitor.actor;
            }
            if (nyxaVisitor?.actor)
            {
                visitorById[NyxaName] = nyxaVisitor;
                actorById[NyxaName] = nyxaVisitor.actor;
            }
            if (aldricVisitor?.actor)
            {
                visitorById[AldricName] = aldricVisitor;
                actorById[AldricName] = aldricVisitor.actor;
            }
            if (ravenVisitor?.actor) visitorById[RavenName] = ravenVisitor;
            if (chiefVisitor?.actor) visitorById[ChiefName] = chiefVisitor;
            if (fangVisitor?.actor)
            {
                visitorById[FangName] = fangVisitor;
                actorById[FangName] = fangVisitor.actor;
            }
            foreach (GuildMission mission in missions) contractById.Add(mission.proof.stamp, mission);
            SeedLedger();
            checkpoint = ReadNewestBook(out bool damaged);
            if (damaged) checkpointMessage = checkpoint == null ? "Запись смены повреждена." : "Смена восстановлена из резервной записи.";
        }

        private DayBook CaptureDay(long generation)
        {
            var actors = new List<SavedActor>();
            foreach (var pair in actorById)
            {
                GuildActor actor = pair.Value;
                Member member = FindMember(actor);
                approvedApplications.TryGetValue(actor, out int approval);
                actors.Add(new SavedActor { id = pair.Key, stats = actor.Profile.stats, dead = deceased.Contains(actor),
                    intake = filedForms.TryGetValue(actor, out var form) ? form : null, approval = approval, number = member?.token.number ?? 0, inscription = member?.token.name,
                    rank = (int)(member?.token.rank ?? GuildRank.F), rankExperience = actor.RankExperience, hasLevelData = true,
                    careerExperience = actor.CareerExperience, trainingPoints = actor.TrainingPoints, missionEarnings = actor.MissionEarnings });
            }
            return new DayBook { version = 2, week = CaptureNarrativeWeek(), day = dayNumber, reserve = reserve, paperStock = paperStock, generation = generation, nextToken = nextTokenNumber,
                fangVisitDay = fangVisitDay, fangSlotSeed = fangSlotSeed,
                ravenDay = ravenDay, ravenVisited = ravenVisited, ravenBooksSold = ravenBooksSold,
                guildStudyBooks = guildStudyBooks, ravenTotemSold = ravenTotemSold, resurrectionTotem = resurrectionTotem,
                supplies = (int[])supplyStock.Clone(),
                orbHintSeen = orbHintSeen, bobFirstVisitDay = bobFirstVisitDay, creatureClipReceived = CreatureClipReceived,
                hasCreatureLanguageState = true, bobLanguageKnown = BobLanguageKnown,
                elvishKnown = ElvishKnown, infernalKnown = InfernalKnown, cipherRotations = (Vector2[])cipherRotations.Clone(),
                applicationGuideSeen = applicationGuideSeen, learnedCardRegister = learnedCardRegister,
                veyraHeard = veyraHeard, veyraCompared = veyraCompared,
                nyxaTrusted = nyxaTrusted, nyxaArchiveChecked = nyxaArchiveChecked,
                aldricDecisionMade = aldricDecisionMade,
                actors = actors.ToArray(), completed = completed.Select(m => m.proof.stamp).ToArray(), incoming = incomingRequests.ToArray(),
                active = outstanding.Values.Select(Snapshot).ToArray(),
                signature = administratorInk.Select(s => new StrokeData { points = s.ToArray() }).ToArray(),
                requests = requestDecisions.Select(r => new SavedRequest { contract = r.Key, decision = r.Value }).ToArray(),
                postedRequests = postedRequestOrder.ToArray(),
                classicRicochet = classicRicochet, loosePapers = CaptureLoosePapers(), ledger = CaptureLedger(),
                morningLosses = morningLosses.Select(Snapshot).ToArray(),
                reportNotices = reportNotices.ToArray(),
                news = campaignNews.Select(n => new SavedNews { text = n.summary, hasReport = n.report != null,
                    report = n.report == null ? null : Snapshot(n.report) }).ToArray() };
        }

        private static SavedReport Snapshot(Expedition e) => new SavedReport {
            visitor = e.visitor.actor.Profile.name, casualty = e.casualty?.Profile.name, contract = e.mission.proof.stamp,
            payOnCompletion = e.payOnCompletion, returnVisitDay = e.returnVisitDay, issuedDay = e.issuedDay, secondJob = e.secondJob, openToSecondJob = e.openToSecondJob,
            rescueKit = e.supply == Supply.RescueKit, supply = e.supply, returnDay = e.returnDay, returnMinute = e.returnMinute, edge = e.attempt.edge, altered = e.alteredItem, marked = e.markedItems, good = e.goodItems,
            resolved = e.resolved, shown = e.outcomeShown, unpacked = e.unpacked, evidence = e.evidence, verdict = e.verdict,
            requiresReceipt = e.requiresReceipt, receiptChecked = e.receiptChecked, receiptMatches = e.receiptMatches,
            receiptSourceDay = e.receiptSourceDay, forgotClientSignature = e.forgotClientSignature, receiptRuling = e.receiptRuling,
            outcome = e.outcome, stats = e.departureStats, requirements = e.attempt.requirements, boundary = e.attempt.boundary,
            usedTotem = e.usedTotem, hasRegistryChance = e.registryChanceTenths.HasValue, registryChanceTenths = e.registryChanceTenths.GetValueOrDefault(),
            landing = e.attempt.landing, coverage = e.departureOdds.Coverage, deathOnMiss = e.departureOdds.DeathOnMiss,
            gains = e.gains.Select(g => new SavedGain { name = g.name, stat = g.stat, previous = g.previous }).ToArray()
        };

        private Expedition RestoreReport(SavedReport s, int? savedThroughDay = null)
        {
            if (savedThroughDay.HasValue && !HasSavedContract(s.contract, savedThroughDay.Value))
                throw new InvalidDataException("report contract");
            GuildMission mission = contractById.TryGetValue(s.contract, out var known) ? known :
                savedThroughDay.HasValue ? CreateDailyRequest(s.contract) : throw new InvalidDataException("missing report contract");
            var expedition = new Expedition { usedTotem = s.usedTotem, visitor = visitorById[s.visitor], mission = mission, payOnCompletion = s.payOnCompletion,
                casualty = string.IsNullOrEmpty(s.casualty) ? null : actorById[s.casualty], returnDay = s.returnDay, returnMinute = s.returnMinute,
                issuedDay = s.issuedDay, secondJob = s.secondJob, openToSecondJob = s.openToSecondJob,
                returnVisitDay = s.returnVisitDay,
                supply = s.supply == Supply.None && s.rescueKit ? Supply.RescueKit : s.supply,
                alteredItem = s.altered, markedItems = s.marked, goodItems = s.good, resolved = s.resolved, outcomeShown = s.shown,
                unpacked = s.unpacked, evidence = s.evidence, verdict = s.verdict, departureStats = s.stats,
                requiresReceipt = s.requiresReceipt, receiptChecked = s.receiptChecked, receiptMatches = s.receiptMatches,
                receiptSourceDay = s.receiptSourceDay, forgotClientSignature = s.forgotClientSignature, receiptRuling = s.receiptRuling,
                attempt = new GuildMission.Attempt(s.requirements, s.edge, s.boundary, s.landing, s.outcome),
                departureOdds = new GuildMission.Odds(s.coverage, s.deathOnMiss),
                registryChanceTenths = s.hasRegistryChance ? s.registryChanceTenths : (int?)null };
            foreach (SavedGain gain in s.gains ?? Array.Empty<SavedGain>())
                expedition.gains.Add(new StatGain(gain.name, gain.stat, gain.previous));
            return expedition;
        }

        // Older news entries store a formatted sentence. Some (including Aldric's permit) have no report ID.
        private string RestoreNewsSummary(SavedNews entry)
        {
            string summary = entry.text;
            if (string.IsNullOrEmpty(summary) || !(entry.hasReport || summary.Contains(" · Гибель · ") ||
                summary.Contains(" · Выдано без удостоверения · "))) return summary;
            const string separator = " · ";
            int last = summary.LastIndexOf(separator, StringComparison.Ordinal);
            if (last < 0) return summary;
            int start = last + separator.Length;
            int stamp = summary.Substring(start) switch
            {
                "Фейерверк у старой башни" => 4,
                "Подготовка новогодних фейерверков" => 513,
                "Сбор еловых ветвей" => 518,
                "Доставка подарков в приют" => 523,
                "Поиск потерянных украшений" => 536,
                "Расследование кражи подарков" => 540,
                "Доставка новогодних подарков" => 545,
                "Установка главной ёлки" => 550,
                "Поиск пропавших подарков" => 551,
                "Магический контроль фейерверков" => 555,
                _ => -1
            };
            if (IsWeekStamp(stamp)) return summary.Substring(0, start) + WeekJobFor(stamp).title;
            return stamp == 4 && contractById.TryGetValue(stamp, out GuildMission mission)
                ? summary.Substring(0, start) + mission.title : summary;
        }

        private void ContinueSavedDay()
        {
            if (checkpoint == null) return;
            RestoreDayBook(checkpoint);
        }

        private void RestoreDayBook(DayBook book)
        {
            goldGains.Clear();
            ResetAchievementPopups(book.classicRicochet);
            RestoreNarrativeWeek(book.week);
            fangVisitDay = book.fangVisitDay;
            fangSlotSeed = book.fangSlotSeed;
            if (fangVisitDay == 0)
            {
                // The same pre-encounter save and its day-opening snapshot must pick the same date.
                var draw = new System.Random(book.day * 7001 + 413);
                int first = NarrativeWeek ? Math.Clamp(book.day + 1, 2, 5) : Math.Max(6, book.day + 1);
                PlanFangVisit(first, NarrativeWeek ? Math.Max(first, 4) : first + 2, draw);
            }
            RestoreRavenStock(book);
            // Reloading a shift also replaces the live reports and the pending trip back to the counter.
            outstanding.Clear();
            issuedToday.Clear();
            reportsToday.Clear();
            completed.Clear();
            campaignNews.Clear();
            deceased.Clear();
            filedForms.Clear();
            approvedApplications.Clear();
            registry.Clear();
            foreach (SavedActor actor in book.actors)
            {
                GuildActor live = actorById[actor.id];
                live.Profile.stats = actor.stats;
                live.RankExperience = Mathf.Max(0, actor.rankExperience);
                live.CareerExperience = actor.hasLevelData ? Mathf.Max(-1, actor.careerExperience) : -1;
                // Old rank awards already changed the saved stats. Only outstanding XP grants points on migration.
                live.TrainingPoints = actor.hasLevelData ? Mathf.Max(0, actor.trainingPoints) : live.RankExperience / ExperiencePerLevel;
                live.MissionEarnings = Mathf.Max(0, actor.missionEarnings + actor.missionEarningsFifths / 5);
                if (actor.dead) { deceased.Add(live); live.gameObject.SetActive(false); }
                if (actor.intake?.lines is { Length: > 0 } lines && !string.IsNullOrWhiteSpace(lines[0]))
                    filedForms[live] = actor.intake;
                if (actor.approval > 0) approvedApplications.Add(live, actor.approval);
                if (actor.number == 0) continue;
                AddMember(visitorById[actor.id], new GuildToken(actor.number, (GuildRank)actor.rank, actor.inscription));
            }
            foreach (SavedActor actor in book.actors)
                if (actor.number != 0 && actor.promotion)
                    RestorePendingPromotion(visitorById[actor.id], (GuildRank)actor.rank);
            // Older applications already contain the clerk's marks. Preserve those at load
            // and track subsequent promotions and roster changes from the restored party.
            foreach (var pair in filedForms)
                if (!pair.Value.hasMeasurement && visitorById.TryGetValue(pair.Key.Profile.name,out var owner))
                    pair.Value.RememberMeasurement(PartyStats(owner));
            nextTokenNumber = book.nextToken;
            if (bobVisitor?.actor && !book.actors.Any(actor => actor.id == bobVisitor.actor.Profile.name)) SeedBob();
            if (veyraVisitor?.actor && !book.actors.Any(actor => actor.id == VeyraName)) SeedVeyra();
            SeedAldricHistory();
            orbHintSeen = book.orbHintSeen;
            applicationGuideSeen = book.applicationGuideSeen;
            learnedCardRegister = book.learnedCardRegister;
            veyraHeard = book.veyraHeard;
            veyraCompared = book.veyraCompared;
            nyxaTrusted = book.nyxaTrusted;
            nyxaArchiveChecked = book.nyxaArchiveChecked;
            aldricDecisionMade = book.aldricDecisionMade;
            reserve = book.reserve + (book.reserveFifths > 0 ? 1 : 0);
            paperStock = book.version < 2 ? PaperPackSize : Mathf.Clamp(book.paperStock, 0, MaxPaperStock);
            RestoreSupplyStock(book.supplies);
            RefreshPaperStack();
            var requests = book.requests ?? Array.Empty<SavedRequest>();
            var incoming = book.incoming ?? Array.Empty<int>();
            var savedContracts = book.completed.Concat(incoming).Concat(requests.Select(r => r.contract))
                .Concat(book.active.Select(r => r.contract)).Concat(book.news.Where(n => n.hasReport).Select(n => n.report.contract));
            savedContracts = savedContracts.Concat((book.morningLosses ?? Array.Empty<SavedReport>()).Select(report => report.contract));
            if (book.version == 3)
                savedContracts = savedContracts.Concat(book.shift.visits.Where(v => v.issued >= 0).Select(v => v.issued))
                    .Concat(book.shift.visits.Where(v => v.hasReport).Select(v => v.report.contract));
            if (NarrativeWeek && book.day == 1) RegisterDailyRequests(NarrativeDayRequests(1));
            RegisterDailyRequests(savedContracts.OrderBy(id => id));
            incomingRequests.Clear();
            incomingRequests.AddRange(incoming.Where(id => !NarrativeWeek || SelectedWeekRequest(id) || GuildSortingPaper.ForStamp(id) != null));
            missionOffice.SetStack(incomingRequests.Count);
            requestDecisions.Clear();
            foreach (SavedRequest request in requests)
                if (!NarrativeWeek || SelectedWeekRequest(request.contract) || GuildSortingPaper.ForStamp(request.contract) != null) requestDecisions[request.contract] = request.decision;
            postedRequestOrder.Clear();
            postedRequestOrder.AddRange((book.postedRequests ?? requests
                .Where(request => request.decision == RequestDecision.Posted).Select(request => request.contract).ToArray()).Distinct());
            foreach (int id in book.completed) completed.Add(contractById[id]);
            foreach (SavedReport saved in book.active)
            {
                Expedition e = RestoreReport(saved);
                if (e.returnVisitDay == 0 && e.resolved && week?.returnVisits?.Contains(saved.contract) == true)
                    e.returnVisitDay = book.day;
                outstanding.Add(e.visitor.actor, e);
            }
            if (week != null) week.returnVisits = null;
            foreach (SavedNews n in book.news) campaignNews.Add((RestoreNewsSummary(n), n.hasReport ? RestoreReport(n.report) : null));
            reportNotices.Clear();
            reportNotices.AddRange(book.reportNotices ?? Array.Empty<ReportNotice>());
            morningLosses.Clear();
            foreach (SavedReport loss in book.morningLosses ?? Array.Empty<SavedReport>()) morningLosses.Add(RestoreReport(loss));
            OpenRegisterPages();
            ClearSignature();
            foreach (StrokeData stroke in book.signature)
            {
                var points = new List<Vector2>(stroke.points);
                administratorInk.Add(points);
                signaturePointCount += points.Count;
                for (int i = 1; i < points.Count; i++)
                {
                    Vector2 d = points[i] - points[i - 1];
                    signatureInkLength += SignaturePixels(d).magnitude / SignatureWidth;
                }
            }
            dayNumber = book.day;
            RestoreCreatureClip(book);
            RestoreLedger(book, savedContracts);
            if (NarrativeWeek && !week.curatedRequests && dayNumber == 1)
            {
                RegisterDailyRequests(NarrativeDayRequests(1));
                foreach (int stamp in new[] { 503, 504, 508, 556 })
                {
                    if (!requestDecisions.ContainsKey(stamp)) requestDecisions[stamp] = RequestDecision.Posted;
                    if (!RequestLedgerDay(stamp).HasValue) RecordNewRequest(contractById[stamp], 1);
                }
            }
            RestoreLoosePapers(book.loosePapers);
            if (book.version == 3)
            {
                RestoreShiftProgress(book.shift);
                // An older save may already be in its last playable shift. Preserve all existing indices.
                if (book.fangVisitDay == 0 && NarrativeWeek && dayNumber == 5 && !guildClosed && fangVisitor?.actor != null)
                {
                    Array.Resize(ref visitors, visitors.Length + 1);
                    visitors[^1] = fangVisitor.AtPeriod(DayPeriod.Day);
                    Array.Resize(ref visits, visitors.Length);
                    if (queueStage == QueueStage.Finished) queueStage = QueueStage.AwaitingSlot;
                }
                RestoreLegacyRavenSlot(book);
                shiftOpening = book.shiftOpening;
                return;
            }
            signatureConfirmed = true;
            tutorialStep = TutorialStep.Complete;
            guildClosed = true;
            queueStage = QueueStage.Finished;
            if (!NarrativeWeek || dayNumber < 6) SignClosedLedgerPage(animate: false);
            if (NarrativeWeek && dayNumber == 5) ShowWeekFinale();
            else StartNewDay();
        }

        private void RestoreCreatureClip(DayBook book)
        {
            RestoreCipherRotations(book.cipherRotations);
            CreatureClipReceived = book.creatureClipReceived;
            ElvishKnown = CreatureClipReceived && book.elvishKnown;
            InfernalKnown = CreatureClipReceived && book.infernalKnown;
            // Until the cipher was introduced, receiving the clip immediately taught Bob's language.
            BobLanguageKnown = CreatureClipReceived && (!book.hasCreatureLanguageState || book.bobLanguageKnown);
            bobFirstVisitDay = book.bobFirstVisitDay;
            if (book.hasCreatureLanguageState || bobFirstVisitDay > 0 || CreatureClipReceived || !bobVisitor?.actor) return;

            // Old saves recorded jobs and conversations, but not the day Bob walked in.
            string bob = bobVisitor.actor.Profile.name;
            int firstVisit = int.MaxValue;
            foreach (LedgerPage page in book.ledger ?? Array.Empty<LedgerPage>())
                if (page.rows != null && Array.Exists(page.rows, row => row.name == bob))
                    firstVisit = Math.Min(firstVisit, page.day);
            var bookmarks = book.week?.dialogue?.bookmarks;
            if (bookmarks != null)
                for (int day = 1; day <= Math.Min(5, book.day); day++)
                    if (Array.Exists(bookmarks, mark => mark?.scene == $"D{day}_04"))
                    {
                        firstVisit = Math.Min(firstVisit, day);
                        break;
                    }
            SavedShift shift = book.shift;
            if (shift != null && shift.activeVisitor < shift.visits.Length &&
                shift.visits[shift.activeVisitor].actor == bob &&
                shift.queue is QueueStage.Approaching or QueueStage.Ready or QueueStage.SteppingAside or QueueStage.Leaving)
                firstVisit = Math.Min(firstVisit, book.day);
            if (firstVisit == int.MaxValue) return;

            bobFirstVisitDay = Math.Max(1, firstVisit);
            // Keep later, already-translated visits intelligible when this morning is in the past.
            bool morningPassed = shift == null || shift.tutorial is TutorialStep.Complete or TutorialStep.OpeningFarewell
                or TutorialStep.SteppingAside or TutorialStep.Leaving && !shift.reviewAfterDelivery;
            CreatureClipReceived = book.day > bobFirstVisitDay + 1 ||
                book.day == bobFirstVisitDay + 1 && morningPassed;
            BobLanguageKnown = CreatureClipReceived;
        }

        private string Slot(int index) => Path.Combine(saveFolder, "shift-" + index + ".json");
        private static string Digest(string json)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
        }

        private bool HasSavedContract(int id, int day) =>
            IsDailyRequest(id) ? DeliveryDay(id) <= day : contractById.ContainsKey(id);

        private bool HasSavedSortingPaper(int id, DayBook book) =>
            book.week?.edition == 3 && GuildSortingPaper.ForStamp(id) is { } paper && paper.day <= book.day;

        private DayBook ReadNewestBook(out bool damaged)
        {
            damaged = false;
            DayBook newest = null;
            for (int slot = 0; slot < 2; slot++)
            {
                string path = Slot(slot);
                if (!File.Exists(path)) continue;
                try
                {
                    Envelope env = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
                    if (env?.data == null || env.digest != Digest(env.data)) throw new InvalidDataException("checksum");
                    DayBook book = JsonUtility.FromJson<DayBook>(env.data);
                    if (book.version is not (1 or 2 or 3) || book.day < 1 || book.generation <= 0 || book.signature == null ||
                        (book.version < 3 && book.signature.Length == 0))
                        throw new InvalidDataException("format");
                    if (book.week?.edition == 3 && (book.day > 6 || book.week.paidDays < 0 || book.week.paidDays > 5))
                        throw new InvalidDataException("narrative week");
                    RemoveRetiredRequests(book);
                    foreach (SavedActor actor in book.actors)
                        if (!actorById.ContainsKey(actor.id)) throw new InvalidDataException("actor");
                    foreach (int id in book.completed)
                        if (!HasSavedContract(id, book.day)) throw new InvalidDataException("mission");
                    var filed = new HashSet<int>();
                    foreach (SavedRequest request in book.requests ?? Array.Empty<SavedRequest>())
                        if (!(HasSavedContract(request.contract, book.day) || HasSavedSortingPaper(request.contract, book) && request.decision == RequestDecision.Discarded) || !Enum.IsDefined(typeof(RequestDecision), request.decision) || !filed.Add(request.contract))
                            throw new InvalidDataException("request");
                    foreach (int id in book.incoming ?? Array.Empty<int>())
                        if (!(HasSavedContract(id, book.day) || HasSavedSortingPaper(id, book)) || !filed.Add(id))
                            throw new InvalidDataException("incoming request");
                    foreach (SavedReport e in book.active) RestoreReport(e, book.day);
                    foreach (SavedReport loss in book.morningLosses ?? Array.Empty<SavedReport>())
                        if (RestoreReport(loss, book.day).casualty == null || loss.outcome != GuildMission.Outcome.Death)
                            throw new InvalidDataException("morning report");
                    foreach (ReportNotice notice in book.reportNotices ?? Array.Empty<ReportNotice>())
                        if (notice == null || notice.dueDay < 2 || notice.dueDay > book.day + 1 ||
                            !HasSavedContract(notice.contract, book.day) || string.IsNullOrWhiteSpace(notice.line))
                            throw new InvalidDataException("report notice");
                    foreach (SavedNews item in book.news) if (item.hasReport) RestoreReport(item.report, book.day);
                    if (book.version == 3) ValidateSavedShift(book);
                    if (newest == null || book.generation > newest.generation) newest = book;
                }
                catch (Exception e) { damaged = true; Debug.LogWarning("Shift book: " + e.Message); }
            }
            return newest;
        }

        private void SaveClosedDay() => SaveDay(CaptureDay(0));

        private void SaveDay(DayBook book)
        {
            if (adminActivity != AdminActivity.None) return;
            try
            {
                Directory.CreateDirectory(saveFolder);
                using var writer = new FileStream(Path.Combine(saveFolder, "save.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
                DayBook last = ReadNewestBook(out _);
                if ((last?.generation ?? 0) != (checkpoint?.generation ?? 0))
                    throw new IOException("The shift was saved from another running game.");
                book.generation = (last?.generation ?? 0) + 1;
                string json = JsonUtility.ToJson(book);
                string payload = JsonUtility.ToJson(new Envelope { data = json, digest = Digest(json) });
                string target = Slot((int)(book.generation % 2));
                string tmp = target + ".tmp";
                using (var file = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(payload);
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (File.Exists(target)) File.Replace(tmp, target, null);
                else File.Move(tmp, target);
                checkpoint = book;
                checkpointMessage = "Смена сохранена";
            }
            catch (Exception ex)
            {
                checkpointMessage = "Ошибка записи · повторить";
                Debug.LogWarning("Shift book: " + ex.Message);
            }
        }
    }
}
