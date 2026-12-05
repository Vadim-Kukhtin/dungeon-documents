using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum RequestDecision { Posted, Shelved, Discarded }
        private int[] OpeningRequests => NarrativeWeek ? FirstDeskRequests : LegacyOpeningRequests;
        private static readonly int[] FirstDeskRequests = { 501, 506, 510, GuildSortingPaper.Colander };
        private static readonly int[] LegacyOpeningRequests = { 0, 1, 11, 10 };
        private readonly Dictionary<int, RequestDecision> requestDecisions = new();
        private readonly List<int> postedRequestOrder = new();
        private readonly List<GuildMission> boardMissions = new();
        private GuildMissionOffice missionOffice;
        private GuildMission heldRequest, shelfRequest;
        private RequestDecision? filingRequest;
        private Pose filingStart, filingEnd;
        private int filingBoardOffset;
        private float reviewActionBegan, filingScale;
        private Vector2 requestReadingLook;
        private bool reviewingIncomingRequests;
        private int openingRequestIndex;
        private GuildSortingPaper sortingRemark;
        private float sortingRemarkUntil;
        private const float FilingDuration = .83f;
        private const float RequestReach = 8.5f;

        private bool CanUseMorningDesk => tutorialStep is TutorialStep.Reviewing or TutorialStep.MorningBriefing
            or TutorialStep.ShopIntroduction or TutorialStep.Supplies or TutorialStep.SupplyOrder or TutorialStep.Signed;
        private bool ReviewingOpeningRequests => tutorialStep == TutorialStep.Reviewing && shelfRequest == null;
        private int OpeningRequestsLeft => OpeningRequests.Length - openingRequestIndex;
        private bool ReviewingRequestStack => ReviewingOpeningRequests || reviewingIncomingRequests;
        private int RequestStackCount => tutorialStep == TutorialStep.Reviewing ? OpeningRequestsLeft : incomingRequests.Count;
        private bool ShelfHasRequests => requestDecisions.ContainsValue(RequestDecision.Shelved);
        private int ShelvedCount
        {
            get
            {
                int count = 0;
                foreach (RequestDecision decision in requestDecisions.Values)
                    if (decision == RequestDecision.Shelved) count++;
                return count;
            }
        }
        private bool WasPinned(GuildMission mission) => requestDecisions.TryGetValue(mission.proof.stamp, out RequestDecision decision)
            && decision == RequestDecision.Posted;

        private void InstallMissionOffice()
        {
            missionOffice = new GuildMissionOffice(regularFont, titleFont);
            RefreshMissionOfficeBoard();
        }

        private void RefreshMissionOfficeBoard(int offset = 0)
        {
            if (missionOffice == null) return;
            postedRequestOrder.RemoveAll(id => !requestDecisions.TryGetValue(id, out RequestDecision decision) ||
                decision != RequestDecision.Posted);
            var ordered = new HashSet<int>(postedRequestOrder);
            foreach (GuildMission mission in missions)
                if (WasPinned(mission) && ordered.Add(mission.proof.stamp)) postedRequestOrder.Add(mission.proof.stamp);
            boardMissions.Clear();
            foreach (int id in postedRequestOrder)
                if (contractById.TryGetValue(id, out GuildMission mission) && IsAvailable(mission)) boardMissions.Add(mission);
            missionOffice.SetBoard(boardMissions, offset);
            missionOffice.SetShelf(ShelvedCount);
        }

        private void BeginOpeningRequestReview()
        {
            tutorialStep = TutorialStep.Reviewing;
            openingRequestIndex = 0;
            missionOffice.SetStack(OpeningRequestsLeft);
            PlayPaperPlace();
            OpenIncomingRequests();
        }

        private void OpenRequestShelf()
        {
            for (int i = missions.Length - 1; i >= 0; i--)
            {
                int id = missions[i].proof.stamp;
                if (!requestDecisions.TryGetValue(id, out RequestDecision decision) || decision != RequestDecision.Shelved)
                    continue;
                reviewingIncomingRequests = false;
                shelfRequest = missions[i];
                SetPanel(Panel.MissionReview);
                AimAtRequestSource();
                return;
            }
        }

        private void OpenIncomingRequests()
        {
            if (RequestStackCount == 0) return;
            shelfRequest = null;
            reviewingIncomingRequests = !ReviewingOpeningRequests;
            SetPanel(Panel.MissionReview);
            AimAtRequestSource();
        }

        private void AimAtRequestSource()
        {
            BoxCollider source = ReviewingRequestStack ? missionOffice.stackTarget : missionOffice.shelfTarget;
            AimFromStanding(source.bounds.center);
            requestReadingLook = look;
        }

        private void LiftRequest()
        {
            if (heldRequest != null || panel != Panel.MissionReview) return;
            sortingRemark = null;
            if (ReviewingRequestStack && RequestStackCount > 0)
            {
                int id = ReviewingOpeningRequests ? OpeningRequests[openingRequestIndex] : incomingRequests[0];
                var loose = GuildSortingPaper.ForStamp(id);
                heldRequest = loose?.sheet ?? contractById[id];
                if (loose?.IsNote == true) SaySortingRemark(loose);
            }
            else heldRequest = shelfRequest;
            if (heldRequest == null) return;
            reviewActionBegan = Time.unscaledTime;
            missionOffice.ShowInHand(heldRequest, ReviewingRequestStack ? missionOffice.StackTop(RequestStackCount) : missionOffice.ShelfTop(ShelvedCount));
            PlayPaperLift();
            if (ReviewingRequestStack) missionOffice.SetStack(RequestStackCount - 1);
            else missionOffice.SetShelf(ShelvedCount - 1);
        }

        private void FileRequest(RequestDecision decision)
        {
            if (heldRequest == null || filingRequest.HasValue || panel != Panel.MissionReview) return;
            if (IrmaStopsFiling(decision)) return;
            if (decision == RequestDecision.Discarded)
            {
                BeginPaperThrow(false);
                return;
            }
            filingRequest = decision;
            reviewActionBegan = Time.unscaledTime;
            filingStart = new Pose(missionOffice.held.position, missionOffice.held.rotation);
            filingScale = missionOffice.held.localScale.x;
            if (decision == RequestDecision.Posted)
            {
                int slot = boardMissions.Count % GuildMissionOffice.BoardPageSize;
                filingBoardOffset = boardMissions.Count - slot;
                missionOffice.SetBoard(boardMissions, filingBoardOffset);
                filingEnd = missionOffice.BoardSlot(slot);
            }
            else filingEnd = missionOffice.ShelfTop(ShelvedCount + (ReviewingRequestStack ? 1 : 0));
        }

        private void CompleteRequestFiling() => CompleteRequestFiling(filingRequest.Value);

        private void CompleteRequestFiling(RequestDecision decision)
        {
            if (heldRequest == null || IrmaStopsFiling(decision)) return;
            sortingRemark = null;
            if (decision == RequestDecision.Posted) PlayBoardPin();
            else if (decision == RequestDecision.Shelved) PlayPaperPlace();
            if (decision == RequestDecision.Discarded && GuildSortingPaper.ForStamp(heldRequest.proof.stamp) == null)
                CrossOffRequest(heldRequest);
            int id = heldRequest.proof.stamp;
            if (decision == RequestDecision.Posted && !WasPinned(heldRequest)) postedRequestOrder.Add(id);
            requestDecisions[id] = decision;
            heldRequest = null;
            filingRequest = null;
            missionOffice.held.gameObject.SetActive(false);
            RefreshMissionOfficeBoard(decision == RequestDecision.Posted ? filingBoardOffset : 0);
            if (reviewingIncomingRequests)
            {
                incomingRequests.RemoveAt(0);
                missionOffice.SetStack(incomingRequests.Count);
                reviewingIncomingRequests = incomingRequests.Count > 0;
                SetPanel(reviewingIncomingRequests ? Panel.MissionReview : Panel.None);
                if (reviewingIncomingRequests) AimAtRequestSource();
                return;
            }
            if (!ReviewingOpeningRequests)
            {
                shelfRequest = null;
                SetPanel(Panel.None);
                return;
            }
            do { openingRequestIndex++; }
            while (openingRequestIndex < OpeningRequests.Length && requestDecisions.ContainsKey(OpeningRequests[openingRequestIndex]));
            missionOffice.SetStack(OpeningRequestsLeft);
            if (OpeningRequestsLeft != 0)
            {
                SetPanel(Panel.MissionReview);
                AimAtRequestSource();
                return;
            }
            tutorialStep = TutorialStep.ShopIntroduction;
            SetPanel(Panel.Tutorial);
        }

        private bool IrmaStopsFiling(RequestDecision decision)
        {
            if (decision == RequestDecision.Discarded) return false;
            var loose = GuildSortingPaper.ForStamp(heldRequest.proof.stamp);
            if (loose == null) return false;
            SaySortingRemark(loose);
            return true;
        }

        private void SaySortingRemark(GuildSortingPaper paper)
        {
            sortingRemark = paper;
            sortingRemarkUntil = Time.unscaledTime + 8;
            if (!npcSpeech.Speaking(MentorName, paper.remark)) npcSpeech.Say(MentorName, paper.remark);
        }

        private void DrawSortingRemark(float width, float height)
        {
            if (sortingRemark == null || heldRequest != sortingRemark.sheet) return;
            if (Time.unscaledTime >= sortingRemarkUntil && !npcSpeech.Speaking(MentorName, sortingRemark.remark)) return;
            if (npcSpeech.Preparing(MentorName, sortingRemark.remark)) return;
            var box = new Rect((width-748)*.5f, height-222, 748, 126);
            Frame(box,true);
            if (mentor) DrawPortrait(new Rect(box.x+19,box.y+21,80,84),mentor.Portrait,.49f);
            Label(new Rect(box.x+115,box.y+10,610,34),MentorName,heading,25,Burgundy);
            Label(new Rect(box.x+115,box.y+42,608,72),sortingRemark.remark,body,20,Ink);
        }

        private void BackFromRequestReview()
        {
            if (panel != Panel.MissionReview || filingRequest.HasValue) return;
            if (heldRequest != null)
            {
                heldRequest = null;
                PlayPaperPlace();
                missionOffice.held.gameObject.SetActive(false);
                if (ReviewingRequestStack) missionOffice.SetStack(RequestStackCount);
                else missionOffice.SetShelf(ShelvedCount);
            }
            reviewingIncomingRequests = false;
            shelfRequest = null;
            SetPanel(Panel.None);
        }

        private void UpdateMissionReviewInput()
        {
            if (filingRequest.HasValue || !Application.isFocused) return;
            if (Input.mouseScrollDelta.y < 0) { BackFromRequestReview(); return; }
            if (!captureLook) CaptureLook(true);
            UpdateLook(Time.unscaledDeltaTime, new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));
            bool clicked = Input.GetMouseButtonDown(0);
            if (clicked) standingClickFrame = Time.frameCount;
            if (clicked || Input.GetKeyDown(KeyCode.E)) InteractWithPointedRequest();
        }

        private bool TryPointedRequest(out RequestDecision? destination)
        {
            destination = null;
            if (panel != Panel.MissionReview || filingRequest.HasValue) return false;
            Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
            if (heldRequest == null)
            {
                BoxCollider source = ReviewingRequestStack ? missionOffice.stackTarget : missionOffice.shelfTarget;
                return source.Raycast(ray, out _, RequestReach);
            }

            float closest = RequestReach;
            if (missionOffice.boardTarget.Raycast(ray, out RaycastHit boardHit, closest))
            {
                closest = boardHit.distance;
                destination = RequestDecision.Posted;
            }
            if (missionOffice.basketTarget.Raycast(ray, out RaycastHit basketHit, closest))
            {
                closest = basketHit.distance;
                destination = RequestDecision.Discarded;
            }
            if (missionOffice.shelfTarget.Raycast(ray, out _, closest)) destination = RequestDecision.Shelved;
            return destination.HasValue;
        }

        private void InteractWithPointedRequest()
        {
            if (panel != Panel.MissionReview || filingRequest.HasValue) return;
            if (TryPointedRequest(out RequestDecision? destination))
            {
                if (destination.HasValue) FileRequest(destination.Value);
                else LiftRequest();
                return;
            }
            GuildStation station = PointedStation(out var hit);
            if (CanUseStation(station))
            {
                bool putBack = heldRequest != null && ReviewingRequestStack && station == missionOffice.incomingStation;
                BackFromRequestReview();
                if (!putBack) UseStation(station, hit.point);
            }
            else if (CanUseMorningDesk && LookingAtActor(mentor))
            {
                BackFromRequestReview();
                SetPanel(Panel.Tutorial);
            }
            else if (AtCounter && LookingAtGuest())
            {
                BackFromRequestReview();
                GreetVisitor();
            }
        }

        private void PoseMissionReview(float dt)
        {
            Vector3 eye = view.transform.parent.TransformPoint(standingEye);
            bool filing = filingRequest.HasValue;
            float elapsed = Time.unscaledTime - reviewActionBegan;
            float blend = 1f - Mathf.Exp(-dt * 8f);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, deskFieldOfView, blend);
            Quaternion aim = filing ? Quaternion.LookRotation(filingEnd.position - eye, Vector3.up) :
                Quaternion.Euler(0, displayLook.x, 0) * forwardView * Quaternion.Euler(displayLook.y, 0, 0);
            view.transform.position = Vector3.Lerp(view.transform.position, eye, blend);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation, aim, blend);
            if (heldRequest == null) return;
            if (!filing)
            {
                float reading = RequestReadingAmount;
                Vector2 front = Vector2.Lerp(new Vector2(.76f, .30f), new Vector2(.50f, .535f), reading);
                PoseHeldRequest(front, Mathf.Lerp(.53f, 1f, reading), blend, Mathf.SmoothStep(0, 1, elapsed / .31f));
                return;
            }

            float t = Mathf.SmoothStep(0, 1, elapsed / (FilingDuration - .13f));
            Vector3 flight = Vector3.Lerp(filingStart.position, filingEnd.position, t);
            flight.y += Mathf.Sin(t * Mathf.PI) * .20f;
            missionOffice.held.SetPositionAndRotation(flight, Quaternion.Slerp(filingStart.rotation, filingEnd.rotation, t));
            float size = filingRequest == RequestDecision.Posted ? .74f : .64f;
            missionOffice.held.localScale = Vector3.one * Mathf.SmoothStep(filingScale, size, t);
            missionOffice.PoseHand(view, 1 - Mathf.Clamp01(t * 5));
            if (elapsed >= FilingDuration) CompleteRequestFiling();
        }

        private void PoseHeldRequest(Vector2 at, float scale, float blend, float grip)
        {
            float distance = .81f * Mathf.Tan(deskFieldOfView * Mathf.Deg2Rad * .5f) /
                Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            var target = view.ViewportToWorldPoint(new Vector3(at.x, at.y, distance));
            Quaternion upright = view.transform.rotation * Quaternion.Euler(-90, 0, 0);
            Transform paper = missionOffice.held;
            paper.SetPositionAndRotation(Vector3.Lerp(paper.position, target, blend),
                Quaternion.Slerp(paper.rotation, upright, blend));
            paper.localScale = Vector3.Lerp(paper.localScale, Vector3.one * scale, blend);
            missionOffice.PoseHand(view, grip);
        }

        private float RequestReadingAmount => Mathf.InverseLerp(15, 4, Vector2.Distance(displayLook, requestReadingLook));

        private void DrawMissionReview(float width, float height)
        {
            string title = ReviewingOpeningRequests ? "Заявки перед открытием  ·  " + (openingRequestIndex + 1) + " из " + OpeningRequests.Length :
                reviewingIncomingRequests ? "Входящие заявки  ·  " + incomingRequests.Count : "Отложенные заявки";
            var header = new Rect((width - 480) * .5f, 24, 480, 50);
            Frame(header, false);
            Label(header, title, center, 22, Ivory);
            if (filingRequest.HasValue) return;

            bool active = TryPointedRequest(out RequestDecision? destination);
            GuildStation station = active ? null : PointedStation(out _);
            bool stationReady = CanUseStation(station);
            bool mentorReady = !active && !stationReady && CanUseMorningDesk && LookingAtActor(mentor);
            bool guestReady = !active && !stationReady && !mentorReady && AtCounter && LookingAtGuest();
            DrawSortingRemark(width, height);
            if (heldRequest == null || RequestReadingAmount < .6f || active)
                DrawDeskReticle(width, height, active || stationReady || mentorReady || guestReady);
            string hint = destination switch
            {
                RequestDecision.Posted => "Повесить на доску",
                RequestDecision.Shelved => "Положить на полку",
                RequestDecision.Discarded => "Смять для броска",
                _ when active => ReviewingRequestStack ? "Взять верхний лист" : "Взять отложенный лист",
                _ when stationReady && heldRequest != null && ReviewingRequestStack && station == missionOffice.incomingStation => "Вернуть лист на стопку",
                _ when stationReady => StationPrompt(station),
                _ when mentorReady => "Поговорить с Ирмой",
                _ when guestReady => "Поговорить с посетителем",
                _ when heldRequest != null => "Доска, полка или корзина  ·  Esc — отойти",
                _ => "К стопке  ·  Esc / колесо вниз — отойти"
            };
            var strip = new Rect((width - 454) * .5f, height - 75, 454, 42);
            Frame(strip, false);
            var key = new Rect(strip.x + 13, strip.y + 8, 29, 26);
            bool canInteract = active || stationReady || mentorReady || guestReady;
            Fill(key, canInteract ? new Color32(250, 207, 94, 255) : new Color32(68, 48, 42, 255));
            Label(key, "E", center, 17, canInteract ? Ink : new Color32(174, 142, 113, 255));
            Label(new Rect(key.xMax + 13, strip.y, strip.width - 66, strip.height), hint, caption, 17, Ivory);
        }
    }
}
