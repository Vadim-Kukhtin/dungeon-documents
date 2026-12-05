using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly string[] ApplicationGuideLines =
        {
            "Заполняя бланк используй печатные буквы, чтобы легче было разобрать.",
            "Все пункты ты заполняешь для себя, расспросить их ты можешь у посетителя",
            "Принадлежность к магии и характеристики можно проверить с помощью приборов на твоем столе",
            "Если ты ошиблась или решила не брать Авантюриста то смело выкидывай бланк"
        };
        private bool applicationGuideSeen;
        private int applicationGuidePage = -1;
        private float guidePageBegan;
        private Texture2D guideVisitor, guideSphere, guideHex, guideBasket;

        private bool ApplicationGuideActive => applicationGuidePage >= 0;

        private void BeginApplicationGuide()
        {
            if (applicationGuideSeen || correctingCard.HasValue) return;
            const string path = "Guild/UI/ApplicationGuide/";
            guideVisitor ??= Resources.Load<Texture2D>(path + "Visitor");
            guideSphere ??= Resources.Load<Texture2D>(path + "Sphere");
            guideHex ??= Resources.Load<Texture2D>(path + "Hex");
            guideBasket ??= Resources.Load<Texture2D>(path + "Basket");
            SetApplicationGuidePage(0);
        }

        private void SetApplicationGuidePage(int page)
        {
            applicationGuidePage = page;
            guidePageBegan = Time.unscaledTime;
            lastLine = null;
            npcSpeech.Stop();
        }

        private void AdvanceApplicationGuide()
        {
            if (applicationGuidePage + 1 == ApplicationGuideLines.Length) FinishApplicationGuide();
            else SetApplicationGuidePage(applicationGuidePage + 1);
        }

        private void FinishApplicationGuide()
        {
            applicationGuideSeen = true;
            applicationGuidePage = -1;
            npcSpeech.Stop();
            pressedCoverButton = null;
            trackingPaperMouse = false;
            settingsClosedFrame = applicationOpenedFrame = Time.frameCount;
            CaptureLook(false);
        }

        private void DrawApplicationGuide(float width, float height)
        {
            Fill(new Rect(0, 0, width, height), new Color32(43, 25, 20, 128));
            var box = new Rect((width - 970) * .5f, (height - 620) * .5f, 970, 620);
            Frame(box, true);
            Label(new Rect(box.x + 40, box.y + 20, 671, 57), "Как заполнить бланк", heading, 39, Ink);
            Label(new Rect(box.xMax - 136, box.y + 23, 92, 54), $"{applicationGuidePage + 1} / {ApplicationGuideLines.Length}", center, 22, Burgundy);
            Fill(new Rect(box.x + 39, box.y + 81, box.width - 78, 1), DocumentRule);

            var visual = new Rect(box.x + 40, box.y + 103, box.width - 80, 334);
            switch (applicationGuidePage)
            {
                case 0:
                    DrawGuideKeyboard(visual);
                    break;
                case 1:
                    DrawGuidePicture(visual, guideVisitor);
                    break;
                case 2:
                    var left = new Rect(visual.x + 18, visual.y, 417, visual.height - 35);
                    var right = new Rect(visual.xMax - 435, visual.y, 417, visual.height - 35);
                    DrawGuidePicture(left, guideSphere);
                    DrawGuidePicture(right, guideHex);
                    Label(new Rect(left.x, left.yMax + 4, left.width, 31), "Сфера стихий", center, 18, SoftInk);
                    Label(new Rect(right.x, right.yMax + 4, right.width, 31), "Измерительный шестигранник", center, 18, SoftInk);
                    break;
                case 3:
                    Rect illustration = DrawGuidePicture(visual, guideBasket);
                    if (guideBasket) DrawGuideThrowArc(illustration);
                    break;
            }

            string line = ApplicationGuideLines[applicationGuidePage];
            bool lineReady = VoiceDialogue(MentorName, line);
            var portrait = new Rect(box.x + 40, box.y + 454, 74, 74);
            Frame(portrait, false);
            if (mentor) DrawPortrait(new Rect(portrait.x + 4, portrait.y + 4, 66, 66), mentor.Portrait, .49f);
            Label(new Rect(portrait.xMax + 18, portrait.y - 3, 179, 26), MentorName, heading, 24, Burgundy);
            if (lineReady) Label(new Rect(portrait.xMax + 18, portrait.y + 28, 790, 54), line, body, 21, Ink);
            Fill(new Rect(box.x + 39, box.y + 550, box.width - 78, 1), DocumentRule);

            var previous = new Rect(box.x + 39, box.y + 565, 132, 38);
            var next = new Rect(box.xMax - 230, previous.y, 191, previous.height);
            bool last = applicationGuidePage == ApplicationGuideLines.Length - 1;
            if (CoverTextButton(previous, "‹  Назад", applicationGuidePage > 0))
                SetApplicationGuidePage(applicationGuidePage - 1);
            else if (CoverTextButton(new Rect(box.center.x - 103, previous.y, 206, previous.height), "Пропустить · Esc"))
                FinishApplicationGuide();
            else if (BoundDialogueButton(next, last ? "К бланку · Enter" : "Дальше · Enter"))
                AdvanceApplicationGuide();
        }

        private Rect DrawGuidePicture(Rect bounds, Texture2D art)
        {
            if (!art) return bounds;
            float scale = Mathf.Min(bounds.width / art.width, bounds.height / art.height);
            var picture = new Rect(bounds.center.x - art.width * scale / 2, bounds.y, art.width * scale, art.height * scale);
            GUI.DrawTexture(picture, art, ScaleMode.ScaleToFit);
            Stroke(picture, DocumentRule);
            return picture;
        }

        private void DrawGuideKeyboard(Rect box)
        {
            const string example = "ТИМ";
            const float interval = .58f;
            float time = Mathf.Repeat(Time.unscaledTime - guidePageBegan, 4.15f) - .50f;
            int index = Mathf.FloorToInt(time / interval);
            int count = Mathf.Clamp(index + 1, 0, example.Length);
            char active = index >= 0 && index < example.Length && time - index * interval < .30f ? example[index] : '\0';
            var preview = new Rect(box.center.x - 218, box.y + 14, 436, 66);
            Frame(preview, true);
            Label(preview, example.Substring(0, count), center, 33, Ink);

            var keyboard = new Rect(box.center.x - 337, box.y + 107, 674, 193);
            Frame(keyboard, false);
            for (int row = 0; row < InkKeys.Length; row++)
            {
                string symbols = InkKeys[row];
                float left = keyboard.center.x - (symbols.Length * 49 - 5) * .5f;
                for (int i = 0; i < symbols.Length; i++)
                {
                    bool pressed = symbols[i] == active;
                    var key = new Rect(left + i * 49, keyboard.y + 19 + row * 54 + (pressed ? 3 : 0), 44, 43);
                    Fill(key, pressed ? Gold : Ivory);
                    Stroke(key, DocumentRule);
                    Label(key, symbols[i].ToString(), center, 21, Ink);
                }
            }
            Label(new Rect(box.x, box.yMax - 31, box.width, 30), "F2 · Русская клавиатура", center, 17, SoftInk);
        }

        private static void DrawGuideThrowArc(Rect picture)
        {
            // Coordinates follow the paper in the hand and the basket in the gameplay capture.
            Vector2 from = picture.position + new Vector2(picture.width * .62f, picture.height * .51f);
            Vector2 to = picture.position + new Vector2(picture.width * .317f, picture.height * .212f);
            Vector2 top = picture.position + new Vector2(picture.width * .445f, picture.height * .035f);
            Vector2 Arc(float t) => Vector2.Lerp(Vector2.Lerp(from, top, t), Vector2.Lerp(top, to, t), t);
            for (int i = 0; i < 10; i++) DrawHintLine(Arc(i * .10f), Arc(i * .10f + .059f), 2.7f, Ivory);
            Vector2 along = (to - Arc(.90f)).normalized;
            Vector2 side = new Vector2(-along.y, along.x);
            DrawHintLine(to, to - along * 13 + side * 6, 3.2f, Ivory);
            DrawHintLine(to, to - along * 13 - side * 6, 3.2f, Ivory);
        }
    }
}
