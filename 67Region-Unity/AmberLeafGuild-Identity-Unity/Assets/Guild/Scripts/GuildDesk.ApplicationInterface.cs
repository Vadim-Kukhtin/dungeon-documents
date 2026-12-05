using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly Color DocumentRule = new Color32(148, 98, 63, 170);
        private static readonly Color SignedGreen = new Color32(62, 91, 64, 255);
        private bool applicationSignPressed, applicationSignOnPaper;
        private const string HiringDuties = "Обязуюсь вести реестр гильдии, выдавать поручения и принимать отчёты.";
        private string HiringTerms => NarrativeWeek ? HiringDuties + "\nИспытательный срок — пять смен." : HiringDuties;
        private static Rect HiringContractBounds(float width, float height) => new((width - 908) * .5f, (height - 624) * .5f, 908, 624);

        private void DrawHiringContract(float width, float height, bool copy = false)
        {
            Fill(new Rect(0, 0, width, height), new Color(.09f, .045f, .03f, .68f));
            Rect box = HiringContractBounds(width, height);
            Frame(box, true);
            float x = box.center.x - SignatureWidth * .5f;
            Label(new Rect(x, box.y + 28, SignatureWidth - 110, 25), copy ? "Экземпляр администратора" : Title, caption, 15, Burgundy);
            Label(new Rect(x, box.y + 55, SignatureWidth - 110, 62), "Договор о найме", heading, 49, Ink);
            GUI.DrawTexture(new Rect(x + SignatureWidth - 84, box.y + 22, 84, 84), guildSeal, ScaleMode.ScaleToFit);
            Fill(new Rect(x, box.y + 128, SignatureWidth, 1), DocumentRule);
            Label(new Rect(x, box.y + 144, SignatureWidth, 39), "Должность — Администратор", heading, 28, Ink);
            Label(new Rect(x, box.y + 194, SignatureWidth, 75), HiringTerms, body, 21, Ink);
            if (copy) Label(new Rect(x, box.y + 270, SignatureWidth, 26), "Договор подписан", caption, 16, SoftInk);
            var pad = new Rect(x, box.y + 301, SignatureWidth, SignatureHeight);
            BlankSheet(pad);
            Fill(new Rect(pad.x + 16, pad.yMax - 30, pad.width - 32, 1), new Color32(164, 122, 81, 115));
            if (!copy) ReadSignature(pad);
            DrawSignature(pad);
            if (!copy && signatureHeld && signatureInside && Event.current.type == EventType.Repaint)
                DrawWritingHand(pad.position + SignaturePixels(previousPointer), 194, 1);
            Label(new Rect(x, pad.yMax + 9, 380, 27), "Подпись администратора", caption, 14, SoftInk);
            if (copy)
            {
                if (Button(new Rect(x, box.yMax - 73, 206, 37), "К журналу"))
                    SetPanel(Panel.Journal);
                return;
            }
            if (ActionButton(new Rect(x, box.yMax - 73, 178, 37), "Отменить штрих", signaturePointCount > 0))
                UndoSignature();
            if (ActionButton(new Rect(x + 189, box.yMax - 73, 122, 37), "Очистить", signaturePointCount > 0))
                ClearSignature();
            if (ShowSignatureHint) DrawSignatureHint(box, pad);
            if (ActionButton(new Rect(pad.xMax - 260, box.yMax - 77, 260, 44), "Подписать договор  ·  Enter", HasSignature, SignedGreen))
                ConfirmSignature();
        }

        private void DrawApplication(float width, float height)
        {
            if(intake==null) return;
            Event e=Event.current;
            bool editing=submission==Submission.Editing;
            bool correcting = correctingCard.HasValue;
            bool pointed=applicationPage.PaperPoint(view.ScreenPointToRay(new Vector2(paperPointer.x*uiScale,Screen.height-paperPointer.y*uiScale)),out Vector2 p);
            if (e.type==EventType.ScrollWheel)
            {
                if (chartZoom) { paperZoom=1; zoomFocus=PlotCentre; chartZoom=false; }
                if (e.delta.y<0 && pointed) zoomFocus=p;
                float nextZoom = paperZoom-e.delta.y*.045f;
                e.Use();
                if (nextZoom < ReadingZoom && editing) { StandAtWorktop(); return; }
                paperZoom=Mathf.Clamp(nextZoom,ReadingZoom,1);
            }
            string missing = correcting ? (string.IsNullOrWhiteSpace(applicationDraft) ? "Впишите имя владельца." : null) : IntakeMissing();
            string status = null;
            if (!editing) status = "Администратор подписывает заявление";
            else if (missing != null) status = "Вам надо заполнить все поля";
            else if (!correcting && !IntakeFeeReady) status = "Лист заполнен. Обсудите взнос с гостем.";
            else if (!correcting)
            {
                int mask = AffinityMask(visitors[activeVisitor]);
                if (intake.elements != (mask == 0 ? 16 : mask)) status = "Отметки стихий расходятся со сферой";
            }
            var head = new Rect(24,20,440,missing == null || !editing ? 45 : 64);
            if (status != null)
            {
                Frame(head,false);
                Label(new Rect(head.x+16,head.y+6,head.width-32,31),status,caption,17,Ivory);
                if (editing && missing != null)
                    Label(new Rect(head.x+16,head.y+32,head.width-32,26),missing,caption,14,Gold);
            }
            Rect sign = ApplicationSignButton(width,correcting);
            var crumple = new Rect(sign.x - 179, sign.y, 163, sign.height);
            bool canCrumple = CanCrumpleApplication;
            if (canCrumple)
            {
                bool overCrumple = crumple.Contains(paperPointer);
                Frame(crumple, false);
                Label(crumple, "Смять бланк", center, 16, overCrumple ? Gold : Ivory);
                if (ClickNamedControl("crumple application", overCrumple))
                {
                    BeginPaperThrow(true);
                    return;
                }
            }
            string signLabel = correcting ? "Перевыпустить удостоверение" : "Подписать";
            bool canSign = editing && missing == null && (correcting ? !AutomaticQuill : IntakeFeeReady);
            bool overSign = sign.Contains(paperPointer);
            bool overSignature = !correcting && pointed && ApplicationSignatureArea.Contains(p);
            if (canSign)
            {
                Fill(sign,overSign ? Color.Lerp(SignedGreen,Gold,.21f) : SignedGreen);
                Stroke(sign,DocumentRule);
                Label(sign,signLabel,center,16,Ivory);
            }
            else
            {
                Frame(sign,false);
                Label(sign,signLabel,center,16,new Color32(190,155,119,255));
            }
            if (!canSign) applicationSignPressed = false;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                applicationSignPressed = canSign && (overSign || overSignature);
                applicationSignOnPaper = !overSign && overSignature;
                if (applicationSignPressed) e.Use();
            }
            else if (e.rawType == EventType.MouseUp && e.button == 0 && applicationSignPressed)
            {
                applicationSignPressed = false;
                e.Use();
                if (applicationSignOnPaper ? overSignature : overSign)
                {
                    chartZoom = false;
                    if (correcting) ReissueFromApplication(); else SubmitApplication();
                    return;
                }
            }
            if(!editing) return;
            if (e.type == EventType.Repaint)
            {
                if (ApplicationGuideFollowUp) DrawApplicationZoomHint(width, height);
                if (canSign && !correcting) DrawApplicationSignaturePointer(width, height);
            }
            if(showInkKeys) DrawApplicationKeyboard(24,height*.5f-97);
            bool overQuestions = DrawFieldQuestions(width, height, correcting);
            bool overUi = overQuestions || overSign || (canCrumple && crumple.Contains(paperPointer)) || (status != null && head.Contains(paperPointer))
                || (showInkKeys && new Rect(24,height*.5f-97,411,197).Contains(paperPointer));
            if(e.type==EventType.MouseDown && e.button==0 && !overUi)
            {
                if (pointed)
                {
                    ClickIntakePaper(p);
                    e.Use();
                }
                else if (!correcting && !showInkKeys)
                    ClickAdjacentInstrumentOrSheet(GuildStation.Kind.Application);
            }
            if(e.type==EventType.KeyDown && activeMark==PaperMark.None && Time.frameCount>applicationOpenedFrame)
            {
                if(e.keyCode==KeyCode.Backspace)
                {
                    StrikeFormLetter();
                    e.Use();
                }
                else if (e.keyCode==KeyCode.F2)
                {
                    showInkKeys = !showInkKeys;
                    chartZoom = false;
                    e.Use();
                }
                else if (e.keyCode==KeyCode.F3 && !correcting)
                {
                    chartZoom = !chartZoom;
                    if (!chartZoom) paperZoom = ReadingZoom;
                    showInkKeys = false;
                    e.Use();
                }
                else if(e.keyCode==KeyCode.Tab || e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter)
                {
                    if (!correcting) FocusIntakeField((selectedField+(e.shift ? 3 : 1))%4);
                    e.Use();
                }
                else if(!e.control && !e.command && e.character!='\0')
                {
                    AppendApplicationInk(e.character);
                    e.Use();
                }
            }
        }

        private static Rect ApplicationSignButton(float width,bool correcting)
        {
            float buttonWidth = correcting ? 254 : 148;
            return new Rect(width-buttonWidth-24,20,buttonWidth,44);
        }

        private void ClickIntakePaper(Vector2 p)
        {
            if(panel!=Panel.Application || submission!=Submission.Editing) return;
            if (correctingCard.HasValue || activeMark!=PaperMark.None) return;
            if(p.y>=77 && p.y<209 && p.x>=19 && p.x<681)
                FocusIntakeField(Mathf.Clamp((int)((p.y-77)/33),0,3));
            else if(NearPlot(p,out int axis,out int level))
            {
                int previous=intake.marks[axis];
                if (level<=previous) return;
                PrepareHatch(axis,previous,level);
                intake.marks[axis]=level;
                if (intake.dots == null || intake.dots.Length != 6) intake.dots = new Vector2[6];
                intake.dots[axis]=p;
                StartMark(PaperMark.Dot,axis,p,p);
            }
            else for(int i=0;i<5;i++) if(ElementBox(i).Contains(p))
            {
                ToggleIntakeElement(i);
                if ((intake.elements & (1<<i))!=0) StartMark(PaperMark.Check,i,p,ElementBox(i).position+new Vector2(2,6));
                break;
            }
        }

        private bool CanStrikeFormLetter => panel == Panel.Application && submission == Submission.Editing
            && activeMark == PaperMark.None && applicationDraft.Length > 0;

        private void StrikeFormLetter()
        {
            if (!CanStrikeFormLetter) return;
            intake.CrossOutLastLetter(selectedField);
            PlayQuillStroke();
            returnCursorToInk = true;
        }

        private void ToggleIntakeElement(int i)
        {
            int flag=1<<i;
            if(i==4) intake.elements=intake.elements==flag ? 0 : flag;
            else intake.elements=(intake.elements & 15)^flag;
            marksDirty=true;
        }

        private static bool NearPlot(Vector2 p,out int axis,out int level)
        {
            axis=level=-1;
            Vector2 delta=p-PlotCentre;
            float angle=Mathf.Atan2(delta.x,-delta.y)*Mathf.Rad2Deg;
            int nearest=(Mathf.RoundToInt(angle/60)+6)%6;
            float offset=Mathf.Abs(Mathf.DeltaAngle(angle,nearest*60));
            float fraction=delta.magnitude*Mathf.Cos((30-offset)*Mathf.Deg2Rad)/Mathf.Cos(30*Mathf.Deg2Rad);
            if(fraction>54.5f) return false;
            int n=Mathf.Clamp(Mathf.RoundToInt((fraction-7)/4.65f),0,10);
            axis=nearest;level=n;
            return true;
        }

        private void DrawApplicationKeyboard(float x, float y)
        {
            Frame(new Rect(x,y,411,197),false);
            Label(new Rect(x+13,y+4,385,24),"Русская клавиатура",caption,15,Gold);
            x+=12; y+=33;
            for (int row = 0; row < InkKeys.Length; row++)
            for (int i = 0; i < InkKeys[row].Length; i++)
            {
                char symbol = char.ToLowerInvariant(InkKeys[row][i]);
                if (Button(new Rect(x+row*8+i*32,y+row*36,29,31),symbol.ToString()))
                    AppendApplicationInk(symbol);
            }
            if (Button(new Rect(x,y+108,128,32),"Пробел")) AppendApplicationInk(' ');
            if (Button(new Rect(x+134,y+108,37,32),".")) AppendApplicationInk('.');
            if (Button(new Rect(x+177,y+108,37,32),",")) AppendApplicationInk(',');
            if (ActionButton(new Rect(x+220,y+108,157,32),"Зачеркнуть букву",CanStrikeFormLetter)) StrikeFormLetter();
        }

        private bool ActionButton(Rect rect, string text, bool enabled, Color? color = null)
        {
            if (!enabled)
            {
                Fill(rect, new Color32(162, 115, 78, 93));
                Stroke(rect, DocumentRule);
                Label(rect, text, center, 15, SoftInk);
                return false;
            }
            if (!color.HasValue) return Button(rect, text);
            Color tint = rect.Contains(Event.current.mousePosition) ? Color.Lerp(color.Value, Gold, .21f) : color.Value;
            Fill(rect, tint);
            Stroke(rect, DocumentRule);
            Label(rect, text, center, 16, Ivory);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }
    }
}
