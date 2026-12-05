using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private Material townVista;

        private MeshRenderer Vista(Transform root, float z, float width, float height, float uCentre, Vector2[] shape)
        {
            if (!townVista)
            {
                townVista = new Material(Shader.Find("Guild/WindowVista")) { name = "Город за окнами" };
                townVista.mainTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "Town.png");
                UnityEditor.AssetDatabase.CreateAsset(townVista, GeneratedPath + "/TownVista.mat");
            }
            MeshRenderer pane = PanelShape(root, "Вид на город", z, townVista, shape);
            Mesh mesh = pane.GetComponent<MeshFilter>().sharedMesh;
            var uv = new Vector2[shape.Length];
            float spanU = .86f * width / height * townVista.mainTexture.height / townVista.mainTexture.width;
            uCentre = Mathf.Clamp(uCentre, spanU * .5f + .013f, 1 - spanU * .5f - .013f);
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(uCentre + shape[i].x / width * spanU, .07f + shape[i].y / height * .86f);
            mesh.uv = uv;
            UnityEditor.EditorUtility.SetDirty(mesh);
            return pane;
        }

        private void BuildWalls(Transform root)
        {
            Transform back = Group(root, "Северная стена", new Vector3(0, 0, 5.47f));
            EntrancePlaster(back, new Vector3(0, 1.95f, 0), new Vector3(15.26f, 3.90f, .21f));
            Block(back, "Деревянный фриз", new Vector3(0, 3.67f, -.17f), new Vector3(15.51f, .33f, .35f), darkWood, .045f);
            Block(back, "Карниз", new Vector3(0, 3.90f, -.08f), new Vector3(15.59f, .22f, .53f), trimWood, .043f);
            Block(back, "Наличник по верху", new Vector3(0, 3.55f, -.318f), new Vector3(15.37f, .052f, .062f), honeyWood, .012f);
            Block(back, "Нижняя панель", new Vector3(0, .48f, -.175f), new Vector3(15.27f, .95f, .17f), trimWood);
            Block(back, "Поручень", new Vector3(0, .99f, -.22f), new Vector3(15.42f, .13f, .25f), darkWood);
            Block(back, "Плинтус", new Vector3(0, .115f, -.223f), new Vector3(15.43f, .15f, .24f), darkWood);
            for (int i = 0; i < 23; i++)
            {
                float x = -7.27f + i * .661f;
                Block(back, "Филёнка", new Vector3(x, .52f, -.269f), new Vector3(.56f, .68f, .039f), i % 3 == 0 ? honeyWood : trimWood, .030f);
            }
            foreach (float x in new[] { -7.49f, -4.57f, -.62f, 1.18f, 4.27f, 7.49f })
                Post(back, new Vector3(x, 0, -.28f), 3.80f);
            Window(Group(back, "Окно в северной стене", new Vector3(-2.52f, .88f, -.19f)), 1.91f, 2.47f);
            Banner(Group(back, "Герб гильдии", new Vector3(.29f, 1.17f, -.28f)), .82f, 2.07f);
            Sconce(Group(back, "Светильник у доски", new Vector3(3.82f, 2.91f, -.31f)));

            Transform side = Group(root, "Западная стена", new Vector3(-7.58f, 0, .04f));
            side.localRotation = Quaternion.Euler(0, -90, 0);
            Block(side, "Штукатурная стена", new Vector3(0, 1.96f, 0), new Vector3(10.84f, 3.92f, .23f), palePlaster, .052f);
            Block(side, "Верхняя балка", new Vector3(0, 3.74f, 0), new Vector3(10.86f, .25f, .41f), darkWood, .051f);
            Block(side, "Нижняя панель", new Vector3(0, .38f, -.16f), new Vector3(10.84f, .75f, .15f), trimWood);
            Block(side, "Поручень", new Vector3(0, .78f, -.22f), new Vector3(10.83f, .12f, .24f), darkWood);
            for (int i = 0; i < 19; i++)
                Block(side, "Филёнка", new Vector3(-5.12f + i * .57f, .38f, -.265f),
                    new Vector3(.48f, .50f, .053f), i % 2 == 0 ? honeyWood : trimWood, .022f);
            foreach (float x in new[] { -5.24f, -3.24f, -.40f, 2.29f, 5.23f })
                Post(side, new Vector3(x, 0, -.23f), 3.80f);
            Window(Group(side, "Западное окно", new Vector3(-1.85f, .75f, -.20f)), 1.66f, 2.19f);
            Window(Group(side, "Окно за архивом", new Vector3(1.02f, .75f, -.20f)), 1.73f, 2.19f);
            Sconce(Group(side, "Боковой светильник", new Vector3(-3.31f, 2.13f, -.31f)));
        }

        private void Post(Transform wall, Vector3 position, float height)
        {
            Transform post = Group(wall, "Несущая стойка", position);
            Block(post, "Брус", new Vector3(0, height / 2, 0), new Vector3(.27f, height, .36f), darkWood, .037f);
            Block(post, "Верхняя втулка", new Vector3(0, height - .27f, 0), new Vector3(.36f, .16f, .42f), trimWood);
            Block(post, "Опора", new Vector3(0, .22f, 0), new Vector3(.37f, .44f, .44f), darkStone, .036f);
            Block(post, "Верх опоры", new Vector3(0, .46f, 0), new Vector3(.39f, .09f, .46f), stone, .016f);
            Block(post, "Узкая планка", new Vector3(0, (height + .45f) / 2, -.184f),
                new Vector3(.057f, height - .72f, .041f), honeyWood, .009f);
        }

        private void Window(Transform root, float width, float height)
        {
            float radius = width / 2;
            float spring = height - radius;
            var silhouette = new List<Vector2> { new Vector2(-radius, 0), new Vector2(radius, 0) };
            for (int i = 0; i <= 14; i++)
            {
                float angle = i * Mathf.PI / 14;
                silhouette.Add(new Vector2(Mathf.Cos(angle) * radius, spring + Mathf.Sin(angle) * radius));
            }
            blueWindowPanes.Add(Vista(root, -.042f, width, height, root.localPosition.x > 0 ? .86f : .23f, silhouette.ToArray()));
            for (int i = -2; i <= 2; i++)
            {
                float x = i * width / 5;
                if (i < 2)
                {
                    float line = x + width / 10;
                    float finish = spring + Mathf.Sqrt(radius * radius - line * line);
                    Block(root, "Вертикальный переплёт", new Vector3(line, finish / 2, -.076f), new Vector3(.046f, finish, .067f), night, .010f);
                }
            }
            for (int i = 0; i <= 13; i++)
            {
                float a = i * Mathf.PI / 14;
                float b = (i + 1) * Mathf.PI / 14;
                Beam(root, "Камень дуги", new Vector3(Mathf.Cos(a) * (radius + .02f), spring + Mathf.Sin(a) * (radius + .02f), -.12f),
                    new Vector3(Mathf.Cos(b) * (radius + .02f), spring + Mathf.Sin(b) * (radius + .02f), -.12f),
                    .137f, .21f, i % 3 == 0 ? stone : honeyWood);
            }
            foreach (float x in new[] { -radius, radius })
                Block(root, "Боковая рама", new Vector3(x, spring / 2, -.12f), new Vector3(.14f, spring, .21f), darkWood);
            foreach (float y in new[] { spring * .44f, spring * .86f, spring + radius * .40f })
            {
                float half = y < spring ? radius : Mathf.Sqrt(radius * radius - (y - spring) * (y - spring));
                Block(root, "Поперечный переплёт", new Vector3(0, y, -.083f), new Vector3(half * 2, .041f, .062f), night, .008f);
            }
            Block(root, "Подоконник", new Vector3(0, -.025f, -.15f), new Vector3(width + .28f, .13f, .48f), honeyWood, .040f);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * width * .21f;
                List<Renderer> panes = i == 0 ? blueWindowPanes : honeyWindowPanes;
                panes.Add(PanelShape(root, "Алмазное стекло", -.125f, i == 0 ? blueGlass : glass,
                    new Vector2(x, .34f), new Vector2(x + .121f, .52f), new Vector2(x, .70f), new Vector2(x - .121f, .52f)));
            }
        }

        private void Banner(Transform root, float width, float height)
        {
            float half = width / 2;
            PanelShape(root, "Полотнище", -.055f, wine, new Vector2(-half, height), new Vector2(-half, .25f),
                new Vector2(0, 0), new Vector2(half, .25f), new Vector2(half, height));
            PanelShape(root, "Вышитое поле", -.065f, burgundy, new Vector2(-half + .052f, height - .078f),
                new Vector2(-half + .052f, .28f), new Vector2(0, .083f), new Vector2(half - .052f, .28f), new Vector2(half - .052f, height - .078f));
            Block(root, "Держатель знамени", new Vector3(0, height + .03f, -.10f), new Vector3(width + .22f, .071f, .078f), brass);
            foreach (float x in new[] { -half - .11f, half + .11f })
                Solid(root, "Навершие", PrimitiveType.Sphere, new Vector3(x, height + .03f, -.10f), Vector3.one * .114f, brass);
            DragonEmblem(Group(root, "Печать на знамени", new Vector3(0, height * .49f, -.11f)), width*.83f);
        }

        internal static void DragonEmblem(Transform root,float height)
        {
            var sprite=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Guild/Resources/Guild/UI/LeafSeal.png");
            if (!sprite) throw new System.InvalidOperationException("Не удалось загрузить герб гильдии.");
            var emblem=new GameObject("Красный Дракон").AddComponent<SpriteRenderer>();
            emblem.transform.SetParent(root,false);
            emblem.transform.localPosition=new Vector3(0,0,-.012f);
            emblem.transform.localScale=Vector3.one*(height/sprite.bounds.size.y);
            emblem.sprite=sprite;
        }

        private void BuildRugs(Transform root)
        {
            Rug(Group(root, "Ковёр у входа", new Vector3(-.22f, .006f, -1.55f)), 2.95f, 6.58f, wine);
            Rug(Group(root, "Коврик у камина", new Vector3(5.61f, .006f, 2.07f)), 2.57f, 2.30f, moss);
            Transform compass = Group(root, "Печать на ковре", new Vector3(-.22f, .052f, -.18f));
            compass.localRotation = Quaternion.Euler(90, 0, 0);
            DragonEmblem(compass,.94f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                Transform ornament = Group(compass, "Стежок", new Vector3(Mathf.Cos(angle) * .72f, Mathf.Sin(angle) * .72f, -.005f));
                ornament.localRotation = Quaternion.Euler(0, 0, i * 45 + 45);
                Block(ornament, "Ромб", Vector3.zero, new Vector3(.069f, .069f, .012f), brass, .007f);
            }
        }

        private void Rug(Transform root, float width, float length, Material color)
        {
            Block(root, "Тканое полотно", new Vector3(0, .012f, 0), new Vector3(width, .039f, length), burgundy, .012f);
            Block(root, "Цветное поле", new Vector3(0, .028f, 0), new Vector3(width - .103f, .023f, length - .097f), color, .006f);
            foreach (float x in new[] { -width / 2 + .134f, width / 2 - .134f })
            {
                Block(root, "Золотой кант", new Vector3(x, .039f, 0), new Vector3(.034f, .013f, length - .23f), patina, .004f);
                for (float z = -length / 2 + .42f; z < length / 2 - .30f; z += .50f)
                {
                    Transform diamond = Block(root, "Орнамент", new Vector3(x * .89f, .041f, z), new Vector3(.077f, .010f, .077f), patina, .003f);
                    diamond.localRotation = Quaternion.Euler(0, 45, 0);
                }
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Block(root, "Поперечный кант", new Vector3(0, .039f, (length / 2 - .12f) * side), new Vector3(width - .234f, .013f, .038f), patina, .004f);
                for (float x = -width / 2 + .07f; x < width / 2 - .05f; x += .098f)
                    Block(root, "Бахрома", new Vector3(x, .009f, (length / 2 + .035f) * side),
                        new Vector3(.028f, .016f, Range(.09f, .16f)), patina, .005f);
            }
        }

        private void Sconce(Transform root)
        {
            Block(root, "Основание бра", new Vector3(0, -.06f, 0), new Vector3(.23f, .34f, .13f), iron);
            Beam(root, "Кронштейн", new Vector3(0, -.13f, -.06f), new Vector3(0, .04f, -.37f), .072f, .073f, iron);
            Lantern(Group(root, "Лампа", new Vector3(0, .08f, -.38f)), .31f);
            roomLights.Add(Point(root, "Тёплое бра", new Vector3(0, .30f, -.57f), 0xFFD28F, 1.08f, 3.2f));
        }

        private void Lantern(Transform root, float scale)
        {
            Block(root, "Латунное дно", new Vector3(0, scale * .09f, 0), new Vector3(scale, .082f, scale), patina, .025f);
            Block(root, "Свет фонаря", new Vector3(0, scale * .59f, 0), new Vector3(scale * .67f, scale, scale * .67f), candle, .028f);
            foreach (float x in new[] { -.39f, .39f })
            foreach (float z in new[] { -.39f, .39f })
                Block(root, "Стойка фонаря", new Vector3(x, .61f, z) * scale, new Vector3(.13f, 1.04f, .13f) * scale, iron, .010f);
            Block(root, "Крышка фонаря", new Vector3(0, 1.14f * scale, 0), new Vector3(1.05f, .25f, 1.05f) * scale, brass, .023f);
            Solid(root, "Петля фонаря", PrimitiveType.Sphere, new Vector3(0, 1.39f * scale, 0), new Vector3(.23f, .38f, .23f) * scale, iron);
        }
    }
}
