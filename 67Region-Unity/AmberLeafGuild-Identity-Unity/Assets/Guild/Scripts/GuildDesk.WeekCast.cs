using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable]
        private sealed class WeekCastSave
        {
            public int aldrikFirstVisit;
            public bool timCleanupReported, timFeeCollected;
            public int timFeeSalaryDay;
            public bool aldrikDeferred, aldrikAskedAboutDisappearance;
            public bool compareArchive, compareDoubleCards, doubleCardsFiled, discussingDisappearance;
        }

        private WeekCastSave weekCast = new WeekCastSave();
        private GuildActor cleaningTim;
        private SpriteRenderer backgroundCleaner;
        private Texture2D oldCardFace;
        private string weekAldricReply;
        private int NarrativeAldricFirstVisit => weekCast.aldrikFirstVisit;
        private bool NarrativeAldricVerified => aldricVisitor?.actor && FindMember(aldricVisitor.actor) != null;
        private bool NarrativeAldricDeferred => weekCast.aldrikDeferred;
        private bool NarrativeAldricPermit => NarrativeWeek && (NarrativeAldricVerified || aldricOrdersOpen);

        private WeekCastSave CaptureWeekCast() => weekCast;
        private void RestoreWeekCast(WeekCastSave state) => weekCast = state ?? new WeekCastSave();

        private void InitWeekCast()
        {
            weekCast = new WeekCastSave();
            ApplyWeekCastProfiles();
            // №109 belongs to Tim even if the clerk registers someone else before him.
            nextTokenNumber = Mathf.Max(110, nextTokenNumber);
            foreach (Member member in registry)
            {
                if (member.actor.Profile.name != "Аурен") continue;
                member.name = "Аруен";
                member.token = new GuildToken(member.token.number, member.token.rank, member.name);
            }
        }

        private void ApplyWeekCastProfiles()
        {
            foreach (var pair in actorById)
            {
                AdventurerProfile profile = pair.Value.Profile;
                switch (pair.Key)
                {
                    case "Тим":
                        cleaningTim = pair.Value;
                        profile.stats = new AdventurerStats(2,5,0,6,3,6);
                        profile.role = "курьер";
                        break;
                    case "Аурен": pair.Value.DisplayName = "Аруен"; break;
                    case "Руна": profile.stats = new AdventurerStats(2,4,8,3,4,6); break;
                    case "Никса": profile.stats = new AdventurerStats(3,9,1,8,5,5); break;
                    case "Боб": profile.stats = new AdventurerStats(2,2,1,5,8,3); break;
                }
            }
            foreach (DaySchedule day in schedule)
            foreach (Visitor visitor in day.visits)
                if (visitor.actor.Profile.name == "Аурен")
                {
                    visitor.name = "Аруен";
                    visitor.cardComplaint = "Меня зовут Аруен. Пожалуйста, сверь имя с книгой.";
                }
                else if (visitor.actor.Profile.name == "Тим")
                {
                    visitor.role = "курьер";
                    visitor.enrollment = "Я хотел бы зарегистрироваться, но восьми золотых у меня пока нет.";
                }
        }

        private Vector3 TimCleaningSpot => guestSpot.position + new Vector3(2.1f, .015f, -2.1f);

        private bool HasIndoorCleaning => NarrativeWeek && cleaningTim &&
            outstanding.TryGetValue(cleaningTim, out Expedition trip) && NarrativeQuestNumber(trip.mission) == 1 &&
            (dayNumber == 1 || issuedToday.ContainsValue(trip.mission));

        private bool TimCleaningInHall => !guildClosed && HasIndoorCleaning && !cleaningTim.gameObject.activeSelf;
        private bool HeadsToCleaning(Visitor visitor) => WeekTim(visitor) && visits[activeVisitor] == VisitStatus.Issued &&
            issuedToday.TryGetValue(activeVisitor, out GuildMission job) && NarrativeQuestNumber(job) == 1;

        private bool WeekTim(Visitor visitor) => NarrativeWeek && visitor?.actor == cleaningTim && cleaningTim;
        private bool TimHasEarnedFee(Visitor visitor) => WeekTim(visitor) && weekCast.timCleanupReported;
        private bool TimFeeSponsored => weekCast.timFeeSalaryDay > 0 || WeekDialogueFlag("sponsor_tim_fee");
        private bool TimNeedsCleaning(Visitor visitor) => WeekTim(visitor) && !TimFeeSponsored &&
            !weekCast.timCleanupReported && !weekCast.timFeeCollected && FindMember(visitor.actor) != null &&
            !outstanding.ContainsKey(visitor.actor);

        private bool TimMayTake(Visitor visitor, GuildMission job) => !WeekTim(visitor) ||
            (NarrativeQuestNumber(job) == 1) == TimNeedsCleaning(visitor);

        private void CollectTimFee()
        {
            if (weekCast.timFeeCollected || weekCast.timFeeSalaryDay != 0) return;
            ReceiveGold(EnrollmentFee);
            weekCast.timFeeCollected = true;
        }

        private bool IsTimCleanupReport(Visitor visitor) => WeekTim(visitor) &&
            outstanding.TryGetValue(visitor.actor, out Expedition trip) && trip.resolved && NarrativeQuestNumber(trip.mission) == 1;

        private void DrawTimWaitingForWork(Visitor visitor, float width, float height)
        {
            Rect box = NovelBounds(width,height);
            DrawNovelLine(box, visitor.actor, "Удостоверение получил! Покажешь, где взять ведро?");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                bool irmaHere = mentor && mentor.gameObject.activeSelf && dayNumber == 1;
                BeginReplies(box,irmaHere ? 3 : 2);
                if (irmaHere && Reply(box,2,"Спросить совета у Ирмы.")) { SetPanel(Panel.MentorHelp); return; }
                if (Reply(box,0,"Предложить уборку зала за восемь золотых.")) { IssueTimCleaning(visitor); return; }
                if (Reply(box,1,"Подожди, я сначала разберусь за стойкой.")) { SetPanel(Panel.None); return; }
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private void PoseTimCleaning()
        {
            if (!TimCleaningInHall)
            {
                if (backgroundCleaner && backgroundCleaner.gameObject.activeSelf) backgroundCleaner.gameObject.SetActive(false);
                return;
            }
            if (!backgroundCleaner)
            {
                var figure = new GameObject("Тим убирает зал").transform;
                figure.SetParent(guestSpot.parent, false);
                backgroundCleaner = figure.gameObject.AddComponent<SpriteRenderer>();
                backgroundCleaner.sprite = Resources.Load<Sprite>("Guild/TimCleaning");
                backgroundCleaner.sharedMaterial = cleaningTim.GetComponentInChildren<SpriteRenderer>(true).sharedMaterial;
                float scale = cleaningTim.Height * .91f / backgroundCleaner.sprite.bounds.size.y;
                figure.localScale = Vector3.one * scale;
            }
            backgroundCleaner.gameObject.SetActive(true);
            var pose = backgroundCleaner.transform;
            float stroke = Mathf.Sin(Time.time * 1.58f);
            pose.position = TimCleaningSpot + Vector3.right * (.045f * stroke);
            Vector3 facing = pose.position - view.transform.position;
            facing.y = 0;
            pose.rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(0, stroke * 3f, 0);
            backgroundCleaner.color = daylight.PaperTint;
        }

        private void BeginNarrativeAldricCheck()
        {
            if (!NarrativeWeek || !AtCounter || !IsAldric(visitors[activeVisitor]) || NarrativeAldricVerified) return;
            ReclaimPresentedCard();
            weekCast.compareArchive = true;
            OpenAldricRecord();
        }

        private void DeferNarrativeAldric()
        {
            if (!AtCounter || !IsAldric(visitors[activeVisitor])) return;
            weekCast.aldrikDeferred = true;
            DismissWithoutMission();
        }

        private void DrawArchiveVerification(Rect bar)
        {
            DrawBoundPanel(bar,bindingArt,18);
            Label(new Rect(bar.x+17,bar.y+4,bar.width-465,44),
                "Альдрик Вальд · ранг A · последнее поручение «Чёрный собор»",body,16,Ivory);
            bool match = registerSpreadOpen && CurrentRegisterPage != null && CurrentRegisterPage == AldricOldRecord;
            if (ActionButton(new Rect(bar.xMax-435,bar.y+8,265,36),"Восстановить запись · 8 з.",match,SignedGreen))
                RestoreAldricRecord();
            else if (Button(new Rect(bar.xMax-160,bar.y+8,150,36),"К разговору"))
            {
                weekCast.compareArchive = false;
                LeaveRegister();
            }
        }

        private void RestoreAldricRecord()
        {
            if (!NarrativeWeek || !weekCast.compareArchive || !AtCounter || !IsAldric(visitors[activeVisitor]) ||
                NarrativeAldricVerified || !registerSpreadOpen || CurrentRegisterPage == null || CurrentRegisterPage != AldricOldRecord) return;
            weekCast.compareArchive = false;
            var token = new GuildToken(nextTokenNumber++,GuildRank.A,AldricName);
            AddMember(aldricVisitor,token);
            ReceiveGold(EnrollmentFee);
            campaignNews.Add(("День "+dayNumber+" · Восстановлена регистрация · "+AldricName+
                " · архив №73 · новое удостоверение №"+token.number+" · 8 з.",null));
            EarnAchievement("Опять потерял");
            weekAldricReply = "Я столько за регистрацию уже заплатил, что мог бы купить собственную гильдию.";
            SelectRegisterRank(GuildRank.A,FindMember(aldricVisitor.actor));
            LeaveRegister();
        }

        private bool CanAskAldricWhereabouts(Visitor visitor) => WeekAldricNewsHeard && IsAldric(visitor) && !weekCast.aldrikAskedAboutDisappearance;

        private void AskAldricWhereabouts()
        {
            weekCast.aldrikAskedAboutDisappearance = weekCast.discussingDisappearance = true;
        }

        private void DrawAldricWhereabouts(Visitor visitor,float width,float height)
        {
            Rect box = NovelBounds(width,height);
            DrawNovelLine(box,visitor.actor,"В Чёрном соборе прошло три дня. Когда я выбрался, оказалось, что здесь меня не было пятьдесят три года. Я сам ещё пытаюсь понять, как это вышло.");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box,1);
                if (Reply(box,0,"Вернуться к делу.")) weekCast.discussingDisappearance = false;
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private void DrawWeekAldric(Visitor visitor,float width,float height)
        {
            Rect box = NovelBounds(width,height);
            bool verified = NarrativeAldricVerified;
            string answer = weekAldricReply ?? (verified ? "С документами теперь всё в порядке. Есть работа?" :
                "В книге я Альдрик Вальд. Последнее поручение — Чёрный собор.");
            DrawNovelLine(box,visitor.actor,answer);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                bool askMissing = CanAskAldricWhereabouts(visitor);
                bool cards = weekCast.doubleCardsFiled;
                int row = 0;
                BeginReplies(box, 3 + (askMissing ? 1 : 0) + (cards ? 1 : 0));
                if (!verified && Reply(box,row++,"Сверить архив и восстановить запись · 8 з.")) { BeginNarrativeAldricCheck(); return; }
                if (verified && Reply(box,row++,CardOnCounter ? "Взять удостоверение." : "Попросить удостоверение."))
                {
                    if (CardOnCounter) InspectPresentedCard(); else TakeGuildToken(visitor);
                    return;
                }
                if (Reply(box,row++,verified ? "Подобрать задание." : "Разрешить взять задание без удостоверения.")) { OpenAldricOrders(); return; }
                if (askMissing && Reply(box,row++,"Ирма сказала, вы пропали без вести. Что произошло?"))
                {
                    AskAldricWhereabouts();
                    return;
                }
                if (cards && Reply(box,row++,"Ещё раз посмотреть оба удостоверения.")) { OpenNarrativeDoubleCards(); return; }
                if (Reply(box,row,verified ? "Сегодня поручений нет." : "В следующий раз принеси удостоверение."))
                {
                    if (verified) DismissWithoutMission(); else DeferNarrativeAldric();
                    return;
                }
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private void OpenNarrativeDoubleCards()
        {
            if (!NarrativeWeek || dayNumber != 5 || !AtCounter || !IsAldric(visitors[activeVisitor])) return;
            weekCast.compareDoubleCards = true;
            SetPanel(Panel.Visitor);
        }

        private void DrawNarrativeDoubleCards(float width,float height)
        {
            Fill(new Rect(0,0,width,height),new Color32(34,22,19,186));
            if (!oldCardFace) oldCardFace = Resources.Load<Texture2D>("Guild/Cards/FaceA");
            float w = Mathf.Min(width*.43f,490f), h = w*.618f;
            float top = (height-h)*.5f;
            for (int i=0;i<2;i++)
            {
                var card = new Rect(width*.5f + (i==0 ? -w-13 : 13),top,w,h);
                Label(new Rect(card.x,card.y-52,w,42),i==0 ? "Удостоверение Альдрика" : "Удостоверение с могилы",heading,26,Ivory);
                Color previous = GUI.color;
                GUI.color = i==0 ? Color.white : new Color(.73f,.59f,.46f);
                GUI.DrawTexture(card,oldCardFace);
                Rect photo = new Rect(card.x+w*.082f,top+h*.245f,w*.245f,h*.54f);
                DrawPortrait(photo,aldricVisitor.actor.Portrait);
                GUI.color = previous;
                Label(new Rect(card.x+w*.40f,top+h*.35f,w*.54f,h*.23f),AldricName,heading,26,Ink);
                Label(new Rect(card.x+w*.50f,top+h*.64f,w*.37f,h*.15f),"№ 73",body,21,Ink);
                DrawPrintedAutograph(new Rect(card.x+w*.68f,top+h*.76f,w*.24f,h*.16f),AldricName,muted:i==1);
            }
            if (Button(new Rect((width-265)*.5f,top+h+23,265,42),"Вернуться к разговору")) FileNarrativeDoubleCards();
        }

        private void FileNarrativeDoubleCards()
        {
            if (!weekCast.compareDoubleCards) return;
            weekCast.compareDoubleCards = false;
            if (weekCast.doubleCardsFiled) return;
            weekCast.doubleCardsFiled = true;
            MarkWeekDialogue("double_identity_revealed");
            EarnAchievement("Двойник");
            campaignNews.Add(("День 5 · Черновик поручения Альдрика Вальда · Поиск человека с удостоверением №73. Отложено до следующей рабочей недели.",null));
        }
    }
}
