using UnityEngine;
using UnityEditor;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private Transform BuildRegistryDesk(Transform root, out GuildCard[] inspection)
        {
            Block(root, "Столешница", new Vector3(0, 1.015f, 0), new Vector3(.90f, .095f, 1.23f), honeyWood, .038f);
            Block(root, "Деревянный задник", new Vector3(-.398f, .50f, 0), new Vector3(.083f, .91f, 1.14f), darkWood);
            foreach (float z in new[] { -.556f, .556f })
            {
                Block(root, "Боковина", new Vector3(0, .53f, z), new Vector3(.78f, .84f, .075f), trimWood, .025f);
                foreach (float x in new[] { -.362f, .362f })
                    Block(root, "Резная ножка", new Vector3(x, .505f, z), new Vector3(.105f, .99f, .093f), darkWood, .018f);
            }
            foreach (float y in new[] { .24f, .60f })
            {
                Block(root, "Открытая полка", new Vector3(-.022f, y, 0), new Vector3(.815f, .063f, 1.134f), trimWood, .023f);
                Block(root, "Латунная кромка полки", new Vector3(.407f, y + .009f, 0), new Vector3(.019f, .019f, 1.075f), patina, .005f);
            }
            StackForms(root, new Vector3(.124f, .637f, -.314f), 6);
            StackForms(root, new Vector3(.14f, .278f, -.255f), 9);
            StackForms(root, new Vector3(.12f, 1.065f, .425f), 4);

            Font cardFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Guild/Art/Inter-Regular.ttf");
            Material[] badgeColors = new Material[(int)GuildRank.S + 1];
            for (int i = 0; i < badgeColors.Length; i++)
            {
                Color32 tint = GuildCard.RankColor((GuildRank)i);
                badgeColors[i] = Matte("Картон ранга " + (GuildRank)i, (tint.r << 16) | (tint.g << 8) | tint.b, fabricGrain, .28f);
            }
            Transform tray = Group(root, "Лоток с жетонами", new Vector3(-.17f, 1.062f, .339f));
            Block(tray, "Дно лотка", new Vector3(0, .014f, 0), new Vector3(.338f, .027f, .331f), darkWood, .012f);
            Block(tray, "Сукно лотка", new Vector3(0, .031f, 0), new Vector3(.298f, .013f, .290f), wine, .008f);
            foreach (float x in new[] { -.164f, .164f })
                Block(tray, "Борт лотка", new Vector3(x, .040f, 0), new Vector3(.029f, .056f, .334f), trimWood, .009f);
            foreach (float z in new[] { -.154f, .154f })
                Block(tray, "Борт лотка", new Vector3(0, .040f, z), new Vector3(.320f, .056f, .028f), trimWood, .009f);
            for (int i = 0; i < badgeColors.Length; i++)
            {
                if (i < 4)
                    MakeBadge(tray, new Vector3(-.075f + .15f * (i / 2), .038f, -.073f + .146f * (i % 2)),
                        (GuildRank)i, badgeColors[i], cardFont, .50f);
                else
                    MakeBadge(root, new Vector3(.198f - (i - 4) * .126f, .639f, .309f + (i - 4) * .047f),
                        (GuildRank)i, badgeColors[i], cardFont, .66f);
            }

            Transform book = Group(root, "Книга регистрации", new Vector3(-.105f, 1.066f, -.267f));
            Material registerLeather = Matte("Красная кожа книги учёта", 0xA42E2F, fabricGrain);
            Block(book, "Кожаный переплёт", new Vector3(0, .021f, 0), new Vector3(.495f, .037f, .57f), registerLeather, .015f);
            foreach (float z in new[] { -.135f, .135f })
            {
                Block(book, "Лист книги", new Vector3(.005f, .047f, z), new Vector3(.460f, .024f, .258f), paper, .009f);
                for (int row = 0; row < 7; row++)
                {
                    float x = -.169f + row * .055f;
                    Block(book, "Строчка имён", new Vector3(x, .060f, z + .034f), new Vector3(.010f, .002f, .141f - row % 3 * .013f), patina, .0007f);
                    Block(book, "Номер записи", new Vector3(x, .060f, z - .084f), new Vector3(.012f, .002f, .034f), trimWood, .0007f);
                }
            }
            Block(book, "Тесьма", new Vector3(.031f, .057f, 0), new Vector3(.48f, .009f, .024f), wine, .004f);

            Transform pad = Group(root, "Коврик для проверки жетона", new Vector3(.235f, 1.062f, .014f));
            Block(pad, "Кожаная подкладка", new Vector3(0, .010f, 0), new Vector3(.20f, .021f, .282f), burgundy, .008f);
            inspection = new GuildCard[badgeColors.Length];
            for (int i = 0; i < inspection.Length; i++)
            {
                inspection[i] = MakeBadge(pad, new Vector3(0, .026f, 0), (GuildRank)i, badgeColors[i], cardFont, 1f);
                inspection[i].gameObject.SetActive(false);
            }
            return book;
        }

        private void StackForms(Transform root, Vector3 position, int count)
        {
            Transform stack = Group(root, "Пачка регистрационных бланков", position);
            stack.localRotation = Quaternion.Euler(0, -9, 0);
            for (int i = 0; i < count; i++)
                Block(stack, "Регистрационный бланк", new Vector3((i % 3 - 1) * .011f, .004f + i * .008f, 0),
                    new Vector3(.305f, .010f, .205f), i % 3 == 0 ? cream : paper, .002f);
            float top = count * .008f + .003f;
            for (int line = 0; line < 4; line++)
                Block(stack, "Разлиновка бланка", new Vector3(.095f - line * .048f, top, .017f),
                    new Vector3(.007f, .003f, .119f), patina, .001f);
        }

        private GuildCard MakeBadge(Transform parent, Vector3 position, GuildRank rank, Material stock, Font font, float scale)
        {
            Transform root = Group(parent, "Удостоверение " + rank, position);
            root.localScale = Vector3.one * scale;
            Block(root, "Прямоугольная основа", new Vector3(0, .005f, 0), new Vector3(.166f, .010f, .254f), stock, .002f);
            Block(root, "Бумажное поле", new Vector3(.004f, .011f, .005f), new Vector3(.134f, .004f, .218f), paper, .001f);
            Block(root, "Полоса ранга", new Vector3(-.049f, .016f, 0), new Vector3(.038f, .004f, .222f), stock, .001f);
            Block(root, "Линия имени", new Vector3(.045f, .015f, 0), new Vector3(.002f, .003f, .194f), patina, .0004f);
            PrintCardLine(root, "Ранг", new Vector3(-.049f, .020f, -.076f), rank.ToString(), font, Shade(0xFFF0CE), .009f);
            TextMesh name = PrintCardLine(root, "Имя владельца", new Vector3(.019f, .020f, 0), "", font, Shade(0x402A26), .007f);
            GuildCard card = root.gameObject.AddComponent<GuildCard>();
            card.Configure(name);
            return card;
        }

        private static TextMesh PrintCardLine(Transform root, string label, Vector3 position, string contents, Font font, Color inkColor, float size)
        {
            Transform print = Group(root, label, position);
            print.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.left);
            TextMesh text = print.gameObject.AddComponent<TextMesh>();
            text.text = contents;
            text.font = font;
            text.fontSize = 48;
            text.characterSize = size;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = inkColor;
            print.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return text;
        }
    }
}
