using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum PauseConfirmation { None, Restart, Leave }

        private bool pauseOpen, settingsOpen, selectedFullscreen;
        private bool ControlMenuOpen => pauseOpen || settingsOpen;
        private PauseConfirmation pauseConfirmation;
        private string pauseFeedback;
        private bool settingsEscapeHeld, settingsEnterHeld;
        private float previousMusicLevel, previousVoiceLevel, previousRoomVolume, previousMouseSpeed, shiftTimeScale;
        private int settingsClosedFrame = -1;
        private List<Vector2Int> displaySizes;
        private int selectedSize;
        private string draggedCoverSlider;

        private void OpenSettings()
        {
            previousMusicLevel = musicLevel;
            previousVoiceLevel = npcSpeech.Level;
            previousRoomVolume = roomVolume;
            previousMouseSpeed = mouseSpeed;
            selectedFullscreen = Screen.fullScreen;
            Vector2Int size = GuildDisplaySettings.Current;
#if UNITY_EDITOR
            // Unity controls the Game view size. Keep the player's choice visible in Play mode.
            size = GuildDisplaySettings.SavedSize();
            selectedFullscreen = GuildDisplaySettings.SavedFullscreen;
#endif
            SelectDisplaySize(size);
            settingsOpen = true;
        }

        private void SelectDisplaySize(Vector2Int size)
        {
            displaySizes = GuildDisplaySettings.Sizes(selectedFullscreen);
            if (selectedFullscreen) size = GuildDisplaySettings.FitFullscreen(size, GuildDisplaySettings.Native);
            if (!displaySizes.Contains(size))
            {
                displaySizes.Add(size);
                displaySizes.Sort((a,b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            }
            selectedSize = displaySizes.IndexOf(size);
        }

        private void PauseGame()
        {
            pauseOpen = true;
            pauseFeedback = null;
            pauseConfirmation = PauseConfirmation.None;
            pressedReply = pendingReply = -1;
            shiftTimeScale = Time.timeScale;
            Time.timeScale = 0;
            npcSpeech.SuspendDialogue();
            signatureHeld = applicationSignPressed = cardDragging = trackingPaperMouse = false;
            CaptureLook(false);
        }

        private void ResumeGame()
        {
            pauseOpen = false;
            pauseConfirmation = PauseConfirmation.None;
            pressedCoverButton = null;
            settingsClosedFrame = Time.frameCount;
            Time.timeScale = shiftTimeScale;
            npcSpeech.ResumeDialogue();
            CaptureLook(CanFreeLook && Application.isFocused);
        }

        private void CloseSettings(bool save)
        {
            if (save)
            {
                GuildDisplaySettings.Store(displaySizes[selectedSize],selectedFullscreen);
                SavePreferences();
            }
            else
            {
                musicLevel = previousMusicLevel;
                npcSpeech.Level = previousVoiceLevel;
                AudioListener.volume = roomVolume = previousRoomVolume;
                mouseSpeed = previousMouseSpeed;
            }
            settingsOpen = false;
            pressedCoverButton = draggedCoverSlider = null;
            settingsClosedFrame = Time.frameCount;
            npcSpeech.Stop();
        }

        // IMGUI and legacy input share the latch so one Esc cannot both step back and pause.
        private bool HandleMenuKey(KeyCode key, bool shift)
        {
            bool escape = key == KeyCode.Escape;
            if (!escape && key != KeyCode.Return && key != KeyCode.KeypadEnter) return false;
            if (DayTransitionActive || AtWeekEnding || LedgerPenActive && panel == Panel.Results && !ControlMenuOpen) return true;
            if (coverIntro)
            {
                if (escape)
                {
                    settingsEscapeHeld = true;
                    StopCoverIntro();
                }
                return true;
            }
            if (escape ? settingsEscapeHeld : settingsEnterHeld) return true;
            if (panel == Panel.Cover && coverSection != CoverSection.Main)
            {
                if (escape) { settingsEscapeHeld = true; coverSection = CoverSection.Main; }
                else settingsEnterHeld = true;
                return true;
            }
            if (escape && adminActivity is (AdminActivity.Arrival or AdminActivity.Basket or AdminActivity.Cipher))
            {
                settingsEscapeHeld = true;
                ReturnToAdmin();
                return true;
            }
            if (!ControlMenuOpen && !escape && !ApplicationGuideActive) return false;
            if (escape) settingsEscapeHeld = true;
            else settingsEnterHeld = true;
            if (ApplicationGuideActive)
            {
                if (escape) FinishApplicationGuide();
                else AdvanceApplicationGuide();
            }
            else if (settingsOpen) CloseSettings(!escape);
            else if (pauseOpen)
            {
                if (escape)
                {
                    if (pauseConfirmation == PauseConfirmation.None) ResumeGame();
                    else pauseConfirmation = PauseConfirmation.None;
                }
            }
            else if (panel == Panel.Cover) confirmNewBook = false;
            else if (shift && (panel == Panel.PaperSupply || EnrollmentAtCounter)) GreetVisitor();
            else if (StandingAtDesk || EnrollmentAtCounter || (panel == Panel.Tutorial && !TutorialConversation)) PauseGame();
            else StepBackFromInteraction();
            return true;
        }

        private void StepBackFromInteraction()
        {
            switch (panel)
            {
                case Panel.Application:
                case Panel.IntakeOrb:
                case Panel.IntakeHex:
                case Panel.ObjectView:
                    StandAtWorktop();
                    break;
                case Panel.Registry:
                    StepAwayFromRegister();
                    break;
                case Panel.Proof:
                    LeaveProof(Panel.None);
                    break;
                case Panel.RavenShop:
                case Panel.QuestReceipt:
                    SetPanel(Panel.Visitor);
                    break;
                case Panel.MissionOutcome:
                    if (showingAudit) showingAudit = false;
                    else CloseMissionOutcome();
                    break;
                case Panel.CounterCase:
                case Panel.ContractCopy:
                    SetPanel(Panel.Journal);
                    break;
                case Panel.Campaign:
                    SetPanel(guildClosed ? Panel.Results : Panel.Journal);
                    break;
                case Panel.ClipCipher:
                    CloseClipCipher();
                    break;
                case Panel.MentorHelp:
                    SetPanel(Panel.Visitor);
                    break;
                case Panel.Visitor when fangCardCheck == FangCardCheck.Apologized:
                    FinishFangFarewell();
                    break;
                case Panel.Visitor when aldricDeclined:
                    DismissWithoutMission();
                    break;
                case Panel.Tutorial when shopLine != null:
                    shopLine = null;
                    npcSpeech.Stop();
                    break;
                case Panel.Tutorial when tutorialStep == TutorialStep.MorningBriefing && DueReportNotice != null:
                    if (ChoicesReady && novelSourceText == DueReportNotice.line) AcknowledgeReportNotice();
                    SetPanel(Panel.None);
                    break;
                case Panel.Tutorial when tutorialStep == TutorialStep.MorningBriefing && irmaElvishLesson:
                    EndIrmaElvishLesson();
                    SetPanel(Panel.None);
                    break;
                case Panel.Tutorial when tutorialStep == TutorialStep.MorningBriefing:
                    if (ChoicesReady && !CreatureClipDue) morningBriefingHeard = true;
                    SetPanel(Panel.None);
                    break;
                case Panel.Tutorial when tutorialStep == TutorialStep.FirstDayFarewell:
                    if (lastSpeaker != MentorName || lastLine != FirstDayGoodbye) npcSpeech.Say(MentorName, FirstDayGoodbye);
                    LeaveAfterFirstVisitor();
                    break;
                case Panel.Tutorial when tutorialStep == TutorialStep.OpeningFarewell:
                    if (lastSpeaker != MentorName || lastLine != GuildOpeningLine) npcSpeech.Say(MentorName, GuildOpeningLine);
                    SetPanel(Panel.None, keepVoice: true);
                    break;
                case Panel.MissionReview:
                    BackFromRequestReview();
                    break;
                case Panel.RequestBoard:
                    BackFromRequestBoard();
                    break;
                case Panel.PaperThrow:
                    CancelPaperThrow();
                    break;
                case Panel.PaperShop:
                    LeavePaperShop();
                    break;
                default:
                    SetPanel(Panel.None);
                    break;
            }
        }

        private void ReleaseSettingsKey(KeyCode key)
        {
            if (key == KeyCode.Escape) settingsEscapeHeld = false;
            else if (key == KeyCode.Return || key == KeyCode.KeypadEnter) settingsEnterHeld = false;
        }

        private void DrawSettings(float x, float y)
        {
            GUI.DrawTexture(new Rect(x+69,y+27,242,125),coverLogo,ScaleMode.ScaleToFit);
            Label(new Rect(x+69,y+155,392,66),"Настройки",heading,52,Ink);
            Fill(new Rect(x+70,y+227,385,1),DocumentRule);
            float left = x+71;
            musicLevel = CoverVolume(left,y+254,"Музыка",musicLevel);
            float voice = CoverVolume(left,y+342,"Голоса NPC",npcSpeech.Level);
            if (voice != npcSpeech.Level) npcSpeech.Level = voice;
            if (CoverTextButton(new Rect(left,y+418,154,32),"Прослушать",voice > 0))
                npcSpeech.Say(MentorName,"Добро пожаловать в гильдию «Красный Дракон».");
            Fill(new Rect(left,y+458,383,1),DocumentRule);

            Label(new Rect(left,y+474,382,37),"Разрешение",heading,29,Ink);
            var size = displaySizes[selectedSize];
            var resolution = new Rect(left,y+523,382,41);
            Stroke(resolution,DocumentRule);
            Label(resolution,$"{size.x} × {size.y}",center,23,Ink);
            if (CoverTextButton(new Rect(left,y+523,50,41),"‹",selectedSize > 0,32)) selectedSize--;
            if (CoverTextButton(new Rect(left+332,y+523,50,41),"›",selectedSize < displaySizes.Count-1,32)) selectedSize++;

            var toggle = new Rect(left,y+582,382,40);
            var check = new Rect(left+2,y+591,23,23);
            Stroke(check,Burgundy);
            if (selectedFullscreen) Diamond(check.center.x,check.center.y,10,Burgundy);
            Label(new Rect(left+39,toggle.y,340,40),"Полный экран",caption,21,Ink);
            if (ClickNamedControl("Полный экран",toggle.Contains(paperPointer)))
            {
                selectedFullscreen = !selectedFullscreen;
                SelectDisplaySize(size);
            }

            if (CoverButton(x+56,y+616,menuSeal,"Сохранить")) CloseSettings(true);
            if (CoverTextButton(new Rect(left+115,y+728,152,35),"Отмена · Esc")) CloseSettings(false);
        }

        private void DrawPause(float width, float height)
        {
            Fill(new Rect(0, 0, width, height), new Color(.08f, .04f, .03f, .60f));
            if (settingsOpen)
            {
                float x = (width - 1440) * .5f + 275;
                float y = (height - 810) * .5f;
                Frame(new Rect(x + 38, y + 12, 815, 784), true);
                DrawSettings(x,y);
                if (!settingsOpen) return;
                float right = x + 500;
                Fill(new Rect(x + 477,y + 225,1,355),DocumentRule);
                roomVolume = CoverVolume(right,y+254,"Громкость зала",roomVolume,315);
                AudioListener.volume = roomVolume;
                mouseSpeed = CoverVolume(right,y+342,"Скорость обзора",mouseSpeed,315,.4f,2);
                return;
            }

            var box = new Rect((width-400)*.5f,(height-404)*.5f,400,404);
            Frame(box,true);
            Label(new Rect(box.x+26,box.y+23,348,48),"Пауза",center,35,Ink);
            Fill(new Rect(box.x+30,box.y+76,340,1),DocumentRule);
            float xButton = box.x + 30;
            if (adminActivity == AdminActivity.Shift)
            {
                if (PauseButton(xButton,box.y+103,"Продолжить")) ResumeGame();
                if (PauseButton(xButton,box.y+165,"Настройки")) OpenSettings();
                if (PauseButton(xButton,box.y+227,"К админ-панели")) ReturnToAdmin();
                return;
            }
            if (pauseConfirmation != PauseConfirmation.None)
            {
                bool restart = pauseConfirmation == PauseConfirmation.Restart;
                string prompt = restart ? "Вернуться к началу этой смены?" : "Выйти в главное меню?";
                Label(new Rect(xButton,box.y+104,340,43),prompt,center,20,Ink);
                string detail = restart ? "Действия за эту смену сбросятся." : "Продолжить можно с последнего сохранения.";
                Label(new Rect(xButton,box.y+155,340,40),detail,center,15,SoftInk);
                if (PauseButton(xButton,box.y+233,restart ? "Начать заново" : "Выйти"))
                {
                    if (restart) QueueShiftRestart();
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                }
                if (PauseButton(xButton,box.y+284,"Назад")) pauseConfirmation = PauseConfirmation.None;
                return;
            }

            if (PauseButton(xButton,box.y+94,"Продолжить")) ResumeGame();
            if (PauseButton(xButton,box.y+146,"Сохранить"))
            {
                if (guildClosed && !GuestPresent) SaveClosedDay();
                else SaveOpenShift();
                pauseFeedback = checkpointMessage;
            }
            if (PauseButton(xButton,box.y+198,"Начать день заново",shiftOpening != null)) pauseConfirmation = PauseConfirmation.Restart;
            if (PauseButton(xButton,box.y+250,"Настройки")) OpenSettings();
            if (PauseButton(xButton,box.y+302,"Выход в меню")) pauseConfirmation = PauseConfirmation.Leave;
            if (pauseFeedback != null)
                Label(new Rect(xButton,box.y+352,340,28),pauseFeedback,center,15,pauseFeedback == "Смена сохранена" ? Moss : Burgundy);
        }

        private bool PauseButton(float x, float y, string text, bool enabled=true)
        {
            var box = new Rect(x,y,340,41);
            bool over = enabled && box.Contains(paperPointer);
            Fill(box,over ? new Color32(116, 50, 53, 255) : enabled ? Burgundy : new Color32(158, 125, 103, 125));
            Stroke(box,over ? Gold : DocumentRule);
            Label(box,text,center,20,enabled ? Ivory : SoftInk);
            return ClickNamedControl(text,over,enabled);
        }

        private float CoverVolume(float x, float y, string title, float value, float width=382, float min=0, float max=1)
        {
            var bar = new Rect(x+4,y+54,width-8,5);
            var hit = new Rect(x-6,y+39,width+12,35);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(paperPointer))
                draggedCoverSlider = title;
            if (draggedCoverSlider == title && e.button == 0 &&
                (e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.rawType == EventType.MouseUp))
            {
                value = Mathf.Round(Mathf.Lerp(min,max,(paperPointer.x-bar.x)/bar.width)*100)*.01f;
                if (e.rawType == EventType.MouseUp) draggedCoverSlider = null;
                e.Use();
            }
            Label(new Rect(x,y,width-102,36),title,heading,29,Ink);
            Label(new Rect(x+width-78,y+1,76,35),$"{Mathf.RoundToInt(value*100)} %",center,20,SoftInk);
            Fill(bar,DocumentRule);
            float amount = bar.width * Mathf.InverseLerp(min,max,value);
            Fill(new Rect(bar.x,bar.y,amount,bar.height),Burgundy);
            float knob = bar.x+amount;
            Diamond(knob,bar.center.y,16,Burgundy);
            Diamond(knob,bar.center.y,9,Gold);
            return value;
        }

        private bool CoverTextButton(Rect rect, string text, bool enabled=true, int size=17)
        {
            bool over = rect.Contains(paperPointer);
            if (enabled && over) Fill(rect,new Color(.56f,.30f,.13f,.12f));
            Color ink = enabled ? Burgundy : new Color(.39f,.25f,.16f,.42f);
            Label(rect,text,center,size,ink);
            Fill(new Rect(rect.x+12,rect.yMax-3,rect.width-24,1),ink);
            return ClickNamedControl(text,over,enabled);
        }
    }
}
