using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private int proofDragControl;

        private void DrawProof(float width, float height)
        {
            Expedition expedition = CurrentProof();
            if (expedition == null || proofTable == null) return;
            GuildProof proof = expedition.mission.proof;
            Fill(new Rect(0, 0, width, height), new Color(.08f, .044f, .027f, .53f));
            var box = new Rect((width - 1120) * .5f, (height - 630) * .5f + 5, 1120, 630);
            Frame(box, true);
            Label(new Rect(box.x + 25, box.y + 14, 700, 47), "Осмотр доказательств", heading, 42, Ink);
            Label(new Rect(box.x + 27, box.y + 62, 765, 23),
                expedition.mission.title + "   /   " + proof.name, caption, 17, SoftInk);
            Label(new Rect(box.x + 793, box.y + 30, 301, 34), expedition.visitor.name, heading, 24, Ink);

            var table = new Rect(box.x + 25, box.y + 95, 748, 447);
            GUI.DrawTexture(table, proofTable.Overview, ScaleMode.StretchToFill, false);
            Stroke(table, SoftInk);
            ProofTableLabel(new Rect(table.x + 30, table.y + 33, 106, 25), "ОБРАЗЕЦ");
            ProofTableLabel(new Rect(table.x + 30, table.y + 189, 106, 25), "ПЛАТОК");
            float progress = UnpackProgress(expedition);
            if (progress < 1) DrawProofPackage(table, proof.kind, progress, expedition.unpacked);
            if (progress >= .9f)
                for (int i = 0; i < proof.ItemCount; i++) DrawEvidenceSlot(table, expedition, i);

            DrawEvidenceDetail(new Rect(box.x + 790, table.y, 304, table.height), expedition);
            DrawProofFooter(box, expedition);
        }

        private void DrawProofPackage(Rect table, GuildProof.Kind kind, float progress, bool unpacked)
        {
            Vector2 position = OnProofTable(table, proofTable.PackagePosition);
            var wrapper = new Rect(position.x - 87 - progress * 148, position.y - 98, 174, 174);
            Color before = GUI.color;
            GUI.color = new Color(before.r, before.g, before.b, before.a * (1 - progress));
            DrawProofArt(wrapper, kind);
            GUI.color = before;
            if (unpacked) return;

            var tag = new Rect(position.x - 91, position.y + 72, 182, 29);
            ProofTableLabel(tag, "ЛКМ  ·  Распаковать");
            var hit = Rect.MinMaxRect(wrapper.xMin, wrapper.yMin, wrapper.xMax, tag.yMax);
            if (hit.Contains(Event.current.mousePosition)) Stroke(tag, Gold);
            if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) UnpackProof();
        }

        private void DrawEvidenceSlot(Rect table, Expedition expedition, int slot)
        {
            Vector2 position = OnProofTable(table, proofTable.ItemPosition(slot));
            var hit = new Rect(position.x - 72, position.y - 77, 144, 151);
            bool selected = slot == selectedProofItem;
            if (selected || hit.Contains(Event.current.mousePosition))
                Stroke(hit, selected ? SoftInk : DocumentRule);
            if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) SelectProofItem(slot);

            int bit = 1 << slot;
            bool marked = (expedition.markedItems & bit) != 0;
            bool good = (expedition.goodItems & bit) != 0;
            var label = new Rect(position.x - 52, position.y + 83, 104, 24);
            if (marked)
            {
                Fill(label, good ? SignedGreen : Burgundy);
                Stroke(label, good ? Moss : Gold);
            }
            Label(label, marked ? (good ? "Годное" : "Негодное") : (slot + 1).ToString(),
                center, 14, marked ? Ivory : SoftInk);
        }

        private void DrawEvidenceDetail(Rect box, Expedition expedition)
        {
            Fill(box, new Color32(255, 242, 215, 136));
            Stroke(box, DocumentRule);
            if (selectedProofItem < 0)
            {
                Label(new Rect(box.x + 16, box.y + 12, 272, 40), "Осмотр предмета", heading, 28, Ink);
                Fill(new Rect(box.x + 16, box.y + 60, 272, 1), DocumentRule);
                string hint = expedition.unpacked ? "Нажми на предмет на платке, чтобы рассмотреть его крупнее."
                    : "Нажми ЛКМ на упаковке. Затем осмотри каждый предмет и сверь его с образцом.";
                Label(new Rect(box.x + 16, box.y + 77, 264, 130), hint, body, 18, SoftInk);
                return;
            }

            Label(new Rect(box.x + 16, box.y + 12, 270, 42), proofTable.ShowingReference ? "Образец" : "Предмет " + (selectedProofItem + 1), heading, 28, Ink);
            var detail = new Rect(box.x + 16, box.y + 60, 272, 218);
            GUI.DrawTexture(detail, proofTable.Detail, ScaleMode.StretchToFill, false);
            Stroke(detail, SoftInk);
            ReadProofRotation(detail);
            Label(new Rect(box.x + 16, box.y + 278, 272, 23), "Поворот мышью · Масштаб колёсиком", center, 14, SoftInk);
            if (Button(new Rect(box.x + 16, box.y + 306, 272, 29), proofTable.ShowingReference ? "К предмету  ·  Пробел" : "Показать образец  ·  Пробел"))
                proofTable.Reference(!proofTable.ShowingReference);

            int bit = 1 << selectedProofItem;
            bool marked = (expedition.markedItems & bit) != 0;
            bool markedGood = marked && (expedition.goodItems & bit) != 0;
            var good = new Rect(box.x + 16, box.y + 352, 129, 42);
            var bad = new Rect(box.x + 156, box.y + 352, 132, 42);
            if (ActionButton(good, "Годное  ·  1", true, SignedGreen)) MarkProofItem(true);
            if (ActionButton(bad, "Негодное  ·  2", true, Burgundy)) MarkProofItem(false);
            if (marked) Stroke(markedGood ? good : bad, Gold);
        }

        private void ReadProofRotation(Rect detail)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive);
            Event current = Event.current;
            switch (current.GetTypeForControl(control))
            {
                case EventType.ScrollWheel when detail.Contains(current.mousePosition):
                    proofTable.Zoom(current.delta.y);
                    current.Use();
                    break;
                case EventType.MouseDown when current.button == 0 && detail.Contains(current.mousePosition):
                    proofDragControl = control;
                    GUIUtility.hotControl = control;
                    current.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == control:
                    proofTable.Rotate(-current.delta.x * 1.15f);
                    current.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == control:
                    EndProofRotation();
                    current.Use();
                    break;
            }
        }

        private void EndProofRotation()
        {
            if (proofDragControl == 0) return;
            if (GUIUtility.hotControl == proofDragControl) GUIUtility.hotControl = 0;
            proofDragControl = 0;
        }

        private void DrawProofFooter(Rect box, Expedition expedition)
        {
            Fill(new Rect(box.x + 25, box.y + 558, box.width - 51, 1), DocumentRule);
            if (Button(new Rect(box.x + 25, box.y + 574, 182, 37), "К разговору")) LeaveProof();
            int marked = 0;
            for (int i = 0; i < expedition.mission.proof.ItemCount; i++)
                if ((expedition.markedItems & (1 << i)) != 0) marked++;
            Label(new Rect(box.x + 231, box.y + 575, 280, 36),
                "Осмотрено " + marked + " из " + expedition.mission.proof.ItemCount, caption, 16, SoftInk);
            bool ready = expedition.markedItems == AllProofItems(expedition);
            bool accept = expedition.goodItems == AllProofItems(expedition);
            string action = !ready ? "Отметь все предметы"
                : accept ? "Зачесть поручение  ·  Enter" : "Отклонить доказательства  ·  Enter";
            if (ActionButton(new Rect(box.x + 744, box.y + 571, 350, 42), action, ready, accept ? SignedGreen : Burgundy))
                JudgeProof();
        }

        private static Vector2 OnProofTable(Rect table, Vector2 normalized) =>
            new Vector2(table.x + normalized.x * table.width, table.y + normalized.y * table.height);

        private void ProofTableLabel(Rect area, string name)
        {
            Fill(area, new Color32(59, 39, 32, 238));
            Stroke(area, new Color32(151, 101, 56, 255));
            Label(area, name, center, 13, Ivory);
        }

        private void DrawProofArt(Rect area, GuildProof.Kind kind)
        {
            Texture2D art = kind switch
            {
                GuildProof.Kind.Herbs or GuildProof.Kind.FirBranches => herbParcel,
                GuildProof.Kind.Trophy or GuildProof.Kind.StoneSamples => trophyPouch,
                _ => null
            };
            if (art != null)
            {
                GUI.DrawTexture(area, art, ScaleMode.ScaleToFit, true);
                return;
            }
            var envelope = new Rect(area.x + 17, area.y + 47, area.width - 34, 91);
            Frame(envelope, true);
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(31, new Vector2(envelope.x + 5, envelope.y + 4));
            Fill(new Rect(envelope.x + 6, envelope.y + 4, 73, 1), DocumentRule);
            GUI.matrix = matrix;
            GUIUtility.RotateAroundPivot(-31, new Vector2(envelope.xMax - 5, envelope.y + 4));
            Fill(new Rect(envelope.xMax - 78, envelope.y + 4, 73, 1), DocumentRule);
            GUI.matrix = matrix;
            Diamond(envelope.center.x, envelope.center.y + 3, 29, Burgundy);
            Diamond(envelope.center.x, envelope.center.y + 3, 13, Gold);
        }
    }
}
