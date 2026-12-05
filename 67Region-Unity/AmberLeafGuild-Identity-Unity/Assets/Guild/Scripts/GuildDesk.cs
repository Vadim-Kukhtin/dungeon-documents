using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk : MonoBehaviour
    {
        public const string Title = "Гильдия «Красный Дракон»";

        [Serializable]
        public sealed class Visitor
        {
            internal Visitor AtPeriod(DayPeriod time)
            {
                var visit = (Visitor)MemberwiseClone();
                visit.period = time;
                return visit;
            }

            public GuildActor actor;
            public GuildActor[] companions = Array.Empty<GuildActor>();
            public string name;
            public string role;
            public DayPeriod period;
            [TextArea] public string request;
            [TextArea] public string enrollment;
            [TextArea] public string dictatedApplication;
            public bool startsRegistered = true;
            public GuildRank initialRank;
            [TextArea] public string cardComplaint;
            public bool refusesMisspelledCard;
            [Range(0, 100)] public int bluffChance = 20;
        }

        [Serializable]
        public sealed class DaySchedule
        {
            public Visitor[] visits;
            public Visitor returnVisit;
        }

        private enum Panel
        {
            None, Visitor, Enrollment, Registry, Journal, Results, Profile, Missions, Campaign, MissionOutcome,
            Signature, Application, IntakeInterview, Tutorial, ContractCopy, Proof, Cover, CounterCase = 18, IntakeOrb, IntakeHex, PaperSupply, ObjectView, MentorHelp,
            MissionReview, RequestBoard, PaperThrow, PaperShop, CardInspection, QuestReceipt, WeekFinale, DayOff, ClipCipher, RavenShop
        }
        private enum VisitStatus { Expected, Visiting, Issued, Reported, Missed, Deceased }
        private enum QueueStage { AwaitingSlot, WaitingOutside, Entering, Approaching, Ready, SteppingAside, Leaving, Finished, GoingToClean, ReturningFromCleaning, RavenAppearing, RavenVanishing }
        private const float ArrivalPause = .62f;
        private const float WalkingSpeed = 2.7f;

        [SerializeField] private Camera view;
        [SerializeField] private DaySchedule[] schedule;
        [SerializeField] private Transform guestSpot;
        [SerializeField] private Transform exitLane;
        [SerializeField] private Transform threshold;
        [SerializeField] private Transform outside;
        [SerializeField] private GuildDoor entrance;
        [SerializeField] private GuildDaylight daylight;
        [SerializeField] private Texture2D sleeves;
        [SerializeField] private Transform registryPoint;
        [SerializeField] private GuildCard[] inspectionBadges;
        [SerializeField] private Font regularFont;
        [SerializeField] private Font titleFont;
        [SerializeField] private AudioSource sound;

        private Visitor[] visitors;
        private VisitStatus[] visits;
        private int dayNumber = 1;
        private bool guildClosed;
        private int totalIssued;
        private int treasury;
        private int activeVisitor;
        private Panel panel;
        private int hallMaskBeforeCover;
        private QueueStage queueStage;
        private Vector3 guestVelocity;
        private float arrivalDelay;
        private Quaternion forwardView;
        private Vector2 look;
        private Vector2 displayLook;
        private bool StandingAtDesk => panel == Panel.None || panel == Panel.PaperSupply;
        private bool GuestPresent => queueStage is not (QueueStage.AwaitingSlot or QueueStage.Finished)
            || tutorialStep == TutorialStep.Leaving;
        private bool CanFreeLook => (adminActivity != AdminActivity.Arrival && (adminActivity != AdminActivity.Basket || panel == Panel.PaperThrow)) &&
            (StandingAtDesk || FreeCardView || panel == Panel.MissionReview || panel == Panel.PaperThrow);
        private bool captureLook, skipRecenterMotion;
        private int standingClickFrame = -1;
        private float noticeUntil;
        private string notice;
        private bool CanCloseGuild => !guildClosed && !TrainingInProgress && !intakeRefundPending && daylight.Period == DayPeriod.Evening;

        public void Configure(Camera sceneCamera, DaySchedule[] guests, GuildActor mentor, Transform reception, Transform aisle, Transform doorway,
            Transform courtyard, GuildDoor door, GuildDaylight lighting, Texture2D firstPersonSleeves, Transform registryBook,
            GuildCard[] badgeModels, GuildMission[] missionCatalog, Font regular, Font heading, AudioSource audioSource,
            Texture2D herbIllustration, Texture2D trophyIllustration)
        {
            view = sceneCamera;
            schedule = guests;
            this.mentor = mentor;
            guestSpot = reception;
            exitLane = aisle;
            threshold = doorway;
            outside = courtyard;
            entrance = door;
            daylight = lighting;
            sleeves = firstPersonSleeves;
            registryPoint = registryBook;
            inspectionBadges = badgeModels;
            missions = missionCatalog;
            regularFont = regular;
            titleFont = heading;
            sound = audioSource;
            herbParcel = herbIllustration;
            trophyPouch = trophyIllustration;
        }

        private GuildNpcSpeech npcSpeech;
        private string lastSpeaker, lastLine;

        private bool VoiceDialogue(string speaker, string line)
        {
            if (speaker != lastSpeaker || line != lastLine)
            {
                if (Event.current.type != EventType.Repaint) return !npcSpeech.Enabled;
                lastSpeaker = speaker;
                lastLine = line;
                npcSpeech.Say(speaker, line);
            }
            return !npcSpeech.Preparing(speaker, line);
        }

        private void Awake()
        {
            useGUILayout = false;
            focusOutline = new GuildFocusOutline(view);
            npcSpeech = gameObject.AddComponent<GuildNpcSpeech>();
            npcSpeech.RegisterFace(MentorName, mentor);
            foreach (var day in schedule)
            {
                foreach (var visitor in day.visits) RegisterVisitorFaces(visitor);
                RegisterVisitorFaces(day.returnVisit);
            }
            InstallBobRuntime();
            InstallVeyra();
            InstallNyxa();
            InstallAldric();
            RegisterVisitorFaces(fangVisitor);
            RegisterVisitorFaces(ravenVisitor);
            RegisterVisitorFaces(chiefVisitor);
            forwardView = view.transform.localRotation;
            deskFieldOfView = view.fieldOfView;
            standingEye = view.transform.localPosition;
            InstallIntakeTools();
            FindPaperSupply();
            SeedRegistry();
            LoadDaySchedule();
        }

        private void RegisterVisitorFaces(Visitor visitor)
        {
            if (visitor == null || visitor.actor == null) return;
            npcSpeech.RegisterFace(visitor.actor.Profile.name, visitor.actor);
            foreach (var companion in visitor.companions) npcSpeech.RegisterFace(companion.Profile.name, companion);
        }

        private void Start()
        {
            StartHallAudio();
            OpenCover();
            InstallMissionOffice();
            deskRegister = new GuildRegisterPrint(registryPoint,regularFont,titleFont);
            OpenRegisterPages();
            if (returnToAdmin) { returnToAdmin = false; coverSection = CoverSection.Admin; }
            else if (!ApplyQueuedDayRestart()) StartCoverIntro();
        }

        private void OnDisable()
        {
            StopCoverIntro();
            focusOutline?.Clear();
            if (pauseOpen) Time.timeScale = shiftTimeScale;
            settingsOpen = pauseOpen = false;
            registerCardView?.Hide();
            if (npcSpeech != null) npcSpeech.Stop();
            lastLine = null;
            signatureHeld = cipherDragging = false;
            CaptureLook(false);
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                pressedCoverButton=null;
                draggedCoverSlider=null;
                pressedReply = -1;
                novelSpaceHeld = quickNovelAdvance = false;
                pressedBoardSlot = -1;
                chargeHeld = false;
                StopHexScan();
                settingsEscapeHeld = settingsEnterHeld = false;
                signatureHeld = applicationSignPressed = false;
                cardDragging = cipherDragging = false;
                CaptureLook(false);
                Cursor.visible = true;
            }
            else CaptureLook(CanFreeLook && !ControlMenuOpen);
            trackingPaperMouse = false;
        }

        private void Update()
        {
            MixHallMusic();
            if (UpdateAdminActivity()) return;
            TickAchievementPopup(Time.unscaledDeltaTime);
            if (DayTransitionActive)
            {
                TickDayTransition();
                return;
            }
            if (AtWeekEnding) { TickWeekEnding(); return; }
            if (Input.GetKeyUp(KeyCode.Escape)) ReleaseSettingsKey(KeyCode.Escape);
            if (Input.GetKeyUp(KeyCode.Return) || Input.GetKeyUp(KeyCode.KeypadEnter)) ReleaseSettingsKey(KeyCode.Return);
            if (Input.GetKeyDown(KeyCode.Escape) &&
                HandleMenuKey(KeyCode.Escape,Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) return;
            if (coverIntro)
            {
                if (Time.realtimeSinceStartup >= coverIntroDeadline) StopCoverIntro();
                return;
            }
            if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && HandleMenuKey(KeyCode.Return,false)) return;
            if (ControlMenuOpen || settingsClosedFrame == Time.frameCount) return;
            if (LedgerPenActive && panel == Panel.Results)
            {
                AdvanceLedgerPen(Time.deltaTime);
                return;
            }
            if (ApplicationGuideActive)
            {
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel is Panel.PaperShop or Panel.RavenShop or Panel.ClipCipher) return;
            if (panel == Panel.Cover)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) StartFromCover();
                return;
            }
            if (tutorialStep == TutorialStep.FirstDayFarewell && panel == Panel.None && !guildClosed) SetPanel(Panel.Tutorial);
            if (MentorOpeningGuild && panel != Panel.Tutorial) UpdateTutorialMotion(Time.deltaTime);
            if (panel == Panel.None && TrainingInProgress && !CanUseMorningDesk)
            {
                UpdateStandingInput();
                return;
            }
            if (panel == Panel.CounterCase)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) FileCounterCase();
                return;
            }
            if (panel == Panel.Tutorial)
            {
                UpdateTutorialMotion(Time.deltaTime);
                if (NovelKeyDown) AdvanceNovel();
                return;
            }
            if (panel == Panel.MissionReview)
            {
                if (filingRequest.HasValue || !(Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.R)))
                {
                    UpdateMissionReviewInput();
                    return;
                }
                BackFromRequestReview();
            }
            if (panel == Panel.PaperThrow)
            {
                UpdatePaperThrow();
                return;
            }
            if (panel == Panel.RequestBoard)
            {
                UpdateRequestBoardInput();
                return;
            }
            if (panel == Panel.Signature)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ConfirmSignature();
                else if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Z)) UndoSignature();
                return;
            }
            if (panel == Panel.ContractCopy)
            {
                if (Input.GetKeyDown(KeyCode.E)
                    || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    SetPanel(Panel.Journal);
                UpdateQueue(Time.deltaTime);
                return;
            }
            UpdateStockTouch();
            if (panel == Panel.ObjectView)
            {
                if (Input.mouseScrollDelta.y < 0) StandAtWorktop();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.PaperSupply)
            {
                if (IsNewApplicant && Input.GetKeyDown(KeyCode.Delete)) RefuseIntake();
                else UpdateStandingInput();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.Application || AtInstrument || panel == Panel.IntakeInterview)
            {
                if (AtInstrument && Input.mouseScrollDelta.y<0) StandAtWorktop();
                else if (panel == Panel.IntakeInterview && NovelKeyDown) AdvanceNovel();
                else if (panel == Panel.Application)
                {
                    if (submission == Submission.Signing)
                    {
                        if (applicationAutograph.Complete && Time.time-signatureStartedAt >= LowerPenTime+SignTime+LiftPenTime+SignedPause)
                            FinishSignedApplication();
                    }
                    else if (activeMark == PaperMark.None) AdvancePen(Time.unscaledDeltaTime);
                }
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.MissionOutcome)
            {
                if (showingAudit)
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E)) showingAudit = false;
                    return;
                }
                if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    Interact();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.Proof)
            {
                UpdateProofInput();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.QuestReceipt)
            {
                if (Input.GetKeyDown(KeyCode.J)) receiptShowsJournal = !receiptShowsJournal;
                if (receiptShowsJournal) ReadLedgerArrows(ref receiptLedgerDay, ref receiptLedgerPageOffsets);
                return;
            }
            if (CardService)
            {
                UpdateCardKeys();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.Missions)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow)) StepBoardSelection(-1);
                else if (Input.GetKeyDown(KeyCode.DownArrow)) StepBoardSelection(1);
            }
            if (panel == Panel.Registry) RegistryPageKeys();
            if (Input.GetKeyDown(KeyCode.R) && !guildClosed && panel != Panel.Enrollment)
            {
                if (panel == Panel.Registry) LeaveRegister();
                else TurnToRegister(Panel.Registry);
                return;
            }
            if (Input.GetKeyDown(KeyCode.J))
            {
                Panel ledger = guildClosed ? Panel.Results : Panel.Journal;
                if (panel != ledger)
                {
                    ViewLedgerDay(dayNumber);
                    journalShowsExperience = false;
                }
                SetPanel(panel == ledger ? Panel.None : ledger);
                return;
            }
            if (Input.GetKeyDown(KeyCode.C) && !InServicePanel && CanCloseGuild)
            {
                CloseGuild();
                return;
            }
            if (panel is Panel.Journal or Panel.Results) ReadLedgerArrows(ref ledgerDay, ref ledgerPageOffsets);
            if (panel == Panel.Results && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                SignAndFinishShift();
                return;
            }

            if ((panel == Panel.Visitor || panel == Panel.Profile || panel == Panel.MentorHelp) && NovelKeyDown)
            {
                AdvanceNovel();
                UpdateQueue(Time.deltaTime);
                return;
            }
            if (panel == Panel.Visitor && bobTakingOrder && AtCounter && IsBob(visitors[activeVisitor]) &&
                Time.unscaledTime - bobOrderBegan >= 1.15f && PageAdvanceReady)
                ContinueConversation();
            if (Input.GetKeyDown(KeyCode.Space)) RingForNextVisit();
            if (panel == Panel.None) UpdateStandingInput();
            else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return)) Interact();
            UpdateQueue(Time.deltaTime);
        }

        private void UpdateStandingInput()
        {
            if (!Application.isFocused) return;
            if (!captureLook) CaptureLook(true);
            UpdateLook(Time.deltaTime,new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")));
            bool clicked = Input.GetMouseButtonDown(0);
            if (clicked) standingClickFrame = Time.frameCount;
            if (clicked || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return)) Interact(clicked);
            else if (Input.mouseScrollDelta.y>0 && PointedStation(out var hit) is GuildStation station &&
                station.station==GuildStation.Kind.Application)
                UseStation(station,hit.point);
        }

        private void Interact(bool fromMouse = false)
        {
            if (panel == Panel.CardInspection)
            {
                var station = PointedStation(out var hit);
                if (station && station.station == GuildStation.Kind.Registry) UseStation(station, hit.point);
            }
            else if (FreeCardView && panel == Panel.Enrollment)
                UseEnrollmentCard();
            else if (StandingAtDesk)
            {
                if (panel == Panel.None && TrainingInProgress && !CanUseMorningDesk)
                {
                    if (!MentorOpeningGuild && (!fromMouse || !mentor || LookingAtActor(mentor)))
                        SetPanel(tutorialStep == TutorialStep.Signing || !mentor ? Panel.Signature : Panel.Tutorial);
                    return;
                }
                var station = PointedStation(out var hit);
                if (guildClosed)
                    SetPanel(Panel.Results);
                else if (CanUseStation(station))
                    UseStation(station,hit.point);
                else if (CanUseMorningDesk && LookingAtActor(mentor))
                    SetPanel(Panel.Tutorial);
                else if (panel==Panel.None && !fromMouse && LookingAtBook)
                    TurnToRegister(Panel.Registry);
                else if (AtCounter && ((panel==Panel.None && !fromMouse) || LookingAtGuest()))
                    GreetVisitor();
                else if (panel==Panel.None && !fromMouse && queueStage == QueueStage.Finished)
                {
                    SetPanel(Panel.Journal);
                }
            }
            else if (panel == Panel.Visitor)
                ContinueConversation();
            else if (panel == Panel.Enrollment)
                StartDelivery();
            else if (panel == Panel.Registry)
                LeaveRegister();
            else if (panel == Panel.Missions)
                DispatchSelected();
            else if (panel == Panel.MissionOutcome)
                ContinueMissionOutcome();
            else if (panel == Panel.Profile)
                SetPanel(Panel.Visitor);
            else if (panel != Panel.Results)
                SetPanel(Panel.None);
        }

        private bool LookingAtGuest() => PointedGuest() != null;

        private GuildActor PointedGuest()
        {
            Visitor visitor = visitors[activeVisitor];
            if (LookingAtActor(visitor.actor)) return visitor.actor;
            if (LookingAtActor(weekSceneGuest)) return weekSceneGuest;
            foreach (GuildActor companion in visitor.companions)
                if (LookingAtActor(companion)) return companion;
            return null;
        }

        private bool LookingAtActor(GuildActor actor)
        {
            if (!actor || !actor.gameObject.activeInHierarchy) return false;
            return actor.IntersectsGaze(view.ViewportPointToRay(new Vector3(.5f,.5f)));
        }

        private void LateUpdate()
        {
            PoseVaneStory();
            if (AtWeekEnding) { PoseWeekEnding(); return; }
            if (pauseOpen)
            {
                UpdateWorldFocus();
                return;
            }
            if ((adminActivity is AdminActivity.None or AdminActivity.Shift) && !guildClosed && !DayTransitionActive && !InServicePanel && !TrainingInProgress && !GuestPresent)
                daylight.AdvanceClock(Time.deltaTime);
            bool atDialogue = IsNovelPanel && (panel != Panel.Tutorial || TutorialConversation);
            Vector2 targetLook = atDialogue ? Vector2.zero : look;
            displayLook = Vector2.Lerp(displayLook, targetLook, 1f - Mathf.Exp(-Time.deltaTime * 22f));
            float returnBlend = 1-Mathf.Exp(-Time.unscaledDeltaTime*6.8f);
            if (returningFromDesk)
                view.transform.localPosition = Vector3.Lerp(view.transform.localPosition,standingEye,returnBlend);
            if (atDialogue || panel == Panel.RavenShop || panel == Panel.ClipCipher && adminActivity != AdminActivity.Cipher) FrameNovelSpeaker(returnBlend);
            else if (panel == Panel.PaperShop) FrameNovelSpeaker(returnBlend, ordering: true);
            else if (panel == Panel.MissionReview) PoseMissionReview(Time.unscaledDeltaTime);
            else if (panel == Panel.RequestBoard) PoseRequestBoard(returnBlend);
            else if (CardService && !FreeCardView)
            {
                PosePhysicalCard(Time.unscaledDeltaTime);
                DrawCardHand();
            }
            else if (AtInstrument) PoseIntakeInstrument(Time.unscaledDeltaTime);
            else if (readingStation) PoseReadingStation(Time.unscaledDeltaTime);
            else if (panel == Panel.Application) PoseApplicationDesk(Time.unscaledDeltaTime);
            else
            {
                view.fieldOfView = deskFieldOfView;
                var lookRotation = Quaternion.Euler(0,displayLook.x,0)*forwardView*Quaternion.Euler(displayLook.y,0,0);
                view.transform.localRotation = returningFromDesk ? Quaternion.Slerp(view.transform.localRotation,lookRotation,returnBlend) : lookRotation;
            }
            if (FreeCardView && CardService)
            {
                PosePhysicalCard(Time.unscaledDeltaTime);
                DrawCardHand();
            }
            if (returningFromDesk && (view.transform.localPosition-standingEye).sqrMagnitude<.000001f)
            {
                view.transform.localPosition=standingEye;
                returningFromDesk=false;
            }
            if (NarrativeWeek) PoseTimCleaning();
            if (presentedReceipt != null) PoseReturnedSheet();
            if (panel == Panel.PaperThrow) PosePaperThrow(Time.unscaledDeltaTime);
            paperThrow?.AnimateConfetti(Time.unscaledDeltaTime);
            if (CardOnCounter)
            {
                cardTime += Time.unscaledDeltaTime;
                PoseCardOnDesk();
            }
            if (panel!=Panel.Application && PaperInUse && intake!=null) DrawInkOnCounter();
            bool openDoor = NeedsOpenDoor();
            if (entrance.Pose(openDoor, Time.deltaTime) && panel != Panel.Cover)
            {
                if (openDoor) PlayDoorOpen();
                else PlayDoorClose();
            }
            if (panel == Panel.Proof && proofTable != null)
            {
                Expedition proof = CurrentProof();
                if (proof != null) proofTable.Refresh(UnpackProgress(proof));
            }
            if (mentor != null && mentor.gameObject.activeSelf)
            {
                mentor.Pose(view, tutorialStep == TutorialStep.Complete ? Vector3.zero : mentorVelocity, Time.time,
                    departing: tutorialStep is TutorialStep.SteppingAside or TutorialStep.Leaving);
                mentor.SetTint(daylight.PaperTint);
            }
            if (activeVisitor < visitors.Length && visitors[activeVisitor].actor.gameObject.activeSelf)
            {
                PoseVisitor(visitors[activeVisitor]);
            }
            UpdateWorldFocus();
            if (panel == Panel.Visitor)
            {
                PoseBobOrder();
                PoseVisitorOrder();
            }
        }

        private void UpdateLook(float deltaTime,Vector2 mouseMotion)
        {
            if (captureLook && !skipRecenterMotion)
            {
                look.x += mouseMotion.x * 2f * mouseSpeed;
                look.y -= mouseMotion.y * 1.7f * mouseSpeed;
            }
            skipRecenterMotion = false;
            look.x += ((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0)) * 58f * deltaTime;
            look.y += ((Input.GetKey(KeyCode.DownArrow) ? 1 : 0) - (Input.GetKey(KeyCode.UpArrow) ? 1 : 0)) * 45f * deltaTime;
            look.x = Mathf.Clamp(look.x, -82f, 84f);
            look.y = Mathf.Clamp(look.y, -19f, 68f);
        }

        private void CaptureLook(bool enabled)
        {
            // Ignore the delta generated when Unity recentres the pointer on capture.
            if (enabled && !captureLook) skipRecenterMotion = true;
            captureLook = enabled;
            Cursor.lockState = enabled ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !enabled && (ControlMenuOpen || ApplicationGuideActive || panel != Panel.Application || !Application.isFocused);
        }

        private void UpdateQueue(float deltaTime)
        {
            guestVelocity = Vector3.zero;
            AdmitReturningVisitor();
            if (TrainingInProgress || queueStage == QueueStage.Finished) return;
            if (queueStage == QueueStage.AwaitingSlot)
            {
                AdmitScheduledVisitor();
                return;
            }
            Visitor visitor = visitors[activeVisitor];
            GuildActor guest = visitor.actor;
            switch (queueStage)
            {
                case QueueStage.RavenAppearing:
                case QueueStage.RavenVanishing:
                    UpdateRavenPortal(visitor,deltaTime);
                    break;
                case QueueStage.WaitingOutside:
                    arrivalDelay -= deltaTime;
                    if (arrivalDelay <= 0)
                        queueStage = QueueStage.Entering;
                    break;
                case QueueStage.Entering:
                    bool crossedEntry = MoveGuest(guest, threshold.position, deltaTime);
                    SetVisitorOpacity(visitor, CourtyardOpacity(guest.transform.position));
                    if (crossedEntry)
                    {
                        RememberBobVisit(visitor);
                        queueStage = QueueStage.Approaching;
                    }
                    break;
                case QueueStage.Approaching:
                    if (IsBob(visitor) ? ApproachBob(guest, deltaTime) : MoveGuest(guest, guestSpot.position, deltaTime))
                        queueStage = QueueStage.Ready;
                    break;
                case QueueStage.Ready:
                    if (!intakeRefundPending && !InServicePanel && (IsServed(visits[activeVisitor])
                        || (!NarrativeWeek && daylight.Period > visitors[activeVisitor].period)))
                    {
                        if (visits[activeVisitor] == VisitStatus.Visiting)
                            visits[activeVisitor] = VisitStatus.Missed;
                        queueStage = HeadsToCleaning(visitor) ? QueueStage.GoingToClean : QueueStage.SteppingAside;
                        if (visits[activeVisitor] == VisitStatus.Issued && queueStage == QueueStage.SteppingAside)
                            BeginTimFarewell(visitor);
                    }
                    else if (panel == Panel.None && !greeted)
                        GreetVisitor();
                    break;
                case QueueStage.GoingToClean:
                    if (MoveGuest(guest, TimCleaningSpot, deltaTime))
                        FinishVisitorTurn(visitor);
                    break;
                case QueueStage.ReturningFromCleaning:
                    if (MoveGuest(guest, guestSpot.position, deltaTime))
                        queueStage = QueueStage.Ready;
                    break;
                case QueueStage.SteppingAside:
                    if (IsRaven(visitor)) { StartRavenPortal(false); break; }
                    if (MoveGuest(guest, exitLane.position, deltaTime))
                        queueStage = QueueStage.Leaving;
                    break;
                case QueueStage.Leaving:
                    if (IsRaven(visitor)) { StartRavenPortal(false); break; }
                    bool crossedExit = MoveGuest(guest, outside.position, deltaTime);
                    SetVisitorOpacity(visitor, CourtyardOpacity(guest.transform.position));
                    if (crossedExit) FinishVisitorTurn(visitor);
                    break;
            }
        }

        private void FinishVisitorTurn(Visitor visitor)
        {
            ClearWeekSceneGuest();
            visitor.actor.gameObject.SetActive(false);
            RecordLeavingVisitor(visitor, activeVisitor);
            BeginTimFarewell(visitor);
            ResetEncounter();
            activeVisitor++;
            guestVelocity = Vector3.zero;
            queueStage = guildClosed || activeVisitor == visitors.Length ? QueueStage.Finished : QueueStage.AwaitingSlot;
            if (!guildClosed && HasImmediateNextVisit()) daylight.AdvanceVisitorInterval();
            SignClosedLedgerPage();
        }

        private bool VisitorAway(Visitor visitor) =>
            NarrativeWeek && NarrativeEscorting(visitor.actor.Profile.name) ||
            outstanding.TryGetValue(visitor.actor, out var trip) && (!trip.resolved || !NarrativeReturnDue(trip));

        private bool AwaitingReportVisit(Expedition trip) =>
            trip.returnVisitDay != dayNumber && !deceased.Contains(trip.visitor.actor);

        private void AdmitReturningVisitor()
        {
            if (outstanding.Count == 0 || TrainingInProgress || guildClosed ||
                queueStage is not (QueueStage.AwaitingSlot or QueueStage.Finished)) return;

            foreach (var trip in outstanding.Values)
                if (!trip.resolved && NarrativeReturnDue(trip))
                {
                    AdvanceExpeditions();
                    break;
                }

            foreach (var trip in outstanding.Values)
            {
                if (!trip.resolved || !AwaitingReportVisit(trip) || !NarrativeReturnDue(trip)) continue;
                var visitor = trip.visitor.AtPeriod(daylight.Period);
                // Keep served slot indices stable for the journal. Reuse the guest's next planned slot, if any.
                int scheduled = Array.FindIndex(visitors, activeVisitor, v => v.actor == visitor.actor);
                if (scheduled < 0)
                {
                    scheduled = visitors.Length;
                    Array.Resize(ref visitors, scheduled + 1);
                    Array.Resize(ref visits, scheduled + 1);
                }
                Array.Copy(visitors, activeVisitor, visitors, activeVisitor + 1, scheduled - activeVisitor);
                Array.Copy(visits, activeVisitor, visits, activeVisitor + 1, scheduled - activeVisitor);
                visitors[activeVisitor] = visitor;
                visits[activeVisitor] = VisitStatus.Expected;
                trip.returnVisitDay = dayNumber;
                queueStage = QueueStage.AwaitingSlot;
                return;
            }
        }

        private bool HasImmediateNextVisit()
        {
            foreach (Expedition trip in outstanding.Values)
                if (AwaitingReportVisit(trip) && NarrativeReturnDue(trip)) return true;
            for (int i = activeVisitor; i < visitors.Length; i++)
            {
                Visitor next = visitors[i];
                if (deceased.Contains(next.actor) || VisitorAway(next) || (!NarrativeWeek && next.period < daylight.Period))
                    continue;
                return next.period <= daylight.Period;
            }
            return false;
        }

        private void AdmitScheduledVisitor()
        {
            DayPeriod current = daylight.Period;
            while (activeVisitor < visitors.Length && ((!NarrativeWeek && visitors[activeVisitor].period < current)
                || deceased.Contains(visitors[activeVisitor].actor) || VisitorAway(visitors[activeVisitor])))
            {
                visits[activeVisitor] = deceased.Contains(visitors[activeVisitor].actor) ? VisitStatus.Deceased : VisitStatus.Missed;
                activeVisitor++;
            }
            if (activeVisitor == visitors.Length)
                queueStage = QueueStage.Finished;
            else if (visitors[activeVisitor].period <= current)
                BeginArrival();
        }

        private bool NeedsOpenDoor()
        {
            if (tutorialStep == TutorialStep.Entering) return true;
            if (tutorialStep == TutorialStep.Leaving && mentor.transform.position.z < threshold.position.z + 1.3f) return true;
            if (tutorialStep == TutorialStep.Approaching)
                return mentor.transform.position.z < threshold.position.z + 1.3f;
            if (queueStage == QueueStage.WaitingOutside) return arrivalDelay < .43f;
            if (queueStage == QueueStage.Entering) return true;
            if (queueStage != QueueStage.Approaching && queueStage != QueueStage.Leaving) return false;
            return visitors[activeVisitor].actor.transform.position.z < threshold.position.z + 1.30f;
        }

        private float CourtyardOpacity(Vector3 position)
        {
            return Mathf.InverseLerp(outside.position.z + .10f, threshold.position.z - .15f, position.z);
        }

        private bool MoveGuest(GuildActor guest, Vector3 destination, float deltaTime)
        {
            Vector3 before = guest.transform.position;
            if (guest.Slime)
            {
                bool landed = guest.Slime.HopTo(destination, deltaTime, WalkingSpeed);
                guestVelocity = (guest.transform.position - before) / Mathf.Max(deltaTime, .001f);
                return landed;
            }
            float speed = guest == veyraVisitor?.actor ? WalkingSpeed * .78f : WalkingSpeed;
            Vector3 next = Vector3.MoveTowards(before, destination, speed * deltaTime);
            guest.transform.position = next;
            Footfall(guest, Vector3.Distance(before, next));
            guestVelocity = (next - before) / Mathf.Max(deltaTime, .001f);
            return next == destination;
        }

        private void PoseVisitor(Visitor visitor)
        {
            bool departing = queueStage is QueueStage.SteppingAside or QueueStage.Leaving or QueueStage.GoingToClean;
            if (weekSceneGuest) PoseWeekGuest(visitor.actor, departing);
            visitor.actor.Pose(view, guestVelocity, Time.time, departing, dayNumber);
            visitor.actor.SetTint(daylight.PaperTint);
            if (IsVeyra(visitor)) PoseVeyra(visitor);
            if (IsNyxa(visitor)) PoseNyxa(visitor);
            if (IsAldric(visitor)) PoseAldric(visitor);
            if (visitor.actor.Slime && visitor.actor.Slime.BubblePops(Time.time, AtCounter && !npcSpeech.Busy) && npcSpeech.Enabled)
                sound.PlayOneShot(visitor.actor.Slime.Sound(GuildSlime.Cue.Bubble), .19f * npcSpeech.Level);
            if (visitor.companions.Length == 0) return;

            float spread = Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(threshold.position.z + .25f, threshold.position.z + 2.50f, visitor.actor.transform.position.z));
            for (int i = 0; i < visitor.companions.Length; i++)
            {
                GuildActor companion = visitor.companions[i];
                if (deceased.Contains(companion)) continue;
                float side = i == 0 ? 1 : -1;
                Vector3 formation = companion.Hovers
                    ? new Vector3(side * Mathf.Lerp(.42f, .57f, spread), visitor.actor.Height * .65f, -.31f)
                    : new Vector3(side * Mathf.Lerp(.26f, 1.04f, spread), .01f, Mathf.Lerp(-.48f - .27f * i, -.22f, spread));
                companion.transform.localPosition = formation + companion.FollowOffset(guestVelocity, Time.deltaTime);
                companion.Pose(view, guestVelocity, Time.time, departing, dayNumber);
                companion.SetTint(daylight.PaperTint);
            }
        }

        private static void SetVisitorOpacity(Visitor visitor, float opacity)
        {
            visitor.actor.SetOpacity(opacity);
            foreach (GuildActor companion in visitor.companions)
                companion.SetOpacity(opacity);
        }

        private void LoadDaySchedule()
        {
            ClearWeekSceneGuest();
            if (visitors != null)
            {
                foreach (Visitor visitor in visitors)
                    visitor.actor.gameObject.SetActive(false);
            }
            if (NarrativeWeek) visitors = WeekSchedule();
            else LoadClassicVisitors();
            InsertFangVisit();
            InsertRavenVisit();
            ResetDayQueue();
        }

        private int fangVisitDay, fangSlotSeed;

        private void PlanFangVisit(int firstDay, int lastDay, System.Random draw)
        {
            fangVisitDay = draw.Next(firstDay, lastDay + 1);
            fangSlotSeed = draw.Next();
        }

        private void InsertFangVisit()
        {
            if (fangVisitor?.actor == null) return;
            // The classic campaign first receives an A-rank order on day six.
            if (fangVisitDay == 0) PlanFangVisit(6, 8, new System.Random(Guid.NewGuid().GetHashCode()));
            if (dayNumber != fangVisitDay || Array.Exists(visitors, IsFang)) return;
            int index = fangSlotSeed % (visitors.Length + 1);
            DayPeriod period = visitors.Length == 0 ? DayPeriod.Day : visitors[Math.Min(index, visitors.Length - 1)].period;
            Array.Resize(ref visitors, visitors.Length + 1);
            Array.Copy(visitors, index, visitors, index + 1, visitors.Length - index - 1);
            visitors[index] = fangVisitor.AtPeriod(period);
        }

        private void LoadClassicVisitors()
        {
            DaySchedule day = schedule[(dayNumber - 1) % schedule.Length];
            visitors = (Visitor[])day.visits.Clone();
            if (dayNumber > 1 && bobVisitor?.actor)
            {
                Array.Resize(ref visitors, visitors.Length + 1);
                visitors[visitors.Length - 1] = bobVisitor;
            }
            if (dayNumber > 1 && veyraVisitor?.actor)
            {
                Array.Resize(ref visitors, visitors.Length + 1);
                visitors[visitors.Length - 1] = veyraVisitor;
            }
            if (dayNumber > 1 && nyxaVisitor?.actor)
            {
                Array.Resize(ref visitors, visitors.Length + 1);
                visitors[visitors.Length - 1] = nyxaVisitor;
            }
            if (AldricScheduled)
            {
                Array.Resize(ref visitors, visitors.Length + 1);
                visitors[visitors.Length - 1] = aldricVisitor;
            }
            Array.Sort(visitors, (first, second) => first.period != second.period ? first.period.CompareTo(second.period) :
                VisitOrder(first).CompareTo(VisitOrder(second)));
        }

        private void ResetDayQueue()
        {
            visits = new VisitStatus[visitors.Length];
            for (int i = 0; i < visitors.Length; i++)
            {
                if (deceased.Contains(visitors[i].actor))
                    visits[i] = VisitStatus.Deceased;
            }
            issuedToday.Clear();
            reportsToday.Clear();
            activeVisitor = 0;
            guestVelocity = Vector3.zero;
            ResetEncounter();
            queueStage = QueueStage.AwaitingSlot;
            RefreshMissionOfficeBoard();
        }

        private int VisitOrder(Visitor visitor) =>
            IsAldric(visitor) ? 1 : IsBob(visitor) || IsVeyra(visitor) || IsNyxa(visitor) ? 2 : 0;

        private void BeginArrival()
        {
            visits[activeVisitor] = VisitStatus.Visiting;
            Visitor visitor = visitors[activeVisitor];
            GuildActor actor = visitor.actor;
            if (IsRaven(visitor))
            {
                ravenVisited = true;
                ravenQuestion = 0;
                ravenShopMessage = null;
                StartRavenPortal(true);
                return;
            }
            bool fromHall = WeekTim(visitor) && HasIndoorCleaning && IsTimCleanupReport(visitor);
            queueStage = fromHall ? QueueStage.ReturningFromCleaning : QueueStage.WaitingOutside;
            arrivalDelay = fromHall ? 0 : ArrivalPause;
            actor.transform.position = fromHall ? TimCleaningSpot : outside.position;
            SetVisitorOpacity(visitor, fromHall ? 1 : 0);
            actor.gameObject.SetActive(true);
        }

        private void SetPanel(Panel next, GuildStation focus = null, bool restoring = false, bool keepVoice = false)
        {
            if (next != panel)
            {
                if (panel == Panel.ClipCipher) cipherDragging = false;
                if (!restoring) WeekCheckPanelChanged(next);
                if (panel == Panel.Tutorial) openingReminder = false;
                if (!restoring && next == Panel.Journal) PlayPageTurn();
                if (!restoring && (next == Panel.Signature || next == Panel.ContractCopy || next == Panel.QuestReceipt)) PlayPaperLift();
                if (!restoring && panel == Panel.QuestReceipt) PlayPaperPlace();
                if (!restoring && panel == Panel.Journal && next == Panel.None) PlayDeskSound(DeskCue.Seal, .15f);
                if (panel == Panel.Visitor)
                {
                    promotionOffered = false;
                    cardReplyPending = false;
                    HideBobOrder();
                    HideVisitorOrder();
                }
                if (IsNovelPanel && !IsDialoguePanel(next) && next != Panel.PaperShop && next != Panel.ClipCipher) view.fieldOfView = deskFieldOfView;
                pressedCoverButton = null;
                if (panel==Panel.Registry) SetRegisterSpread(false);
                if (panel==Panel.RequestBoard)
                {
                    LeaveBoardNote();
                    SetRequestBoardPage(0);
                }
                ResetNovel();
                if (!keepVoice) npcSpeech.Stop();
                lastLine = null;
                applicationGuidePage = -1;
                if (next == Panel.Signature) signatureHintBegan = Time.unscaledTime;
            }
            if (CardService && next != panel)
            {
                if (!heldToken.HasValue) StopPhysicalCard();
                else if (next != Panel.Registry) ReturnPresentedCardToDesk();
            }
            if (panel == Panel.Signature && next != panel) signatureHeld = false;
            if (panel != next)
            {
                if (panel == Panel.IntakeOrb)
                {
                    tracingOrb = false;
                    LightSphere(-1);
                }
                if (panel == Panel.IntakeHex) StopHexScan();
                touchedStock = null;
                if (correctingCard.HasValue && (next == Panel.Visitor || next == Panel.Enrollment))
                {
                    ClearDeskPaper();
                    correctingCard = null;
                }
                if (panel == Panel.Application)
                {
                    applicationAnswer = null;
                    applicationSignPressed = false;
                    deskQuill.ShowInWell(true);
                    writingHandReady = trackingPaperMouse = returnCursorToInk = false;
                    activeMark = PaperMark.None;
                    marksDirty = true;
                    completedLetters = applicationInk.Length;
                    letterProgress = 0;
                    submission = Submission.Editing;
                    chartZoom = false;
                }
                bool deskBefore = panel == Panel.Application || panel == Panel.MissionReview || panel == Panel.PaperThrow || AtInstrument || readingStation;
                bool deskAfter = next == Panel.Application || next == Panel.MissionReview || next == Panel.IntakeOrb || next == Panel.IntakeHex || focus;
                if (deskBefore && !deskAfter) returningFromDesk = true;
                if (deskAfter) returningFromDesk = false;
                readingStation = focus;
                if (next == Panel.Application)
                {
                    paperZoom = ReadingZoom;
                    returnCursorToInk = completedLetters < applicationInk.Length;
                    applicationPage ??= new GuildApplicationParchment(guestSpot);
                    applicationPage.sheet.localPosition = GuildApplicationParchment.CounterPosition;
                    applicationPage.sheet.gameObject.SetActive(true);
                    BeginApplicationGuide();
                }
                else if (next == Panel.ObjectView && focus && focus.station == GuildStation.Kind.Application)
                    BeginApplicationGuide();
            }
            // The intro and cover fill the screen. Keep the camera active for IMGUI while skipping the hall.
            if (next == Panel.Cover && panel != Panel.Cover)
            {
                hallMaskBeforeCover = view.cullingMask;
                view.cullingMask = 0;
            }
            else if (panel == Panel.Cover && next != Panel.Cover)
                view.cullingMask = hallMaskBeforeCover;
            panel = next;
            ShowReturnedSheet(restoring);
            CaptureLook(CanFreeLook && !ControlMenuOpen && Application.isFocused);
        }

        private void CloseGuild()
        {
            if (!CanCloseGuild) return;
            guildClosed = true;
            for (int i = 0; i < visits.Length; i++)
            {
                if (!IsServed(visits[i]) && visits[i] != VisitStatus.Deceased)
                    visits[i] = VisitStatus.Missed;
            }

            switch (queueStage)
            {
                case QueueStage.AwaitingSlot:
                case QueueStage.WaitingOutside:
                    visitors[activeVisitor].actor.gameObject.SetActive(false);
                    queueStage = QueueStage.Finished;
                    break;
                case QueueStage.RavenAppearing:
                    StartRavenPortal(false);
                    break;
                case QueueStage.ReturningFromCleaning:
                    queueStage = QueueStage.SteppingAside;
                    break;
                case QueueStage.Entering:
                case QueueStage.Approaching:
                    queueStage = QueueStage.Leaving;
                    break;
                case QueueStage.Ready:
                    queueStage = QueueStage.SteppingAside;
                    break;
            }
            noticeUntil = 0;
            ResetEncounter();
            look = Vector2.zero;
            PlayDeskSound(DeskCue.DeskBell, .32f);
            journalShowsExperience = false;
            ViewLedgerDay(dayNumber);
            SignClosedLedgerPage();
            SetPanel(Panel.Results);
        }

        private void StartNewDay()
        {
            if (!guildClosed) return;
            ledgerPenElapsed = -1;
            if (NarrativeWeek && dayNumber >= 5) { BeginDayOff(); return; }
            if (mentor != null) mentor.gameObject.SetActive(false);
            guildClosed = false;
            dayNumber++;
            ViewLedgerDay(dayNumber);
            totalIssued = 0;
            totalRegistered = 0;
            totalReports = 0;
            totalFailed = 0;
            exposedFakes = 0;
            proofErrors = 0;
            totalDead = 0;
            treasury = 0;
            suppliesSpent = 0;
            caseFiled = false;
            caseSelection = -1;
            noticeUntil = 0;
            look = Vector2.zero;
            daylight.RestartDay();
            AdvanceExpeditions();
            LoadDaySchedule();
            if (mentor) BeginMorningDelivery();
            else SetPanel(Panel.None);
            RememberShiftOpening();
        }

        private bool CanCallNext => NextBellMinute(out _);

        private bool NextBellMinute(out int minute)
        {
            minute = int.MaxValue;
            if (panel != Panel.None || guildClosed || TrainingInProgress || GuestPresent ||
                queueStage is not (QueueStage.AwaitingSlot or QueueStage.Finished)) return false;
            if (queueStage == QueueStage.AwaitingSlot && activeVisitor < visitors.Length)
            {
                DayPeriod period = visitors[activeVisitor].period;
                if (period <= daylight.Period) return false;
                minute = period == DayPeriod.Day ? 720 : 1080;
            }
            else if (daylight.Period < DayPeriod.Evening) minute = 1080;

            foreach (var trip in outstanding.Values)
                if (AwaitingReportVisit(trip) && trip.returnDay <= dayNumber)
                {
                    if (NarrativeReturnDue(trip)) return false;
                    minute = Math.Min(minute, NarrativeReturnMinute(trip));
                }
            return minute != int.MaxValue;
        }

        private void RingForNextVisit()
        {
            if (!NextBellMinute(out int minute)) return;
            daylight.WaitUntilMinute(minute);
            PlayDeskSound(DeskCue.DeskBell, .43f);
        }

    }
}
