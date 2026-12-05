using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private const string ScenePath = "Assets/Guild/Scenes/GuildHall.unity";
        private const string ArtPath = "Assets/Guild/Art/";
        private const string GeneratedPath = "Assets/Guild/Hall Assets";

        private enum Grain { Wood, Stone, Fabric, Paper }
        private readonly System.Random random = new System.Random(1709);
        private Material[] boards;
        private Material darkWood, trimWood, honeyWood, floorEdge, plaster, palePlaster, stone, darkStone, grout;
        private Material brass, patina, wine, burgundy, moss, paper, cream, iron, glass, blueGlass, candle, flameOrange;
        private Material flameGold, unlitBlack, leaf, night, courtyard;
        private Material[] books;
        private Material contact;
        private Material pixelSprite;
        private Texture2D woodGrain, stoneGrain, fabricGrain, paperGrain;
        private readonly List<Light> roomLights = new List<Light>();
        private readonly List<Renderer> honeyWindowPanes = new List<Renderer>();
        private readonly List<Renderer> blueWindowPanes = new List<Renderer>();
        private Renderer courtyardSky;

        [MenuItem("Гильдия/Открыть тестовую сцену", priority = 20)]
        public static void OpenHall()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void AssembleAndBuild()
        {
            try
            {
                new HallBuilder().Create();
                string[] args = Environment.GetCommandLineArgs();
                int position = Array.IndexOf(args, "-guildBuild");
                if (position >= 0 && position + 1 < args.Length)
                    BuildWindows(args[position + 1]);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void BuildExisting()
        {
            string[] args = Environment.GetCommandLineArgs();
            int position = Array.IndexOf(args, "-guildBuild");
            if (position < 0 || position + 1 >= args.Length)
                throw new ArgumentException("Provide a Windows .exe path after -guildBuild.");
            BuildWindows(args[position + 1]);
        }

        private static void BuildWindows(string output)
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = output,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
        }

        private void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(GeneratedPath))
                AssetDatabase.DeleteAsset(GeneratedPath);
            AssetDatabase.CreateFolder("Assets/Guild", "Hall Assets");

            PlayerSettings.productName = GuildDesk.Title;
            PlayerSettings.companyName = "Amber Leaf";
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 810;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            QualitySettings.antiAliasing = 4;
            QualitySettings.pixelLightCount = 8;
            QualitySettings.shadowDistance = 42;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowCascades = 2;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Shade(0xB79F95);
            RenderSettings.ambientEquatorColor = Shade(0xA27D73);
            RenderSettings.ambientGroundColor = Shade(0x765342);
            RenderSettings.reflectionIntensity = 0.15f;

            MakeMaterials();
            Transform hall = new GameObject("Зал гильдии · 3D").transform;
            BuildFloor(Group(hall, "Дубовый пол"));
            BuildWalls(Group(hall, "Стены и окна"));
            GuildDoor door = BuildEntrance(FacingGroup(hall, "Вход в гильдию", new Vector3(0, 0, -5.40f), 180));
            BuildEastWall(FacingGroup(hall, "Восточная стена", new Vector3(7.58f, 0, .03f), 90));
            BuildCeiling(Group(hall, "Деревянный потолок"));
            BuildRugs(Group(hall, "Ковры и мозаика"));
            BuildCounter(Group(hall, "Стойка администратора", new Vector3(0, 0, 2.53f)));
            Transform registryBook = BuildRegistryDesk(Group(hall, "Стол регистрации", new Vector3(-1.72f, 0, 3.66f)), out GuildCard[] badgeModels);
            BuildBookcase(FacingGroup(hall, "Архив", new Vector3(-5.86f, 0, -4.81f), 180));
            BuildMissionOffice(hall);
            BuildFireplace(FacingGroup(hall, "Камин", new Vector3(5.83f, 0, -4.84f), 180));
            BuildSideboard(Group(hall, "Скамья и сундуки", new Vector3(-6.36f, 0, -1.17f)));
            BuildTable(Group(hall, "Стол посетителей", new Vector3(4.72f, 0, -2.86f)), 1.08f);
            BuildTable(Group(hall, "Чайный столик", new Vector3(-5.42f, 0, -2.90f)), 0.68f);
            BuildGreenery(Group(hall, "Растения", new Vector3(0, 0, 0)));
            BuildPaperColliders(hall);
            GuildDaylight daylight = LightHall(Group(hall, "Освещение"));

            Transform people = new GameObject("Персонажи · 2D").transform;
            Transform administrator = Group(people, "Администратор · за стойкой", new Vector3(0, 0, 3.84f));
            var cameraObject = Group(administrator, "Камера · от первого лица", new Vector3(0, 1.74f, 0)).gameObject;
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Shade(0x261E2C);
            camera.allowMSAA = true;
            camera.allowHDR = false;
            camera.nearClipPlane = 0.045f;
            camera.farClipPlane = 65;
            camera.transform.localRotation = Quaternion.Euler(5.5f, 180f, 0);
            cameraObject.AddComponent<AudioListener>();

            var receptionPosition = new Vector3(0, .025f, 1.01f);
            var courtyardPosition = new Vector3(0, -.016f, -6.71f);
            GuildDesk.DaySchedule[] guests = BuildSchedules(people, camera, courtyardPosition);
            GuildActor mentor = Actor(people, camera, "Ирма · администратор", "GuildMentor", courtyardPosition, 2.10f, 8);
            mentor.gameObject.SetActive(false);

            Transform locations = new GameObject("Маршрут посетителей").transform;
            Transform reception = Group(locations, "Перед стойкой", receptionPosition);
            Transform aisle = Group(locations, "Проход к выходу", new Vector3(-.92f, .025f, -.83f));
            Transform doorway = Group(locations, "Порог", new Vector3(0, .025f, -5.36f));
            Transform courtyard = Group(locations, "Во дворе", courtyardPosition);
            var game = new GameObject("Смена администратора");
            var audio = game.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0;
            Font regular = AssetDatabase.LoadAssetAtPath<Font>(ArtPath + "Inter-Regular.ttf");
            Font heading = AssetDatabase.LoadAssetAtPath<Font>(ArtPath + "Cormorant-Bold.ttf");
            if (!regular) regular = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!heading) heading = regular;
            Texture2D sleeves = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "ReceptionHands.png");
            Texture2D herbs = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "HerbParcel.png");
            Texture2D trophies = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath + "TrophyPouch.png");
            var desk = game.AddComponent<GuildDesk>();
            desk.Configure(camera, guests, mentor, reception, aisle, doorway, courtyard, door, daylight, sleeves,
                registryBook, badgeModels, BuildMissions(), regular, heading, audio, herbs, trophies);
            AddBob(desk, people, camera, courtyardPosition);
            AddVeyra(desk, people, camera, courtyardPosition);
            AddNyxa(desk, people, camera, courtyardPosition);
            AddAldric(desk, people, camera, courtyardPosition);
            AddFang(desk, people, camera, courtyardPosition);
            AddRaven(desk, people, camera, courtyardPosition);
            AddChief(desk, people, camera, courtyardPosition);

            BakeSceneryMeshes(hall);
            BakeDeskDetails(hall);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Selection.activeObject = hall.gameObject;
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 1.60f, -.20f), camera.transform.rotation, 4f, false);
            Debug.Log(GuildDesk.Title + " · сцена сохранена.");
        }

        private GuildActor Actor(Transform parent, Camera camera, string label, string spriteName, Vector3 position, float height, float phase, bool hovers = false, Sprite sprite = null)
        {
            Transform root = Group(parent, label, position);
            Transform visual = Group(root, "Рисованный спрайт");
            if (!sprite) sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + spriteName + ".png");
            if (!sprite) throw new FileNotFoundException("Missing imported character sprite: " + spriteName);
            var renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = pixelSprite;
            Transform shadow = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            shadow.name = "Контактная тень";
            shadow.SetParent(root, false);
            shadow.localPosition = new Vector3(.01f, .047f, .05f);
            shadow.localRotation = Quaternion.Euler(90, 0, 0);
            ObjectDestroyCollider(shadow.gameObject);
            var mesh = shadow.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = contact;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            GuildActor actor = root.gameObject.AddComponent<GuildActor>();
            actor.SetArtwork(renderer, shadow, height, phase, hovers);
            actor.Pose(camera, Vector3.zero, 0);
            return actor;
        }

        private void MakeMaterials()
        {
            woodGrain = MakeGrain("Древесное волокно", Grain.Wood);
            stoneGrain = MakeGrain("Зерно штукатурки", Grain.Stone);
            fabricGrain = MakeGrain("Ткань", Grain.Fabric);
            paperGrain = MakeGrain("Бумага", Grain.Paper);
            boards = new[] { Matte("Доска · светлая", 0xA6754E, woodGrain), Matte("Доска · орех", 0x96613E, woodGrain),
                Matte("Доска · охра", 0xAE7850, woodGrain), Matte("Доска · карамель", 0x9F6847, woodGrain),
                Matte("Доска · старый дуб", 0x875537, woodGrain), Matte("Доска · тёплая", 0xAD7353, woodGrain) };
            darkWood = Matte("Морёный дуб", 0x542F2B, woodGrain);
            trimWood = Matte("Ореховая обвязка", 0x79472F, woodGrain);
            honeyWood = Matte("Медовый дуб", 0xAC6B3C, woodGrain);
            floorEdge = Matte("Основание", 0x3C2630, stoneGrain);
            plaster = Matte("Песочная штукатурка", 0xB48861, stoneGrain);
            palePlaster = Matte("Светлая штукатурка", 0xCCA06F, stoneGrain);
            stone = Matte("Песчаник", 0xA47C62, stoneGrain);
            darkStone = Matte("Тёмный камень", 0x6C5051, stoneGrain);
            grout = Matte("Кладочный шов", 0x493435, stoneGrain);
            brass = Matte("Латунь", 0xD7A35B, null, .32f);
            patina = Matte("Старая бронза", 0x996742, null, .27f);
            wine = Matte("Бордовая ткань", 0x793A45, fabricGrain);
            burgundy = Matte("Тёмная ткань", 0x54313E, fabricGrain);
            moss = Matte("Оливковая ткань", 0x666D4C, fabricGrain);
            paper = Matte("Пергамент", 0xEAC28C, paperGrain);
            cream = Matte("Слоновая кость", 0xE4C5A1, stoneGrain);
            iron = Matte("Воронёное железо", 0x43313B, null, .2f);
            leaf = Matte("Дикий мирт", 0x788454, fabricGrain);
            glass = Emissive("Стекло · слюда", 0xC2C19A, 0x99AC83, .34f);
            blueGlass = Emissive("Стекло · бирюза", 0x87A6A1, 0x649998, .31f);
            candle = Emissive("Фитиль", 0xFFE1A4, 0xFF9F4F, 1.5f);
            flameOrange = Emissive("Пламя · янтарь", 0xC36A25, 0xF58036, .80f);
            flameGold = Emissive("Пламя · золото", 0xE4B480, 0xFFBE67, .92f);
            night = Emissive("Стекло · обводка", 0x494452, 0x302E3B, .03f);
            courtyard = Emissive("Свет из двора", 0x90AA9B, 0xA7B69E, .35f);
            unlitBlack = NewMaterial("Сажа", "Unlit/Color");
            unlitBlack.color = Shade(0x251B23);
            books = new[] { Matte("Переплёт · терракота", 0x934E41, fabricGrain), Matte("Переплёт · шалфей", 0x67724F, fabricGrain),
                Matte("Переплёт · слива", 0x6E4764, fabricGrain), Matte("Переплёт · коньяк", 0xA96B42, fabricGrain),
                Matte("Переплёт · синий", 0x4C646E, fabricGrain), Matte("Переплёт · каштан", 0x643D38, fabricGrain) };

            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "Градиент тени", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float r = new Vector2((x - 31.5f) / 31.5f, (y - 31.5f) / 31.5f).magnitude;
                pixels[y * 64 + x] = new Color32(28, 15, 22, (byte)(Mathf.Pow(Mathf.Max(0, 1 - r * r), 2.5f) * 135));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, GeneratedPath + "/Contact.asset");
            contact = NewMaterial("Тень спрайта", "Unlit/Transparent");
            contact.mainTexture = texture;
            contact.renderQueue = 2990;
            pixelSprite = NewMaterial("Бумажные спрайты", "Sprites/Default");
        }

        private Texture2D MakeGrain(string name, Grain kind)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            Color32[] pixels = new Color32[size * size];
            var dice = new System.Random(192 + (int)kind);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float noise = (float)dice.NextDouble() * 16f;
                float cloud = Mathf.PerlinNoise(x * .061f, y * .061f) - .5f;
                float value = kind switch
                {
                    Grain.Wood => 218 + noise + 20 * cloud + 13 * Mathf.Sin(y * .79f + Mathf.PerlinNoise(x * .025f, y * .098f) * 3.6f),
                    Grain.Stone => 218 + noise + 34 * cloud,
                    Grain.Fabric => 218 + noise + 12 * cloud - (x % 3 == 0 || y % 3 == 0 ? 9 : 0),
                    _ => 232 + noise + 17 * cloud
                };
                byte shade = (byte)Mathf.Clamp(value, 0, 255);
                pixels[y * size + x] = new Color32(shade, shade, shade, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, GeneratedPath + "/" + kind + ".asset");
            return texture;
        }

        private static Material NewMaterial(string name, string shaderName)
        {
            var material = new Material(Shader.Find(shaderName)) { name = name };
            AssetDatabase.CreateAsset(material, GeneratedPath + "/" + name + ".mat");
            return material;
        }

        private static Material Matte(string name, int color, Texture texture = null, float gloss = .11f)
        {
            Material material = NewMaterial(name, "Standard");
            material.color = Shade(color);
            material.mainTexture = texture;
            material.SetFloat("_Glossiness", gloss);
            return material;
        }

        private static Material Emissive(string name, int color, int light, float intensity)
        {
            Material material = Matte(name, color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Shade(light).linear * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return material;
        }

        private static Color Shade(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        private float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
    }

    public sealed class GuildSpriteImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Guild/Art/", StringComparison.Ordinal) || !assetPath.EndsWith(".png", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 200;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.spritePivot = new Vector2(.5f, 0);
            importer.SetTextureSettings(settings);
        }
    }
}
