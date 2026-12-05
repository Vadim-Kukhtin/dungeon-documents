using System;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildMissionSheet : IDisposable
    {
        private static readonly Color32 Brown = new Color32(64, 34, 24, 255);
        private static readonly Color32 Burgundy = new Color32(125, 52, 42, 255);
        private static readonly Color32 Brass = new Color32(166, 112, 57, 255);
        private static readonly Quaternion Face = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        private readonly Transform paper;
        private readonly Transform notePage;
        private readonly TextMesh noteHeading, noteTitle, noteText, noteSignOff;
        private readonly Material ink;
        private readonly TextMesh title, client, rank, fee, danger, brief, delivery, talents, signature;
        private readonly TextMesh[] numbers = new TextMesh[AdventurerStats.Count];
        private readonly Texture2D coinTexture;
        private readonly Sprite flatSprite, coinSprite;
        private readonly SpriteRenderer rankFill;
        private readonly GuildMissionRadar radar = new();
        private readonly SpriteRenderer chart;
        private readonly SpriteRenderer autograph;
        internal GuildMissionSheet(Transform leaf, Material ink, Font regular, Font heading)
        {
            paper = new GameObject("Печать поручения").transform;
            paper.SetParent(leaf,false);
            notePage = new GameObject("Записка").transform;
            notePage.SetParent(leaf,false);
            noteHeading = Text(notePage,ink,regular,-.178f,.218f,Burgundy);
            noteTitle = Text(notePage,ink,heading,-.178f,.154f,Brown);
            noteText = Text(notePage,ink,regular,-.178f,.069f,Brown);
            noteSignOff = Text(notePage,ink,heading,-.151f,-.175f,Burgundy);
            notePage.gameObject.SetActive(false);
            this.ink = ink;
            flatSprite = SpriteFor(Texture2D.whiteTexture);
            coinTexture = MakeCoin();
            coinSprite = SpriteFor(coinTexture);

            PlaceImage(Resources.Load<Sprite>("Guild/UI/LeafSeal"), new Vector2(-.161f, .226f), Vector2.one * .043f, Color.white);
            Caption(regular, -.127f, .235f, "КРАСНЫЙ ДРАКОН   ·   ПОРУЧЕНИЕ", .014f, .309f, Burgundy);
            Rule(.194f);
            title = Text(paper, ink, heading, -.185f, .179f, Brown);
            client = Text(paper, ink, regular, -.185f, .130f, Burgundy);

            var badge = new Vector2(-.139f, .086f);
            PlaceImage(flatSprite, badge, new Vector2(.092f, .039f), Brass, .0036f).sortingOrder = -3;
            rankFill = PlaceImage(flatSprite, badge, new Vector2(.086f, .033f), Color.white);
            rankFill.sortingOrder = -2;
            rank = Text(paper, ink, heading, -.178f, .099f, new Color32(255, 246, 217, 255));
            PlaceImage(coinSprite, new Vector2(-.064f, .086f), Vector2.one * .027f, Color.white);
            fee = Text(paper, ink, heading, -.046f, .099f, Brown);
            danger = Text(paper, ink, regular, .026f, .095f, Brown);
            Rule(.060f);

            brief = Text(paper, ink, regular, -.185f, .047f, Brown);
            delivery = Text(paper, ink, regular, -.185f, -.038f, Brown);
            Rule(-.098f);

            Caption(heading, -.185f, -.113f, "Навыки", .023f, .128f, Burgundy);
            talents = Text(paper, ink, regular, -.185f, -.145f, Brown);
            PlaceImage(flatSprite, new Vector2(-.051f, -.176f), new Vector2(.0013f, .120f), Brass);
            Caption(heading, -.033f, -.108f, "Требования", .0185f, .218f, Burgundy);
            chart = PlaceImage(null, new Vector2(.026f, -.185f), Vector2.one * .115f, Color.white);
            for (int i = 0; i < numbers.Length; i++)
                numbers[i] = Text(paper, ink, regular, .096f, -.140f - i * .016f, Brown);
            Rule(-.242f);
            signature = Text(paper, ink, regular, -.185f, -.249f, Burgundy);
            autograph = PlaceImage(null, new Vector2(.099f, -.257f), new Vector2(.112f, .112f), Color.white);
        }

        internal void Print(GuildMission mission, Sprite customerSignature)
        {
            var loose = GuildSortingPaper.ForStamp(mission.proof.stamp);
            bool personal = loose?.IsNote == true;
            paper.gameObject.SetActive(!personal);
            notePage.gameObject.SetActive(personal);
            if (personal)
            {
                GuildIdentityModel.Fit(noteHeading, loose.heading, .017f, .36f);
                GuildIdentityModel.Fit(noteTitle, mission.title, .042f, .36f);
                string[] paragraphs = mission.brief.Split('\n');
                for (int i=0; i<paragraphs.Length; i++) paragraphs[i] = Wrap(paragraphs[i], 32);
                FitParagraph(noteText, string.Join("\n", paragraphs), .024f, .36f, .216f);
                GuildIdentityModel.Fit(noteSignOff, loose.signOff, .023f, .332f);
                return;
            }
            GuildIdentityModel.Fit(title, mission.title, .042f, .373f);
            string contract = GuildDesk.NarrativeContractLabel(mission);
            GuildIdentityModel.Fit(client, contract == null ? mission.client : contract + "   ·   " + mission.client, .018f, .365f);
            GuildIdentityModel.Fit(rank, "РАНГ " + mission.rank, .021f, .081f);
            rankFill.color = (Color)Color32.Lerp(GuildCard.RankColor(mission.rank), new Color32(47, 28, 27, 255), .38f);
            GuildIdentityModel.Fit(fee, mission.fee.ToString(), .024f, .061f);
            danger.color = mission.canKill ? Burgundy : new Color32(63, 80, 45, 255);
            GuildIdentityModel.Fit(danger, mission.canKill ? "ОПАСНО ДЛЯ ЖИЗНИ" : "БЕЗ УГРОЗЫ ЖИЗНИ", .014f, .165f);
            FitParagraph(brief, Wrap(mission.brief, 47), .019f, .372f, .078f);
            FitParagraph(delivery, Wrap("К сдаче: " + mission.ReturnInstructions, 56), .015f, .372f, .053f);
            FitParagraph(talents, Wrap(GuildMission.TalentNames(mission.required, mission.needsAnyTalent), 17), .017f, .120f, .087f);
            GuildIdentityModel.Fit(signature, mission.OralReport ? "Принимает администратор" :
                mission.proof.UsesItems ? "Добычу проверяет гильдия" : "Подпись заказчика", .014f, .198f);
            autograph.sprite = customerSignature;

            AdventurerStats requirements = mission.Requirements;
            var texture = radar.GetTexture(default, requirements, 0, 1);
            if (!chart.sprite) chart.sprite = SpriteFor(texture);
            for (int i = 0; i < numbers.Length; i++)
                GuildIdentityModel.Fit(numbers[i], AdventurerStats.Label(i) + "  " + requirements.Value(i), .0135f, .097f);
        }

        private static void FitParagraph(TextMesh text, string value, float size, float width, float height)
        {
            GuildIdentityModel.Fit(text, value, size, width);
            float printedHeight = text.GetComponent<MeshRenderer>().localBounds.size.y * text.transform.localScale.y;
            if (printedHeight > height) text.transform.localScale *= height / printedHeight;
        }

        private void Rule(float height) =>
            PlaceImage(flatSprite, new Vector2(0, height), new Vector2(.37f, .0013f), Brass);

        private void Caption(Font font, float x, float y, string value, float size, float width, Color color) =>
            GuildIdentityModel.Fit(Text(paper, ink, font, x, y, color), value, size, width);

        private SpriteRenderer PlaceImage(Sprite sprite, Vector2 at, Vector2 size, Color color, float depth = .0040f)
        {
            var image = new GameObject("Графика заявки").AddComponent<SpriteRenderer>();
            image.transform.SetParent(paper, false);
            image.transform.localPosition = new Vector3(at.x, depth, at.y);
            image.transform.localRotation = Face;
            Vector3 bounds = sprite ? sprite.bounds.size : Vector3.one;
            image.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1);
            image.sprite = sprite;
            image.color = color;
            image.sortingOrder = -1;
            return image;
        }

        private static Sprite SpriteFor(Texture2D texture) =>
            Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
                texture.width, 0, SpriteMeshType.FullRect);

        internal static TextMesh Text(Transform parent, Material ink, Font font, float x, float top, Color color)
        {
            var text = new GameObject("Текст заявки").AddComponent<TextMesh>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = new Vector3(x, .0053f, top);
            text.transform.localRotation = Face;
            text.anchor = TextAnchor.UpperLeft;
            text.font = font;
            text.fontSize = 84;
            text.characterSize = .017f;
            text.lineSpacing = .93f;
            text.color = color;
            text.richText = false;
            var renderer = text.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return text;
        }

        internal static string Wrap(string value, int width)
        {
            var text = new StringBuilder();
            int col = 0;
            foreach (string word in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (col + 1 + word.Length > width && col > 0)
                {
                    text.Append('\n');
                    col = 0;
                }
                if (col > 0) { text.Append(' '); col++; }
                text.Append(word);
                col += word.Length;
            }
            return text.ToString();
        }

        private static Texture2D MakeCoin()
        {
            const int size = 80;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Золотая монета" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + .5f, y + .5f) - Vector2.one * (size * .5f);
                float radius = p.magnitude;
                if (radius > 38.5f) continue;
                float shine = Mathf.Clamp01(.45f + (p.y - p.x) * .009f);
                Color32 tone = radius > 35 ? new Color32(125, 69, 26, 255)
                    : radius > 28 ? Color32.Lerp(new Color32(177, 105, 29, 255), new Color32(255, 222, 121, 255), shine)
                    : Color32.Lerp(new Color32(169, 105, 32, 255), new Color32(247, 187, 71, 255), shine);
                float diamond = Mathf.Abs(p.x) + Mathf.Abs(p.y) * .72f;
                if (diamond < 15) tone = diamond > 11 ? new Color32(128, 74, 28, 255) : new Color32(255, 224, 128, 255);
                tone.a = (byte)(255 * Mathf.Clamp01(38.5f - radius));
                pixels[y * size + x] = tone;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public void Dispose()
        {
            if (chart && chart.sprite) UnityEngine.Object.Destroy(chart.sprite);
            UnityEngine.Object.Destroy(flatSprite);
            UnityEngine.Object.Destroy(coinSprite);
            UnityEngine.Object.Destroy(coinTexture);
            radar.Dispose();
        }
    }
}
