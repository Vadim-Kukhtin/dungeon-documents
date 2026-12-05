using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum PointerEdge { None, FaceLeft, FaceRight, FaceUp, FaceDown }

        private struct TutorialPointer
        {
            internal Vector2 tip, direction;
            internal PointerEdge edge;
            internal string label;
            internal bool labelBelowTip;
        }

        private static readonly Color PointerInk = new Color32(67, 39, 29, 240);
        private static readonly Color PointerGold = new Color32(244, 199, 120, 255);
        private readonly TutorialPointer[] tutorialPointers = new TutorialPointer[3];
        private bool ApplicationGuideFollowUp => applicationGuideSeen && PaperInUse && intake != null &&
            TakingApplication && !intakeRefundPending;

        private void DrawTutorialPointers(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            int count = CollectTutorialPointers(width, height);
            for (int i = 0; i < count; i++) DrawTutorialPointer(tutorialPointers[i], i, width);
        }

        private int CollectTutorialPointers(float width, float height)
        {
            if (ControlMenuOpen || ApplicationGuideActive) return 0;
            var safe = Rect.MinMaxRect(96, 124, width - 96, height - 135);
            if (panel == Panel.CardInspection && !learnedCardRegister)
            {
                var pointer = ProjectTutorialPointer(registryPoint.position, "Сверить по книге учёта", width, height, safe);
                Vector3 book = view.WorldToViewportPoint(registryPoint.position);
                // When the card hides the book, guide the player's gaze from the reticle.
                if (pointer.edge == PointerEdge.None && book.z > 0 && CardUnderPointer(book))
                {
                    var centre = new Vector2(width * .5f, height * .5f);
                    pointer.direction = (new Vector2(book.x * width, (1 - book.y) * height) - centre).normalized;
                    pointer.tip = centre + pointer.direction * 57;
                }
                tutorialPointers[0] = pointer;
                return 1;
            }
            if (FreeCardView && panel == Panel.Enrollment)
            {
                if (cardPlace == CardPlace.Table)
                    tutorialPointers[0] = ProjectTutorialPointer(identity.transform.position, "Взять удостоверение", width, height, safe);
                else if (cardPlace == CardPlace.Hand)
                    tutorialPointers[0] = ProjectTutorialPointer(VisitorTutorialPoint(), "Выдать удостоверение", width, height, safe);
                else return 0;
                return 1;
            }
            if (panel == Panel.MissionReview && ReviewingOpeningRequests && openingRequestIndex == 0 && !filingRequest.HasValue)
            {
                if (heldRequest == null)
                {
                    tutorialPointers[0] = ProjectTutorialPointer(missionOffice.stackTarget.bounds.center, "Взять задание", width, height, safe);
                    return 1;
                }

                tutorialPointers[0] = ProjectTutorialPointer(missionOffice.boardTarget.bounds.center, "Доска", width, height, safe);
                tutorialPointers[1] = ProjectTutorialPointer(missionOffice.basketTarget.bounds.center, "Корзина", width, height, safe);
                tutorialPointers[2] = ProjectTutorialPointer(missionOffice.shelfTarget.bounds.center, "Полка", width, height, safe);
                tutorialPointers[2].labelBelowTip = tutorialPointers[2].direction.y > .7f;
                SpaceEdgePointers(safe, tutorialPointers.Length);
                return tutorialPointers.Length;
            }

            if (StandingAtDesk && ApplicationGuideFollowUp)
            {
                int count = 0;
                if (!intake.InterviewComplete)
                    tutorialPointers[count++] = ProjectTutorialPointer(VisitorTutorialPoint(), "Расспросить", width, height, safe);
                if (!intake.orbRead)
                    tutorialPointers[count++] = ProjectTutorialPointer(affinitySphere.position + Vector3.up * .13f,
                        "Узнать магию", width, height, safe);
                if (!intake.hexRead)
                    tutorialPointers[count++] = ProjectTutorialPointer(surveyHex.position + Vector3.up * .044f,
                        "Проверить способности", width, height, safe);
                SpaceEdgePointers(safe, count);
                return count;
            }

            if (!StandingAtDesk || TrainingInProgress || applicationGuideSeen || !IsNewApplicant || touchedStock ||
                intakeRefundPending || approvedApplications.ContainsKey(visitors[activeVisitor].actor)) return 0;
            if (PaperInUse)
                tutorialPointers[0] = ProjectTutorialPointer(applicationPage.sheet.position, "Открыть бланк", width, height, safe);
            else if (CanTakeBlank && upperStock)
                tutorialPointers[0] = ProjectTutorialPointer(upperStock.topSheet.bounds.center, "Взять бланк", width, height, safe);
            else
                return 0;
            return 1;
        }

        private Vector3 VisitorTutorialPoint()
        {
            GuildActor guest = visitors[activeVisitor].actor;
            return guest.transform.position + Vector3.up * guest.Height * .62f;
        }

        private TutorialPointer ProjectTutorialPointer(Vector3 target, string label, float width, float height, Rect safe, bool pointUp = false)
        {
            Vector3 viewport = view.WorldToViewportPoint(target);
            var point = new Vector2(viewport.x * width, (1 - viewport.y) * height);
            if (viewport.z > view.nearClipPlane && safe.Contains(point))
            {
                Vector2 direction = !pointUp && point.y < safe.yMin + 82 ? Vector2.up : Vector2.down;
                return new TutorialPointer { tip = point - direction * 10, direction = direction, label = label };
            }

            Vector2 delta = point - safe.center;
            if (viewport.z <= view.nearClipPlane)
            {
                // Behind the camera the perspective projection flips. Use angles to keep the arrow on the correct side.
                Vector3 local = view.transform.InverseTransformPoint(target);
                float yaw = Mathf.Atan2(local.x, local.z);
                float pitch = Mathf.Atan2(-local.y, new Vector2(local.x, local.z).magnitude);
                delta = new Vector2(yaw * safe.width, pitch * safe.height);
            }
            if (delta.sqrMagnitude < 1) delta = Vector2.down;
            float scaleX = Mathf.Abs(delta.x) / safe.width;
            float scaleY = Mathf.Abs(delta.y) / safe.height;
            Vector2 tip = safe.center + delta * (.5f / Mathf.Max(scaleX, scaleY));
            PointerEdge edge = scaleX >= scaleY
                ? delta.x < 0 ? PointerEdge.FaceLeft : PointerEdge.FaceRight
                : delta.y < 0 ? PointerEdge.FaceUp : PointerEdge.FaceDown;
            return new TutorialPointer { tip = tip, direction = delta.normalized, edge = edge, label = label };
        }

        private void SpaceEdgePointers(Rect safe, int count)
        {
            for (int i = 1; i < count; i++)
            {
                ref TutorialPointer pointer = ref tutorialPointers[i];
                if (pointer.edge == PointerEdge.None) continue;
                bool vertical = pointer.edge is PointerEdge.FaceLeft or PointerEdge.FaceRight;
                float spacing = vertical ? 80 : 183;
                float original = vertical ? pointer.tip.y : pointer.tip.x;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    float offset = (attempt + 1) / 2 * spacing * (attempt % 2 == 1 ? 1 : -1);
                    float next = Mathf.Clamp(original + offset, vertical ? safe.yMin : safe.xMin, vertical ? safe.yMax : safe.xMax);
                    bool fits = true;
                    for (int j = 0; j < i; j++)
                    {
                        TutorialPointer other = tutorialPointers[j];
                        if (other.edge == pointer.edge && Mathf.Abs(next - (vertical ? other.tip.y : other.tip.x)) < spacing - 1)
                            fits = false;
                    }
                    if (!fits) continue;
                    if (vertical) pointer.tip.y = next;
                    else pointer.tip.x = next;
                    break;
                }
            }
        }

        private void DrawTutorialPointer(TutorialPointer pointer, int index, float width)
        {
            Vector2 direction = pointer.direction;
            float bob = (Mathf.Sin(Time.unscaledTime * 4.6f + index * .65f) + 1) * 3.5f;
            Vector2 tip = pointer.tip - direction * bob;
            Vector2 tail = tip - direction * 43;
            Vector2 side = new(-direction.y, direction.x);
            Vector2 wing = tip - direction * 16;
            DrawHintLine(tail, tip, 10, PointerInk);
            DrawHintLine(wing + side * 11, tip, 10, PointerInk);
            DrawHintLine(wing - side * 11, tip, 10, PointerInk);
            DrawHintLine(tail, tip, 5.5f, PointerGold);
            DrawHintLine(wing + side * 11, tip, 5.5f, PointerGold);
            DrawHintLine(wing - side * 11, tip, 5.5f, PointerGold);

            float labelWidth = Mathf.Max(pointer.label.Length > 8 ? 140 : 91, pointer.label.Length * 8 + 32);
            float labelY = direction.y < -.28f ? tail.y + 13 : tail.y - 37;
            if (pointer.labelBelowTip) labelY = pointer.tip.y + 6;
            var tag = new Rect(Mathf.Clamp(tail.x - labelWidth * .5f, 12, width - labelWidth - 12), labelY, labelWidth, 28);
            Fill(tag, PointerInk);
            Stroke(tag, new Color32(202, 144, 80, 255));
            Label(tag, pointer.label, center, 16, PointerGold);
        }

        private void DrawApplicationZoomHint(float width, float height)
        {
            var box = new Rect(width - 146, height - 68, 122, 44);
            Fill(box, PointerInk);
            Stroke(box, PointerGold);
            DrawHintMouse(new Vector2(box.x + 20, box.center.y), showWheel: true);
            var top = new Vector2(box.x + 43, box.center.y - 9);
            var bottom = new Vector2(top.x, box.center.y + 9);
            DrawHintLine(top, bottom, 2.5f, PointerGold);
            for (int side = -1; side <= 1; side += 2)
            {
                DrawHintLine(top, top + new Vector2(side * 5, 5), 2.5f, PointerGold);
                DrawHintLine(bottom, bottom + new Vector2(side * 5, -5), 2.5f, PointerGold);
            }
            Label(new Rect(box.x + 53, box.y, box.width - 62, box.height), "Зум", center, 17, PointerGold);
        }

        private void DrawApplicationSignaturePointer(float width, float height)
        {
            var safe = Rect.MinMaxRect(96, 124, width - 96, height - 100);
            Vector3 target = applicationPage.InkPoint(ApplicationAutograph.Origin + ApplicationAutograph.Size * .5f);
            DrawTutorialPointer(ProjectTutorialPointer(target, "ЛКМ · Подписать", width, height, safe, pointUp: true), 0, width);
        }
    }
}
