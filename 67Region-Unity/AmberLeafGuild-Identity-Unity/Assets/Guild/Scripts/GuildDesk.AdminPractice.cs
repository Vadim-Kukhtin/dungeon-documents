using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum AdminActivity { None, Shift, Arrival, Basket, Cipher }
        private AdminActivity adminActivity;
        private static bool returnToAdmin;
        private bool leavingPractice;
        private Visitor previewGuest;
        private const int BasketBallCount = 10;
        private int practiceThrows, practiceHits, practiceReady;
        private bool waitingForBob;
        private float bobReturnedAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPracticeMenu()
        {
            returnToAdmin = false;
            adminTab = AdminTab.Shifts;
            previewDay = 1;
        }

        private void ReturnToAdmin()
        {
            if (leavingPractice) return;
            leavingPractice = true;
            returnToAdmin = true;
            CaptureLook(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void StartPracticeShift(int day)
        {
            adminActivity = AdminActivity.Shift;
            BeginNarrativeWeek();
            BeginTutorial();
            if (day == 1) { RememberShiftOpening(); return; }

            // A later-day entry starts with the common story prerequisites from prior mornings.
            var tim = visitorById["Тим"];
            if (FindMember(tim.actor) == null) AddMember(tim,new GuildToken(109,GuildRank.F,tim.name));
            weekCast.timFeeCollected = true;
            paperStock = 4;
            RefreshPaperStack();
            openingRequestIndex = OpeningRequests.Length;
            foreach (int id in OpeningRequests)
                requestDecisions[id] = GuildSortingPaper.ForStamp(id) == null ? RequestDecision.Posted : RequestDecision.Discarded;
            signatureConfirmed = true;
            administratorInk.Add(new List<Vector2> { new(.33f,.65f), new(.43f,.24f), new(.41f,.62f), new(.50f,.38f), new(.49f,.60f), new(.68f,.50f) });
            signaturePointCount = administratorInk[0].Count;
            signatureInkLength = .55f;
            retraceSignature = true;
            bobFirstVisitDay = 1;
            if (day == 2) BookExpedition(bobVisitor,contractById[556],Supply.None,1,0,1,100);
            else
            {
                CreatureClipReceived = BobLanguageKnown = ElvishKnown = true;
                weekCast.aldrikFirstVisit = 2;
                week.aldricNews = day > 3;
                week.vane = day == 3 ? VaneStage.Broken : day == 4 ? VaneStage.Repaired : VaneStage.Delivered;
                completed.Add(contractById[556]);
                if (day > 3) { RegisterDailyRequests(new[] {557}); completed.Add(contractById[557]); }
            }
            week.paidDays = day-1;
            week.registrations = 1;
            reserve = EarnedWeekSalary;
            dayNumber = day-1;
            guildClosed = true;
            StartNewDay();
        }

        private void StartPracticeArrival(Visitor guest,int day)
        {
            adminActivity = AdminActivity.Arrival;
            if (!NarrativeWeek) BeginNarrativeWeek();
            previewGuest = guest;
            dayNumber = day;
            if (guest != null && day == 2 && IsBob(guest)) week.vane = VaneStage.BobSearching;
            if (day == 6)
            {
                BeginDayOff();
                CaptureLook(false);
                return;
            }
            SetPanel(Panel.None);
            look = Vector2.zero;
            if (guest != null) BeginPracticeGuest(guest);
            else
            {
                mentor.transform.position = outside.position;
                mentor.SetOpacity(0);
                mentor.gameObject.SetActive(true);
                tutorialStep = TutorialStep.Entering;
            }
            CaptureLook(false);
        }

        private void BeginPracticeGuest(Visitor guest)
        {
            tutorialStep = TutorialStep.Complete;
            visitors = new[] { guest.AtPeriod(DayPeriod.Morning) };
            ResetDayQueue();
            BeginArrival();
        }

        private void StartPracticeCipher(ClipLanguage language)
        {
            adminActivity = AdminActivity.Cipher;
            CreatureClipReceived = true;
            RollCipherStarts(Guid.NewGuid().GetHashCode());
            OpenCipherSphere(language);
        }

        private void StartPracticeBasket()
        {
            adminActivity = AdminActivity.Basket;
            practiceThrows = practiceHits = 0;
            waitingForBob = false;
            ClearLoosePapers();
            if (bobVisitor?.actor) bobVisitor.actor.gameObject.SetActive(false);
            SetPanel(Panel.None);
            for (int i=0;i<BasketBallCount;i++) AddLoosePaper(CounterPaperPosition(i),i);
            TakePracticeBall();
        }

        private void TakePracticeBall()
        {
            practiceReady = loosePapers.FindAll(paper => paper.slot >= 0).Count;
            var next = loosePapers.Find(paper => paper.slot >= 0);
            if (next != null) PickUpLoosePaper(next.prop.GetComponent<GuildStation>());
        }

        private void FinishPracticeThrow(bool hit)
        {
            practiceThrows++;
            if (hit) practiceHits++;
            TakePracticeBall();
            if (practiceReady != 0 || loosePapers.Count == 0) return;
            waitingForBob = true;
            bobReturnedAt = -1;
            look = Vector2.zero;
            BeginPracticeGuest(bobVisitor);
        }

        private bool UpdateAdminActivity()
        {
            if (adminActivity == AdminActivity.None) return false;
            if (leavingPractice) return true;
            if (Input.GetKeyDown(KeyCode.F8) || (adminActivity != AdminActivity.Shift && Input.GetKeyDown(KeyCode.Escape)))
            {
                ReturnToAdmin();
                return true;
            }
            if (adminActivity == AdminActivity.Arrival)
            {
                if (previewGuest == null)
                {
                    if (tutorialStep is TutorialStep.Entering or TutorialStep.Approaching) UpdateTutorialMotion(Time.deltaTime);
                    else mentorVelocity = Vector3.zero;
                }
                else if (dayNumber != 6 && queueStage != QueueStage.Ready) UpdateQueue(Time.deltaTime);
                else guestVelocity = Vector3.zero;
                return true;
            }
            if (adminActivity != AdminActivity.Basket || panel == Panel.PaperThrow) return false;
            if (waitingForBob)
            {
                if (queueStage != QueueStage.Ready) UpdateQueue(Time.deltaTime);
                else
                {
                    guestVelocity = Vector3.zero;
                    if (bobReturnedAt < 0) bobReturnedAt = Time.unscaledTime;
                    if (Time.unscaledTime - bobReturnedAt >= 1.2f)
                    {
                        waitingForBob = bobPaperLinePending = false;
                        TakePracticeBall();
                    }
                }
            }
            return true;
        }

        private void DrawAdminReturnHint(float width)
        {
            var rect = new Rect(width-228,adminActivity == AdminActivity.Shift ? 125 : 18,216,35);
            if (BoundDialogueButton(rect,"К админ-панели · F8")) ReturnToAdmin();
        }

        private bool DrawAdminActivity(float width,float height)
        {
            if (adminActivity == AdminActivity.Arrival)
            {
                var bar = new Rect((width-760)*.5f,height-90,760,68);
                Frame(bar,false);
                string name = previewGuest?.actor.DisplayName ?? MentorName;
                Label(new Rect(bar.x+20,bar.y+8,230,52),name,heading,28,Ivory);
                if (BoundDialogueButton(new Rect(bar.x+262,bar.y+12,222,44),"Повторить приход"))
                    StartPracticeArrival(previewGuest,dayNumber);
                if (BoundDialogueButton(new Rect(bar.x+500,bar.y+12,245,44),"К админ-панели")) ReturnToAdmin();
                return true;
            }
            if (adminActivity != AdminActivity.Basket) return false;
            var score = new Rect(22,18,362,53);
            Frame(score,false);
            Label(score,$"В запасе  {practiceReady}     В корзине  {practiceHits} / {BasketBallCount}",center,20,Ivory);
            DrawAdminReturnHint(width);
            if (panel == Panel.PaperThrow) return false;
            if (waitingForBob)
            {
                var message = new Rect((width-492)*.5f,height-94,492,56);
                Frame(message,false);
                Label(message,bobReturnedAt < 0 ? "Боб собирает бумагу" : "Боб вернул бумагу к стойке",center,23,Ivory);
            }
            else
            {
                var result = new Rect((width-540)*.5f,(height-260)*.5f,540,260);
                Frame(result,true);
                Label(new Rect(result.x+30,result.y+28,480,60),"Все десять в корзине!",center,35,Ink);
                Label(new Rect(result.x+30,result.y+100,480,42),"Всего бросков · "+practiceThrows,center,23,SoftInk);
                if (BoundDialogueButton(new Rect(result.x+24,result.y+178,236,48),"Ещё десять бросков")) StartPracticeBasket();
                if (BoundDialogueButton(new Rect(result.x+276,result.y+178,240,48),"К админ-панели")) ReturnToAdmin();
            }
            return true;
        }
    }
}
