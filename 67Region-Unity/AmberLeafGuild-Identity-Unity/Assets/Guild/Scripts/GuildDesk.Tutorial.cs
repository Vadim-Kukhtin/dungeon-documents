using UnityEngine;
using UnityEngine.Serialization;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum TutorialStep { Complete, Entering, Approaching, Welcome, Signing, Briefing, Reviewing, Supplies, Signed, SteppingAside, MorningBriefing, SupplyOrder, Leaving, OpeningFarewell, ShopIntroduction, FirstDayFarewell }
        private const string MentorName = "Ирма";
        private const string SignedGreeting = "У дверей уже ждёт новичок. Скажи, когда его впустить.";
        private const string FirstOpeningWish = "Открываю. Приглашай посетителя к стойке. Если понадобится помощь, я рядом.";
        private const string FirstDayGoodbye = "Ну что, оставляю стойку тебе. Удачи с первой сменой! До завтра.";
        private const string OpeningWish = "Открываю гильдию. Хорошего тебе дня и удачной смены!";
        private const string RequestBriefing = "Вот заявки на сегодня. У меня простой алгоритм проверки. Сначала читаю, чего хочет заказчик, потом решаю, кому работа по силам. Подходящие повесь на доску, сомнительные отложи.";
        private const string ShopIntroduction = "Если гильдии что-то понадобится, закажи у меня. Выберешь товар в каталоге, а я его принесу.";
        private const string ShopBriefing = "Держи четыре золотых. Закажи пачку бланков — на каждого новичка нужен свой лист.";
        private const string IrmaElvishGreeting = "Мара рэ!";
        private const string IrmaElvishTranslation = "Добрый день! Слышишь? Теперь клипса запомнила эльфийский. С другими языками поступай так же.";
        private const string MorningGreeting = "Доброе утро. Я принесла три новые заявки. Давай разберём их, пока посетители ждут у дверей.";
        private const string OpeningReminder = "На столе ещё есть заявки. Разберём их и откроем гильдию.";
        private static readonly string[] IntroLines =
        {
            "Новенькая? Я Ирма. Добро пожаловать в гильдию!",
            "Вот твой договор. Подпиши, и я покажу тебе стойку."
        };

        [FormerlySerializedAs("guildMaster"), SerializeField] private GuildActor mentor;
        private TutorialStep tutorialStep;
        private int introLine;
        private Vector3 mentorVelocity;
        private string GuildOpeningLine => dayNumber == 1 ? FirstOpeningWish : OpeningWish;
        private bool TrainingInProgress => tutorialStep != TutorialStep.Complete && (dayNumber > 1 || tutorialStep != TutorialStep.Leaving)
            || (!mentor && !signatureConfirmed);
        private int bobFirstVisitDay;
        private bool CreatureClipReceived { get; set; }
        private bool BobLanguageKnown { get; set; }
        private bool CanTuneBobClip => CanTuneVisitorClip && VisitorClipLanguage == ClipLanguage.Bob;
        private const string IrmaDayQuestion = "Как вчера прошёл день? Кто к тебе заходил?";
        private const string TellIrmaAboutBob = "Приходил слизень. Он что-то говорил, а я его не поняла.";
        private bool toldIrmaAboutBob;
        private bool irmaElvishLesson;
        private bool CanTuneIrmaClip => CreatureClipReceived && !ElvishKnown && irmaElvishLesson &&
            panel == Panel.Tutorial && tutorialStep == TutorialStep.MorningBriefing;
        private bool CreatureClipDue => bobFirstVisitDay > 0 && dayNumber > bobFirstVisitDay && !CreatureClipReceived;

        private void RememberBobVisit(Visitor visitor)
        {
            if (bobFirstVisitDay == 0 && IsBob(visitor)) bobFirstVisitDay = dayNumber;
        }

        private void ReceiveCreatureClip()
        {
            if (panel != Panel.Tutorial || tutorialStep != TutorialStep.MorningBriefing || !CreatureClipDue || !toldIrmaAboutBob) return;
            CreatureClipReceived = true;
            StartIrmaElvishLesson();
        }

        private void StartIrmaElvishLesson()
        {
            irmaElvishLesson = true;
            ResetNovel();
        }

        private void EndIrmaElvishLesson()
        {
            irmaElvishLesson = false;
            ResetNovel();
        }

        private Vector3 MentorSidePosition => guestSpot.position + new Vector3(1.42f, 0, -.63f);
        private bool MentorOpeningGuild => tutorialStep is TutorialStep.OpeningFarewell or TutorialStep.SteppingAside or TutorialStep.Leaving;
        private bool TutorialConversation => tutorialStep is TutorialStep.Welcome or TutorialStep.Briefing or TutorialStep.Supplies
            or TutorialStep.SupplyOrder or TutorialStep.Signed or TutorialStep.Reviewing or TutorialStep.MorningBriefing or TutorialStep.OpeningFarewell
            or TutorialStep.ShopIntroduction or TutorialStep.FirstDayFarewell;
        private bool MentorCanHelp => mentor && mentor.gameObject.activeSelf && tutorialStep == TutorialStep.Complete
            && dayNumber == 1 && IsNewApplicant && (activeVisitor == 0 || NarrativeWeek && WeekTim(visitors[activeVisitor]));

        private void BeginTutorial()
        {
            goldGains.Clear();
            ResetAchievementPopups(false);
            reportNotices.Clear();
            bobFirstVisitDay = 0;
            toldIrmaAboutBob = false;
            irmaElvishLesson = false;
            CreatureClipReceived = false;
            BobLanguageKnown = false;
            ElvishKnown = false;
            InfernalKnown = false;
            RollCipherStarts(System.Guid.NewGuid().GetHashCode());
            orbHintSeen = false;
            applicationGuideSeen = false;
            learnedCardRegister = false;
            applicationGuidePage = -1;
            introLine = 0;
            shopLine = null;
            requestDecisions.Clear();
            postedRequestOrder.Clear();
            if (NarrativeWeek)
                foreach (int stamp in new[] { 503, 504, 508, 556 }) requestDecisions[stamp] = RequestDecision.Posted;
            paperStock = 0;
            RefreshPaperStack();
            RefreshMissionOfficeBoard();
            if (mentor == null)
            {
                ChangeReserve(PaperPackPrice);
                SetPanel(Panel.Signature);
                return;
            }
            mentor.transform.position = outside.position;
            mentor.gameObject.SetActive(true);
            mentor.SetOpacity(0);
            tutorialStep = TutorialStep.Entering;
            SetPanel(Panel.Tutorial);
        }

        private void UpdateTutorialMotion(float deltaTime)
        {
            mentorVelocity = Vector3.zero;
            switch (tutorialStep)
            {
                case TutorialStep.Entering:
                    if (MoveMentor(threshold.position, deltaTime))
                        tutorialStep = TutorialStep.Approaching;
                    mentor.SetOpacity(CourtyardOpacity(mentor.transform.position));
                    break;
                case TutorialStep.Approaching:
                    mentor.SetOpacity(1);
                    if (MoveMentor(guestSpot.position, deltaTime))
                    {
                        if (dayNumber > 1)
                        {
                            if (adminActivity != AdminActivity.Arrival) DeliverMorningRequests();
                            tutorialStep = TutorialStep.MorningBriefing;
                        }
                        else tutorialStep = TutorialStep.Welcome;
                    }
                    break;
                case TutorialStep.OpeningFarewell when panel == Panel.None:
                    if (!npcSpeech.Speaking(MentorName, GuildOpeningLine)) tutorialStep = TutorialStep.SteppingAside;
                    break;
                case TutorialStep.SteppingAside:
                    if (dayNumber == 1)
                    {
                        if (MoveMentor(MentorSidePosition, deltaTime))
                        {
                            tutorialStep = TutorialStep.Complete;
                            SetPanel(Panel.None);
                        }
                    }
                    else if (MoveMentor(exitLane.position, deltaTime)) tutorialStep = TutorialStep.Leaving;
                    break;
                case TutorialStep.Leaving:
                    bool outsideHall = MoveMentor(outside.position, deltaTime);
                    mentor.SetOpacity(CourtyardOpacity(mentor.transform.position));
                    if (outsideHall)
                    {
                        mentor.gameObject.SetActive(false);
                        tutorialStep = TutorialStep.Complete;
                        SignClosedLedgerPage();
                        if (panel == Panel.Tutorial) SetPanel(Panel.None);
                    }
                    break;
            }
        }

        private void ExplainStarterOrder()
        {
            if (tutorialStep != TutorialStep.ShopIntroduction || panel != Panel.Tutorial) return;
            ChangeReserve(PaperPackPrice);
            tutorialStep = TutorialStep.Supplies;
            ResetNovel();
        }

        private void BeginTimFarewell(Visitor visitor)
        {
            if (dayNumber == 1 && !guildClosed && Tim(visitor) && tutorialStep == TutorialStep.Complete &&
                mentor && mentor.gameObject.activeSelf)
                tutorialStep = TutorialStep.FirstDayFarewell;
        }

        private void LeaveAfterFirstVisitor()
        {
            if (tutorialStep != TutorialStep.FirstDayFarewell) return;
            tutorialStep = TutorialStep.Leaving;
            SetPanel(Panel.None, keepVoice: true);
        }

        private bool MoveMentor(Vector3 destination, float deltaTime)
        {
            Vector3 visitorVelocity = guestVelocity;
            bool arrived = MoveGuest(mentor, destination, deltaTime);
            mentorVelocity = guestVelocity;
            guestVelocity = visitorVelocity;
            return arrived;
        }

        private Texture2D creatureClipArt;

        private void DrawCreatureClipGift(Rect box)
        {
            if (Event.current.type != EventType.Repaint) return;
            creatureClipArt ??= Resources.Load<Texture2D>("Guild/UI/CreatureClip");
            if (creatureClipArt == null) return;
            const float size = 172f;
            var rect = new Rect(box.x + box.width * .23f, box.y - size * .72f, size, size);
            GUI.DrawTexture(rect, creatureClipArt, ScaleMode.ScaleToFit, true);
        }

        private void DrawTutorial(float width, float height)
        {
            if (!TutorialConversation)
            {
                var status = new Rect((width - 361) * .5f, height - 139, 361, 43);
                Frame(status, false);
                string text = tutorialStep == TutorialStep.Leaving ? "Ирма выходит из зала" :
                    tutorialStep == TutorialStep.SteppingAside ? "Гильдия открывается" : "Ирма подходит к стойке";
                Label(status, text, center, 16, Ivory);
                return;
            }

            Rect box = NovelBounds(width, height);
            if (NarrativeWeek && tutorialStep == TutorialStep.Welcome)
            {
                DrawWeekScene(box, "D1_01", mentor, () => { tutorialStep = TutorialStep.Signing; SetPanel(Panel.Signature); });
                return;
            }
            if (tutorialStep == TutorialStep.FirstDayFarewell)
            {
                DrawNovelLine(box, mentor, FirstDayGoodbye);
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                BeginReplies(box, 1);
                if (Reply(box, 0, "До завтра, Ирма.") || (Event.current.type == EventType.Repaint && PageAdvanceReady &&
                    Time.time - pageBegan >= PageText.Length / LettersPerSecond + 1.25f))
                    LeaveAfterFirstVisitor();
                return;
            }
            if (tutorialStep == TutorialStep.OpeningFarewell)
            {
                DrawNovelLine(box, mentor, GuildOpeningLine);
                if (Event.current.type == EventType.Repaint && PageAdvanceReady &&
                    Time.time - pageBegan >= GuildOpeningLine.Length / LettersPerSecond + .5f)
                    tutorialStep = TutorialStep.SteppingAside;
                return;
            }
            if (tutorialStep == TutorialStep.MorningBriefing && DueReportNotice != null)
            {
                DrawNovelLine(box, mentor, DueReportNotice.line);
                if (NovelClose(box)) { StepBackFromInteraction(); return; }
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                BeginReplies(box, 1);
                if (Reply(box, 0, "Понятно.")) AcknowledgeReportNotice();
                return;
            }
            if (tutorialStep == TutorialStep.MorningBriefing && CreatureClipDue)
            {
                DrawNovelLine(box, mentor, toldIrmaAboutBob
                    ? "А, это Боб! Держи клипсу. Это дешифратор. Я скажу пару слов по-эльфийски, а ты поворачивай сферу, пока не увидишь перевод."
                    : IrmaDayQuestion);
                if (toldIrmaAboutBob) DrawCreatureClipGift(box);
                if (NovelClose(box)) { StepBackFromInteraction(); return; }
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                BeginReplies(box, 1);
                if (toldIrmaAboutBob)
                {
                    if (Reply(box, 0, "Надеть клипсу.")) ReceiveCreatureClip();
                }
                else if (Reply(box, 0, TellIrmaAboutBob))
                {
                    toldIrmaAboutBob = true;
                    ResetNovel();
                }
                return;
            }
            if (tutorialStep == TutorialStep.MorningBriefing && irmaElvishLesson)
            {
                DrawNovelLine(box, mentor, ElvishKnown ? IrmaElvishTranslation : IrmaElvishGreeting);
                if (NovelClose(box)) { StepBackFromInteraction(); return; }
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                if (ElvishKnown)
                {
                    BeginReplies(box, 1);
                    if (Reply(box, 0, "К заявкам.")) EndIrmaElvishLesson();
                }
                else
                {
                    BeginReplies(box, 2);
                    if (Reply(box, 0, "Настроить клипсу.")) BeginClipCipher(ClipLanguage.Elvish);
                    else if (Reply(box, 1, "Вернёмся к заявкам.")) EndIrmaElvishLesson();
                }
                return;
            }
            if (shopLine != null)
            {
                DrawNovelLine(box, mentor, shopLine);
                DrawNovelReader(box);
                if (Event.current.type == EventType.Repaint && PageAdvanceReady && novelPage + 1 == novelPages.Length &&
                    Time.time - pageBegan >= PageText.Length / LettersPerSecond + .45f)
                    OpenPaperShop();
                return;
            }
            if (DrawIrmaVaneHandoff(box)) return;
            if (openingReminder || tutorialStep == TutorialStep.Reviewing)
            {
                DrawNovelLine(box, mentor, openingReminder ? OpeningReminder :
                    "Подходящие заказы вешай на доску, а сомнительные можешь отложить на полку или выбросить. Стопка подождёт.");
                DrawNovelReader(box);
                if (ChoicesReady)
                {
                    BeginReplies(box, openingReminder ? 2 : 3);
                    if (Reply(box, 0, openingReminder ? "Разобрать заявки." : "Продолжить разбор.")) { FinishMorningBriefing(true); return; }
                    if (Reply(box, 1, "К стойке.")) { SetPanel(Panel.None); return; }
                    if (!openingReminder && Reply(box, 2, "Открыть гильдию.")) FinishMorningBriefing(false);
                }
                return;
            }
            if (tutorialStep == TutorialStep.MorningBriefing)
            {
                DrawNovelLine(box, mentor, MorningDeliveryLine());
                if (NovelClose(box)) { StepBackFromInteraction(); return; }
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                int shopIndex = incomingRequests.Count > 0 ? 1 : 0;
                bool canPractice = CreatureClipReceived && !ElvishKnown;
                BeginReplies(box, shopIndex + (canPractice ? 3 : 2));
                if (shopIndex == 1 && Reply(box, 0, "Разобрать заявки.")) { FinishMorningBriefing(true); return; }
                if (Reply(box, shopIndex, "Магазин")) { RequestPaperShop(); return; }
                if (Reply(box, shopIndex + 1, "Открыть гильдию.")) { FinishMorningBriefing(false); return; }
                if (canPractice && Reply(box, shopIndex + 2, "Попробовать клипсу на эльфийском.")) StartIrmaElvishLesson();
                return;
            }
            if (tutorialStep == TutorialStep.ShopIntroduction)
            {
                DrawNovelLine(box, mentor, ShopIntroduction);
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                BeginReplies(box, 1);
                if (Reply(box, 0, "Что заказать сначала?")) ExplainStarterOrder();
                return;
            }
            if (tutorialStep is TutorialStep.Supplies or TutorialStep.SupplyOrder)
            {
                DrawNovelLine(box, mentor, tutorialStep == TutorialStep.Supplies ? ShopBriefing :
                    "На полке пока пусто. Когда будешь готова, я снова покажу тебе каталог.", pageLength: 230);
                DrawNovelReader(box);
                if (!ChoicesReady) return;
                BeginReplies(box, 1);
                if (Reply(box, 0, "Магазин")) RequestPaperShop();
                return;
            }
            bool signed = tutorialStep == TutorialStep.Signed;
            bool briefing = tutorialStep == TutorialStep.Briefing;
            int lineIndex = Mathf.Clamp(introLine, 0, IntroLines.Length - 1);
            bool contract = tutorialStep == TutorialStep.Welcome && lineIndex == IntroLines.Length - 1;
            string line = signed ? SignedGreeting : briefing ? RequestBriefing : IntroLines[lineIndex];
            DrawNovelLine(box, mentor, line, pageLength: 230);
            DrawNovelReader(box);
            if (!ChoicesReady) return;
            if (signed)
            {
                BeginReplies(box, 2);
                if (Reply(box, 0, "К стойке.")) { SetPanel(Panel.None); return; }
                if (Reply(box, 1, "Открыть гильдию.")) FinishMorningBriefing(false);
                return;
            }
            BeginReplies(box, 1);
            if (!Reply(box, 0, briefing ? "Проверить задания" : contract ? "Подписать договор" : "Дальше")) return;
            if (briefing) BeginOpeningRequestReview();
            else if (contract)
            {
                tutorialStep = TutorialStep.Signing;
                SetPanel(Panel.Signature);
            }
            else introLine++;
        }

        private void DrawMentorHelp(float width, float height)
        {
            Rect box = NovelBounds(width, height);
            DrawNovelLine(box, mentor,
                WeekTim(visitors[activeVisitor]) && TimFeeSponsored ?
                    (FindMember(visitors[activeVisitor].actor) == null ? "Заполни бланк и выдай Тиму удостоверение. Его взнос я запишу на тебя." :
                    "Взнос оплачен. Можешь подобрать Тиму поручение на доске или отпустить его до завтра.") :
                TimNeedsCleaning(visitors[activeVisitor]) ? "Теперь предложи Тиму уборку. Когда он вернётся, его заработок пойдёт на взнос." :
                WeekTim(visitors[activeVisitor]) ? "Расспроси Тима, заполни бланк и выдай удостоверение. Взнос можно отложить: Тим заработает его уборкой зала." :
                "Расспроси его и возьми бланк с полки под стойкой. Обведи сферу мышью, чтобы узнать стихии, и зажми кнопку шестигранника, пока не загорятся показания по всем шести осям. Перенеси их на лист. Когда всё заполнишь, попроси взнос. Если решишь принять новичка, подпиши заявление.");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box, 1);
                if (Reply(box, 0, "К заявителю.")) { SetPanel(Panel.Visitor); return; }
            }
            if (NovelClose(box)) SetPanel(Panel.Visitor);
        }
    }
}
