using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private GuildPaperThrow paperThrow;
        private bool throwingApplication, chargeHeld;
        private float chargeStarted, throwPower;
        private Panel applicationThrowReturn;
        private GuildCardGrip throwGrip;
        private readonly Vector3[] throwHintPath = new Vector3[2];

        private bool CanCrumpleApplication => PaperInUse && intake != null && !correctingCard.HasValue &&
            (panel != Panel.Application || submission == Submission.Editing);

        private void BeginPaperThrow(bool fromApplication)
        {
            if (fromApplication && !CanCrumpleApplication) return;
            paperThrow ??= new GuildPaperThrow(missionOffice.basket);
            throwingApplication = fromApplication;
            chargeHeld = false;
            throwPower = 0;
            if (fromApplication)
            {
                applicationThrowReturn = panel;
                paperThrow.Begin(applicationPage.sheet, new Vector2(GuildApplicationParchment.Width, GuildApplicationParchment.Depth));
                ClearDeskPaper();
            }
            else
            {
                paperThrow.Begin(missionOffice.held, new Vector2(.43f, .55f));
                missionOffice.held.gameObject.SetActive(false);
            }
            PlayPaperCrumple();
            SetPanel(Panel.PaperThrow, keepVoice: !fromApplication && sortingRemark?.sheet == heldRequest && heldRequest != null);
            AimFromStanding(paperThrow.Rim);
        }

        private void CancelPaperThrow()
        {
            if (paperThrow.Flying) return;
            chargeHeld = false;
            paperThrow.Hide();
            if (heldLoosePaper != null)
            {
                heldLoosePaper.prop.gameObject.SetActive(true);
                heldLoosePaper = null;
                SetPanel(Panel.None);
                return;
            }
            if (throwingApplication)
            {
                applicationPage.sheet.gameObject.SetActive(true);
                SetPanel(applicationThrowReturn);
                if (applicationThrowReturn == Panel.Application) applicationOpenedFrame = Time.frameCount;
            }
            else
            {
                missionOffice.held.gameObject.SetActive(true);
                reviewActionBegan = Time.unscaledTime;
                SetPanel(Panel.MissionReview);
            }
        }

        private void UpdatePaperThrow()
        {
            float dt = Time.unscaledDeltaTime;
            if (paperThrow.Flying)
            {
                AdvancePaperFlight(dt);
                return;
            }
            if (!Application.isFocused) return;
            if (!captureLook) CaptureLook(true);
            UpdateLook(dt, new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));
            if (!paperThrow.Ready) return;
            if (Input.GetMouseButtonDown(0)) StartPaperCharge();
            if (chargeHeld && Input.GetMouseButtonUp(0)) ReleasePaperCharge();
        }

        private void AdvancePaperFlight(float dt)
        {
            var contact = paperThrow.Fly(dt);
            if (contact == GuildPaperThrow.Contact.Basket)
            {
                PlayBasket();
                if (paperThrow.BasketRicochet) EarnAchievement(RicochetTitle);
            }
            else if (contact == GuildPaperThrow.Contact.Impact) PlayPaperImpact();
            if (paperThrow.Finished) FinishPaperThrow();
        }

        private void StartPaperCharge()
        {
            chargeStarted = Time.unscaledTime;
            chargeHeld = true;
        }

        private void ReleasePaperCharge()
        {
            throwPower = GuildPaperThrow.Charge(Time.unscaledTime - chargeStarted);
            chargeHeld = false;
            if (paperThrow.Launch(view, throwPower)) PlayPaperThrow();
        }

        private void PosePaperThrow(float dt)
        {
            if (paperThrow.Flying) return;
            paperThrow.Hold(view, dt);
            throwGrip ??= new GuildCardGrip();
            Vector3 hand = view.WorldToViewportPoint(paperThrow.HandPosition(view));
            throwGrip.Draw(view, new Vector2(hand.x + .025f, hand.y + .01f), .23f, 1, hand.z + .025f, hand.z - .015f);
        }

        private void FinishPaperThrow()
        {
            paperThrow.Hide();
            if (heldLoosePaper != null)
            {
                if (paperThrow.Hit)
                {
                    loosePapers.Remove(heldLoosePaper);
                    Destroy(heldLoosePaper.prop.gameObject);
                }
                else
                {
                    heldLoosePaper.slot = -1;
                    heldLoosePaper.rest = paperThrow.RestingPosition;
                    PlaceLoosePaper(heldLoosePaper);
                }
                heldLoosePaper = null;
                SetPanel(Panel.None);
                if (adminActivity == AdminActivity.Basket) FinishPracticeThrow(paperThrow.Hit);
                return;
            }
            if (!paperThrow.Hit) AddLoosePaper(paperThrow.RestingPosition, -1);
            if (!throwingApplication)
            {
                CompleteRequestFiling(RequestDecision.Discarded);
                return;
            }

            // The interview and measurements belong to the visitor. Only the clerk's ink was discarded.
            intake = new GuildIntakeForm { askedTopics = intake.askedTopics, orbRead = intake.orbRead, hexRead = intake.hexRead };
            activeMark = PaperMark.None;
            marksDirty = true;
            showInkKeys = chartZoom = false;
            selectedField = 0;
            ResetPen();
            StandAtWorktop();
        }

        private void DrawPaperThrow(float width, float height)
        {
            if (!throwingApplication && heldRequest != null) DrawSortingRemark(width,height - 64);
            float power = chargeHeld ? GuildPaperThrow.Charge(Time.unscaledTime - chargeStarted) : throwPower;
            if (!paperThrow.Flying) DrawDeskReticle(width, height, chargeHeld);
            if (chargeHeld && Event.current.type == EventType.Repaint)
                DrawThrowHint(power);

            var meter = new Rect((width - 474) * .5f, height - 136, 474, 100);
            Frame(meter, false);
            string label = paperThrow.Landed ? (paperThrow.Hit ? "В корзине!" : "Мимо корзины") :
                paperThrow.Flying ? "Бросок" : paperThrow.Ready ? "Сила броска" : "Сминаем лист";
            Label(new Rect(meter.x + 22, meter.y + 8, 322, 28), label, caption, 18, Ivory);
            Label(new Rect(meter.xMax - 104, meter.y + 8, 90, 28), Mathf.RoundToInt(power * 100) + "%", center, 21, Gold);
            var gauge = new Rect(meter.x + 22, meter.y + 41, meter.width - 44, 13);
            Fill(gauge, new Color32(63, 29, 28, 255));
            Fill(new Rect(gauge.x, gauge.y, gauge.width * power, gauge.height), new Color32(223, 159, 63, 255));
            Stroke(gauge, Gold);
            if (!paperThrow.Flying) Label(new Rect(meter.x + 10, meter.y + 60, meter.width - 20, 31),
                "Зажми ЛКМ для силы, отпусти для броска", center, 17, Ivory);
        }

        private void DrawThrowHint(float power)
        {
            paperThrow.Preview(view, power, throwHintPath, .075f);
            Vector3 start = view.WorldToScreenPoint(throwHintPath[0]);
            Vector3 sample = view.WorldToScreenPoint(throwHintPath[1]);
            if (start.z <= view.nearClipPlane || sample.z <= view.nearClipPlane) return;
            var direction = new Vector2(sample.x - start.x, start.y - sample.y).normalized;
            if (direction == Vector2.zero) return;

            Vector3 hand = paperThrow.HandPosition(view);
            Vector3 center = view.WorldToScreenPoint(hand);
            Vector3 edge = view.WorldToScreenPoint(hand + view.transform.right * (GuildPaperThrow.Radius * 1.16f));
            var point = new Vector2(center.x, Screen.height - center.y) / uiScale;
            point += direction * ((edge.x - center.x) / uiScale + 4);
            DrawHintLine(point, point + direction * 32, 1.5f, new Color32(253, 230, 180, 100));
        }
    }
}
