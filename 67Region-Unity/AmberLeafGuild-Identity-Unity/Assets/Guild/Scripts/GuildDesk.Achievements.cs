using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const string RicochetTitle = "Рикошет";
        private const float AchievementDuration = 4.8f;
        private const float AchievementTextWidth = 465, AchievementDescriptionHeight = 52;
        private static readonly Dictionary<string, (int tile, string description)> AchievementBadges = new()
        {
            ["Первый рабочий день"] = (0, "Твоя подпись стоит под договором с гильдией."),
            ["С чего-то нужно начинать"] = (1, "Тим получил своё первое удостоверение."),
            ["Герой со шваброй"] = (2, "Первое поручение Тима. В гильдии чисто!"),
            ["Кошки-мышки"] = (3, "Кошка госпожи Марты вернулась домой."),
            ["Боб одобряет"] = (4, "Боб сдавал по поручению каждую смену. Блоп!"),
            ["Три искры, четыре проблемы"] = (5, "«Три искры» трижды отметились в журнале поручений."),
            ["Железное сердце"] = (6, "Под охраной Аурена и Вардена дети добрались до праздника."),
            ["Опять потерял"] = (7, "Альдрик снова числится в гильдии. И снова с удостоверением."),
            ["Двойник"] = (8, "Два удостоверения на одно лицо. Хорошо, что ты сверила записи."),
            ["Бульк"] = (9, "Ты расспросила Боба обо всём. Блоп!"),
            ["Это инструмент!"] = (10, "Бран пришёл чинить. Молоток у него для работы."),
            ["Без комментариев"] = (11, "Три предложения о переговорах. Три отказа Вейры."),
            ["Не всё то золото, что горит"] = (12, "Фейерверк Руны зажёг золотую стрелу над крышами."),
            [GuidingStarHonour] = (13, "В Ночь путеводных огней с тракта видна дорога домой."),
            ["До понедельника"] = (14, "Первая рабочая неделя позади. Можно закрывать журнал."),
            [RicochetTitle] = (15, "Мы забыли рикошет, а вы забили рикошетом")
        };

        private readonly Queue<string> achievementPopups = new();
        private float achievementElapsed;
        private bool classicRicochet;
        private Texture2D achievementAtlas;

        private void EarnAchievement(string name)
        {
            if (adminActivity != AdminActivity.None) return;
            if (NarrativeWeek)
            {
                if (week.achievements.Contains(name)) return;
                week.achievements.Add(name);
            }
            else
            {
                if (name != RicochetTitle || classicRicochet) return;
                classicRicochet = true;
            }
            StoreHonour(name);
            achievementPopups.Enqueue(name);
        }

        private void ResetAchievementPopups(bool savedClassicRicochet)
        {
            achievementPopups.Clear();
            achievementElapsed = 0;
            classicRicochet = savedClassicRicochet;
        }

        private void TickAchievementPopup(float dt)
        {
            if (achievementPopups.Count == 0 || ControlMenuOpen || panel == Panel.Cover || DayTransitionActive) return;
            if (dt <= 0) return;
            if (achievementElapsed == 0) PlayDeskSound(DeskCue.Achievement, .42f);
            achievementElapsed += dt;
            if (achievementElapsed < AchievementDuration) return;
            achievementPopups.Dequeue();
            achievementElapsed = 0;
        }

        private void DrawAchievementPopup(float width)
        {
            if (achievementPopups.Count == 0 || ControlMenuOpen) return;
            string name = achievementPopups.Peek();
            var badge = AchievementBadges[name];

            float visibility = Mathf.SmoothStep(0, 1, Mathf.Clamp01(achievementElapsed / .36f)) *
                Mathf.SmoothStep(0, 1, Mathf.Clamp01((AchievementDuration - achievementElapsed) / .32f));
            const float w = 117 + AchievementTextWidth + 23, h = 118;
            var plaque = new Rect((width - w) * .5f, Mathf.Lerp(-h - 6, 16, visibility), w, h);
            Color original = GUI.color;
            GUI.color = new Color(original.r, original.g, original.b, original.a * visibility);
            Fill(new Rect(plaque.x + 2, plaque.y + 4, w, h), new Color(.08f, .025f, .025f, .4f * visibility));
            DrawBoundPanel(plaque, bindingArt, 20);

            var mat = new Rect(plaque.x + 13, plaque.center.y - 43, 86, 86);
            Fill(mat, new Color(.38f, .20f, .09f, visibility));
            Fill(new Rect(mat.x + 1, mat.y + 1, 84, 84), new Color(1, .83f, .49f, visibility));
            Fill(new Rect(mat.x + 3, mat.y + 3, 80, 80), new Color(.50f, .30f, .14f, visibility));
            var inset = new Rect(mat.x + 5, mat.y + 5, 76, 76);
            DrawBadgeTile(inset, badge.tile);

            float left = mat.xMax + 18;
            Label(new Rect(left, plaque.y + 10, AchievementTextWidth, 40), name, heading, 31, new Color32(255, 222, 156, 255));
            Fill(new Rect(left, plaque.y + 53, AchievementTextWidth, 1), new Color(.84f, .64f, .35f, .52f * visibility));
            Label(new Rect(left, plaque.y + 59, AchievementTextWidth, AchievementDescriptionHeight), badge.description, body, 18, Ivory);
            GUI.color = original;
        }

        private void DrawBadgeTile(Rect inset, int tile)
        {
            if (!achievementAtlas) achievementAtlas = Resources.Load<Texture2D>("Guild/UI/AchievementBadges");
            // Atlas rows are authored top to bottom. A half texel inset keeps adjacent paintings out of the frame.
            if (achievementAtlas)
            {
                float margin = .5f / achievementAtlas.width;
                var uv = new Rect(tile % 4 * .25f + margin, (3 - tile / 4) * .25f + margin,
                    .25f - 2 * margin, .25f - 2 * margin);
                GUI.DrawTextureWithTexCoords(inset, achievementAtlas, uv);
            }
        }
    }
}
