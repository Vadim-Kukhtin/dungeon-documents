using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdateBobInHall()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var builder = new HallBuilder
            {
                pixelSprite = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Бумажные спрайты.mat"),
                contact = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Тень спрайта.mat")
            };
            var desk = UnityEngine.Object.FindFirstObjectByType<GuildDesk>();
            var people = GameObject.Find("Персонажи · 2D");
            var courtyard = GameObject.Find("Во дворе");
            if (!desk || !people || !courtyard || !Camera.main || !builder.pixelSprite || !builder.contact)
                throw new InvalidOperationException("The existing guild hall is missing a character, camera or routing dependency.");
            builder.AddBob(desk, people.transform, Camera.main, courtyard.transform.position);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Bob in the guild hall.");
        }

        private void AddBob(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            const string name = GuildSlime.CharacterName;
            Transform existing = people.Find(name);
            GuildActor bob = existing ? existing.GetComponent<GuildActor>() : Actor(people, camera, name, GuildSlime.ArtName, courtyard, .54f, 1);
            if (!bob.GetComponent<GuildSlime>()) bob.gameObject.AddComponent<GuildSlime>();
            Describe(bob, name, "синяя слизь · уборщик гильдии", Talent.Cleaning | Talent.Eating | Talent.Sewers | Talent.Kitchen,
                new AdventurerStats(2,5,1,5,6,2),
                "Боб выполз из кухонного стока в день ярмарки. Пока повар искал совок, Боб уже доел крошки под первым столом и посматривал на второй. С тех пор он убирает в гильдии за хлебные корки.",
                "Чистит липкие полы, котлы и стоки. Знает городскую канализацию. Охотно берётся за поручения, где можно что-нибудь съесть. После работы мясника убирает обрезки и моет лотки.",
                "Не берётся за охрану и драки. Охрана повара остаётся охраной, даже если в заявке упоминается кухня.");
            bob.gameObject.SetActive(false);
            desk.ConfigureBob(Visit(bob, DayPeriod.Day, GuildRank.F, "Пи-пи!", bluffChance: 0), BobMissions());
            EditorUtility.SetDirty(desk);
        }

        private static GuildMission[] BobMissions() => new[]
        {
            Mission("Сухари после ярмарки", "Пекарь Лада", "У лавки осталась целая гора сухарей. Можно съесть её до закрытия рынка, чтобы ночью хлеб не растащили мыши?",
                "Записка пекаря и корешок с печатью пекарни.", Talent.Eating, new AdventurerStats(1,1,0,2,4,1), GuildRank.F, 0, 8,
                "К вечеру под лавкой не осталось ни одного сухаря. Пекарь отметила работу, а Боб попросил ещё.",
                "Бочка с сухарями осталась на закрытой телеге. Пекарь договорилась открыть её наутро.",
                proof: Proof(GuildProof.Kind.Document, "Записка пекаря", "Под лавкой чисто. Пекарь передала записку.", 14)),
            Mission("Липкий пол после пира", "Хозяйка трактира", "Под столами засох мёд. Нужно отмыть пол и собрать крошки, пока в зале никого нет.",
                "Подписанная отметка хозяйки и её корешок.", Talent.Cleaning, new AdventurerStats(1,3,0,4,4,1), GuildRank.F, 0, 10,
                "Хозяйка проверила пол под каждым столом. Крошек и липких пятен больше нет.",
                "Трактир пришлось открыть раньше срока. Уборку прервали, пока гостей снова не станет меньше.",
                proof: Proof(GuildProof.Kind.Document, "Отметка хозяйки", "Проверили даже под дальним столом. Вот отметка трактирщицы.", 15)),
            Mission("Слив за железной решёткой", "Городской водовод", "За узкой решёткой забился слив. Нужно пролезть внутрь, убрать ветки и проверить, что вода снова уходит.",
                "Акт водовода и корешок с городским оттиском.", Talent.Cleaning | Talent.Sewers, new AdventurerStats(2,5,0,4,5,1), GuildRank.F, 0, 13,
                "Из слива вынесли мокрые ветки. Водовод пропустил пробное ведро и подтвердил, что вода уходит свободно.",
                "Решётка присела на погнутую раму. Водовод отложил проверку до ремонта.",
                proof: Proof(GuildProof.Kind.Document, "Акт о прочистке", "Вода опять уходит. Водовод оставил акт.", 16)),
            Mission("Котлы к ужину", "Повар гильдии", "Повар занят ужином. Вымой пустые котлы и сложи их у двери. Горячий котёл оставь на плите.",
                "Запись повара и корешок из кухонной книги.", Talent.Cleaning | Talent.Kitchen, new AdventurerStats(1,3,0,4,3,1), GuildRank.F, 0, 10,
                "Остывшие котлы вымыты и стоят у двери. Повар поставил отметку до подачи ужина.",
                "Грязные котлы не успели остыть. Повар отложил мытьё до конца ужина.",
                proof: Proof(GuildProof.Kind.Document, "Запись повара", "Котлы готовы. Вот листок из кухонной книги.", 17)),
            Mission("Уборка объедков в разделочном цехе", "Мясник Гавр", "После разделки собери обрезки с пола и очисти лотки. Мясник уберёт ножи и откроет цех после работы.",
                "Подтверждение мясника и отрывной корешок.", Talent.Cleaning | Talent.Eating | Talent.Kitchen, new AdventurerStats(1,3,0,4,5,1), GuildRank.F, 0, 12,
                "Лотки чистые, обрезки собраны. Мясник подписал расписку и оставил Бобу хлебную корочку.",
                "Разделка затянулась. Цех так и не освободили к назначенному часу.",
                proof: Proof(GuildProof.Kind.Document, "Расписка мясника", "Мясник проверил лотки и пол. Вот его расписка.", 18)),
            Mission("Охрана кухни", "Повар гильдии", "Постой у кухонной двери до ужина. Нужно следить, чтобы посторонние не входили к печам.",
                "Запись о карауле и отметка повара.", Talent.Guard, new AdventurerStats(3,1,0,4,4,1), GuildRank.F, 0, 11,
                "Дежурный пропускал только работников кухни. Повар подтвердил, что никто не мешал готовить ужин.",
                "Пост оставили раньше времени. Повар закрыл дверь и закончил работу в одиночку.",
                proof: Proof(GuildProof.Kind.Document, "Запись о карауле", "До конца смены у кухни дежурили. Вот отметка повара.", 19))
        };
    }
}
