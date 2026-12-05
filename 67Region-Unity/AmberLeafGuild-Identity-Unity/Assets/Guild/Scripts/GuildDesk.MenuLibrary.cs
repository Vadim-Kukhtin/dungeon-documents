using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum CoverSection { Main, Honours, Admin }
        private enum AdminTab { Shifts, Visitors, Games }
        private CoverSection coverSection;
        private static AdminTab adminTab;
        private static int previewDay = 1;
        private int honoursPage;
        private readonly HashSet<string> profileHonours = new();

        private string HonourFile(int tile) => Path.Combine(saveFolder, "Honours", tile + ".flag");

        private void ReadHonours()
        {
            profileHonours.Clear();
            foreach (var entry in AchievementBadges)
                if (File.Exists(HonourFile(entry.Value.tile))) profileHonours.Add(entry.Key);
            if (checkpoint?.week?.achievements != null)
                foreach (string name in checkpoint.week.achievements)
                    StoreHonour(name == "С Новым годом!" ? GuidingStarHonour : name);
            if (checkpoint?.classicRicochet == true) StoreHonour(RicochetTitle);
        }

        private void StoreHonour(string name)
        {
            if (!AchievementBadges.TryGetValue(name, out var badge) || !profileHonours.Add(name)) return;
            try
            {
                string file = HonourFile(badge.tile);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (File.Open(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite)) { }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("Не удалось сохранить достижение «" + name + "». " + e.Message);
            }
        }

        private bool DrawCoverSection(float width, float height)
        {
            if (coverSection == CoverSection.Main) return false;
            bool honours = coverSection == CoverSection.Honours;
            Fill(new Rect(0, 0, width, height), new Color(.10f,.055f,.04f,.68f));
            var box = new Rect((width-1070)*.5f,(height-684)*.5f,1070,684);
            Frame(box,true);
            float x = box.x + 36, y = box.y + 26;
            Label(new Rect(x,y,710,66),honours ? "Достижения" : "Админ-панель",heading,48,Ink);
            if (honours)
                Label(new Rect(box.xMax-300,y+16,255,38),$"Получено  {profileHonours.Count} / {AchievementBadges.Count}",center,22,Burgundy);
            Fill(new Rect(x,y+70,998,1),DocumentRule);
            if (honours) DrawHonours(box); else DrawAdminTabs(box);
            Fill(new Rect(x,box.yMax-86,998,1),DocumentRule);
            if (BoundDialogueButton(new Rect(x,box.yMax-68,192,42),"В главное меню")) coverSection = CoverSection.Main;
            return true;
        }

        private void DrawHonours(Rect box)
        {
            const int perPage = 8;
            foreach (var entry in AchievementBadges)
            {
                int slot = entry.Value.tile - honoursPage * perPage;
                if (slot < 0 || slot >= perPage) continue;
                float x = box.x + 36 + slot % 2 * 508, y = box.y + 112 + slot / 2 * 119;
                bool earned = profileHonours.Contains(entry.Key);
                var tile = new Rect(x+2,y+9,73,73);
                Fill(tile,earned ? Gold : DocumentRule);
                Color tint = GUI.color;
                if (!earned) GUI.color = new Color(.65f,.62f,.59f,.7f);
                DrawBadgeTile(new Rect(tile.x+3,tile.y+3,67,67),entry.Value.tile);
                GUI.color = tint;
                Label(new Rect(x+90,y,395,34),entry.Key,heading,24,Ink);
                Label(new Rect(x+90,y+32,395,46),entry.Value.description,body,17,SoftInk);
                Label(new Rect(x+90,y+79,380,24),earned ? "Получено" : "Закрыто",caption,15,earned ? Moss : SoftInk);
                Fill(new Rect(x,y+108,486,1),DocumentRule);
            }
            int last = (AchievementBadges.Count-1) / perPage;
            float bottom = box.yMax-68;
            if (honoursPage > 0 && BoundDialogueButton(new Rect(box.xMax-374,bottom,115,42),"Назад")) honoursPage--;
            Label(new Rect(box.xMax-253,bottom,100,42),$"{honoursPage+1} / {last+1}",center,20,Ink);
            if (honoursPage < last && BoundDialogueButton(new Rect(box.xMax-147,bottom,110,42),"Дальше")) honoursPage++;
        }

        private bool MenuChoice(Rect rect, string title, bool selected)
        {
            bool over = rect.Contains(paperPointer);
            Fill(rect,selected ? Burgundy : over ? new Color32(238,209,154,240) : new Color32(219,190,145,98));
            Stroke(rect,selected || over ? Gold : DocumentRule);
            Label(rect,title,center,20,selected ? Ivory : Ink);
            return ClickNamedControl(title,over);
        }

        private void DrawAdminTabs(Rect box)
        {
            float x = box.x+36, y = box.y+112;
            if (MenuChoice(new Rect(x,y,245,51),"Смены",adminTab == AdminTab.Shifts)) adminTab = AdminTab.Shifts;
            if (MenuChoice(new Rect(x+253,y,245,51),"Приход героев",adminTab == AdminTab.Visitors)) adminTab = AdminTab.Visitors;
            if (MenuChoice(new Rect(x+506,y,245,51),"Мини-игры",adminTab == AdminTab.Games)) adminTab = AdminTab.Games;
            y += 83;
            if (adminTab == AdminTab.Games)
            {
                Label(new Rect(x,y,920,46),"Корзина для бумаг",heading,32,Ink);
                Label(new Rect(x,y+51,720,54),"Десять бумажных шариков. Когда они закончатся, Боб соберёт промахи и принесёт их к стойке.",body,21,SoftInk);
                if (BoundDialogueButton(new Rect(x+746,y+41,246,50),"Начать броски")) StartPracticeBasket();
                Fill(new Rect(x,y+135,995,1),DocumentRule);
                Label(new Rect(x,y+166,900,50),"Дешифратор",heading,32,Ink);
                if (BoundDialogueButton(new Rect(x,y+237,310,55),"1 · Язык Боба")) StartPracticeCipher(ClipLanguage.Bob);
                if (BoundDialogueButton(new Rect(x+334,y+237,310,55),"2 · Эльфийский")) StartPracticeCipher(ClipLanguage.Elvish);
                if (BoundDialogueButton(new Rect(x+668,y+237,310,55),"3 · Инфернальный")) StartPracticeCipher(ClipLanguage.Infernal);
                return;
            }
            for (int d=1; d<=6; d++)
            {
                string label = d==6 ? "Выходной" : "Смена "+d;
                if (MenuChoice(new Rect(x+(d-1)*167,y,155,45),label,previewDay==d)) previewDay=d;
            }
            y+=73;
            if (adminTab == AdminTab.Shifts)
            {
                Label(new Rect(x,y,940,55),previewDay==6 ? "Выходной в гильдии" : "Начало смены "+previewDay,heading,38,Ink);
                Label(new Rect(x,y+72,894,76),"Пробная игра с начала выбранного дня. Вернуться к выбору можно клавишей F8.",body,22,SoftInk);
                if (BoundDialogueButton(new Rect(x,y+195,315,54),"Войти в выбранный день")) StartPracticeShift(previewDay);
                return;
            }
            Label(new Rect(x,y,970,42),"Чей приход показать?",heading,29,Ink);
            int index = 0;
            if (previewDay <= WeekGuests.Length)
            {
                DrawArrivalChoice(x,y+60,ref index,MentorName,null);
                foreach (string key in WeekGuests[previewDay-1])
                    if (visitorById.TryGetValue(key,out var visitor)) DrawArrivalChoice(x,y+60,ref index,visitor.actor.DisplayName,visitor);
                if (previewDay >= 2 && previewDay <= 4 && fangVisitor?.actor) DrawArrivalChoice(x,y+60,ref index,fangVisitor.name,fangVisitor);
                if (previewDay is 3 or 4 && ravenVisitor?.actor) DrawArrivalChoice(x,y+60,ref index,RavenName,ravenVisitor);
                if (previewDay == 5 && chiefVisitor?.actor) DrawArrivalChoice(x,y+60,ref index,ChiefName,chiefVisitor);
            }
            else DrawArrivalChoice(x,y+60,ref index,bobVisitor.name,bobVisitor);
        }

        private void DrawArrivalChoice(float x,float y,ref int index,string name,Visitor guest)
        {
            var rect = new Rect(x+(index%4)*250,y+(index/4)*52,237,43);
            index++;
            if (BoundDialogueButton(rect,name)) StartPracticeArrival(guest,previewDay);
        }
    }
}
