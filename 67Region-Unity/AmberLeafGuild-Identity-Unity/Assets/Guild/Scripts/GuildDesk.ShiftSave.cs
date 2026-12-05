using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable] private sealed class SavedVisit
        {
            public string actor;
            public VisitStatus status;
            public DayPeriod period;
            public int issued = -1;
            public bool hasReport;
            public SavedReport report;
        }

        [Serializable] private sealed class SavedDialoguePage
        {
            public string text;
            public int pages;
        }

        [Serializable] private sealed class SavedShift
        {
            public SavedVisit[] visits;
            public Panel panel;
            public TutorialStep tutorial;
            public QueueStage queue;
            public int activeVisitor, introLine, openingRequestIndex, caseSelection;
            public int issued, registered, reports, failed, dead, treasury, spent, exposedFakes, proofErrors;
            public int treasuryFifths = 0; // Legacy fractional balance.
            public float clock, arrivalDelay, ledgerSigningElapsed;
            public bool ledgerSigning, bobPaperLinePending, fetchingLoosePaper;
            public Vector2 look;
            public Vector3 guestPosition, mentorPosition;
            public bool signatureConfirmed, caseFiled, mentorVisible, morningBriefingHeard, toldIrmaAboutBob, irmaElvishLesson;
            public bool reviewAfterDelivery = false; // Older saves could send Irma outside before the player sorted her delivery.
            public int ravenQuestion;
            public bool promotionOffered, greeted, tokenVerified, presentedCard, cardReplyPending, paperOnDesk, feeTendered, intakeRefundPending;
            public FangCardCheck fangCardCheck;
            public SavedDialoguePage[] visitorDialogue;
            public bool legacyGreetingSeen, bobAcceptedReplacement, veyraReplaced;
            public bool guildClosed;
            public string applicant, sceneGuest;
            public int selectedField;
            public bool hasDraft;
            public GuildIntakeForm draft;
        }

        private string shiftOpening;
        private static string queuedDayRestart;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetQueuedDayRestart() => queuedDayRestart = null;

        private void RememberShiftOpening() => shiftOpening = JsonUtility.ToJson(CaptureShiftBook());

        private void QueueShiftRestart()
        {
            DayBook opening = JsonUtility.FromJson<DayBook>(shiftOpening);
            opening.applicationGuideSeen |= applicationGuideSeen;
            opening.learnedCardRegister |= learnedCardRegister;
            queuedDayRestart = JsonUtility.ToJson(opening);
        }

        private void SaveOpenShift()
        {
            DayBook book = CaptureShiftBook();
            book.shiftOpening = shiftOpening;
            SaveDay(book);
        }

        private bool ApplyQueuedDayRestart()
        {
            if (queuedDayRestart == null) return false;
            string opening = queuedDayRestart;
            queuedDayRestart = null;
            RestoreDayBook(JsonUtility.FromJson<DayBook>(opening));
            shiftOpening = opening;
            return true;
        }

        private DayBook CaptureShiftBook()
        {
            DayBook book = CaptureDay(0);
            book.version = 3;
            book.shift = new SavedShift {
                visits = visitors.Select((visitor, i) => new SavedVisit { actor = visitor.actor.Profile.name,
                    period = visitor.period, status = visits[i], issued = issuedToday.TryGetValue(i, out var mission) ? mission.proof.stamp : -1,
                    hasReport = reportsToday.TryGetValue(i, out var report), report = report == null ? null : Snapshot(report) }).ToArray(),
                panel = panel switch
                {
                    Panel.CardInspection or Panel.MissionReview => Panel.None,
                    Panel.ClipCipher => cipherReturnPanel,
                    Panel.PaperThrow when !throwingApplication => Panel.None,
                    _ => panel
                },
                tutorial = tutorialStep, queue = queueStage, activeVisitor = activeVisitor,
                bobPaperLinePending = bobPaperLinePending, fetchingLoosePaper = bobCollectedPapers.Count > 0,
                clock = daylight.Elapsed, arrivalDelay = arrivalDelay, look = look,
                sceneGuest = weekSceneGuest ? weekSceneGuest.Profile.name : null,
                guestPosition = activeVisitor < visitors.Length ? visitors[activeVisitor].actor.transform.position : Vector3.zero,
                mentorVisible = mentor && mentor.gameObject.activeSelf,
                mentorPosition = mentor ? mentor.transform.position : Vector3.zero,
                signatureConfirmed = signatureConfirmed, introLine = introLine,
                guildClosed = guildClosed, ledgerSigning = LedgerPenActive,
                ledgerSigningElapsed = LedgerPenActive ? ledgerPenElapsed : 0,
                openingRequestIndex = openingRequestIndex, morningBriefingHeard = morningBriefingHeard,
                toldIrmaAboutBob = toldIrmaAboutBob,
                irmaElvishLesson = irmaElvishLesson,
                issued = totalIssued, registered = totalRegistered, reports = totalReports, failed = totalFailed,
                dead = totalDead, treasury = treasury, spent = suppliesSpent,
                exposedFakes = exposedFakes, proofErrors = proofErrors, caseFiled = caseFiled, caseSelection = caseSelection,
                ravenQuestion = ravenQuestion, promotionOffered = promotionOffered, cardReplyPending = cardReplyPending, greeted = greeted, tokenVerified = tokenVerified, presentedCard = heldToken.HasValue && (CardOnCounter || panel is Panel.Registry or Panel.CardInspection),
                fangCardCheck = fangCardCheck,
                visitorDialogue = visitorLineProgress.Select(line => new SavedDialoguePage { text = line.Key, pages = line.Value }).ToArray(),
                legacyGreetingSeen = legacyVisitorGreetingSeen, bobAcceptedReplacement = bobAcceptedReplacement, veyraReplaced = veyraReplaced,
                applicant = applicant ? applicant.Profile.name : null, selectedField = selectedField,
                hasDraft = intake != null, draft = intake, paperOnDesk = PaperInUse,
                feeTendered = feeTendered, intakeRefundPending = intakeRefundPending
            };
            return book;
        }

        private Visitor FindSavedVisit(string actor, int day)
        {
            DaySchedule scheduled = schedule[(day - 1) % schedule.Length];
            if (scheduled.returnVisit?.actor && scheduled.returnVisit.actor.Profile.name == actor)
                return scheduled.returnVisit;
            return Array.Find(scheduled.visits, visitor => visitor.actor.Profile.name == actor) ?? visitorById[actor];
        }

        private void ValidateSavedShift(DayBook book)
        {
            ValidateShiftProgress(book);
            var opening = JsonUtility.FromJson<DayBook>(book.shiftOpening);
            if (opening == null || opening.version != 3 || opening.day != book.day || !string.IsNullOrEmpty(opening.shiftOpening))
                throw new InvalidDataException("shift opening");
            if (RemoveRetiredRequests(opening)) book.shiftOpening = JsonUtility.ToJson(opening);
            ValidateShiftProgress(opening);
        }

        private void ValidateShiftProgress(DayBook book)
        {
            SavedShift shift = book.shift;
            if (book.signature == null || shift?.visits == null || shift.activeVisitor < 0 || shift.activeVisitor > shift.visits.Length ||
                (shift.activeVisitor == shift.visits.Length && shift.queue != QueueStage.Finished) ||
                !Enum.IsDefined(typeof(Panel), shift.panel) || !Enum.IsDefined(typeof(TutorialStep), shift.tutorial) ||
                !Enum.IsDefined(typeof(QueueStage), shift.queue) || (shift.signatureConfirmed && book.signature.Length == 0) ||
                (!string.IsNullOrEmpty(shift.applicant) && !actorById.ContainsKey(shift.applicant)))
                throw new InvalidDataException("shift state");
            foreach (SavedVisit visit in shift.visits)
            {
                if (!visitorById.ContainsKey(visit.actor) || !Enum.IsDefined(typeof(VisitStatus), visit.status) ||
                    (visit.issued >= 0 && !HasSavedContract(visit.issued, book.day)))
                    throw new InvalidDataException("shift visit");
                if (visit.hasReport) RestoreReport(visit.report, book.day);
            }
        }

        private void RestoreShiftProgress(SavedShift shift)
        {
            ClearWeekSceneGuest();
            guildClosed = shift.guildClosed;
            foreach (Visitor visitor in visitors) visitor.actor.gameObject.SetActive(false);
            visitors = shift.visits.Select(visit => NarrativeWeek || visit.actor == FangName ? visitorById[visit.actor].AtPeriod(visit.period) : FindSavedVisit(visit.actor, dayNumber).AtPeriod(visit.period)).ToArray();
            visits = shift.visits.Select(visit => visit.status).ToArray();
            activeVisitor = shift.activeVisitor;
            queueStage = shift.queue;
            ravenQuestion = Mathf.Clamp(shift.ravenQuestion,0,2);
            ravenShopMessage = null;
            arrivalDelay = shift.arrivalDelay;
            daylight.RestoreClock(shift.clock);
            look = displayLook = shift.look;
            for (int i = 0; i < shift.visits.Length; i++)
            {
                var visit = shift.visits[i];
                if (visit.issued >= 0) issuedToday[i] = contractById[visit.issued];
                if (visit.hasReport) reportsToday[i] = RestoreReport(visit.report);
            }

            issuedToday.TryGetValue(activeVisitor,out lastIssued);
            bobAcceptedReplacement = shift.bobAcceptedReplacement;
            veyraReplaced = shift.veyraReplaced;
            reportsToday.TryGetValue(activeVisitor,out mostRecentReport);
            signatureConfirmed = shift.signatureConfirmed;
            bool resumeDeliveryReview = shift.reviewAfterDelivery && dayNumber > 1 &&
                shift.tutorial is TutorialStep.SteppingAside or TutorialStep.Leaving;
            tutorialStep = resumeDeliveryReview ? TutorialStep.MorningBriefing : shift.tutorial;
            morningBriefingHeard = resumeDeliveryReview || shift.morningBriefingHeard;
            toldIrmaAboutBob = shift.toldIrmaAboutBob;
            irmaElvishLesson = shift.irmaElvishLesson && CreatureClipReceived && tutorialStep == TutorialStep.MorningBriefing;
            introLine = shift.introLine;
            openingRequestIndex = Mathf.Clamp(shift.openingRequestIndex, 0, OpeningRequests.Length);
            if (NarrativeWeek && !week.curatedRequests)
            {
                if (dayNumber == 1 && tutorialStep == TutorialStep.Reviewing)
                    openingRequestIndex = System.Array.FindIndex(FirstDeskRequests, id => !requestDecisions.ContainsKey(id));
                if (openingRequestIndex < 0) openingRequestIndex = FirstDeskRequests.Length;
                week.curatedRequests = true;
            }
            if (mentor)
            {
                bool visible = resumeDeliveryReview || shift.mentorVisible && (tutorialStep != TutorialStep.Complete || dayNumber == 1);
                if (visible && !guildClosed && dayNumber == 1 && tutorialStep == TutorialStep.Complete &&
                    shift.visits.Take(activeVisitor).Any(v => v.actor == "Тим"))
                    tutorialStep = TutorialStep.FirstDayFarewell;
                mentor.transform.position = resumeDeliveryReview ? guestSpot.position : shift.mentorPosition;
                mentor.SetOpacity(tutorialStep is TutorialStep.Entering or TutorialStep.Approaching or TutorialStep.Leaving
                    ? CourtyardOpacity(shift.mentorPosition) : 1);
                mentor.gameObject.SetActive(visible);
            }
            if (queueStage is not (QueueStage.AwaitingSlot or QueueStage.Finished))
            {
                Visitor visitor = visitors[activeVisitor];
                bool replayCollection = shift.fetchingLoosePaper && IsBob(visitor) && queueStage == QueueStage.Approaching;
                Vector3 position = replayCollection ? threshold.position : shift.guestPosition;
                // Old shifts used the courtyard route for both legs of the cleaning errand.
                if (HeadsToCleaning(visitor) && queueStage is (QueueStage.SteppingAside or QueueStage.Leaving))
                {
                    queueStage = QueueStage.GoingToClean;
                    position = guestSpot.position;
                }
                else if (!guildClosed && WeekTim(visitor) && HasIndoorCleaning && IsTimCleanupReport(visitor) &&
                    queueStage is (QueueStage.WaitingOutside or QueueStage.Entering or QueueStage.Approaching))
                {
                    queueStage = QueueStage.ReturningFromCleaning;
                    position = TimCleaningSpot;
                }
                visitor.actor.transform.position = position;
                bool indoors = queueStage is QueueStage.GoingToClean or QueueStage.ReturningFromCleaning;
                SetVisitorOpacity(visitor, indoors ? 1 : CourtyardOpacity(position));
                visitor.actor.gameObject.SetActive(true);
                if (NarrativeWeek && shift.sceneGuest != null && visitorById.TryGetValue(shift.sceneGuest, out var companion) &&
                    companion.actor != visitor.actor && !deceased.Contains(companion.actor))
                    ShowWeekGuest(visitor.actor, companion.actor);
                if (shift.presentedCard && PresentedTokenFor(visitor) is GuildToken token)
                {
                    heldToken = token;
                    OpenPhysicalCard(token,false);
                    ReturnPresentedCardToDesk();
                }
            }

            totalIssued = shift.issued;
            totalRegistered = shift.registered;
            totalReports = shift.reports;
            totalFailed = shift.failed;
            totalDead = shift.dead;
            treasury = shift.treasury + (shift.treasuryFifths > 0 ? 1 : 0);
            suppliesSpent = shift.spent;
            exposedFakes = shift.exposedFakes;
            proofErrors = shift.proofErrors;
            caseFiled = shift.caseFiled;
            caseSelection = shift.caseSelection;
            greeted = shift.greeted;
            bobPaperLinePending = shift.bobPaperLinePending && AtCounter && IsBob(visitors[activeVisitor]);
            visitorLineProgress.Clear();
            foreach (var line in shift.visitorDialogue ?? Array.Empty<SavedDialoguePage>())
                if (!string.IsNullOrEmpty(line?.text) && line.pages > 0)
                    visitorLineProgress[line.text] = line.pages;
            legacyVisitorGreetingSeen = shift.legacyGreetingSeen || shift.visitorDialogue == null && greeted;
            tokenVerified = shift.tokenVerified;
            fangCardCheck = shift.fangCardCheck;
            applicant = string.IsNullOrEmpty(shift.applicant) ? null : actorById[shift.applicant];
            intake = shift.hasDraft ? shift.draft : null;
            if (intake != null) FocusIntakeField(shift.selectedField);
            if (shift.paperOnDesk)
            {
                applicationPage ??= new GuildApplicationParchment(guestSpot);
                applicationPage.sheet.gameObject.SetActive(true);
            }
            feeTendered = shift.feeTendered;
            intakeRefundPending = shift.intakeRefundPending;
            intakeCoins.gameObject.SetActive(feeTendered);
            // A lifted sheet still belongs to its source until filing or a throw finishes.
            if (heldRequest != null) missionOffice.held.gameObject.SetActive(false);
            heldRequest = shelfRequest = null;
            filingRequest = null;
            reviewingIncomingRequests = false;
            RestoreMissingMorningRequest();
            if (tutorialStep == TutorialStep.MorningBriefing) IncludeMorningNote();
            missionOffice.SetStack(RequestStackCount);
            RefreshMissionOfficeBoard();
            // Restore the door at the visitor's saved position before resuming movement.
            entrance.Pose(NeedsOpenDoor(), 1f);
            ledgerPenElapsed = -1;
            if (shift.ledgerSigning && guildClosed && !GuestPresent && signedLedgerPages.TryGetValue(dayNumber, out var closingInk))
                BeginLedgerPen(closingInk, Mathf.Clamp(shift.ledgerSigningElapsed, 0, LedgerPenDuration));
            else SignClosedLedgerPage();
            Panel restoredPanel = shift.panel switch
            {
                _ when guildClosed => Panel.Results,
                _ when resumeDeliveryReview => Panel.None,
                Panel.MissionReview => Panel.None,
                Panel.PaperThrow when shift.tutorial is TutorialStep.Reviewing or TutorialStep.MorningBriefing || !shift.hasDraft => Panel.None,
                Panel.QuestReceipt or Panel.Proof => Panel.Visitor,
                _ => shift.panel
            };
            if (restoredPanel == Panel.Registry && AtCounter && heldToken.HasValue) returnToVisitor = greeted;
            SetPanel(restoredPanel, restoring: true);
            cardReplyPending = shift.cardReplyPending && restoredPanel == Panel.Visitor && CardOnCounter;
            promotionOffered = false;
            promotionOffered = shift.promotionOffered && CanSuggestPromotion;
            cardReplyReadAt = -1;
            if (restoredPanel == Panel.None && tutorialStep == TutorialStep.OpeningFarewell)
                npcSpeech.Say(MentorName, GuildOpeningLine);
        }
    }
}
