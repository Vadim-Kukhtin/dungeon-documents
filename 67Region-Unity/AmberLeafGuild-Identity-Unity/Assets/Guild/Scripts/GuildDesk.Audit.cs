using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private bool showingAudit;

        private static bool CaughtForgery(Expedition e) =>
            (e.evidence == Evidence.FirstInvalid || e.evidence == Evidence.SecondInvalid) &&
            (e.ForgedReceipt && e.receiptChecked && !e.receiptMatches ||
                e.ItemProof && e.verdict == Verdict.Reject && (e.goodItems & (1 << e.alteredItem)) == 0);

        private static int MarkErrors(Expedition e)
        {
            bool genuineSignature = e.HasReceiptSignature && !e.ForgedReceipt;
            int errors = e.HasReceiptRuling ? (e.Credited == (e.outcome == GuildMission.Outcome.Success) ? 0 : 1)
                : e.requiresReceipt && e.receiptChecked && e.receiptMatches != genuineSignature ? 1 : 0;
            if (!e.ItemProof || e.verdict == Verdict.Pending) return errors;
            for (int i = 0; i < e.mission.proof.ItemCount; i++)
                if (((e.goodItems & (1 << i)) != 0) != (EvidenceVariant(e, i) == GuildProof.Variant.Genuine)) errors++;
            return errors;
        }

        private static string VisibleFinding(GuildProof proof, GuildProof.Variant variant)
        {
            GuildProof.Kind kind = proof.kind;
            if (kind == GuildProof.Kind.Document)
                return variant == GuildProof.Variant.Genuine ? "Оттиск совпал с образцом." : "Оттиск другой формы.";
            if (kind == GuildProof.Kind.Herbs)
                return variant == GuildProof.Variant.Genuine ? "Целый стебель с серебристыми жилками." :
                    variant == GuildProof.Variant.WrongCount ? "Верхушка стебля обломана." : "Округлые листья и ржавые пятна.";
            if (kind == GuildProof.Kind.StoneSamples)
                return variant == GuildProof.Variant.Genuine ? "Целый камень с двумя золотистыми прожилками." :
                    variant == GuildProof.Variant.WrongCount ? "Край камня сколот." : "Пористый камень без прожилок.";
            if (kind == GuildProof.Kind.FirBranches)
                return variant == GuildProof.Variant.Genuine ? "Короткая еловая хвоя, верхушечная почка цела." :
                    variant == GuildProof.Variant.WrongCount ? "Верхушка обломана, виден светлый срез." : "Длинные парные хвоинки. Это сосна.";
            if (kind == GuildProof.Kind.Trophy && proof.stamp is 508 or 522 or 533)
            {
                if (variant == GuildProof.Variant.WrongCount)
                    return proof.stamp == 508 ? "Остриё клыка обломано." :
                        proof.stamp == 522 ? "Кончик когтя обломан." : "Верхний край нароста сколот.";
                if (variant == GuildProof.Variant.WrongKind)
                    return proof.stamp == 508 ? "Тёмный рог с другим изгибом." :
                        proof.stamp == 522 ? "Светлая кость. У химеры когти тёмные." : "Рыжеватый камень с другим изгибом.";
                return proof.stamp == 508 ? "Целый изогнутый клык кабана цвета слоновой кости." :
                    proof.stamp == 522 ? "Целый тёмный коготь химеры, остриё загнуто." : "Целый серый осколок нароста тролля.";
            }
            return variant == GuildProof.Variant.Genuine ? "Левое ухо с двумя синими метками." :
                variant == GuildProof.Variant.WrongCount ? "Правое ухо. Кончик загнут в другую сторону." : "Округлый кончик, меток шайки нет.";
        }

        private void DrawAudit(float width, float height, Expedition e)
        {
            var box = new Rect((width - 790) / 2, (height - 460) / 2, 790, 460);
            Frame(box, true);
            float x = box.x + 30;
            Label(new Rect(x, box.y + 18, 690, 25), "ПОСЛЕ СДАЧИ  ·  " + e.visitor.name, caption, 14, Burgundy);
            Label(new Rect(x, box.y + 49, 706, 52), "Сверка заказчика", heading, 40, Ink);
            Label(new Rect(x, box.y + 107, 720, 28), e.mission.title, caption, 18, SoftInk);
            if (e.requiresReceipt && e.receiptChecked)
            {
                string signature = !e.HasReceiptSignature ? "Пустая строка" : e.ForgedReceipt ? "Чужая подпись" : "Подпись заказчика";
                bool correct = e.receiptMatches == (e.HasReceiptSignature && !e.ForgedReceipt);
                Label(new Rect(x, box.y + 134, 720, 21), signature + (correct ? " · сверка верна" : " · ошибка при сверке"),
                    caption, 15, correct ? Moss : Burgundy);
            }
            for (int i = 0; i < e.mission.proof.ItemCount; i++)
            {
                float y = box.y + 158 + i * 60;
                GuildProof.Variant variant = EvidenceVariant(e, i);
                bool good = (e.goodItems & (1 << i)) != 0;
                bool right = good == (variant == GuildProof.Variant.Genuine);
                Fill(new Rect(x, y, 730, 1), DocumentRule);
                Diamond(x + 7, y + 23, 8, right ? Moss : Burgundy);
                Label(new Rect(x + 25, y + 5, 210, 30), "Предмет " + (i + 1) + "  ·  " + (good ? "Годное" : "Негодное"), caption, 16, Ink);
                Label(new Rect(x + 242, y + 8, 481, 42), VisibleFinding(e.mission.proof, variant), body, 16, right ? Ink : Burgundy);
            }
            Label(new Rect(x, box.y + 354, 713, 32), MarkErrors(e) == 0 ? "Все отметки подтверждены." :
                "Ошибок в отметках   ·   " + MarkErrors(e), caption, 18, MarkErrors(e) == 0 ? Moss : Burgundy);
            if (Button(new Rect(x, box.y + 401, 245, 35), "К результату")) showingAudit = false;
        }
    }
}
