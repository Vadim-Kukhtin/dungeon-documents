using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private static void DeskStation(Transform parent, GuildStation.Kind kind, Vector3 position, Vector3 size)
        {
            Transform spot = Group(parent, kind.ToString(), position);
            spot.gameObject.layer = GuildStation.Layer;
            var hit = spot.gameObject.AddComponent<BoxCollider>();
            hit.size = size;
            hit.isTrigger = true;
            spot.gameObject.AddComponent<GuildStation>().station = kind;
        }

        private void BuildCounter(Transform root)
        {
            Block(root, "Основа стойки", new Vector3(0, .55f, 0), new Vector3(3.38f, 1.09f, .72f), darkWood, .054f, true);
            Block(root, "Карниз стойки", new Vector3(0, 1.10f, 0), new Vector3(3.59f, .19f, .91f), trimWood, .051f);
            Block(root, "Столешница стойки", new Vector3(0, 1.209f, 0), new Vector3(3.70f, .10f, .96f), honeyWood, .035f);
            Block(root, "Медная полоска", new Vector3(0, 1.074f, -.469f), new Vector3(3.49f, .034f, .036f), patina, .008f);
            foreach (float x in new[] { -1.15f, 0f, 1.15f })
            {
                Block(root, "Филёнка стойки", new Vector3(x, .57f, -.367f), new Vector3(.98f, .70f, .082f), trimWood, .038f);
                Block(root, "Внутренняя рамка", new Vector3(x, .57f, -.417f), new Vector3(.79f, .53f, .036f), honeyWood, .025f);
                Block(root, "Деревянная вставка", new Vector3(x, .57f, -.443f), new Vector3(.70f, .45f, .027f), trimWood, .018f);
            }
            DragonEmblem(Group(root, "Клеймо гильдии", new Vector3(0, .58f, -.467f)),.37f);
            AddCounterProps(root);
            DeskStation(root, GuildStation.Kind.Journal, new Vector3(.065f, 1.30f, .02f), new Vector3(.75f,.13f,.50f));
            DeskStation(root, GuildStation.Kind.Bell, new Vector3(-.85f, 1.34f, .10f), new Vector3(.34f,.19f,.34f));
            FitPaperCabinet(root);
        }

        // Update the existing, dressed hall without regenerating the rest of the scene.
        public static void UpdatePaperCabinet()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
            var counter = GameObject.Find("Стойка администратора");
            if (!counter) throw new InvalidDataException("Reception counter is missing.");
            FitPaperCabinet(counter.transform);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        private static void FitPaperCabinet(Transform root)
        {
            Transform back = root.Find("Основа стойки");
            back.localPosition = new Vector3(0,.55f,-.31f);
            back.localScale = new Vector3(1,1,.14f);
            var wood = back.GetComponent<MeshRenderer>().sharedMaterial;
            var oak = root.Find("Столешница стойки").GetComponent<MeshRenderer>().sharedMaterial;
            var brass = root.Find("Медная полоска").GetComponent<MeshRenderer>().sharedMaterial;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Guild/Models/CounterShelves.fbx");
            var cabinet = root.Find("Полки для заявлений");
            if (!cabinet)
            {
                cabinet = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,root)).transform;
                cabinet.name = "Полки для заявлений";
            }
            var finishes = new Dictionary<string,Material>();
            foreach (var obj in root.Find("Предметы на стойке · Blender").GetComponentsInChildren<MeshRenderer>())
                foreach (var mat in obj.sharedMaterials) finishes[mat.name] = mat;
            int stocks = 0;
            foreach (var part in cabinet.GetComponentsInChildren<MeshRenderer>())
            {
                string key = part.name.Split('.')[0];
                part.sharedMaterial = key switch
                {
                    "CabinetUpright" or "Bullnose" => wood,
                    "Shelf" or "Stile" => oak,
                    "Bead" or "ShelfPeg" or "IndexFrame" => brass,
                    "UpperTop" or "LowerTop" or "Gathering" or "IndexLetters" => finishes["Страницы журнала"],
                    "BoundFolio" or "FolioBoard" or "IndexFace" => finishes["Бордовый переплёт журнала"],
                    "LinenTie" => finishes["Обрез журнала"],
                    _ => part.sharedMaterial
                };
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                if (part.name != "UpperTop" && part.name != "LowerTop") continue;
                Vector3 center = root.InverseTransformPoint(part.bounds.center);
                string name = part.name=="UpperTop" ? "Бланки на верхней полке" : "Бланки на нижней полке";
                var stock = root.Find(name);
                if (!stock)
                {
                    DeskStation(root, GuildStation.Kind.Forms, center+Vector3.up*.019f, new Vector3(.60f,.11f,.40f));
                    stock = root.GetChild(root.childCount-1);
                    stock.name = name;
                }
                stock.position = part.bounds.center;
                stock.GetComponent<BoxCollider>().size = new Vector3(.58f,.025f,.37f);
                stock.GetComponent<GuildStation>().topSheet = part;
                stocks++;
            }
            if (stocks != 2) throw new InvalidDataException("Both stacks need a removable top sheet.");
            BindCounterQuill(root);
        }

        private static void BindCounterQuill(Transform counter)
        {
            var parts=new List<Renderer>();
            MeshRenderer shaft=null,ink=null;
            foreach (var mesh in counter.Find("Предметы на стойке · Blender").GetComponentsInChildren<MeshRenderer>())
            {
                if (mesh.name=="Pooled ink") ink=mesh;
                if (mesh.name=="Tapered quill shaft") shaft=mesh;
                if (mesh.name!="Tapered quill shaft" && mesh.name!="Hand-cut feather vane" &&
                    !mesh.name.StartsWith("Feather barb",System.StringComparison.Ordinal)) continue;
                parts.Add(mesh);
                GameObjectUtility.SetStaticEditorFlags(mesh.gameObject,0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh.gameObject);
            }
            if (!shaft || !ink || parts.Count<3) throw new InvalidDataException("The Blender quill needs its shaft, feather and ink surface.");
            if (!counter.TryGetComponent(out GuildCounterQuill quill)) quill=counter.gameObject.AddComponent<GuildCounterQuill>();
            quill.Configure(parts.ToArray());
        }

        private void AddCounterProps(Transform root)
        {
            const string modelPath = "Assets/Guild/Models/ReceptionDeskProps.fbx";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (!model)
                throw new FileNotFoundException("Import the Blender reception desk props before generating the hall.", modelPath);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            instance.name = "Предметы на стойке · Blender";
            instance.transform.localPosition = Vector3.up * 1.26f;
            instance.transform.localRotation = Quaternion.Euler(0, 180, 0);

            Material brightMetal = Matte("Полированная латунь стойки", 0xD7A759, null, .49f);
            brightMetal.SetFloat("_Metallic", .26f);
            Material agedMetal = Matte("Патина стойки", 0xA66E3B, null, .33f);
            agedMetal.SetFloat("_Metallic", .21f);
            var slots = new Dictionary<string, Material>
            {
                ["LedgerLeather"] = Matte("Бордовый переплёт журнала", 0x723744, fabricGrain),
                ["LeatherEdge"] = Matte("Кромка журнала", 0x9A5B49, fabricGrain),
                ["Vellum"] = Matte("Страницы журнала", 0xEDD3A0, paperGrain),
                ["PageEdges"] = Matte("Обрез журнала", 0xC4A17C, paperGrain),
                ["SepiaInk"] = Matte("Чернила на страницах", 0x734432),
                ["FadedRule"] = Matte("Разлиновка журнала", 0xBCA079),
                ["Ribbon"] = Matte("Лента закладки", 0xA5483D, fabricGrain),
                ["PolishedBrass"] = brightMetal,
                ["AntiqueBrass"] = agedMetal,
                ["DarkWalnut"] = darkWood,
                ["BlackenedIron"] = iron,
                ["InkGlaze"] = Matte("Глазурованная чернильница", 0x405A58, null, .55f),
                ["LiquidInk"] = Matte("Чернила в чернильнице", 0x241B25, null, .56f),
                ["CreamFeather"] = Matte("Писчее перо", 0xEDD9B1, paperGrain),
                ["FeatherBarbs"] = Matte("Бородки пера", 0xBC8E62),
                ["LanternGlass"] = Emissive("Матовая слюда фонаря", 0xDBA965, 0xFFC66E, .58f),
                ["OliveCloth"] = books[1],
                ["RustCloth"] = books[0]
            };
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i].name;
                    if (!slots.TryGetValue(name, out Material surface))
                        throw new InvalidDataException("Unknown Blender reception prop material: " + name);
                    materials[i] = surface;
                }
                renderer.sharedMaterials = materials;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        private void BuildBookcase(Transform root)
        {
            Block(root, "Задник шкафа", new Vector3(0, 1.35f, .22f), new Vector3(1.96f, 2.65f, .17f), darkWood, .034f, true);
            foreach (float x in new[] { -1.01f, 1.01f })
                Block(root, "Боковина шкафа", new Vector3(x, 1.37f, 0), new Vector3(.14f, 2.75f, .59f), trimWood);
            foreach (float y in new[] { .18f, .80f, 1.42f, 2.04f, 2.67f })
                Block(root, "Полка шкафа", new Vector3(0, y, -.01f), new Vector3(2.12f, .107f, .65f), honeyWood, .024f);
            Block(root, "Верх шкафа", new Vector3(0, 2.74f, 0), new Vector3(2.21f, .15f, .70f), darkWood, .033f);
            for (int row = 0; row < 4; row++)
            {
                float x = -.90f;
                float y = .24f + row * .62f;
                while (x < .76f)
                {
                    float width = Range(.106f, .177f);
                    float height = Range(.25f, .46f);
                    float center = x + width / 2;
                    Material cover = books[random.Next(books.Length)];
                    Block(root, "Переплёт книги", new Vector3(center, y + height / 2, -.07f), new Vector3(width, height, .33f), cover, .018f);
                    Block(root, "Тиснение", new Vector3(center, y + height * .72f, -.240f), new Vector3(width * .73f, .036f, .016f), patina, .005f);
                    if (row % 2 == 0)
                        Block(root, "Ярлык", new Vector3(center, y + height * .23f, -.24f), new Vector3(width * .45f, .044f, .017f), brass, .004f);
                    x += width + Range(.016f, .043f);
                }
            }
            Cylinder(root, "Кувшин", new Vector3(-.57f, 2.93f, .04f), .27f, .30f, blueGlass);
            Solid(root, "Крышка кувшина", PrimitiveType.Sphere, new Vector3(-.57f, 3.10f, .04f), new Vector3(.18f, .052f, .18f), darkStone);
            ClosedBook(root, new Vector3(.38f, 2.82f, 0), .54f, books[2]);
        }

        private void BuildFireplace(Transform root)
        {
            Block(root, "Кладка камина", new Vector3(0, 1.66f, .23f), new Vector3(2.21f, 3.38f, .57f), grout, .062f);
            Block(root, "Каминный подиум", new Vector3(0, .064f, -.36f), new Vector3(2.60f, .16f, 1.36f), darkStone, .05f, true);
            Block(root, "Каменная губа", new Vector3(0, .137f, -.44f), new Vector3(2.66f, .094f, 1.37f), stone, .035f);
            Block(root, "Копоть в проёме", new Vector3(0, .83f, -.095f), new Vector3(1.61f, 1.36f, .083f), unlitBlack, .028f);
            for (int row = 0; row < 8; row++)
            {
                float y = .29f + row * .385f;
                for (int col = -2; col <= 2; col++)
                {
                    if (row < 4 && Mathf.Abs(col) < 2) continue;
                    float x = col * .437f + (row % 2) * .061f;
                    Block(root, "Выступающий камень", new Vector3(x, y, -.119f + Range(-.025f, .028f)),
                        new Vector3(.408f, .35f, .16f), (row + col * 2) % 3 == 0 ? darkStone : stone, .042f);
                }
            }
            const float radius = .72f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI / 9;
                float b = (i + 1) * Mathf.PI / 9;
                Beam(root, "Камни арки камина", new Vector3(Mathf.Cos(a) * radius, .82f + Mathf.Sin(a) * radius, -.293f),
                    new Vector3(Mathf.Cos(b) * radius, .82f + Mathf.Sin(b) * radius, -.293f), .198f, .276f, i == 4 ? cream : stone);
            }
            foreach (float x in new[] { -radius, radius })
                Block(root, "Основание арки", new Vector3(x, .49f, -.30f), new Vector3(.19f, .71f, .27f), stone, .033f);
            Block(root, "Каминная полка", new Vector3(0, 1.92f, -.20f), new Vector3(2.41f, .16f, .58f), darkWood, .045f);
            Block(root, "Резной карниз камина", new Vector3(0, 2.02f, -.20f), new Vector3(2.49f, .086f, .63f), honeyWood, .026f);
            Lantern(Group(root, "Лампа на камине", new Vector3(-.75f, 2.065f, -.21f)), .23f);
            ClosedBook(root, new Vector3(.65f, 2.062f, -.20f), .42f, books[4]);
            Transform fire = Group(root, "Огонь", new Vector3(0, .16f, -.35f));
            for (int i = 0; i < 4; i++)
            {
                Transform log = Cylinder(fire, "Полено", new Vector3(0, .073f + i * .016f, -.15f + .09f * i), .18f, .66f, darkWood);
                log.localRotation = Quaternion.Euler(0, -19 + i * 17, 89);
            }
            var flames = new List<Transform>();
            for (int i = 0; i < 9; i++)
            {
                float x = (i % 5 - 2) * .165f;
                float height = Range(.34f, .82f);
                Transform piece = Solid(fire, "Язык пламени", PrimitiveType.Sphere, new Vector3(x, height * .38f, -.06f + i / 5 * .15f),
                    new Vector3(.15f, height, .12f), i % 3 == 0 ? flameGold : flameOrange);
                flames.Add(piece);
            }
            var embers = new Transform[14];
            for (int i = 0; i < embers.Length; i++)
                embers[i] = Solid(fire, "Искра", PrimitiveType.Sphere, Vector3.up * .35f, Vector3.one * .03f, i % 3 == 0 ? flameGold : flameOrange);
            Light glow = Point(fire, "Отблеск камина", new Vector3(0, .68f, -.46f), 0xFF963F, 3.4f, 5.7f);
            fire.gameObject.AddComponent<GuildFire>().SetFlames(glow, flames.ToArray(), embers);
        }

        private void BuildTable(Transform root, float size)
        {
            Cylinder(root, "Столешница", new Vector3(0, .83f, 0), size * 1.83f, .15f, trimWood);
            Cylinder(root, "Поверхность столешницы", new Vector3(0, .918f, 0), size * 1.76f, .041f, honeyWood);
            Cylinder(root, "Ножка стола", new Vector3(0, .41f, 0), .24f, .82f, darkWood);
            Cylinder(root, "Опора стола", new Vector3(0, .085f, 0), size * 1.23f, .16f, darkWood);
            ColliderBox(root, "Объём стола", new Vector3(0, .48f, 0), new Vector3(size * 1.34f, .94f, size * 1.34f));
            Block(root, "Салфетка", new Vector3(0, .945f, 0), new Vector3(size * .80f, .024f, size * 1.27f), size > 1 ? wine : moss, .010f);
            ClosedBook(root, new Vector3(-size * .27f, .963f, .10f), .37f, books[4]);
            Lantern(Group(root, "Настольная лампа", new Vector3(.18f, .952f, size * .24f)), .23f);
            Cylinder(root, "Кружка", new Vector3(.20f, 1.021f, -.24f), .135f, .138f, cream);
            Cylinder(root, "Чай", new Vector3(.20f, 1.089f, -.24f), .107f, .007f, darkWood);
            for (int i = 0; i < (size > 1 ? 3 : 2); i++)
            {
                float angle = .42f + i * (size > 1 ? 2.11f : 2.58f);
                Transform seat = Group(root, "Табурет", new Vector3(Mathf.Cos(angle) * size * 1.25f, 0, Mathf.Sin(angle) * size * 1.26f));
                Block(seat, "Сиденье", new Vector3(0, .49f, 0), new Vector3(.48f, .12f, .47f), trimWood, .046f, true);
                Block(seat, "Подушка", new Vector3(0, .57f, 0), new Vector3(.39f, .07f, .38f), size > 1 ? moss : wine, .029f);
                foreach (float x in new[] { -.16f, .16f })
                foreach (float z in new[] { -.16f, .16f })
                    Block(seat, "Ножка табурета", new Vector3(x, .238f, z), new Vector3(.07f, .46f, .07f), darkWood, .012f);
            }
        }

        private void BuildSideboard(Transform root)
        {
            Block(root, "Рама скамьи", new Vector3(0, .45f, 0), new Vector3(.64f, .72f, 1.79f), trimWood, .05f, true);
            Block(root, "Подушка скамьи", new Vector3(0, .83f, 0), new Vector3(.65f, .14f, 1.76f), burgundy, .053f);
            Block(root, "Спинка скамьи", new Vector3(-.32f, 1.14f, 0), new Vector3(.17f, .74f, 1.85f), darkWood, .033f);
            for (int i = 0; i < 3; i++)
                Block(root, "Подушка спинки", new Vector3(-.213f, 1.14f, -.55f + .55f * i), new Vector3(.18f, .52f, .46f), wine, .055f);
            Transform chest = Group(root, "Сундук", new Vector3(.03f, 0, 1.59f));
            Block(chest, "Деревянный короб", new Vector3(0, .29f, 0), new Vector3(.94f, .53f, .65f), trimWood, .048f, true);
            Block(chest, "Крышка сундука", new Vector3(0, .57f, 0), new Vector3(.99f, .16f, .70f), honeyWood, .048f);
            foreach (float x in new[] { -.28f, .28f })
            {
                Block(chest, "Стяжка на крышке", new Vector3(x, .651f, 0), new Vector3(.082f, .025f, .65f), iron, .006f);
                Block(chest, "Стяжка на коробе", new Vector3(x, .35f, -.33f), new Vector3(.075f, .53f, .023f), iron, .006f);
            }
            Block(chest, "Замок", new Vector3(0, .43f, -.346f), new Vector3(.15f, .16f, .048f), brass, .021f);
        }

        private void BuildGreenery(Transform root)
        {
            foreach (Vector3 position in new[] { new Vector3(7.02f, 0, 3.65f), new Vector3(-6.70f, 0, 2.67f), new Vector3(.74f, 0, 4.69f) })
            {
                Transform pot = Group(root, "Горшок с миртом", position);
                Cylinder(pot, "Глиняный горшок", new Vector3(0, .28f, 0), .56f, .56f, darkStone);
                Cylinder(pot, "Борт горшка", new Vector3(0, .54f, 0), .64f, .10f, stone);
                Cylinder(pot, "Земля", new Vector3(0, .594f, 0), .51f, .022f, darkWood);
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * 2.40f;
                    float length = Range(.23f, .49f);
                    Vector3 start = new Vector3(0, .56f, 0);
                    Vector3 tip = new Vector3(Mathf.Cos(angle) * length, Range(.85f, 1.30f), Mathf.Sin(angle) * length);
                    Beam(pot, "Ветка", start, tip, .033f, .036f, moss);
                    Vector3 delta = tip - start;
                    Transform cluster = Solid(pot, "Лист мирта", PrimitiveType.Sphere, tip - delta * .14f,
                        new Vector3(.118f, .26f, .052f), i % 3 == 0 ? moss : leaf);
                    cluster.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                }
                ColliderBox(pot, "Объём горшка", new Vector3(0, .3f, 0), new Vector3(.48f, .60f, .48f));
            }
        }

        private void ClosedBook(Transform root, Vector3 position, float width, Material cover)
        {
            Transform closed = Group(root, "Книга", position);
            closed.localRotation = Quaternion.Euler(0, Range(-21f, 21f), 0);
            Block(closed, "Переплёт", new Vector3(0, width * .098f, 0), new Vector3(width, width * .196f, width * .76f), cover, .014f);
            Block(closed, "Обрез", new Vector3(width * .05f, width * .095f, -.015f), new Vector3(width * .87f, width * .12f, width * .74f), cream, .009f);
        }

        private static Transform Cylinder(Transform parent, string label, Vector3 position, float diameter, float height, Material material)
        {
            return Solid(parent, label, PrimitiveType.Cylinder, position, new Vector3(diameter, height / 2, diameter), material);
        }
    }
}
