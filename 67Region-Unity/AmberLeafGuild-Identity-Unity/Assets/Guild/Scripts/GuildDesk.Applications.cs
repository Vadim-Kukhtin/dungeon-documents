using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private readonly List<List<Vector2>> administratorInk = new List<List<Vector2>>();
        private readonly Dictionary<GuildActor, int> approvedApplications = new Dictionary<GuildActor, int>();
        private bool signatureConfirmed;
        private int signaturePointCount;
        private float signatureInkLength;
        private GuildActor applicant;
        private int applicationOpenedFrame, selectedField, intakeTopic;
        private GuildIntakeForm intake;
        private readonly Dictionary<GuildActor, GuildIntakeForm> filedForms = new Dictionary<GuildActor, GuildIntakeForm>();
        private bool feeTendered, intakeRefundPending;
        private CardPurpose? correctingCard;
        private string applicationDraft => intake?.lines[selectedField] ?? "";
        private string applicationInk => intake?.WrittenLine(selectedField) ?? "";

        private bool HasSignature => signatureInkLength >= .018f;

        private void RecordSignaturePoint(Vector2 point, bool beginStroke)
        {
            if (panel != Panel.Signature) return;
            point = new Vector2(Mathf.Clamp01(point.x), Mathf.Clamp01(point.y));
            if (beginStroke)
            {
                administratorInk.Add(new List<Vector2> { point });
                signaturePointCount++;
                if (signaturePaper != null && !retraceSignature) TraceSignature(administratorInk[administratorInk.Count - 1], 0);
                return;
            }
            if (administratorInk.Count == 0) return;
            List<Vector2> stroke = administratorInk[administratorInk.Count - 1];
            Vector2 delta = point - stroke[stroke.Count - 1];
            float length = SignaturePixels(delta).magnitude / SignatureWidth;
            if (length < .0005f) return;
            stroke.Add(point);
            if (signaturePaper != null && !retraceSignature) TraceSignature(stroke, stroke.Count - 1);
            signaturePointCount++;
            signatureInkLength += length;
            PlayQuillStroke();
        }

        private void ClearSignature()
        {
            administratorInk.Clear();
            signaturePointCount = 0;
            signatureInkLength = 0;
            retraceSignature = true;
        }

        private void ConfirmSignature()
        {
            if (panel != Panel.Signature || !HasSignature) return;
            signatureConfirmed = true;
            EarnAchievement("Первый рабочий день");
            PlayPaperPlace();
            signatureHeld = false;
            if (tutorialStep == TutorialStep.Signing)
            {
                tutorialStep = TutorialStep.Briefing;
                SetPanel(Panel.Tutorial);
            }
            else
                SetPanel(Panel.None);
        }

        private bool IsNewApplicant => AtCounter && activeVisitor >= 0 && activeVisitor < visitors.Length &&
            visits[activeVisitor] == VisitStatus.Visiting && !IsAldric(visitors[activeVisitor]) && !IsFang(visitors[activeVisitor]) && !IsRaven(visitors[activeVisitor]) && !IsChief(visitors[activeVisitor]) && !IsTimCleanupReport(visitors[activeVisitor]) && FindMember(visitors[activeVisitor].actor) == null;

        private void PrepareIntake(Visitor visitor)
        {
            if (applicant == visitor.actor && intake != null) return;
            ResetApplication(keepBlank: applicant == null && PaperInUse);
            applicant = visitor.actor;
            intake = new GuildIntakeForm();
        }

        private void BeginApplication(Visitor visitor)
        {
            if (!signatureConfirmed || !IsNewApplicant || intakeRefundPending || approvedApplications.ContainsKey(visitor.actor)) return;
            PrepareIntake(visitor);
            applicationOpenedFrame = Time.frameCount;
            if (PaperInUse) SetPanel(Panel.Application);
            else StandAtWorktop();
        }

        private void OpenIntakeInterview()
        {
            if (!IsNewApplicant || intakeRefundPending) return;
            PrepareIntake(visitors[activeVisitor]);
            SetPanel(Panel.IntakeInterview);
        }

        private void ResetApplication(bool keepBlank = false)
        {
            if (!keepBlank) ClearDeskPaper();
            activeMark = PaperMark.None;
            paperZoom = ReadingZoom;
            zoomFocus = new Vector2(350,207);
            ClearIntakeTools();
            applicant = null;
            intake = keepBlank ? new GuildIntakeForm() : null;
            selectedField = intakeTopic = 0;
            correctingCard = null;
            feeTendered = showInkKeys = chartZoom = false;
            intakeRefundPending = false;
            marksDirty = true;
            ResetPen();
        }

        private void FocusIntakeField(int field)
        {
            selectedField = Mathf.Clamp(field, 0, 3);
            completedLetters = applicationInk.Length;
            letterProgress = 0;
            returnCursorToInk = false;
        }

        private void AppendApplicationInk(char symbol)
        {
            if (panel != Panel.Application || submission != Submission.Editing || activeMark != PaperMark.None || intake == null ||
                applicationDraft.Length >= 48 || (char.IsWhiteSpace(symbol) && (symbol != ' ' || applicationDraft.Length == 0))) return;
            if (char.IsLetterOrDigit(symbol) || char.IsPunctuation(symbol) || symbol == ' ')
            {
                intake.AppendLetter(selectedField, symbol);
                returnCursorToInk = true;
            }
        }

        private string IntakeMissing()
        {
            for (int i = 0; i < 4; i++) if (string.IsNullOrWhiteSpace(intake.lines[i])) return "Заполните поле «" + GuildIntakeForm.Fields[i] + "»";
            if (!intake.InterviewComplete)
                for (int i=1;i<4;i++) if ((intake.askedTopics & (1<<i)) == 0) return "Уточните у гостя: "+GuildIntakeForm.Fields[i].ToLowerInvariant();
            if (!intake.orbRead) return "Проверьте отклик сферы";
            if (intake.elements == 0) return "Отметьте стихии или «Нет дара»";
            if (!intake.hexRead) return "Снимите показания шестигранника";
            for (int i = 0; i < 6; i++) if (intake.marks[i] < 0) return "Поставьте точку на оси «" + AdventurerStats.Label(i) + "»";
            return null;
        }

        private bool IntakeFeeReady => feeTendered || (AtCounter && WeekTim(visitors[activeVisitor]));

        private bool CanRequestIntakeFee => panel == Panel.Visitor && IsNewApplicant && !IntakeFeeReady &&
            !intakeRefundPending && !approvedApplications.ContainsKey(visitors[activeVisitor].actor);

        private void RequestIntakeFee()
        {
            if (!CanRequestIntakeFee) return;
            PrepareIntake(visitors[activeVisitor]);
            feeTendered = true;
            intakeCoins.gameObject.SetActive(true);
            showInkKeys = false;
            PlayCoins();
        }

        private void SubmitApplication()
        {
            if (panel != Panel.Application || submission != Submission.Editing || !signatureConfirmed ||
                !IsNewApplicant || intakeRefundPending || !IntakeFeeReady || IntakeMissing() != null || approvedApplications.ContainsKey(applicant)) return;
            npcSpeech.Stop();
            showInkKeys = false;
            submission = Submission.FinishingText;
            if (completedLetters >= applicationInk.Length) BeginApplicationSignature();
        }

        private void FinishSignedApplication()
        {
            if (panel != Panel.Application || submission != Submission.Signing || !IsNewApplicant ||
                intakeRefundPending || !IntakeFeeReady || applicant != visitors[activeVisitor].actor || approvedApplications.ContainsKey(applicant)) return;
            intake.RememberMeasurement(PartyStats(visitors[activeVisitor]));
            filedForms[applicant] = intake;
            approvedApplications.Add(applicant, 100);
            if (!WeekTim(visitors[activeVisitor])) ReceiveGold(EnrollmentFee);
            // Older saves can have a completed cleaning report awaiting registration.
            else if (TimHasEarnedFee(visitors[activeVisitor])) CollectTimFee();
            intakeCoins.gameObject.SetActive(false);
            feeTendered = false;
            PlayDeskSound(DeskCue.Seal, .34f);
            ClearDeskPaper();
            BeginCardIssue(CardPurpose.Enrollment);
        }

        private void ReviewCardName(CardPurpose purpose)
        {
            var visitor = visitors[activeVisitor];
            if (NameOnApplication(visitor.actor) == null)
            {
                misspelledCard = null;
                BeginCardIssue(purpose, true);
                return;
            }
            // Only the name is editable on a filed sheet. Keep the archived entry intact until confirmed.
            var filed = filedForms[visitor.actor];
            intake = new GuildIntakeForm { elements = filed.elements, marks = filed.marks, dots = filed.dots,
                orbRead = filed.orbRead, hexRead = filed.hexRead, askedTopics = filed.askedTopics };
            for (int row = 0; row < GuildIntakeForm.Fields.Length; row++) intake.CopyTextLineFrom(filed, row);
            applicant = visitor.actor;
            correctingCard = purpose;
            marksDirty = true;
            showInkKeys = false;
            FocusIntakeField(0);
            applicationOpenedFrame = Time.frameCount;
            SetPanel(Panel.Application);
        }

        private void ReissueFromApplication()
        {
            if (!correctingCard.HasValue || string.IsNullOrWhiteSpace(applicationDraft)) return;
            CardPurpose purpose = correctingCard.Value;
            filedForms[applicant].CopyTextLineFrom(intake, 0);
            misspelledCard = null;
            BeginCardIssue(purpose, true);
        }

        private void RefuseIntake()
        {
            if (!IsNewApplicant || intakeRefundPending) return;
            Visitor visitor = visitors[activeVisitor];
            if (feeTendered || (WeekTim(visitor) ? weekCast.timFeeCollected : filedForms.ContainsKey(visitor.actor)))
            {
                intakeRefundPending = true;
                noticeUntil = 0;
                SetPanel(Panel.Visitor);
                return;
            }
            CompleteIntakeRefusal(null);
        }

        private void ResolveIntakeRefund(bool refund)
        {
            if (!IsNewApplicant || !intakeRefundPending) return;
            CompleteIntakeRefusal(refund);
        }

        private void CompleteIntakeRefusal(bool? refund)
        {
            Visitor visitor = visitors[activeVisitor];
            GuildActor actor = visitor.actor;
            if (WeekTim(visitor))
            {
                weekDialogueFlags.Remove("sponsor_tim_fee");
                weekDialogueFlags.Remove("tim_cleanup_agreed");
                weekDialogueFlags.Remove("D1_02#0#0");
            }
            bool charged = filedForms.Remove(actor);
            bool alreadyCollected = WeekTim(visitor) ? weekCast.timFeeCollected : charged;
            if (refund == true && alreadyCollected) ReceiveGold(-EnrollmentFee);
            else if (refund == false && feeTendered && !alreadyCollected) ReceiveGold(EnrollmentFee);
            if (WeekTim(visitor) && refund.HasValue) weekCast.timFeeCollected = !refund.Value;
            if (refund == true && feeTendered && !alreadyCollected) PlayCoins();
            approvedApplications.Remove(actor);
            string result = refund switch
            {
                true => "В приёме отказано. Взнос возвращён.",
                false => "В приёме отказано. Взнос оставлен в казне.",
                null => "В приёме отказано."
            };
            campaignNews.Add((visitor.name + " · " + result, null));
            DismissWithoutMission();
            ResetApplication();
            Notify(result);
        }

        private void DrawIntakeRefund(Visitor visitor, Rect box)
        {
            DrawNovelLine(box, visitor.actor, "Тогда верните, пожалуйста, мои восемь золотых.");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box, 2);
                if (Reply(box, 0, "Вернуть деньги.")) { ResolveIntakeRefund(true); return; }
                if (Reply(box, 1, "Не возвращать.")) { ResolveIntakeRefund(false); return; }
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }
    }

    [Serializable]
    internal sealed class GuildIntakeForm
    {
        internal static readonly string[] Fields = { "Имя", "Специализация", "Сильные стороны", "Недостатки" };
        internal static readonly string[] Elements = { "Огонь", "Вода", "Воздух", "Земля", "Нет дара" };
        // Clean entries are used by the identity card and register. Only corrected rows need an additional paper copy.
        public string[] lines = { "", "", "", "" };
        [Serializable]
        private sealed class CorrectedLine
        {
            public string written;
            public bool[] crossed;
        }
        [SerializeField] private CorrectedLine[] corrections;
        public int elements, askedTopics;
        public int[] marks = { -1, -1, -1, -1, -1, -1 };
        public Vector2[] dots = new Vector2[6];
        public bool orbRead, hexRead;
        public bool hasMeasurement;
        public AdventurerStats measuredAtRegistration;

        private CorrectedLine Correction(int row)
        {
            // Older forms have only the clean entries. Unity can also deserialize empty slots as empty objects.
            if (corrections == null || row >= corrections.Length) return null;
            var line = corrections[row];
            return !string.IsNullOrEmpty(line?.written) && line.crossed?.Length == line.written.Length ? line : null;
        }

        internal string WrittenLine(int row) => Correction(row)?.written ?? lines[row] ?? "";

        internal bool IsCrossedOut(int row, int index)
        {
            var line = Correction(row);
            return line != null && index >= 0 && index < line.crossed.Length && line.crossed[index];
        }

        internal void AppendLetter(int row, char letter)
        {
            var paper = Correction(row);
            if (paper != null)
            {
                paper.written += letter;
                Array.Resize(ref paper.crossed, paper.written.Length);
            }
            lines[row] += letter;
        }

        internal void CrossOutLastLetter(int row)
        {
            string clean = lines[row];
            if (string.IsNullOrEmpty(clean)) return;
            var paper = Correction(row);
            if (paper == null)
            {
                if (corrections?.Length != Fields.Length) Array.Resize(ref corrections, Fields.Length);
                corrections[row] = paper = new CorrectedLine { written = clean, crossed = new bool[clean.Length] };
            }
            int index = Array.LastIndexOf(paper.crossed, false);
            paper.crossed[index] = true;
            lines[row] = clean.Substring(0, clean.Length - 1);
        }

        internal void CopyTextLineFrom(GuildIntakeForm source, int row)
        {
            lines[row] = source.lines[row];
            var paper = source.Correction(row);
            if (paper == null)
            {
                if (corrections != null && row < corrections.Length) corrections[row] = null;
                return;
            }
            if (corrections?.Length != Fields.Length) Array.Resize(ref corrections, Fields.Length);
            corrections[row] = new CorrectedLine { written = paper.written, crossed = (bool[])paper.crossed.Clone() };
        }

        internal bool InterviewComplete => (askedTopics & 0b1110) == 0b1110;

        internal void RememberMeasurement(AdventurerStats measured)
        {
            measuredAtRegistration = measured;
            hasMeasurement = true;
        }

        internal AdventurerStats RegistryStats(AdventurerStats current)
        {
            AdventurerStats result = current;
            for (int axis = 0; marks != null && axis < Mathf.Min(marks.Length,AdventurerStats.Count); axis++)
            {
                if (marks[axis] < 0) continue;
                int change = hasMeasurement ? current.Value(axis) - measuredAtRegistration.Value(axis) : 0;
                result.Set(axis,Mathf.Clamp(marks[axis]+change,0,AdventurerStats.Maximum));
            }
            return result;
        }
    }
}
