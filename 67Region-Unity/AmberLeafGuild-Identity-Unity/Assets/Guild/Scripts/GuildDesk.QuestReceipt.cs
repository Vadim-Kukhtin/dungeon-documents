using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        // Percent rolls use hundredths so each step of Attention removes exactly 0.45 percentage points.
        private static float RollSignaturePercent() => Random.Range(0, 10000) / 100f;

        private static float ForgottenSignaturePercent(int attention) =>
            (500 - 45 * Mathf.Clamp(attention, 0, AdventurerStats.Maximum)) / 100f;

        private void SetReceiptRequirement(Expedition report, int issueDay, float signatureRoll = 100f)
        {
            report.requiresReceipt = report.mission.NeedsClientSignature && report.outcome != GuildMission.Outcome.Death;
            report.forgotClientSignature = report.requiresReceipt && report.outcome == GuildMission.Outcome.Success
                && signatureRoll < ForgottenSignaturePercent(report.visitor.actor.Profile.stats.attention);
            report.receiptSourceDay = RequestLedgerDay(report.mission.proof.stamp) ?? issueDay;
        }

        private Expedition CurrentReceipt()
        {
            if (!AtCounter || !outstanding.TryGetValue(visitors[activeVisitor].actor, out Expedition report)) return null;
            return report.resolved && report.ReceiptPending ? report : null;
        }

        private void OpenQuestReceipt()
        {
            Expedition report = CurrentReceipt();
            if (report == null) return;
            receiptShowsJournal = false;
            receiptLedgerDay = LedgerSpreadStart(Mathf.Clamp(report.receiptSourceDay, 0, dayNumber));
            receiptLedgerPageOffsets = Vector2.zero;
            SetPanel(Panel.QuestReceipt);
        }

        private void JudgeQuestReceipt(bool accept)
        {
            if (panel != Panel.QuestReceipt) return;
            Expedition report = CurrentReceipt();
            if (report == null) return;
            report.receiptChecked = true;
            report.receiptRuling = accept ? Verdict.Accept : Verdict.Reject;
            report.receiptMatches = accept && report.HasReceiptSignature;
            if (report.ItemProofPending)
                OpenProof();
            else OpenMissionOutcome(report, Panel.Visitor);
        }

        private Expedition presentedReceipt;
        private const float ComparisonBookWidth = 926, ReceiptGap = 24;

        private void ShowReturnedSheet(bool restoring)
        {
            Expedition report = panel is Panel.Visitor or Panel.QuestReceipt ? CurrentReceipt() : null;
            if (report == presentedReceipt) return;
            if (report == null)
            {
                missionOffice.held.gameObject.SetActive(false);
            }
            else
            {
                Sprite signature = report.HasReceiptSignature ? autographs.Print(report.mission.client, report.ForgedReceipt) : null;
                missionOffice.ShowInHand(report.mission, new Pose(OrderAtGuest, Quaternion.identity), signature);
                if (panel == Panel.Visitor && !restoring) PlayPaperPlace();
            }
            presentedReceipt = report;
        }

        private Rect ReceiptPaperBounds(float width, float height)
        {
            float paperHeight = receiptShowsJournal ? 522 : 614;
            float paperWidth = paperHeight * (.43f / .55f);
            float groupWidth = paperWidth + (receiptShowsJournal ? ReceiptGap + ComparisonBookWidth : 0);
            return new Rect((width - groupWidth) * .5f, (height - paperHeight) * .5f - 14, paperWidth, paperHeight);
        }

        private void PoseReturnedSheet()
        {
            Transform paper = missionOffice.held;
            Quaternion facing = view.transform.rotation * Quaternion.Euler(-90, 0, 0);
            if (panel == Panel.Visitor)
            {
                GuildActor guest = presentedReceipt.visitor.actor;
                Vector3 hand = guest.transform.position + Vector3.up * (guest.Height * .59f)
                    - view.transform.right * (guest.Height * .13f) - view.transform.forward * .14f;
                paper.SetPositionAndRotation(hand, facing * Quaternion.Euler(0, -9, 0));
                paper.localScale = Vector3.one * (guest.Slime ? .41f : .70f);
                return;
            }

            float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 810f);
            float width = Screen.width / scale, height = Screen.height / scale;
            Rect bounds = ReceiptPaperBounds(width, height);
            const float depth = .57f;
            Vector3 position = view.ViewportToWorldPoint(new Vector3(bounds.center.x / width, 1 - bounds.center.y / height, depth));
            float visibleHeight = 2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            paper.SetPositionAndRotation(position, facing);
            paper.localScale = Vector3.one * (visibleHeight * bounds.height / height / .55f);
        }

        private void DrawQuestReceipt(float width, float height)
        {
            Expedition report = CurrentReceipt();
            if (report == null) return;
            Rect sheet = ReceiptPaperBounds(width, height);
            var header = new Rect(sheet.x, sheet.y - 40, sheet.width, 34);
            DrawBoundPanel(header, bindingArt, 8);
            Label(new Rect(header.x + 10, header.y, header.width - 54, header.height),
                (NarrativeWeek ? "Лист Q" + NarrativeQuestNumber(report.mission).ToString("000") : "Лист № " + (report.mission.proof.stamp + 1)) + "   ·   " + LedgerDate(report.receiptSourceDay), center, 17, Ivory);
            if (LedgerButton(new Rect(header.xMax - 38, header.y + 2, 34, 30), "×"))
            {
                SetPanel(Panel.Visitor);
                return;
            }

            var decision = new Rect(sheet.x, sheet.yMax + 9, sheet.width, 38);
            float half = (decision.width - 10) * .5f;
            string accept = report.HasReceiptSignature ? "Подпись верна · зачесть" : "Поверить и зачесть";
            if (LedgerButton(new Rect(decision.x, decision.y, half, decision.height), accept, true, SignedGreen))
                JudgeQuestReceipt(true);
            if (LedgerButton(new Rect(decision.xMax - half, decision.y, half, decision.height), "Отказать в зачёте", true, Burgundy))
                JudgeQuestReceipt(false);
            if (panel != Panel.QuestReceipt) return;

            if (receiptShowsJournal)
            {
                var journal = new Rect(sheet.xMax + ReceiptGap, (height - 690) * .5f, ComparisonBookWidth, 610);
                DrawLedgerSpread(journal, receiptLedgerDay, ref receiptLedgerPageOffsets, false);
                Rect bar = LedgerToolbarBounds(journal);
                Frame(bar, false);
                DrawLedgerTurnButtons(bar, ref receiptLedgerDay, ref receiptLedgerPageOffsets);
                if (LedgerButton(new Rect(bar.center.x - 120, bar.y + 7, 240, 34), "Закрыть журнал  ·  J"))
                    receiptShowsJournal = false;
            }
            else if (LedgerButton(new Rect(sheet.center.x - 120, decision.yMax + 6, 240, 34), "Открыть журнал  ·  J"))
                receiptShowsJournal = true;
        }
    }
}
