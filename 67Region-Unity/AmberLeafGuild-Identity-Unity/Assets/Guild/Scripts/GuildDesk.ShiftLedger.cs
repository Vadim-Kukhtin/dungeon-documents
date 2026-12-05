using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum LedgerAction { New, Accepted, Completed, Failed, Died }

        [Serializable]
        private sealed class LedgerRow
        {
            public LedgerAction action;
            public int contract;
            public string name, title, signer;
            public bool crossed;

            internal LedgerRow Cancelled() => new() { action = action, contract = contract, name = name,
                title = title, signer = signer, crossed = true };
        }

        [Serializable]
        private sealed class LedgerPage
        {
            public int day;
            public LedgerRow[] rows;
            public StrokeData[] signature;
        }

        private static readonly DateTime LedgerEpoch = new(1479, 10, 12);
        private readonly GuildAutographs autographs = new();
        private readonly SortedDictionary<int, List<LedgerRow>> ledgerRows = new();
        private readonly Dictionary<int, StrokeData[]> signedLedgerPages = new();
        private int ledgerDay, receiptLedgerDay;
        private Vector2 ledgerPageOffsets, receiptLedgerPageOffsets;
        private bool receiptShowsJournal;
        private float dayFadeAt = -1;
        private bool dayChangedDuringFade;
        private const float DayTransitionDuration = 3.55f;
        private string transitionDayTitle, transitionDateText;
        private bool DayTransitionActive => dayFadeAt >= 0;
        private ApplicationAutograph ledgerAutograph;
        private float ledgerPenElapsed = -1;
        private bool LedgerPenActive => ledgerPenElapsed >= 0;
        private const float LedgerPenDuration = LowerPenTime + SignTime + LiftPenTime;

        private static string LedgerDate(int day) => LedgerEpoch.AddDays(day).ToString("dd'/'MM'/'yyyy",
            System.Globalization.CultureInfo.InvariantCulture);

        private void SeedLedger()
        {
            foreach (int id in OpeningRequests)
                if (contractById.TryGetValue(id, out GuildMission mission)) RecordNewRequest(mission, NarrativeWeek ? 1 : 0);
        }

        private List<LedgerRow> RowsForDay(int day)
        {
            if (!ledgerRows.TryGetValue(day, out var rows)) ledgerRows.Add(day, rows = new());
            return rows;
        }

        private int? RequestLedgerDay(int contract)
        {
            foreach (var page in ledgerRows.Reverse())
                if (page.Value.Exists(row => row.contract == contract && row.action == LedgerAction.New)) return page.Key;
            return null;
        }

        private void RecordNewRequest(GuildMission mission, int day, bool reissued = false)
        {
            if (!reissued && RequestLedgerDay(mission.proof.stamp).HasValue) return;
            AppendLedgerRow(day, mission, LedgerAction.New, null, mission.client);
        }

        private void CrossOffRequest(GuildMission mission)
        {
            RecordNewRequest(mission, dayNumber);
            var rows = RowsForDay(RequestLedgerDay(mission.proof.stamp).Value);
            int index = rows.FindIndex(row => row.contract == mission.proof.stamp && row.action == LedgerAction.New);
            rows[index] = rows[index].Cancelled();
        }

        private void AppendLedgerRow(int day, GuildMission mission, LedgerAction action, string name, string signer = null)
        {
            var rows = RowsForDay(day);
            if (!rows.Exists(row => row.action == action && row.contract == mission.proof.stamp && row.name == name))
                rows.Add(new LedgerRow { action = action, contract = mission.proof.stamp,
                    title = mission.title, name = name, signer = signer });
        }

        private void RecordLeavingVisitor(Visitor visitor, int slot)
        {
            if (reportsToday.TryGetValue(slot, out Expedition report)) RecordLedgerReport(report, dayNumber);
            if (issuedToday.TryGetValue(slot, out GuildMission mission))
            {
                RecordNewRequest(mission, dayNumber);
                AppendLedgerRow(dayNumber, mission, LedgerAction.Accepted,
                    NarrativeQuestNumber(mission) == 54 ? "Аруен и Варден" : visitor.name, visitor.actor.Profile.name);
            }
        }

        private void RecordLedgerReport(Expedition report, int day)
        {
            if (report.casualty != null && !ledgerRows.Values.Any(rows => rows.Exists(row =>
                row.action == LedgerAction.Died && row.contract == report.mission.proof.stamp &&
                row.name == report.casualty.DisplayName)))
                AppendLedgerRow(day, report.mission, LedgerAction.Died, report.casualty.DisplayName, MentorName);
            if (report.casualty == report.visitor.actor) return;
            AppendLedgerRow(day, report.mission, report.Credited ? LedgerAction.Completed : LedgerAction.Failed,
                NarrativeQuestNumber(report.mission) == 54 ? "Аруен и Варден" : report.visitor.name);
        }

        private LedgerPage[] CaptureLedger() => ledgerRows.Keys.Union(signedLedgerPages.Keys).OrderBy(day => day)
            .Select(day => new LedgerPage { day = day, rows = RowsForDay(day).ToArray(),
                signature = signedLedgerPages.TryGetValue(day, out var sign) ? sign : null }).ToArray();

        private void RestoreLedger(DayBook book, IEnumerable<int> knownRequests)
        {
            ledgerRows.Clear();
            signedLedgerPages.Clear();
            ledgerPenElapsed = -1;
            ViewLedgerDay(dayNumber);
            if (book.ledger != null)
            {
                foreach (LedgerPage page in book.ledger)
                {
                    var rows = RowsForDay(page.day);
                    foreach (LedgerRow row in page.rows ?? Array.Empty<LedgerRow>())
                    {
                        if (IsWeekStamp(row.contract)) row.title = WeekJobFor(row.contract).title;
                        else if (contractById.TryGetValue(row.contract, out GuildMission job)) row.title = job.title;
                        rows.Add(row);
                    }
                    if (page.signature?.Length > 0) signedLedgerPages[page.day] = page.signature;
                }
                RestorePendingReceipts();
                return;
            }

            SeedLedger();
            foreach (int id in knownRequests.Distinct())
            {
                if (!contractById.TryGetValue(id, out GuildMission mission)) continue;
                if (IsDailyRequest(id)) RecordNewRequest(mission, DeliveryDay(id));
                if (requestDecisions.TryGetValue(id, out var decision) && decision == RequestDecision.Discarded)
                    CrossOffRequest(mission);
            }
            SavedShift shift = book.shift;
            SavedVisit stillInside = shift != null && shift.queue is not (QueueStage.AwaitingSlot or QueueStage.Finished) &&
                shift.activeVisitor < shift.visits.Length ? shift.visits[shift.activeVisitor] : null;
            foreach (Expedition report in outstanding.Values.Concat(campaignNews.Where(n => n.report != null).Select(n => n.report)))
            {
                int issued = report.issuedDay > 0 ? report.issuedDay : Mathf.Clamp(report.returnDay - 1, 1, dayNumber);
                RecordNewRequest(report.mission, issued);
                if (issued != dayNumber || stillInside?.issued != report.mission.proof.stamp ||
                    stillInside.actor != report.visitor.actor.Profile.name)
                    AppendLedgerRow(issued, report.mission, LedgerAction.Accepted, report.visitor.name, report.visitor.actor.Profile.name);
            }
            foreach (var entry in campaignNews)
            {
                if (entry.report == null) continue;
                string[] words = entry.summary.Split(' ', 3);
                int day = words.Length > 1 && int.TryParse(words[1], out int n) ? n : entry.report.returnDay;
                if (day == dayNumber && stillInside?.hasReport == true && stillInside.report.contract == entry.report.mission.proof.stamp &&
                    stillInside.actor == entry.report.visitor.actor.Profile.name) continue;
                RecordLedgerReport(entry.report, Mathf.Clamp(day, 1, dayNumber));
            }
            RestorePendingReceipts();
        }

        private void RestorePendingReceipts()
        {
            foreach (Expedition report in outstanding.Values)
            {
                if (!report.mission.NeedsClientSignature)
                {
                    // A pending report can have been saved under the old signed-sheet rule.
                    report.requiresReceipt = report.receiptChecked = report.receiptMatches = report.forgotClientSignature = false;
                    report.receiptRuling = Verdict.Pending;
                    if (report.mission.OralReport) report.evidence = Evidence.None;
                    else if (report.outcome == GuildMission.Outcome.Success && report.evidence == Evidence.None)
                        report.evidence = Evidence.Genuine;
                    if (report.resolved && (report.ProofPending || report.mission.OralReport)) completed.Remove(report.mission);
                    continue;
                }
                if (report.outcome == GuildMission.Outcome.Death || report.receiptChecked || report.verdict != Verdict.Pending) continue;
                // Old saves could complete an uninspected report overnight. Keep any earlier verdicts and archived records intact.
                if (!report.requiresReceipt) SetReceiptRequirement(report, Mathf.Clamp(report.returnDay - 1, 1, dayNumber));
                if (report.resolved && report.ReceiptPending) completed.Remove(report.mission);
            }
        }

        private void SignClosedLedgerPage(bool animate = true)
        {
            if (!guildClosed || GuestPresent || administratorInk.Count == 0 || signedLedgerPages.ContainsKey(dayNumber)) return;
            // Ledger strokes are saved in page coordinates, including hand-signed pages from older shifts.
            FitSignature(administratorInk, new Vector2(180, LedgerSignatureHeight), out float scale, out Vector2 offset);
            signedLedgerPages[dayNumber] = administratorInk.Select(stroke => new StrokeData {
                points = stroke.Select(point => (SignaturePixels(point) * scale + offset) / LedgerInkSize).ToArray()
            }).ToArray();
            if (animate) BeginLedgerPen(signedLedgerPages[dayNumber], 0);
        }

        private void BeginLedgerPen(StrokeData[] ink, float elapsed)
        {
            ViewLedgerDay(dayNumber);
            if (panel != Panel.Results) SetPanel(Panel.Results);
            ledgerAutograph ??= new ApplicationAutograph(LedgerInkSize, 1.5f);
            ledgerAutograph.BeginLedger(ink);
            ledgerPenElapsed = 0;
            AdvanceLedgerPen(elapsed, false);
        }

        private void AdvanceLedgerPen(float delta, bool sound = true)
        {
            if (!LedgerPenActive) return;
            ledgerPenElapsed += Mathf.Max(0, delta);
            float progress = Mathf.Clamp01((ledgerPenElapsed - LowerPenTime) / SignTime);
            if (ledgerAutograph.Advance(progress) && sound) PlayQuillStroke();
            if (ledgerPenElapsed >= LedgerPenDuration) ledgerPenElapsed = -1;
        }

        private void SignAndFinishShift()
        {
            if (!guildClosed || panel != Panel.Results || !IsLedgerDayVisible(ledgerDay, dayNumber) ||
                GuestPresent || DayTransitionActive || LedgerPenActive || !signedLedgerPages.ContainsKey(dayNumber)) return;
            SettleWeekShift();
            SaveClosedDay();
            if (checkpointMessage == "Ошибка записи · повторить") return;
            if (NarrativeWeek && dayNumber == 5) { ShowWeekFinale(); return; }
            StartShiftFade();
        }

        private void StartShiftFade()
        {
            int nextDay = dayNumber + 1;
            transitionDayTitle = NarrativeWeek && nextDay == 6 ? "ВЫХОДНОЙ" : "ДЕНЬ " + nextDay;
            transitionDateText = LedgerDate(nextDay);
            if (!daybreakArt) daybreakArt = Resources.Load<Texture2D>("Guild/UI/Daybreak");
            dayChangedDuringFade = false;
            dayFadeAt = Time.unscaledTime;
            CaptureLook(false);
        }

        private void TickDayTransition()
        {
            float elapsed = Time.unscaledTime - dayFadeAt;
            if (!dayChangedDuringFade && elapsed >= 1.23f)
            {
                dayChangedDuringFade = true;
                StartNewDay();
                CaptureLook(false);
            }
            if (elapsed < DayTransitionDuration) return;
            dayFadeAt = -1;
            CaptureLook(CanFreeLook && Application.isFocused);
        }
    }
}
