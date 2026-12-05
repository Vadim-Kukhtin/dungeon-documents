using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum CardPurpose { Enrollment, Promotion, Replacement }
        private enum Conversation { Enrollment, EnrollmentCard, Quest, Report, Promotion, CardReaction, Done, NyxaRank, Aldric, IntakeRefund }
        private const int EnrollmentFee = 8;

        private readonly struct GuildToken
        {
            public readonly int number;
            public readonly GuildRank rank;
            public readonly string name;

            public GuildToken(int number, GuildRank rank, string name)
            {
                this.number = number;
                this.rank = rank;
                this.name = name;
            }
        }

        private sealed class Member
        {
            public GuildActor actor;
            public string name;
            public GuildToken token;
            public bool historical;
        }

        private readonly List<Member> registry = new List<Member>();
        private int nextTokenNumber = 101;
        private int totalRegistered;
        private int totalReports;
        private bool greeted;
        private bool tokenVerified;
        private bool returnToVisitor;
        private GuildToken? heldToken;
        private bool cardReplyPending;
        private float cardReplyReadAt;
        private bool learnedCardRegister;
        private CardPurpose? writingPurpose;
        private GuildRank writingRank;
        private int writingNumber;
        private string inscription;
        private GuildToken? misspelledCard;
        private bool cardRefused;
        private string bookFeedback;

        private bool AtCounter => queueStage == QueueStage.Ready && !guildClosed;
        private bool InServicePanel => panel == Panel.Cover || panel == Panel.Visitor || panel == Panel.Enrollment || panel == Panel.Missions
            || panel == Panel.Profile || panel == Panel.MentorHelp || panel == Panel.MissionReview || panel == Panel.RequestBoard || panel == Panel.PaperThrow || panel is Panel.PaperShop or Panel.RavenShop
            || panel == Panel.MissionOutcome || panel == Panel.Signature || panel == Panel.ClipCipher
            || panel == Panel.Application || panel == Panel.PaperSupply || panel == Panel.IntakeInterview || panel == Panel.IntakeOrb || panel == Panel.IntakeHex || panel == Panel.Tutorial || panel == Panel.ContractCopy
            || panel == Panel.CounterCase || panel == Panel.Proof || panel == Panel.QuestReceipt
            || (panel == Panel.Registry && returnToVisitor);
        private bool LookingAtBook
        {
            get
            {
                Vector3 point = view.WorldToViewportPoint(registryPoint.position);
                return displayLook.x > 24f && point.z > 0f && Mathf.Abs(point.x - .5f) < .27f
                    && Mathf.Abs(point.y - .5f) < .29f;
            }
        }

        private void SeedRegistry()
        {
            foreach (DaySchedule day in schedule)
            foreach (Visitor visitor in day.visits)
            {
                if (visitor.startsRegistered && FindMember(visitor.actor) == null)
                    AddMember(visitor, new GuildToken(nextTokenNumber++, visitor.initialRank, visitor.name));
            }
            SeedBob();
            SeedVeyra();
            SeedAldricHistory();
        }

        private Member FindMember(GuildActor actor) => registry.Find(member => member.actor == actor && !member.historical);

        private void AddMember(Visitor visitor, GuildToken token)
        {
            registry.Add(new Member { actor = visitor.actor, name = visitor.name, token = token });
        }

        private Conversation CurrentConversation(Visitor visitor)
        {
            if (intakeRefundPending) return Conversation.IntakeRefund;
            if (misspelledCard.HasValue) return Conversation.CardReaction;
            Member member = FindMember(visitor.actor);
            if (promotionOffered && CanPromote(member)) return Conversation.Promotion;
            if (IsServed(visits[activeVisitor])) return Conversation.Done;
            if (outstanding.TryGetValue(visitor.actor, out Expedition expedition) && expedition.resolved) return Conversation.Report;
            if (IsAldric(visitor)) return Conversation.Aldric;
            if (IsFang(visitor)) return Conversation.Quest;
            if (member != null && IsNyxa(visitor) && nyxaRankTalk) return Conversation.NyxaRank;
            if (member != null) return Conversation.Quest;
            return approvedApplications.ContainsKey(visitor.actor) ? Conversation.EnrollmentCard : Conversation.Enrollment;
        }

        private static bool IsServed(VisitStatus status) => status == VisitStatus.Issued || status == VisitStatus.Reported;

        private void GreetVisitor()
        {
            if (!AtCounter) return;
            greeted = true;
            if (bobPaperLinePending)
            {
                look = Vector2.zero;
                SetPanel(Panel.Visitor);
                return;
            }
            if (NarrativeWeek && NarrativeAldricFirstVisit == 0 && IsAldric(visitors[activeVisitor])) weekCast.aldrikFirstVisit = dayNumber;
            ShowVeyraMap(visitors[activeVisitor]);
            look = Vector2.zero;
            if (outstanding.TryGetValue(visitors[activeVisitor].actor, out Expedition expedition)
                && expedition.resolved && !expedition.outcomeShown && !expedition.ProofPending && !expedition.mission.OralReport)
                OpenMissionOutcome(expedition, Panel.Visitor);
            else
                SetPanel(Panel.Visitor);
        }

        private void ContinueConversation()
        {
            if (!AtCounter) return;
            if (bobPaperLinePending) return;
            Visitor visitor = visitors[activeVisitor];
            switch (CurrentConversation(visitor))
            {
                case Conversation.Enrollment:
                    BeginApplication(visitor);
                    break;
                case Conversation.EnrollmentCard:
                    BeginCardIssue(CardPurpose.Enrollment);
                    break;
                case Conversation.Quest:
                    OpenMissions();
                    break;
                case Conversation.NyxaRank:
                    AnswerNyxaRank(false);
                    break;
                case Conversation.Report:
                    if (outstanding[visitor.actor].ReceiptPending) OpenQuestReceipt();
                    else if (outstanding[visitor.actor].ItemProofPending) OpenProof();
                    else AcceptReport(visitor);
                    break;
                case Conversation.Promotion:
                    BeginCardIssue(CardPurpose.Promotion);
                    break;
                case Conversation.CardReaction:
                    CardPurpose retry = cardRefused ? writingPurpose.Value : CardPurpose.Replacement;
                    ReviewCardName(retry);
                    break;
                case Conversation.Done:
                    SetPanel(Panel.None);
                    break;
            }
        }

        private void TurnToRegister(Panel next, GuildStation focus = null)
        {
            if (next == Panel.Registry)
            {
                if (heldToken.HasValue && cardPlace == CardPlace.Hand) learnedCardRegister = true;
                if (panel != Panel.Registry) SetRegisterSpread(false);
                OpenRegisterPages();
                if (heldToken.HasValue && cardPlace == CardPlace.Table) identity.gameObject.SetActive(false);
                focus ??= registryPoint.GetComponent<GuildStation>();
            }
            returnToVisitor = AtCounter && greeted;
            look = new Vector2(62f, 19f);
            SetPanel(next,focus);
        }

        private void TakeGuildToken(Visitor visitor, bool announce = true)
        {
            if (heldToken.HasValue || PresentedTokenFor(visitor) is not GuildToken token) return;
            heldToken = token;
            cardReplyPending = announce;
            cardReplyReadAt = -1;
            bookFeedback = null;
            OpenPhysicalCard(token,false);
            PlayCardHandle();
        }

        private void ReclaimPresentedCard()
        {
            if (!heldToken.HasValue) return;
            heldToken = null;
            StopPhysicalCard();
            PlayCardHandle();
        }

        private void LeaveRegister()
        {
            if (returnToVisitor && AtCounter)
                GreetVisitor();
            else
                SetPanel(Panel.None);
            returnToVisitor = false;
        }

        private void StepAwayFromRegister()
        {
            SetPanel(Panel.None);
            returnToVisitor=false;
        }

        private void BeginCardIssue(CardPurpose purpose, bool fresh = false)
        {
            if (!AtCounter) return;
            GuildActor actor = visitors[activeVisitor].actor;
            Member member = FindMember(actor);
            if (purpose != CardPurpose.Enrollment && member == null) return;
            if (purpose == CardPurpose.Enrollment && (intakeRefundPending || member != null || !approvedApplications.ContainsKey(actor))) return;
            if (purpose == CardPurpose.Promotion && !CanPromote(member)) return;
            if (fresh || writingPurpose != purpose)
            {
                writingPurpose = purpose;
                writingRank = purpose switch
                {
                    CardPurpose.Enrollment => GuildRank.F,
                    CardPurpose.Promotion => (GuildRank)((int)member.token.rank + 1),
                    _ => member.token.rank
                };
                writingNumber = purpose == CardPurpose.Enrollment && WeekTim(visitors[activeVisitor]) ? 109 : nextTokenNumber++;
                cardRefused = false;
            }
            // Pre-enrolled visitors and older shift books can have a register entry without a form.
            inscription = NameOnApplication(actor) ?? member?.name ?? visitors[activeVisitor].name;
            heldToken = null;
            if (purpose == CardPurpose.Enrollment)
            {
                returnToVisitor = greeted;
                SetPanel(Panel.Enrollment);
            }
            else TurnToRegister(Panel.Enrollment);
            OpenPhysicalCard(new GuildToken(writingNumber, writingRank, inscription),true);
            PlayCardHandle();
        }

        private string NameOnApplication(GuildActor actor) =>
            filedForms.TryGetValue(actor, out var form) && form.lines != null && form.lines.Length > 0 &&
            !string.IsNullOrWhiteSpace(form.lines[0]) ? form.lines[0] : null;

        private static bool NameMatches(string written, string official) =>
            string.Equals(written.Trim().Trim('«', '»').Trim(), official.Trim().Trim('«', '»').Trim(), StringComparison.OrdinalIgnoreCase);

        private void CommitIssuedCard()
        {
            if (panel != Panel.Enrollment || cardPlace != CardPlace.Delivery || !AtCounter || !writingPurpose.HasValue || string.IsNullOrWhiteSpace(inscription)) return;
            Visitor visitor = visitors[activeVisitor];
            Member member = FindMember(visitor.actor);
            CardPurpose purpose = writingPurpose.Value;
            if (purpose == CardPurpose.Enrollment ? member != null : member == null) return;
            if (purpose == CardPurpose.Enrollment && !approvedApplications.ContainsKey(visitor.actor)) return;
            if (purpose == CardPurpose.Promotion && !CanPromote(member)) return;

            var card = new GuildToken(writingNumber, writingRank, inscription);
            bool correct = NameMatches(card.name, visitor.name);
            misspelledCard = correct ? null : card;
            cardRefused = !correct && visitor.refusesMisspelledCard;
            if (!cardRefused)
            {
                if (purpose == CardPurpose.Enrollment)
                {
                    AddMember(visitor, card);
                    totalRegistered++;
                    if (WeekTim(visitor)) EarnAchievement("С чего-то нужно начинать");
                    if (WeekTim(visitor) && WeekDialogueFlag("sponsor_tim_fee") && !weekCast.timFeeCollected && weekCast.timFeeSalaryDay == 0)
                    {
                        weekCast.timFeeSalaryDay = dayNumber;
                        ReceiveGold(EnrollmentFee);
                    }
                    // Earlier day books charged the fee when the card changed hands.
                    if (!filedForms.ContainsKey(visitor.actor))
                    {
                        if (!WeekTim(visitor)) ReceiveGold(EnrollmentFee);
                        else if (TimHasEarnedFee(visitor)) CollectTimFee();
                    }
                    if (IsNyxa(visitor) && !NarrativeWeek) nyxaRankTalk = true;
                    if (TimHasEarnedFee(visitor) && reportsToday.ContainsKey(activeVisitor)) visits[activeVisitor] = VisitStatus.Reported;
                    Notify("Удостоверение выдано");
                }
                else
                {
                    if (purpose == CardPurpose.Promotion)
                        ApplyRankPromotion(visitor, member.token.rank);
                    member.token = card;
                    Notify(purpose == CardPurpose.Promotion ? "Новый ранг  ·  " + card.rank : "Выдано новое удостоверение");
                }
                tokenVerified = purpose == CardPurpose.Enrollment && IsNyxa(visitor);
                writingPurpose = null;
                // File the updated sheet at its new rank as soon as the card changes hands.
                SelectRegisterRank(card.rank,FindMember(visitor.actor));
            }
            LeaveRegister();
        }

        private void CheckToken(Member record)
        {
            if (CheckingFangCard) { SearchFangRegister(); return; }
            if (!registerSpreadOpen || record == null || !AtCounter || cardPlace != CardPlace.Hand
                || !heldToken.HasValue || visits[activeVisitor] != VisitStatus.Visiting) return;
            cardMatched = false;
            GuildToken presented = heldToken.Value;
            if (record.historical || record.actor != visitors[activeVisitor].actor || record.token.number != presented.number
                || record.token.rank != presented.rank)
            {
                bookFeedback = "Не та запись. Сверь номер и ранг.";
                return;
            }
            if (!NameMatches(presented.name, record.name))
            {
                bookFeedback = "Имя отличается от записи. Нужен новый бланк.";
                return;
            }
            cardMatched = true;
            bookFeedback = "Запись совпала. Верни удостоверение владельцу.";
        }

        private void AcceptReport(Visitor visitor)
        {
            if (!AtCounter || visits[activeVisitor] != VisitStatus.Visiting
                || !outstanding.TryGetValue(visitor.actor, out Expedition expedition) || !expedition.resolved || expedition.ProofPending) return;
            ReceiveVaneReport(expedition);
            outstanding.Remove(visitor.actor);
            mostRecentReport = expedition;
            reportsToday[activeVisitor] = expedition;
            visits[activeVisitor] = VisitStatus.Reported;
            totalReports++;
            Member member = FindMember(visitor.actor);
            if (expedition.Credited)
            {
                PayMissionReward(expedition);
                CreditMissionExperience(expedition);
            }
            if (expedition.outcome == GuildMission.Outcome.Success)
            {
                if (NarrativeWeek && NarrativeQuestNumber(expedition.mission) == 58) MarkWeekDialogue("heir_found");
                completed.Add(expedition.mission);
                if (expedition.mission.proof.stamp == VeyraTower)
                    campaignNews.Add(("День " + dayNumber + " · Предупреждение Вейры · Древние печати слабеют. Карта опасных мест передана в архив.", null));
                if (IsNyxa(visitor) && expedition.mission.proof.stamp == NyxaRuins)
                    campaignNews.Add(("День " + dayNumber + " · Девять жизней · Никса нашла донесение наставника и следующий переход между печатями.", null));
            }
            QueueReportNotice(expedition);
            if (!expedition.Credited) totalFailed++;
            if (expedition.ItemProof || expedition.requiresReceipt)
            {
                if (CaughtForgery(expedition)) exposedFakes++;
                proofErrors += MarkErrors(expedition);
            }
            campaignNews.Add(("День " + dayNumber + " · " + ReportStatus(expedition) + " · "
                + visitor.name + " · " + expedition.mission.title, expedition));
            RefreshMissionOfficeBoard();
            if (member != null && CurrentRegisterPage == member) SelectRegisterPage(registerIndex);
            if (WeekTim(visitor) && NarrativeQuestNumber(expedition.mission) == 1 && expedition.Credited)
            {
                weekCast.timCleanupReported = true;
                // Older saves may still have sent Tim to work before he registered.
                if (member == null) visits[activeVisitor] = VisitStatus.Visiting;
                Notify(weekCast.timFeeSalaryDay > 0 ? "Тим получил 8 золотых за уборку. Найденные 5 монет вернулись в кассу." :
                    "Взнос Тима — 8 золотых. Ещё 5 найденных монет возвращены в кассу.");
                return;
            }
            string experience = "+" + MissionExperience(expedition.mission.rank) + " опыта";
            PlayDeskSound(DeskCue.Seal, .28f);
            if (expedition.Credited)
            {
                string recipient = visitor.companions.Length == 0 ? "Авантюристу" : "Отряду";
                string payment = recipient + " " + expedition.mission.AdventurerShare + " з.";
                if (NarrativeQuestNumber(expedition.mission) == 23 && IsEscortLead(visitor.actor.Profile.name) && visitor.actor.Profile.name != "Варден")
                    payment = "Награда возвращена в приют";
                else if (expedition.payOnCompletion)
                    payment += "  ·  В казну " + expedition.mission.GuildShare + " з.";
                Notify((CanPromote(member) ? experience + "  ·  Доступно повышение" : "Отчёт принят  ·  " + experience) + "\n" + payment);
            }
            else Notify(ReportStatus(expedition));
        }

        private void HideCards()
        {
            foreach (GuildCard badge in inspectionBadges)
                badge.gameObject.SetActive(false);
        }

        private void ResetEncounter()
        {
            greeted = false;
            promotionOffered = false;
            cardReplyPending = false;
            ResetBobPaperVisit();
            ClearCommissionDiscussion();
            fangCardCheck = FangCardCheck.Unchecked;
            visitorLineProgress.Clear();
            legacyVisitorGreetingSeen = false;
            tokenVerified = false;
            returnToVisitor = false;
            heldToken = null;
            writingPurpose = null;
            inscription = "";
            misspelledCard = null;
            cardRefused = false;
            bookFeedback = null;
            selectedMission = null;
            StopPhysicalCard();
            ResetApplication(keepBlank: applicant == null && PaperInUse);
            lastIssued = null;
            mostRecentReport = null;
            bobRejected = null;
            bobAcceptedReplacement = bobTakingOrder = false;
            HideBobOrder();
            HideVisitorOrder();
            veyraReply = OfferReply.Accept;
            veyraReplaced = false;
            veyraProfileNote = null;
            if (veyraMap) veyraMap.gameObject.SetActive(false);
            nyxaRankTalk = nyxaTrialFirst = false;
            nyxaReply = OfferReply.Accept;
            nyxaRejected = null;
            nyxaProfileNote = nyxaResponse = null;
            aldricAskedForCard = aldricOrdersOpen = aldricDeclined = false;
            weekAldricReply = null;
            weekCast.compareArchive = weekCast.compareDoubleCards = weekCast.discussingDisappearance = false;
            HideCards();
        }

        private void Notify(string text)
        {
            notice = text;
            noticeUntil = Time.time + 4.7f;
        }
    }
}
