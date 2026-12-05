using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdateVeyraInHall()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var builder = new HallBuilder
            {
                pixelSprite = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Бумажные спрайты.mat"),
                contact = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Тень спрайта.mat"),
                paper = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Пергамент.mat"),
                burgundy = AssetDatabase.LoadAssetAtPath<Material>(GeneratedPath + "/Тёмная ткань.mat")
            };
            var desk = UnityEngine.Object.FindFirstObjectByType<GuildDesk>();
            var people = GameObject.Find("Персонажи · 2D");
            var courtyard = GameObject.Find("Во дворе");
            if (!desk || !people || !courtyard || !Camera.main || !builder.pixelSprite || !builder.contact || !builder.paper || !builder.burgundy)
                throw new InvalidOperationException("Could not find the guild hall character anchors or materials.");
            builder.AddVeyra(desk, people.transform, Camera.main, courtyard.transform.position);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Veyra in the guild hall.");
        }

        private void AddVeyra(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            const string name = GuildDesk.VeyraName;
            Transform existing = people.Find(name);
            GuildActor veyra = existing ? existing.GetComponent<GuildActor>() : Actor(people, camera, name, "Veyra", courtyard, 2.10f, 4);
            Describe(veyra, name, "тифлинг · следопыт и специалист по проклятиям", Talent.Trail | Talent.Runes | Talent.Investigation | Talent.Curses | Talent.Stealth,
                new AdventurerStats(4, 7, 6, 9, 5, 3),
                "В моей деревне начали пропадать люди. Первой обвинили меня. Под старой сторожевой башней я нашла печать. Некоторых успела вернуть. В гильдию пришла за доступом к архивам. Теперь вижу тот же знак на картах со всего королевства.",
                "Различаю следы в темноте, читаю оккультные знаки и умею входить незаметно. Лучше всего у меня получаются поиски людей и расследования в руинах.",
                "Не берусь за церемонии, бессмысленную жестокость и изгнание демонов в одиночку. Приписка администратора. Не спрашивать при посетителях, откуда она знает язык демонов.");

            Transform map = desk.transform.Find("Свёрнутая карта Вейры");
            if (!map)
            {
                map = Group(desk.transform, "Свёрнутая карта Вейры");
                Cylinder(map, "Пергамент", Vector3.zero, .067f, .33f, paper);
                Cylinder(map, "Лента", new Vector3(0, .044f, 0), .069f, .033f, burgundy);
                Cylinder(map, "Край рулона", new Vector3(0, .154f, 0), .073f, .024f, paper);
                Cylinder(map, "Нутро рулона", new Vector3(0, .167f, 0), .022f, .003f, burgundy);
            }
            map.gameObject.SetActive(false);
            veyra.gameObject.SetActive(false);
            desk.ConfigureVeyra(Visit(veyra, DayPeriod.Morning, GuildRank.D,
                "Доброе утро. Мир ещё не рухнул? Есть что-нибудь странное? Желательно не очередная крыса размером с собаку.",
                bluffChance: 0), map, VeyraMissions());
            EditorUtility.SetDirty(desk);
        }

        private static GuildMission[] VeyraMissions() => new[]
        {
            Mission("Исчезновение ночного сторожа", "Управляющая Лейда",
                "Дозорный пропал после обхода старых арок. У последнего фонаря осталась полоска пепла, хотя огонь не разводили. Найди сторожа и выясни, что случилось.",
                "Схема обхода и расписка управляющей.", Talent.Trail | Talent.Investigation, new AdventurerStats(3, 5, 2, 8, 4, 2), GuildRank.D, 1, 24,
                "Сторож найден живым в затопленном подвале. На защёлке остался знак, похожий на рассечённое кольцо.",
                "До рассвета следы смыло. Дозор продолжит поиски с другого берега.",
                proof: Proof(GuildProof.Kind.Document, "Схема обхода", "Сторожа вывели через подвал. Отметила место находки на схеме.", 20)),
            Mission("Амулет повторяющихся кошмаров", "Переплётчица Эйна",
                "Каждую ночь Эйна видит один и тот же лестничный пролёт. Она нашла амулет между страницами старой книги. Опиши источник чар и подскажи, как безопасно его хранить.",
                "Оттиск амулета и подписанная опись.", Talent.Runes | Talent.Curses, new AdventurerStats(1, 3, 7, 8, 4, 3), GuildRank.D, 2, 26,
                "Амулет изолирован. Эйна впервые спала спокойно. На оправе тот же разомкнутый круг, что и в других донесениях.",
                "Узор с амулета стёрся при проявлении. Придётся сверить старые переплёты и повторить осмотр.",
                proof: Proof(GuildProof.Kind.Document, "Оттиск амулета", "Амулет заперт в ящике. Вот оттиск и подпись хозяйки.", 21)),
            Mission("Периметр заброшенной башни", "Городская картографка",
                "Нанеси на карту подходы к башне и отметь обвалы. Если найдёшь знаки на камне, срисуй их. Внутрь ходить не требуется.",
                "Карта подходов и копия знака.", Talent.Trail | Talent.Investigation | Talent.Runes, new AdventurerStats(3, 6, 4, 8, 5, 1), GuildRank.D, 1, 23,
                "Найден сухой проход с севера и зарисован знак на кладке. Глубокие трещины отмечены красным.",
                "Кладка осыпалась в сухой ров. Без обходного пути карту закончить не удалось.",
                proof: Proof(GuildProof.Kind.Document, "Карта подходов", "Башню обошла по периметру. Знак у северной стены перерисовала сюда.", 22)),
            Mission("След пропавшего травника", "Аптекарь Сивер",
                "Травник не вернулся с восточного склона. У него синяя накидка и перевязанные медной проволокой ножны. Проверь тропу вдоль ручья и осмотри старую сушильню.",
                "Расписка аптекаря и место находки на карте.", Talent.Trail | Talent.Investigation, new AdventurerStats(3, 6, 0, 7, 5, 3), GuildRank.D, 1, 22,
                "Травника нашли у сушильни. Он подвернул ногу и переждал дождь под навесом.",
                "У ручья след спутался с отпечатками рыбацких сапог. Поиски продолжит вечерний дозор.",
                proof: Proof(GuildProof.Kind.Document, "Расписка аптекаря", "Травник уже у аптекаря. Пусть в следующий раз оставляет записку.", 23)),
            Mission("Свечение у старого склепа", "Смотрительница кладбища",
                "После заката над лестницей склепа горит фиолетовый свет. Есть следы потустороннего существа. Отметь время вспышек, осмотри наружные руны и вернись с донесением.",
                "Калька с наружной руны и отметки времени.", Talent.Trail | Talent.Runes | Talent.Curses, new AdventurerStats(3, 6, 7, 9, 6, 1), GuildRank.D, 2, 28,
                "Свечение повторяет один и тот же знак. Его зарисовали, пока вспышки не исчезли к рассвету.",
                "Свет погас до первого замера. На влажной кладке не осталось читаемых следов.",
                proof: Proof(GuildProof.Kind.Document, "Калька смотрительницы", "Проверила следы снаружи. Существо не трогала. Вот знак и время вспышек.", 24)),
            Mission("Разведка заброшенного склада", "Вахмистр Лот",
                "Кто-то ночами пользуется старым складом. Отметь запасные выходы и число людей внутри. Возвращайся, если тебя заметят.",
                "Схема ходов и записка дозора.", Talent.Trail | Talent.Stealth, new AdventurerStats(2, 8, 1, 8, 5, 2), GuildRank.D, 2, 25,
                "Дозор получил план двух проходов. Посетители склада так и не заметили разведку.",
                "У склада сменили часового. Пришлось уйти, прежде чем он поднял тревогу.",
                proof: Proof(GuildProof.Kind.Document, "Схема склада", "Два выхода, трое внутри. Вот схема, пока не переменили караул.", 25)),
            Mission("Охрана праздничной церемонии", "Распорядитель ярмарки",
                "Встань у помоста во время приветствия гостей и не пропускай зрителей к ленте. После церемонии проверь оба выхода.",
                "Ведомость церемонии и подпись распорядителя.", Talent.Guard | Talent.Talk, new AdventurerStats(4, 3, 0, 5, 5, 5), GuildRank.D, 1, 22,
                "Церемония прошла спокойно. Распорядитель подписал ведомость после того, как разошлись гости.",
                "Гости прорвались за ленту. Организаторы прервали церемонию.",
                proof: Proof(GuildProof.Kind.Document, "Ведомость церемонии", "Гости разошлись. Вот ведомость с подписью.", 26)),
            Mission("Уничтожение высшего демона", "Комендант внешнего кольца",
                "Разведка подтвердила появление высшего демона. Заказ требует закрыть разлом и уничтожить существо. У склепа действует отдельный наряд на наблюдение.",
                "Акт коменданта и схема закрытого разлома.", Talent.Guard | Talent.Runes, new AdventurerStats(8, 7, 9, 7, 9, 5), GuildRank.A, 9, 71,
                "Разлом закрыт. Комендант проверил периметр и подписал акт.",
                "Разлом пришлось оставить под наблюдением. Существо ушло в глубину.",
                canKill: true, proof: Proof(GuildProof.Kind.Document, "Акт коменданта", "Акт подписан. На схеме видны три закрытых прохода.", 27)),
            Mission("Печать под сторожевой башней", "Вейра",
                "Вейра сопоставила донесения и пометила входы на карте. Нужен отряд. Следопыт ведёт к печати, знаток рун сверяет знак, защитник держит путь отхода.",
                "Сводка экспедиции с подписью и карта ослабших печатей.", Talent.Trail | Talent.Runes | Talent.Guard, new AdventurerStats(7, 6, 6, 7, 6, 3), GuildRank.D, 4, 37,
                "Под башней вскрылась связь между исчезновениями и ослабевшими печатями. Карта стала первым предупреждением гильдии.",
                "Подходы перекрыл обвал. Отряд вернулся и отметил более длинный путь к печати.",
                proof: Proof(GuildProof.Kind.Document, "Сводка экспедиции", "Вот карта. Печати ослабевают одна за другой. На обороте подписали, где ждать первых происшествий.", 28))
        };
    }
}
