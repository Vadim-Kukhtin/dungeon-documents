using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private static Transform FacingGroup(Transform parent, string name, Vector3 position, float yaw)
        {
            Transform root = Group(parent, name, position);
            root.localRotation = Quaternion.Euler(0, yaw, 0);
            return root;
        }

        private void BuildCeiling(Transform root)
        {
            Transform ceiling = Block(root, "Дощатый потолок", new Vector3(0, 4.02f, .02f),
                new Vector3(15.14f, .16f, 10.78f), trimWood, .035f);
            ceiling.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 7; i++)
            {
                float z = -4.99f + i * 1.67f;
                Block(root, "Поперечная балка", new Vector3(0, 3.82f, z),
                    new Vector3(15.09f, .31f, .22f), darkWood, .040f);
                Block(root, "Строганая кромка", new Vector3(0, 3.665f, z),
                    new Vector3(15.02f, .026f, .18f), honeyWood, .009f);
            }
            foreach (float x in new[] { -5.28f, -2.60f, 2.60f, 5.28f })
                Block(root, "Продольная балка", new Vector3(x, 3.85f, .03f),
                    new Vector3(.15f, .20f, 10.72f), darkWood, .025f);
            for (int i = 0; i < 25; i++)
            {
                float x = -7.09f + i * .59f;
                Block(root, "Шов потолочных досок", new Vector3(x, 3.934f, .03f),
                    new Vector3(.022f, .027f, 10.72f), darkWood, .005f);
            }
            HangingLamp(Group(root, "Подвесная лампа над залом", new Vector3(0, 3.59f, -2.0f)), .36f);
        }

        private void HangingLamp(Transform root, float size)
        {
            for (int i = 0; i < 5; i++)
                Cylinder(root, "Звено подвеса", new Vector3(0, -.035f - i * .054f, 0), .042f, .047f, iron);
            Lantern(Group(root, "Подвесной фонарь", Vector3.down * .74f), size);
            roomLights.Add(Point(root, "Свет подвесного фонаря", new Vector3(0, -.57f, 0), 0xFFCE83, .90f, 4.7f));
        }

        private void BuildEastWall(Transform root)
        {
            Block(root, "Штукатурка", new Vector3(0, 1.97f, 0), new Vector3(10.83f, 3.93f, .23f), plaster, .05f);
            Block(root, "Высокий карниз", new Vector3(0, 3.74f, -.11f), new Vector3(10.87f, .25f, .37f), darkWood, .042f);
            Block(root, "Нижняя панель", new Vector3(0, .45f, -.17f), new Vector3(10.84f, .88f, .19f), trimWood);
            Block(root, "Кромка панели", new Vector3(0, .93f, -.19f), new Vector3(10.82f, .14f, .24f), darkWood);
            foreach (float x in new[] { -5.24f, -3.13f, -1.03f, 1.36f, 3.35f, 5.25f })
                Post(root, new Vector3(x, 0, -.23f), 3.83f);
            Window(Group(root, "Окно у стойки", new Vector3(-2.06f, .86f, -.19f)), 1.41f, 2.35f);
            Window(Group(root, "Окно у посетителей", new Vector3(2.37f, .87f, -.19f)), 1.64f, 2.42f);
            Sconce(Group(root, "Светильник у восточного окна", new Vector3(3.83f, 2.37f, -.28f)));
        }

        private GuildDoor BuildEntrance(Transform root)
        {
            Transform leftLeaf = null;
            Transform rightLeaf = null;
            foreach (int side in new[] { -1, 1 })
            {
                EntrancePlaster(root, new Vector3(4.39f * side, 1.94f, 0), new Vector3(6.58f, 3.88f, .25f));
                Block(root, "Нижняя обшивка", new Vector3(4.42f * side, .44f, -.16f), new Vector3(6.45f, .88f, .17f), trimWood);
                Block(root, "Кант обшивки", new Vector3(4.42f * side, .92f, -.20f), new Vector3(6.48f, .13f, .26f), darkWood);
                foreach (float distance in new[] { 1.33f, 4.62f, 7.40f })
                    Post(root, new Vector3(distance * side, 0, -.24f), 3.79f);
                Window(Group(root, "Окно у входа", new Vector3(3.10f * side, .95f, -.19f)), 1.78f, 2.34f);
                Sconce(Group(root, "Фонарь у входа", new Vector3(1.65f * side, 2.24f, -.23f)));
            }
            EntrancePlaster(root, new Vector3(0, 3.43f, 0), new Vector3(2.55f, .96f, .25f));
            Block(root, "Карниз над входом", new Vector3(0, 3.82f, -.12f), new Vector3(15.42f, .26f, .38f), darkWood, .047f);
            Block(root, "Резная планка", new Vector3(0, 3.64f, -.32f), new Vector3(15.35f, .055f, .068f), honeyWood, .013f);

            const float radius = 1.11f;
            const float spring = 1.77f;
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI / 14f;
                float b = (i + 1) * Mathf.PI / 14f;
                Vector2 first = new Vector2(radius * Mathf.Cos(a), spring + radius * Mathf.Sin(a));
                Vector2 second = new Vector2(radius * Mathf.Cos(b), spring + radius * Mathf.Sin(b));
                PanelShape(root, "Штукатурка над дугой", -.13f, plaster, first, second, new Vector2(second.x, 3.02f),
                    new Vector2(first.x, 3.02f));
                Beam(root, "Камень над входом", new Vector3(first.x, first.y, -.22f),
                    new Vector3(second.x, second.y, -.22f), .19f, .36f, i % 4 == 0 ? cream : stone);
            }
            foreach (int side in new[] { -1, 1 })
            {
                Block(root, "Боковина входа", new Vector3(radius * side, spring / 2, -.22f),
                    new Vector3(.20f, spring, .36f), stone, .032f);
                Transform hinge = Group(root, side < 0 ? "Левая створка" : "Правая створка", new Vector3(1.02f * side, 0, .10f));
                if (side < 0) leftLeaf = hinge;
                else rightLeaf = hinge;
                Block(hinge, "Створка из дуба", new Vector3(-side * .504f, .875f, 0),
                    new Vector3(1.005f, 1.735f, .105f), darkWood, .030f);
                for (int i = 0; i < 4; i++)
                    Block(hinge, "Доска двери", new Vector3(-side * (.131f + i * .249f), .875f, -.06f),
                        new Vector3(.237f, 1.65f, .041f), i % 2 == 0 ? honeyWood : trimWood, .018f);
                foreach (float y in new[] { .31f, 1.33f })
                    Block(hinge, "Оковка двери", new Vector3(-side * .504f, y, -.086f),
                        new Vector3(.95f, .075f, .05f), iron, .012f);
                Block(hinge, "Латунная накладка", new Vector3(-side * .87f, .87f, -.091f), new Vector3(.118f, .19f, .037f), patina, .017f);
                Solid(hinge, "Ручка двери", PrimitiveType.Sphere, new Vector3(-side * .87f, .89f, -.131f),
                    new Vector3(.074f, .074f, .068f), brass);
            }
            Block(root, "Каменный порог", new Vector3(0, .012f, .09f), new Vector3(2.25f, .13f, .90f), stone, .048f);
            Block(root, "Ступень во двор", new Vector3(0, -.087f, .78f), new Vector3(2.37f, .18f, .65f), darkStone, .045f);
            Block(root, "Плитка во дворе", new Vector3(0, -.17f, 1.84f), new Vector3(4.55f, .20f, 2.75f), stone, .035f);
            for (int row = 0; row < 7; row++)
            for (int col = -2; col <= 2; col++)
                Block(root, "Брусчатка", new Vector3(col * .44f + row % 2 * .13f, -.06f, 1.08f + row * .348f),
                    new Vector3(.41f, .10f, .315f), (col + row) % 3 == 0 ? darkStone : stone, .024f);
            courtyardSky = Vista(root, 3.71f, 6.2f, 4.52f, .53f, new[]
            {
                new Vector2(-3.1f, 0), new Vector2(3.1f, 0), new Vector2(3.1f, 4.52f), new Vector2(-3.1f, 4.52f)
            });
            courtyardSky.transform.localPosition += Vector3.down * .70f;
            for (int i = 0; i < 16; i++)
            {
                float x = -2.64f + i * .36f;
                Solid(root, "Силуэт кроны во дворе", PrimitiveType.Sphere, new Vector3(x, Range(.27f, 1.64f), Range(2.71f, 3.68f)),
                    new Vector3(Range(.62f, .89f), Range(1.05f, 1.86f), .42f), i % 3 == 0 ? moss : leaf);
            }
            Block(root, "Каменная ограда во дворе", new Vector3(0, .27f, 2.74f),
                new Vector3(4f, .69f, .29f), stone, .035f);
            GuildDoor door = root.gameObject.AddComponent<GuildDoor>();
            door.Configure(leftLeaf, rightLeaf);
            return door;
        }

        private void EntrancePlaster(Transform root, Vector3 position, Vector3 size)
        {
            Transform wall = Block(root, "Штукатурка", position, size, palePlaster, .05f);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
