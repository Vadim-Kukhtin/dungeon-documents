using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum Evidence { None, Genuine, FirstInvalid, SecondInvalid, UnsignedClaim }
        private enum Verdict { Pending, Accept, Reject }
        private const float UnpackDuration = .48f;

        [SerializeField] private Texture2D herbParcel;
        [SerializeField] private Texture2D trophyPouch;
        private int exposedFakes;
        private int proofErrors;
        private GuildEvidenceTable proofTable;
        private int selectedProofItem = -1;
        private float unpackAt;

        private static Evidence PickEvidence(GuildMission mission, GuildMission.Outcome outcome, int bluffChance, int roll)
        {
            if (mission.proof == null || mission.OralReport) return Evidence.None;
            if (outcome == GuildMission.Outcome.Success) return mission.proof.IsRequired ? Evidence.Genuine : Evidence.None;
            if (outcome != GuildMission.Outcome.Failure || roll >= bluffChance) return Evidence.None;
            if (mission.NeedsClientSignature && (!mission.proof.IsRequired || roll % 3 == 2)) return Evidence.UnsignedClaim;
            return roll % 2 == 0 ? Evidence.FirstInvalid : Evidence.SecondInvalid;
        }

        private Expedition CurrentProof()
        {
            if (!AtCounter || !outstanding.TryGetValue(visitors[activeVisitor].actor, out Expedition expedition))
                return null;
            return expedition.resolved && !expedition.ReceiptPending && expedition.ItemProofPending ? expedition : null;
        }

        private void OpenProof()
        {
            Expedition proof = CurrentProof();
            if (proof == null) return;
            ReleaseProofTable();
            GuildProof item = proof.mission.proof;
            var contents = new GuildProof.Variant[item.ItemCount];
            for (int i = 0; i < contents.Length; i++) contents[i] = EvidenceVariant(proof, i);
            proofTable = new GuildEvidenceTable(item, contents);
            selectedProofItem = -1;
            unpackAt = float.NegativeInfinity;
            look = new Vector2(0, 14);
            SetPanel(Panel.Proof);
        }

        private void LeaveProof(Panel back = Panel.Visitor)
        {
            ReleaseProofTable();
            look = Vector2.zero;
            SetPanel(back);
        }

        private void ReleaseProofTable()
        {
            EndProofRotation();
            proofTable?.Dispose();
            proofTable = null;
        }

        private float UnpackProgress(Expedition proof) => proof.unpacked
            ? Mathf.Clamp01((Time.time - unpackAt) / UnpackDuration) : 0;

        private void UnpackProof()
        {
            if (panel != Panel.Proof) return;
            Expedition proof = CurrentProof();
            if (proof == null || proof.unpacked) return;
            proof.unpacked = true;
            unpackAt = Time.time;
            PlayDeskSound(DeskCue.Cord, .38f);
        }

        private void SelectProofItem(int index)
        {
            if (panel != Panel.Proof || proofTable == null) return;
            Expedition proof = CurrentProof();
            if (proof == null || !proof.unpacked || UnpackProgress(proof) < .9f
                || index < 0 || index >= proof.mission.proof.ItemCount) return;
            if (selectedProofItem == index) return;
            selectedProofItem = index;
            proofTable.Focus(index);
        }

        private void MarkProofItem(bool good)
        {
            if (panel != Panel.Proof || selectedProofItem < 0) return;
            Expedition proof = CurrentProof();
            if (proof == null || !proof.unpacked) return;
            int bit = 1 << selectedProofItem;
            if ((proof.markedItems & bit) == 0 || ((proof.goodItems & bit) != 0) != good) PlayDeskSound(DeskCue.Seal, .28f);
            proof.markedItems |= bit;
            if (good) proof.goodItems |= bit;
            else proof.goodItems &= ~bit;
        }

        private static int AllProofItems(Expedition proof) => (1 << proof.mission.proof.ItemCount) - 1;

        private void JudgeProof()
        {
            if (panel != Panel.Proof) return;
            Expedition proof = CurrentProof();
            if (proof == null || !proof.unpacked || proof.markedItems != AllProofItems(proof)) return;
            proof.verdict = proof.goodItems == AllProofItems(proof) ? Verdict.Accept : Verdict.Reject;
            ReleaseProofTable();
            look = Vector2.zero;
            OpenMissionOutcome(proof, Panel.Visitor);
        }

        private void UpdateProofInput()
        {
            if (Input.GetKeyDown(KeyCode.Space) && proofTable != null) proofTable.Reference(!proofTable.ShowingReference);
            else if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) MarkProofItem(true);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) MarkProofItem(false);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) JudgeProof();
        }

        private static GuildProof.Variant EvidenceVariant(Expedition report, int index)
        {
            if (index != report.alteredItem) return GuildProof.Variant.Genuine;
            return report.evidence switch
            {
                Evidence.FirstInvalid => GuildProof.Variant.WrongCount,
                Evidence.SecondInvalid => GuildProof.Variant.WrongKind,
                _ => GuildProof.Variant.Genuine
            };
        }

        private static string ReportStatus(Expedition report)
        {
            if (report.ProofPending) return "Требуется проверка";
            if (report.HasReceiptRuling) return report.Credited ? "Отчёт зачтён" : "В зачёте отказано";
            if (report.forgotClientSignature) return "Нет подписи заказчика";
            if (report.HasReceiptSignature && !report.receiptMatches && report.outcome == GuildMission.Outcome.Success)
                return "Зачёт отклонён";
            if (report.evidence == Evidence.None) return report.Credited ? "Выполнено" : "Провалено";
            if (report.evidence == Evidence.Genuine) return report.Credited ? "Выполнено" : "Зачёт отклонён";
            return CaughtForgery(report) ? "Подлог раскрыт" : "Подлог пропущен";
        }

        private static Color ReportColor(Expedition report)
        {
            return report.Credited || !report.HasReceiptRuling && CaughtForgery(report) ? Moss : Burgundy;
        }

        private static string CaughtDialogue(string name) => name switch
        {
            "Тим" => "Я думал, здесь как в игре. Собрал три похожие штуки, отнёс и получил награду. Ладно. В журнале пиши как есть.",
            "Руна" => "Мой настоящий мешок сгорел. Вместе с доказательствами. Я побоялась вернуться с пустыми руками.",
            "Бруна" => "Лиэль с самого начала говорила, что ты заметишь. За отряд отвечаю я. Записывай провал.",
            "Бран" => "Положил замену, пока никто не видел. Зря. По работе мастера такое пятно долго помнят.",
            _ => "Ты нашла подмену. Заказ я не выполнил. Запиши мой отчёт как есть."
        };

        private string ReportDialogue(Expedition report)
        {
            if (report.mission.OralReport) return ReportText(report);
            if (report.ReceiptPending)
            {
                if (report.forgotClientSignature || report.evidence == Evidence.UnsignedClaim)
                    return "Вот лист задания. Работа сделана, а попросить подпись у заказчика совсем вылетело из головы.";
                return report.HasReceiptSignature ? "Вот наш лист задания. Заказчик расписался внизу."
                    : "Заказ выполнить не удалось. Вот лист задания, строка для подписи пустая.";
            }
            if (report.ItemProofPending) return report.mission.proof.claim;
            if (report.HasReceiptRuling)
                return report.Credited ? (report.HasReceiptSignature ? "Хорошо. Запиши, что поручение принято." : "Спасибо за доверие. В следующий раз принесу лист с подписью.")
                    : "Понятно. Тогда запиши, что отчёт не принят.";
            if (report.forgotClientSignature) return "Понимаю. Без подписи работу не зачтут. В другой раз первым делом покажу заказчику лист.";
            if (report.ForgedReceipt && !report.receiptMatches)
                return "Да, это моя роспись. Заказчик её не ставил. Работу закончить не удалось.";
            if (report.evidence == Evidence.FirstInvalid || report.evidence == Evidence.SecondInvalid)
                return CaughtForgery(report)
                    ? CaughtDialogue(report.visitor.actor.Profile.name)
                    : "Заказчик обнаружил подмену при повторной сверке. Поручение вернётся на доску, а ошибка попадёт в итоги смены.";
            if (report.outcome == GuildMission.Outcome.Success && !report.Credited)
                return "Заказчик подтвердил мои доказательства. Гильдия отклонила верный отчёт, и заказ снова будет открыт.";
            if (IsVeyra(report.visitor) && report.casualty == null)
                return ReportText(report) + (report.outcome == GuildMission.Outcome.Success
                    ? " Все живы. Даже заказчик. Можешь записать как чудо."
                    : " Я сделала всё, что могла. В следующий раз нужно быть осторожнее.");
            if (IsNyxa(report.visitor) && report.casualty == null)
                return ReportText(report) + (report.outcome == GuildMission.Outcome.Success
                    ? " Никто меня не видел. Кроме одной наглой вороны."
                    : " Я вернулась. Это уже неплохой результат.");
            return ReportText(report);
        }
    }
}
