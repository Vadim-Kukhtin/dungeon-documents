using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly Color Ivory = new Color32(251, 234, 197, 255);
        private static readonly Color Gold = new Color32(233, 185, 112, 255);
        private static readonly Color Ink = new Color32(54, 32, 26, 255);
        private static readonly Color SoftInk = new Color32(103, 62, 43, 255);
        private static readonly Color Moss = new Color32(86, 111, 74, 255);
        private static readonly Color Burgundy = new Color32(100, 43, 48, 255);

        private GUIStyle heading;
        private GUIStyle body;
        private GUIStyle caption;
        private GUIStyle center;
        private Texture2D parchment;
        private Texture2D darkGrain;
        private Texture2D folioArt;
        private Texture2D bindingArt;
        private Texture2D guildSeal;
        private readonly GUIContent buttonCaption = new GUIContent();
        private float uiScale;
        private Vector2 paperPointer;

        private void OnGUI()
        {
            // All controls use explicit rectangles. Input and repaint still run through the same GUI controls.
            if (Event.current.type == EventType.Layout) return;
            ReleaseLiftedSignature();
            ReleaseCardCapture();
            EnsureSkin();
            Matrix4x4 originalMatrix = GUI.matrix;
            uiScale = Mathf.Min(Screen.width / 1440f, Screen.height / 810f);
            // Capture each original event before decorative GUI transforms can change its coordinates.
            Event guiEvent = Event.current;
            if (guiEvent.type == EventType.KeyUp)
            {
                ReleaseSettingsKey(guiEvent.keyCode);
                if (guiEvent.keyCode == KeyCode.Space) novelSpaceHeld = false;
            }
            else if (guiEvent.type == EventType.KeyDown && HandleMenuKey(guiEvent.keyCode,guiEvent.shift)) guiEvent.Use();
            if (Time.frameCount==standingClickFrame && guiEvent.type==EventType.MouseDown && guiEvent.button==0)
                guiEvent.Use();
            Vector2 rawPointer = guiEvent.mousePosition;
            if (settingsClosedFrame == Time.frameCount && (guiEvent.isMouse || guiEvent.isKey || guiEvent.type == EventType.ScrollWheel))
                guiEvent.Use();
            bool onApplication = panel == Panel.Application && !ControlMenuOpen && !ApplicationGuideActive;
            if (onApplication)
            {
                var mouse = Input.mousePosition;
                Vector2 sample = guiEvent.isMouse || guiEvent.type == EventType.ScrollWheel
                    ? rawPointer : new Vector2(mouse.x, Screen.height-mouse.y);
                if (AutomaticQuill && submission != Submission.Signing)
                {
                    Vector3 nib = view.WorldToScreenPoint(applicationNib);
                    guiEvent.mousePosition = new Vector2(nib.x, Screen.height-nib.y);
                    if (guiEvent.type == EventType.MouseDown) guiEvent.Use();
                }
                else guiEvent.mousePosition = TrackPaperMouse(sample);
            }
            paperPointer = guiEvent.mousePosition / uiScale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1));
            float width = Screen.width / uiScale;
            float height = Screen.height / uiScale;

            if (!DrawAdminActivity(width, height)) DrawPanels(width, height, guiEvent);
            if (adminActivity == AdminActivity.Shift && !pauseOpen) DrawAdminReturnHint(width);
            if (guiEvent.type == EventType.Repaint && panel != Panel.Cover && !pauseOpen && !DayTransitionActive)
            {
                DrawGoldGains(width, height);
                DrawAchievementPopup(width);
            }
            GUI.matrix = originalMatrix;
            if (onApplication) guiEvent.mousePosition = rawPointer;
        }

        private void DrawPanels(float width, float height, Event guiEvent)
        {
            if (DayTransitionActive)
            {
                DrawDayTransition(width, height);
                return;
            }
            if (AtWeekEnding)
            {
                DrawWeekEnding(width, height);
                return;
            }
            if (ApplicationGuideActive)
            {
                DrawApplicationGuide(width, height);
                return;
            }
            if (pauseOpen || panel == Panel.Cover)
            {
                if (pauseOpen) DrawPause(width,height);
                else DrawCover(width,height);
                return;
            }
            if (panel == Panel.RavenShop) { DrawRavenShop(width,height); return; }
            if (panel == Panel.ClipCipher)
            {
                DrawClipCipher(width, height);
                return;
            }
            if (panel == Panel.MissionReview)
            {
                DrawMissionReview(width, height);
                DrawTutorialPointers(width, height);
                return;
            }
            if (panel == Panel.RequestBoard)
            {
                DrawRequestBoard(width, height);
                return;
            }
            if (panel == Panel.PaperThrow || panel == Panel.PaperShop)
            {
                if (panel == Panel.PaperThrow) DrawPaperThrow(width, height);
                else DrawPaperShop(width, height);
                return;
            }
            if (panel == Panel.ObjectView)
            {
                if (Button(new Rect((width-184)*.5f,height-67,184,38),"Отойти")) StandAtWorktop();
                return;
            }
            if (panel == Panel.PaperSupply)
            {
                DrawPaperSupply(width,height);
                DrawTutorialPointers(width, height);
                return;
            }
            if (AtInstrument)
            {
                DrawIntakeInstrument(width,height);
                return;
            }
            if (CardService)
            {
                if (panel==Panel.Registry) DrawRegistry(width,height);
                else if (panel==Panel.CardInspection) DrawPresentedCard(width,height);
                else if (FreeCardView) DrawEnrollmentAtCounter(width,height);
                else DrawCardService(width,height);
                if (cardPlace == CardPlace.Hand && (panel != Panel.Registry || registerLift >= .98f))
                    DrawCardFlipHint(width, height);
                return;
            }
            if (panel == Panel.Application || panel == Panel.Signature || panel == Panel.ContractCopy)
            {
                if (panel == Panel.Application)
                {
                    DrawApplication(width, height);
                    DrawCounterQuill();
                }
                else DrawHiringContract(width, height, panel == Panel.ContractCopy);
                return;
            }
            if (panel == Panel.Registry)
            {
                DrawRegistry(width, height);
                return;
            }
            if (panel == Panel.QuestReceipt)
            {
                DrawQuestReceipt(width, height);
                return;
            }
            DrawSleeves(width, height);
            if (panel is Panel.Journal or Panel.Results)
            {
                DrawLedger(width, height, panel == Panel.Results);
                return;
            }
            if (IsNovelPanel)
            {
                Panel dialoguePanel = panel;
                if (panel == Panel.Visitor)
                    DrawConversation(visitors[activeVisitor], width, height);
                else if (panel == Panel.IntakeInterview) DrawIntakeInterview(width,height);
                else if (panel == Panel.Profile) DrawProfile(width, height);
                else if (panel == Panel.MentorHelp) DrawMentorHelp(width, height);
                else DrawTutorial(width, height);
                if (panel == dialoguePanel && ChoicesReady && replyCount > 0 && CanSuggestPromotion)
                {
                    int row = replyCount - (CanTuneVisitorClip ? 2 : 1);
                    GuildRank next = FindMember(visitors[activeVisitor].actor).token.rank + 1;
                    if (Reply(NovelBounds(width, height), row, "Предложить повышение до ранга " + next + "."))
                    {
                        promotionOffered = true;
                        ResetNovel();
                    }
                }
                if (panel == dialoguePanel && CanTuneVisitorClip && ChoicesReady && replyCount > 0 &&
                    Reply(NovelBounds(width, height), replyCount - 1, "Настроить клипсу."))
                    BeginClipCipher(VisitorClipLanguage);
                if (panel == dialoguePanel) HandleNovelQuickInput(guiEvent);
                if (Time.time < noticeUntil) DrawNotice(width, height);
                return;
            }
            if (panel == Panel.None)
            {
                DrawShiftPrompt(width, height);
                DrawTutorialPointers(width, height);
            }
            if (panel != Panel.Missions)
            {
                DrawShiftClock();
                DrawControls(height);
            }
            if (panel == Panel.None && CanCloseGuild)
                DrawClosingKey(width);
            if (panel == Panel.Missions)
                DrawMissions(width, height);
            else if (panel == Panel.Campaign)
                DrawCampaign(height);
            else if (panel == Panel.MissionOutcome)
                DrawMissionOutcome(width, height);
            else if (panel == Panel.CounterCase)
                DrawCounterCase(width, height);
            else if (panel == Panel.Proof)
                DrawProof(width, height);
            if (panel != Panel.MissionOutcome && panel != Panel.Signature && panel != Panel.ContractCopy &&
                panel != Panel.Proof && panel != Panel.QuestReceipt
                && Time.time < noticeUntil)
                DrawNotice(width, height);
        }

        private void EnsureSkin()
        {
            if (heading != null) return;
            heading = MakeStyle(titleFont, TextAnchor.MiddleLeft, false);
            body = MakeStyle(regularFont, TextAnchor.UpperLeft, true);
            caption = MakeStyle(regularFont, TextAnchor.MiddleLeft, false);
            center = MakeStyle(regularFont, TextAnchor.MiddleCenter, false);
            parchment = Texture("Пергамент", new Color32(239, 211, 160, 255), 19, 8);
            darkGrain = Texture("Кожа переплёта", new Color32(42, 25, 27, 246), 9, 2);
            folioArt = Resources.Load<Texture2D>("Guild/UI/Folio");
            bindingArt = Resources.Load<Texture2D>("Guild/UI/Binding");
            guildSeal = Resources.Load<Texture2D>("Guild/UI/LeafSeal");
            shopCoin = Resources.Load<Texture2D>("Guild/UI/Shop/Coin");
            dialogueArt = Resources.Load<Texture2D>("Guild/UI/DialogueFrame");
            replyArt = Resources.Load<Texture2D>("Guild/UI/ReplyRows");
        }

        private static GUIStyle MakeStyle(Font font, TextAnchor alignment, bool wrap)
        {
            return new GUIStyle { font = font, alignment = alignment, wordWrap = wrap, clipping = TextClipping.Clip };
        }

        private static Texture2D Texture(string textureName, Color32 baseColor, int grain, int amplitude)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = textureName, wrapMode = TextureWrapMode.Clamp };
            var random = new System.Random(46);
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int shade = random.Next(-grain, grain) / 3 + Mathf.RoundToInt(Mathf.PerlinNoise(x * .032f, y * .032f) * amplitude);
                pixels[y * size + x] = new Color32((byte)(baseColor.r + shade), (byte)(baseColor.g + shade),
                    (byte)(baseColor.b + shade), baseColor.a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static void Fill(Rect box, Color tint, Texture texture = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color before = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(box, texture == null ? Texture2D.whiteTexture : texture, ScaleMode.StretchToFill, true);
            GUI.color = before;
        }

        private static void Label(Rect box, string text, GUIStyle style, int size, Color textColor)
        {
            style.fontSize = size;
            style.normal.textColor = textColor;
            GUI.Label(box, text, style);
        }

        private static void Stroke(Rect box, Color color)
        {
            Fill(new Rect(box.x, box.y, box.width, 1), color);
            Fill(new Rect(box.x, box.yMax - 1, box.width, 1), color);
            Fill(new Rect(box.x, box.y, 1, box.height), color);
            Fill(new Rect(box.xMax - 1, box.y, 1, box.height), color);
        }

        private static void Diamond(float x, float y, float size, Color tint)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, 45), Vector3.one);
            Fill(new Rect(-size / 2, -size / 2, size, size), tint);
            GUI.matrix = matrix;
        }

        // The corners occupy 192 x 192 pixels in both 1536 x 1024 source illustrations.
        private static readonly Vector4 PanelU = new Vector4(0, .125f, .875f, 1);
        private static readonly Vector4 PanelV = new Vector4(1, .8125f, .1875f, 0);

        private void DrawBoundPanel(Rect box, Texture2D art, float border)
        {
            if (Event.current.type != EventType.Repaint) return;
            float edge = Mathf.Min(border, Mathf.Min(box.width, box.height) * .5f);
            var x = new Vector4(box.x, box.x + edge, box.xMax - edge, box.xMax);
            var y = new Vector4(box.y, box.y + edge, box.yMax - edge, box.yMax);
            // IMGUI rounds adjacent draws independently at fractional window scales.
            float overlap = 1.5f / uiScale;
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                var dest = Rect.MinMaxRect(x[col], y[row], x[col+1], y[row+1]);
                if (dest.width <= 0 || dest.height <= 0) continue;
                if (col < 2) dest.xMax = Mathf.Min(box.xMax, dest.xMax + overlap);
                if (row < 2) dest.yMax = Mathf.Min(box.yMax, dest.yMax + overlap);
                var uv = Rect.MinMaxRect(PanelU[col], PanelV[row+1], PanelU[col+1], PanelV[row]);
                GUI.DrawTextureWithTexCoords(dest, art, uv, true);
            }
        }

        private void Frame(Rect box, bool paper)
        {
            if (Event.current.type != EventType.Repaint) return;
            Fill(new Rect(box.x + 3, box.y + 5, box.width, box.height), new Color(0.07f, .025f, .018f, .38f));
            DrawBoundPanel(box, paper ? folioArt : bindingArt, paper ? 46 : 27);
        }

        private void DrawShiftClock()
        {
            var box = new Rect(34, 28, 294, 96);
            Frame(box, false);
            GUI.DrawTexture(new Rect(box.x + 17, box.y + 19, 58, 58), guildSeal, ScaleMode.ScaleToFit);
            Label(new Rect(box.x + 92, box.y + 9, 183, 42), "Смена " + dayNumber, heading, 37, Ivory);
            Label(new Rect(box.x + 92, box.y + 51, 87, 33), daylight.ClockTime, caption, 25, Ivory);
            string period = guildClosed ? "Закрыто" : GuildDaylight.PeriodName(daylight.Period);
            Color periodColor = guildClosed ? Ivory : daylight.Period switch
            {
                DayPeriod.Morning => new Color32(255, 201, 152, 255),
                DayPeriod.Day => new Color32(255, 223, 133, 255),
                _ => new Color32(225, 201, 252, 255)
            };
            Label(new Rect(box.x + 184, box.y + 51, 94, 33), period, caption, 21, periodColor);
        }

        private void DrawControls(float height)
        {
            var box = new Rect(34, height - 66, guildClosed ? 350 : panel == Panel.None ? 620 : 551, 41);
            DrawBoundPanel(box, bindingArt, 14);
            Key(new Rect(45, box.y + 9, 56, 23), "Мышь");
            Label(new Rect(109, box.y + 6, 111, 29), "Осмотреться", caption, 14, Ivory);
            if (guildClosed)
            {
                Key(new Rect(219, box.y + 9, 22, 23), "J");
                Label(new Rect(249, box.y + 6, 125, 29), "Итоги смены", caption, 14, Ivory);
                return;
            }
            Key(new Rect(219, box.y + 9, 22, 23), "E");
            Label(new Rect(249, box.y + 6, 79, 29), "Разговор", caption, 14, Ivory);
            Key(new Rect(326, box.y + 9, 22, 23), "J");
            Label(new Rect(356, box.y + 6, 70, 29), "Журнал", caption, 14, Ivory);
            Key(new Rect(422, box.y + 9, 22, 23), "R");
            Label(new Rect(452, box.y + 6, 58, 29), "Книга", caption, 14, Ivory);
            if (panel == Panel.None)
            {
                Key(new Rect(513,box.y+9,35,23),"Esc");
                Label(new Rect(556,box.y+6,96,29),"Настройки",caption,14,Ivory);
            }
        }

        private void DrawClosingKey(float width)
        {
            var box = new Rect(width - 247, 139, 213, 41);
            Frame(box, false);
            Key(new Rect(box.x + 13, box.y + 9, 25, 23), "C");
            Label(new Rect(box.x + 49, box.y, 153, box.height), "Закрыть гильдию", caption, 15, Ivory);
        }

        private void Key(Rect box, string key)
        {
            Fill(box, new Color32(87, 53, 42, 255));
            Stroke(box, new Color32(160, 110, 65, 255));
            Label(box, key, center, 13, Gold);
        }

        private void DrawSleeves(float width, float height)
        {
            if (Event.current.type != EventType.Repaint || !sleeves) return;
            Vector2 opacity = SleeveOpacity(displayLook);
            float reach = TouchReach();
            float widthOnScreen = 755f;
            float heightOnScreen = widthOnScreen * sleeves.height / sleeves.width;
            float x = width / 2 - widthOnScreen / 2 - Mathf.Clamp(displayLook.x * 3.5f, -95f, 95f);
            float bottom = height + 8f;
            float y = bottom - heightOnScreen - Mathf.Clamp(displayLook.y,-16f,7f)*2f;
            float halfWidth = widthOnScreen / 2;
            float spread = StandingAtDesk || EnrollmentAtCounter ? 166f : 0;
            DrawSleeve(new Rect(x-spread,y,halfWidth,bottom-y),0f,opacity.x);
            var right = new Rect(x+halfWidth+spread,y,halfWidth,bottom-y);
            if (reach>0)
            {
                var screen = view.WorldToScreenPoint(touchPoint);
                if (screen.z>0)
                {
                    Vector2 tip = new Vector2(screen.x,Screen.height-screen.y)/uiScale;
                    float h = Mathf.Max(heightOnScreen,(bottom-tip.y)/.58f);
                    float w = h*halfWidth/heightOnScreen;
                    var touch = new Rect(tip.x-w*.24f,tip.y-h*.42f,w,h);
                    right.position = Vector2.Lerp(right.position,touch.position,reach);
                    right.size = Vector2.Lerp(right.size,touch.size,reach);
                }
            }
            DrawSleeve(right,.5f,Mathf.Lerp(opacity.y,1,reach));
        }

        private static Vector2 SleeveOpacity(Vector2 direction)
        {
            float left = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12f, 32f, -direction.x));
            float right = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12f, 32f, direction.x));
            return new Vector2(left,right);
        }

        private void DrawSleeve(Rect box, float startU, float opacity)
        {
            if (opacity <= 0) return;
            Color previous = GUI.color;
            Color tint = daylight.PaperTint;
            tint.a = opacity;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(box, sleeves, new Rect(startU, 0, .5f, 1), true);
            GUI.color = previous;
        }

        private void DrawDeskReticle(float width,float height,bool active)
        {
            Diamond(width*.5f,height*.5f,active ? 9 : 6,SoftInk);
            Diamond(width*.5f,height*.5f,active ? 5 : 3,active ? new Color32(255,217,66,255) : Ivory);
        }

        private void DrawShiftPrompt(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            var box = new Rect(width / 2 - 142, height - 108, 284, 33);
            var station = PointedStation(out _);
            DrawDeskReticle(width,height,worldFocusActive);
            string text;
            if (TrainingInProgress && MentorOpeningGuild)
                text = "Ирма открывает гильдию";
            else if (CanUseMorningDesk)
            {
                if (CanUseStation(station)) text = StationPrompt(station);
                else if (LookingAtActor(mentor)) text = "E  ·  Поговорить с Ирмой";
                else return;
            }
            else if (TrainingInProgress)
                text = tutorialStep is TutorialStep.Signed or TutorialStep.MorningBriefing ?
                    "E  ·  Поговорить с Ирмой" : "E  ·  Продолжить обучение";
            else if (guildClosed)
            {
                text = "J  ·  Итоги смены";
            }
            else if (station)
            {
                text = StationPrompt(station);
            }
            else if (CanCallNext)
                text = queueStage == QueueStage.Finished ? "Пробел  ·  Дождаться вечера" : "Пробел  ·  Вызвать посетителя";
            else if (LookingAtBook)
            {
                text = "E  ·  Книга учёта";
            }
            else if (queueStage == QueueStage.Ready && visits[activeVisitor] == VisitStatus.Visiting)
            {
                Visitor visitor = visitors[activeVisitor];
                Vector3 point = view.WorldToScreenPoint(visitor.actor.transform.position + Vector3.up * (visitor.actor.Height + .115f));
                float x = point.x / uiScale;
                float y = (Screen.height - point.y) / uiScale;
                text = "E  ·  " + visitor.name + " у стойки";
                if (point.z > 0f && x > width * .31f && x < width * .69f && y > 56 && y < height - 160)
                {
                    center.fontSize = 15;
                    float labelWidth = Mathf.Max(178f, center.CalcSize(new GUIContent(text)).x + 24f);
                    box = new Rect(x - labelWidth / 2, y - 30, labelWidth, 29);
                    Fill(box, new Color32(246, 215, 158, 255));
                    Stroke(box, new Color32(108, 62, 42, 255));
                    Label(box, text, center, 15, Ink);
                    return;
                }
            }
            else if (queueStage == QueueStage.Finished)
                text = "Приём посетителей завершён";
            else if (queueStage == QueueStage.AwaitingSlot)
                text = "Следующий визит  ·  " + GuildDaylight.PeriodName(visitors[activeVisitor].period);
            else if (queueStage == QueueStage.GoingToClean)
                text = "Тим идёт за шваброй";
            else if (queueStage == QueueStage.SteppingAside || queueStage == QueueStage.Leaving)
                text = "Посетитель уходит";
            else
                text = "Посетитель идёт к стойке";

            Fill(box, Color.white, darkGrain);
            Stroke(box, new Color32(141, 98, 66, 255));
            Label(box, text, center, 15, Ivory);
        }

        private bool FinishedCardReply(Rect box, GuildActor speaker, string line)
        {
            DrawNovelLine(box, speaker, line, rememberVisitorLine: false);
            if (Event.current.type != EventType.Repaint || !PageAdvanceReady) return false;
            if (cardReplyReadAt < 0) cardReplyReadAt = Time.unscaledTime;
            return quickNovelAdvance || Time.unscaledTime - cardReplyReadAt >= .65f;
        }

        private void DrawConversation(Visitor visitor, float width, float height)
        {
            if (cardReplyPending && CardOnCounter)
            {
                if (FinishedCardReply(NovelBounds(width, height), visitor.actor, CardPresentationLine(visitor)))
                    SetPanel(Panel.None);
                return;
            }
            if (bobPaperLinePending && IsBob(visitor))
            {
                DrawBobPaperThanks(visitor, width, height);
                return;
            }
            if (discussedMission != null)
            {
                DrawCommissionDiscussion(visitor, width, height);
                return;
            }
            if (NarrativeWeek && weekCast.compareDoubleCards) { DrawNarrativeDoubleCards(width,height); return; }
            if (NarrativeWeek && weekCast.discussingDisappearance && IsAldric(visitor)) { DrawAldricWhereabouts(visitor,width,height); return; }
            if (DrawVaneConversation(visitor, NovelBounds(width, height))) return;
            if (IsRaven(visitor)) { DrawRavenConversation(visitor,width,height); return; }
            if (IsFang(visitor)) { DrawFangConversation(visitor, width, height); return; }
            if (!promotionOffered && DrawWeekVisitorDialogue(visitor, width, height)) return;
            Conversation stage = CurrentConversation(visitor);
            if (stage == Conversation.Quest && TimNeedsCleaning(visitor)) { DrawTimWaitingForWork(visitor,width,height); return; }
            if (stage == Conversation.IntakeRefund)
            {
                DrawIntakeRefund(visitor, NovelBounds(width, height));
                return;
            }
            if (stage == Conversation.Aldric)
            {
                DrawAldricConversation(visitor, width, height);
                return;
            }
            if (stage == Conversation.NyxaRank)
            {
                DrawNyxaRankTalk(visitor, width, height);
                return;
            }
            bool secondJob = stage == Conversation.Done && CanOfferSecondJob();
            bool bob = IsBob(visitor);
            bool bobRefusal = bob && stage == Conversation.Quest && bobRejected != null;
            bool veyra = IsVeyra(visitor);
            bool veyraRefusal = veyra && stage == Conversation.Quest && veyraReply != OfferReply.Accept;
            bool nyxa = IsNyxa(visitor);
            bool refusal = bobRefusal || veyraRefusal || (nyxa && stage == Conversation.Quest && nyxaRejected != null);
            Expedition report = stage == Conversation.Report ? outstanding[visitor.actor] : null;
            int practiceRows = report != null && report.ProofPending ? 0 : PracticeRows(report);
            float reportHeight = practiceRows > 0 ? 50 + practiceRows * PracticeRowHeight : 0;
            Rect box = NovelBounds(width, height);
            string dialogue = visitor.request;
            bool visitorGreeting = false;
            string action;
            switch (stage)
            {
                case Conversation.Enrollment:
                    visitorGreeting = !feeTendered;
                    dialogue = TimHasEarnedFee(visitor) ? "Я уже отработал взнос. Теперь можно закончить регистрацию?" :
                        feeTendered ? "Вот восемь золотых. Всё верно?" : visitor.enrollment;
                    action = PaperInUse ? "Заполнить заявление." :
                        visitor.companions.Length > 0 ? "Начать регистрацию отряда." : "Начать регистрацию.";
                    break;
                case Conversation.EnrollmentCard:
                    dialogue = nyxa ? "Давай посмотрим, какую карточку мне там выписали." : "Спасибо! Можно забрать моё удостоверение?";
                    action = "Взять удостоверение ранга F";
                    break;
                case Conversation.Report:
                    dialogue = ReportDialogue(report);
                    action = report.ReceiptPending ? "Проверить лист задания" :
                        report.ItemProofPending ? "Проверить доказательства" : "Записать отчёт";
                    break;
                case Conversation.Done:
                    bool reported = visits[activeVisitor] == VisitStatus.Reported;
                    reportsToday.TryGetValue(activeVisitor, out var filedReport);
                    dialogue = reported ? AfterReportLine(visitor, filedReport, secondJob) :
                        nyxa && lastIssued != null ? NyxaAcceptanceLine(lastIssued) :
                        veyra && lastIssued != null ? VeyraResponse(lastIssued) :
                        bob ? (bobAcceptedReplacement ? GuildSlime.Replacement : GuildSlime.Accepted) : DepartureLine(visitor);
                    if (secondJob)
                    {
                        dialogue = bob && bobRejected != null ? GuildSlime.Refusal :
                            veyra && veyraReply != OfferReply.Accept ? VeyraResponse(null) :
                            nyxa && nyxaRejected != null ? NyxaGreeting(visitor) : dialogue;
                    }
                    action = secondJob ? "Предложить ещё одно поручение." : "Попрощаться.";
                    break;
                case Conversation.Promotion:
                    GuildRank rank = FindMember(visitor.actor).token.rank;
                    GuildRank next = (GuildRank)((int)rank + 1);
                    dialogue = PromotionLine(visitor);
                    action = "Оформить удостоверение ранга " + next + ".";
                    break;
                case Conversation.CardReaction:
                    dialogue = string.IsNullOrEmpty(visitor.cardComplaint)
                        ? "Похоже, в моём имени опечатка. Проверим запись?"
                        : visitor.cardComplaint;
                    action = NameOnApplication(visitor.actor) == null ? "Перевыпустить по реестру" : "Исправить имя в заявлении";
                    break;
                default:
                    visitorGreeting = !refusal && (!nyxa || nyxaResponse == null && !NyxaArchiveReady);
                    dialogue = veyra ? (veyraRefusal ? VeyraResponse(null) : VeyraGreeting()) :
                        (nyxa && nyxaRejected != null) ? NyxaGreeting(visitor) :
                        nyxa ? NyxaGreeting(visitor) : bobRefusal ? GuildSlime.Refusal : VisitorGreeting(visitor);
                    action = refusal ? "Подобрать другое" : "Подобрать задание.";
                    break;
            }
            DrawNovelLine(box, visitor.actor, dialogue, visitorGreeting: visitorGreeting);
            if (practiceRows > 0)
            {
                float viewHeight = Mathf.Min(reportHeight,174);
                var note = new Rect(box.x+15,box.y+17-viewHeight,524,viewHeight+24);
                Frame(note,true);
                var region = new Rect(note.x+12,note.y+12,note.width-24,viewHeight);
                var content = new Rect(0, 0, region.width - (reportHeight > viewHeight ? 20 : 0),reportHeight);
                practiceScroll = GUI.BeginScrollView(region, practiceScroll, content, false, false);
                DrawPracticeReport(content, report);
                GUI.EndScrollView();
            }

            DrawNovelReader(box);
            if (ChoicesReady)
            {
                bool askMissing = CanAskAldricWhereabouts(visitor);
                bool keepCard = stage == Conversation.CardReaction && !cardRefused;
                bool cardOption = stage == Conversation.Quest && !tokenVerified;
                bool noMission = stage == Conversation.Quest;
                bool requestFee = stage == Conversation.Enrollment && CanRequestIntakeFee;
                bool askMentor = stage == Conversation.Enrollment && MentorCanHelp;
                bool refuse = IsNewApplicant && !keepCard;
                bool compareReports = veyra && stage == Conversation.Quest && VeyraSignReady;
                bool nyxaArchive = nyxa && stage == Conversation.Quest && NyxaArchiveReady;
                int count = 2 + (keepCard || refuse || noMission ? 1 : 0) + (cardOption || requestFee ? 1 : 0) + (askMentor ? 1 : 0)
                    + (refusal ? 1 : 0) + (compareReports ? 1 : 0) + (nyxaArchive ? 1 : 0);
                if (askMissing) count++;
                if (secondJob) count++;
                BeginReplies(box,count);
                if (Reply(box,0,action))
                {
                    if (secondJob) OfferSecondJob(); else ContinueConversation();
                    return;
                }
                int row=1;
                if (secondJob && Reply(box,row++,"На сегодня всё. До встречи!")) { ContinueConversation(); return; }
                if (askMissing && Reply(box,row++,"Ирма сказала, вы пропали без вести. Что произошло?")) { AskAldricWhereabouts(); return; }
                if (refusal && Reply(box,row++,"Свериться с книгой.")) { OpenVisitorRecord(visitor); return; }
                if (compareReports && Reply(box,row++,"Посмотреть знак в донесениях."))
                {
                    OpenProfile();
                    veyraProfileNote = VeyraSign;
                    return;
                }
                if (nyxaArchive && Reply(box,row++,"Сверить номер с архивом."))
                {
                    OpenProfile();
                    nyxaProfileNote = NyxaArchiveRequest;
                    return;
                }
                if (cardOption && Reply(box,row++,CardOnCounter ? "Взять удостоверение." : "Попросить удостоверение."))
                {
                    if (CardOnCounter) InspectPresentedCard();
                    else TakeGuildToken(visitor);
                    return;
                }
                if (stage == Conversation.Promotion)
                {
                    if (Reply(box, row++, "Вернуться к разговору.")) { promotionOffered = false; ResetNovel(); }
                }
                else if (Reply(box,row++,stage==Conversation.Enrollment ? "Расспросить о заявителе." : "Расспросить о прошлом."))
                {
                    if (stage == Conversation.Enrollment) OpenIntakeInterview(); else OpenProfile();
                    return;
                }
                if (keepCard && Reply(box,row++,"Оставить удостоверение как есть.")) { misspelledCard=null; return; }
                if (requestFee && Reply(box,row++,"Запросить взнос · "+EnrollmentFee+" з.")) { RequestIntakeFee(); return; }
                if (askMentor && Reply(box,row++,"Попросить Ирму о помощи.")) { SetPanel(Panel.MentorHelp); return; }
                if (refuse && Reply(box,row++,"Отказать в приёме.")) { RefuseIntake(); return; }
                if (noMission && Reply(box,row,"Сейчас для вас нет заданий."))
                {
                    TellVisitorNoWork(visitor);
                    return;
                }
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private static void DrawPortrait(Rect box, Sprite sprite, float heightFraction = .58f)
        {
            Texture2D atlas = sprite.texture;
            Rect area = sprite.rect;
            if (sprite.name == GuildSlime.ArtName)
            {
                float scale = Mathf.Min((box.width - 12) / area.width, (box.height - 12) / area.height);
                Vector2 size = area.size * scale;
                var print = new Rect(box.center - size * .5f, size);
                var full = new Rect(area.x / atlas.width, area.y / atlas.height, area.width / atlas.width, area.height / atlas.height);
                GUI.DrawTextureWithTexCoords(print, atlas, full, true);
                return;
            }
            float t = box.width / box.height;
            if (sprite.name == "Nyxa") heightFraction = Mathf.Min(heightFraction, .35f);
            float cropHeight = Mathf.Min(area.height * heightFraction, area.width / t);
            float cropWidth = cropHeight * t;
            var uv = new Rect((area.center.x - cropWidth / 2) / atlas.width, (area.yMax - cropHeight - 1) / atlas.height,
                cropWidth / atlas.width, cropHeight / atlas.height);
            var inner = new Rect(box.x + 1, box.y + 1, box.width - 2, box.height - 2);
            GUI.DrawTextureWithTexCoords(inner, atlas, uv, true);
        }


        private void DrawClose(Rect panelBox)
        {
            if (Button(new Rect(panelBox.xMax - 41, panelBox.y + 16, 25, 25), "×"))
                SetPanel(Panel.None);
        }

        private bool BoundDialogueButton(Rect box, string text)
        {
            bool over = box.Contains(paperPointer);
            DrawBoundPanel(box, bindingArt, 12);
            if (over) Stroke(box, Gold);
            Label(box, text, center, 17, Ivory);
            return ClickNamedControl(text, over);
        }

        private bool Button(Rect box, string text)
        {
            DrawBoundPanel(box, bindingArt, 12);
            if (box.Contains(Event.current.mousePosition))
            {
                Fill(new Rect(box.x+2, box.y+2, box.width-4, box.height-4), new Color32(235, 176, 105, 46));
                Stroke(box, Gold);
            }
            center.fontSize = 16;
            buttonCaption.text = text;
            while (center.fontSize > 12 && center.CalcSize(buttonCaption).x > box.width - 10)
                center.fontSize--;
            Label(box, text, center, center.fontSize, Ivory);
            return GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        private void DrawNotice(float width, float height)
        {
            float noticeHeight = notice.IndexOf('\n') >= 0 ? 68 : 41;
            var box = new Rect(width - 396, IsNovelPanel ? 24 : height - noticeHeight - 25, 362, noticeHeight);
            Frame(box, false);
            Diamond(box.x + 19, box.center.y, 6, Gold);
            Label(new Rect(box.x + 32, box.y, box.width - 40, box.height), notice, caption, 17, Ivory);
        }
    }
}
