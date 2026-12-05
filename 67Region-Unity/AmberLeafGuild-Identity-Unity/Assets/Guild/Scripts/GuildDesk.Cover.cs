using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private Texture2D cover, coverLogo, menuButtonBase, menuSeal, menuQuill, menuKey, menuSettings;
        private string pressedCoverButton;
        private bool confirmNewBook;
        private float mouseSpeed, roomVolume;

        private void OpenCover()
        {
            cover = Resources.Load<Texture2D>("Guild/Cover");
            coverLogo = Resources.Load<Texture2D>("Guild/UI/GuildLogo");
            menuButtonBase = Resources.Load<Texture2D>("Guild/UI/MenuButtonBase");
            menuSeal = Resources.Load<Texture2D>("Guild/UI/MenuSeal");
            menuQuill = Resources.Load<Texture2D>("Guild/UI/MenuQuill");
            menuKey = Resources.Load<Texture2D>("Guild/UI/MenuKey");
            menuSettings = Resources.Load<Texture2D>("Guild/UI/MenuSettings");
            mouseSpeed = Mathf.Clamp(GuildPreferences.Read("MouseSpeed", 1), .4f, 2);
            roomVolume = Mathf.Clamp01(GuildPreferences.Read("RoomVolume", .8f));
            AudioListener.volume = roomVolume;
            PrepareCheckpoint();
            ReadHonours();
            SetPanel(Panel.Cover);
        }

        private void StartFromCover()
        {
            if (coverSection != CoverSection.Main) return;
            if (checkpoint != null && !confirmNewBook) ContinueSavedDay();
            else
            {
                BeginNarrativeWeek();
                BeginTutorial();
                RememberShiftOpening();
            }
            confirmNewBook = false;
        }

        private void DrawCover(float width, float height)
        {
            if (coverIntro)
            {
                DrawCoverIntro(width, height);
                return;
            }
            Fill(new Rect(0, 0, width, height), Ink);
            float x=(width-1440)*.5f,y=(height-810)*.5f;
            GUI.DrawTexture(new Rect(0, 0, width, height), cover, ScaleMode.ScaleAndCrop);
            if (settingsOpen)
            {
                DrawSettings(x,y);
                return;
            }
            if (DrawCoverSection(width, height)) return;
            GUI.DrawTexture(new Rect(x+43,y+27,456,229),coverLogo,ScaleMode.ScaleToFit);
            Label(new Rect(x+69,y+258,435,49),Title,heading,36,Ink);
            Fill(new Rect(x+69,y+312,380,1),DocumentRule);
            if (confirmNewBook)
            {
                Label(new Rect(x+69,y+364,389,61),"При первом сохранении новая игра заменит прежнюю.",body,18,SoftInk);
                if (CoverButton(x+56,y+430,menuQuill,"Начать новую игру")) StartFromCover();
                if (CoverButton(x+56,y+530,menuKey,"Назад")) confirmNewBook=false;
            }
            else
            {
                string resume=checkpoint==null ? "Продолжить" : "Продолжить · смена "+(checkpoint.version == 3 ? checkpoint.day : checkpoint.day+1);
                if (checkpoint?.week?.finished == true) resume = "Итоги демоверсии";
                if (CoverButton(x+56,y+316,menuSeal,resume,checkpoint!=null)) StartFromCover();
                if (CoverButton(x+56,y+419,menuQuill,"Новая игра"))
                {
                    if (checkpoint!=null) confirmNewBook=true;
                    else StartFromCover();
                }
                if (CoverButton(x+56,y+522,menuSettings,"Настройки")) OpenSettings();
                if (CoverButton(x+56,y+625,menuKey,"Выход")) Application.Quit();
                if (BoundDialogueButton(new Rect(width-240,height-114,216,42), "Админ-панель")) coverSection = CoverSection.Admin;
                if (BoundDialogueButton(new Rect(width-240,height-63,216,42), "Достижения")) { honoursPage = 0; coverSection = CoverSection.Honours; }
            }
            if (checkpointMessage!=null) Label(new Rect(x+69,y+744,389,54),checkpointMessage,body,15,Burgundy);
        }

        private bool CoverButton(float x,float y,Texture2D icon,string text,bool enabled=true)
        {
            var plate = new Rect(x + 4, y + 24, 400, 84);
            var iconSlot = new Rect(plate.x + 25, plate.center.y - 29, 58, 58);
            bool over = plate.Contains(paperPointer);
            Color previous=GUI.color;
            GUI.color=!enabled ? new Color(.70f,.66f,.63f,.65f) :
                pressedCoverButton==text && over ? new Color(.87f,.78f,.65f) :
                over ? new Color(1f,.94f,.82f) : Color.white;
            GUI.DrawTexture(plate,menuButtonBase,ScaleMode.ScaleToFit);
            GUI.DrawTexture(iconSlot,icon,ScaleMode.ScaleToFit);
            GUI.color=previous;
            Label(new Rect(plate.x + 91, plate.y, plate.width - 115, plate.height),text,center,22,enabled ? Ink : SoftInk);
            return ClickNamedControl(text,over,enabled);
        }

        private bool ClickNamedControl(string id,bool over,bool enabled=true)
        {
            Event input=Event.current;
            if (enabled && over && input.type==EventType.MouseDown && input.button==0)
            {
                pressedCoverButton=id;
                input.Use();
            }
            else if (input.rawType==EventType.MouseUp && input.button==0 && pressedCoverButton==id)
            {
                pressedCoverButton=null;
                input.Use();
                return enabled && over;
            }
            return false;
        }

        private void SavePreferences()
        {
            PlayerPrefs.SetFloat("MouseSpeed", mouseSpeed);
            PlayerPrefs.SetFloat("RoomVolume", roomVolume);
            PlayerPrefs.SetFloat("GuildMusic", musicLevel);
            PlayerPrefs.SetFloat("GuildVoiceVolume", npcSpeech.Level);
            PlayerPrefs.Save();
        }

    }
}
