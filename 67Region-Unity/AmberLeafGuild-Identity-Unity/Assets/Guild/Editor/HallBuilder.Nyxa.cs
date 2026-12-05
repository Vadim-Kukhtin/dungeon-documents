using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdateNyxaInHall()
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
                throw new InvalidOperationException("Could not find the guild hall character anchors or materials.");
            builder.AddNyxa(desk, people.transform, Camera.main, courtyard.transform.position);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Nyxa in the guild hall.");
        }

        private void AddNyxa(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            const string name = GuildDesk.NyxaName;
            Transform existing = people.Find(name);
            GuildActor nyxa = existing ? existing.GetComponent<GuildActor>() : Actor(people, camera, name, "Nyxa", courtyard, 1.98f, 5);
            Describe(nyxa, name, "кошколюдка · городская разведчица", Talent.Trail | Talent.Stealth | Talent.Investigation,
                new AdventurerStats(3, 8, 0, 9, 4, 4),
                "Я выросла на крышах. Наставник учил меня читать следы в пыли на черепице. Потом исчез. От него остались ключ и записка с разломанной печатью. Мне нужны архивы гильдии. Деньги и признание тоже пригодятся.",
                "Читаю следы в городском шуме и помню, какие крыши выдержат человека. Нахожу то, мимо чего остальные проходят дважды.",
                "На открытом месте и на воде мне тяжело. Обещаю раньше, чем думаю. Опыт на крышах пока проверен только соседями.");
            nyxa.gameObject.SetActive(false);
            desk.ConfigureNyxa(Visit(nyxa, DayPeriod.Evening, GuildRank.F,
                "Ну что, сегодня уже можно что-нибудь посерьёзнее? По свежему следу я и в сумерках пройду.",
                enrollment: "Запиши меня в гильдию. Я Никса. Ищу людей и вещи, а по крышам хожу тише, чем ты страницы переворачиваешь. Взнос принесла.",
                complaint: "Никса. Четыре буквы. Если даже их перепутать, как мы потом найдём моё дело в архиве?",
                strict: true, bluffChance: 0), NyxaMissions());
            EditorUtility.SetDirty(desk);
        }

        private static GuildMission[] NyxaMissions() => new[]
        {
            Mission("Украденный кошелёк", "Торговка Деля",
                "У рыбных рядов украли кошелёк с медной рыбкой на шнурке. Найди, где его спрятали. Если рядом будут воры, позови стражу.",
                "Кошелёк и расписка Дели.", Talent.Trail | Talent.Investigation, new AdventurerStats(1, 6, 0, 8, 3, 2), GuildRank.F, 1, 13,
                "Кошелёк нашли под сломанной черепицей. Торговка узнала свою медную рыбку и подписала расписку.",
                "В рыночной толчее след потерялся. Стражу предупредили, но к вечеру кошелёк не нашёлся.",
                proof: Proof(GuildProof.Kind.Document, "Расписка о возврате", "Я заметила свежую царапину на черепице. Кошелёк лежал под ней. Вот расписка.", 29)),
            Mission("Письмо через черепичные крыши", "Фонарщица Хана",
                "Доставь письмо дозорному на чердаке мастера. Улица перекрыта из-за ремонта. Окно с синим фонарём видно с крыш.",
                "Подписанный корешок письма.", Talent.Trail, new AdventurerStats(1, 7, 0, 5, 3, 2), GuildRank.F, 0, 10,
                "Дозорный получил письмо через чердачное окно и вернул подписанный корешок.",
                "Синий фонарь погас. Письмо вернули, чтобы отправить его утром обычной дорогой.",
                proof: Proof(GuildProof.Kind.Document, "Корешок письма", "Передала через чердак. Окно с фонарём было вторым, а не первым. Вот подпись.", 30)),
            Mission("Кошка на крыше красильни", "Красильщица Лиса",
                "Кошка Тучка застряла на чердачном карнизе. Заберись по сухим стропилам и сними её, пока не начался дождь.",
                "Расписка хозяйки.", Talent.Trail | Talent.Stealth, new AdventurerStats(1, 7, 0, 6, 3, 2), GuildRank.F, 0, 11,
                "Тучку сняли с карниза. Дома она тут же спряталась в корзину с нитками.",
                "Кошка перепрыгнула на соседний карниз. Хозяйка решила подождать с миской у открытого окна.",
                proof: Proof(GuildProof.Kind.Document, "Расписка красильщицы", "Тучка ест у хозяйки. О том, как много она мяукает, в расписке ни слова.", 31)),
            Mission("Крысы под зерновым складом", "Мельник Вест",
                "Разбери дощатые закутки, перетаскай мешки к двери и удержи проход, пока рабочие расставляют ловушки.",
                "Отметка мельника об уборке.", Talent.Guard | Talent.Cleaning, new AdventurerStats(5, 3, 0, 4, 5, 2), GuildRank.F, 1, 12,
                "Мешки целы, проход вычищен. Мельник пересчитал ловушки и подписал отметку.",
                "Зерно отсырело, пока разбирали проход. Работу пришлось отложить до разгрузки.",
                proof: Proof(GuildProof.Kind.Document, "Отметка мельника", "Мешки перенесли. Вест поставил отметку после проверки.", 32)),
            Mission("След контрабандиста", "Дозорная Мей",
                "Отследи связного от лавки до верхних складов. Иди по сухим навесам, оцени запасной выход. При смене караула возвращайся к дозорной.",
                "Схема маршрута и отметка дозора.", Talent.Stealth | Talent.Investigation, new AdventurerStats(2, 9, 0, 9, 6, 2), GuildRank.E, 2, 21,
                "Связной оставил пакет в высоком слуховом окне. На воске видно «№ 43 К» и знак расколотого круга.",
                "Связной заметил движение навеса. Пришлось уйти через соседний двор с ушибленной рукой.",
                proof: Proof(GuildProof.Kind.Document, "Схема маршрута", "На воске был архивный номер 43 К. Я срисовала его на схему до прихода дозора.", 33)),
            Mission("Разведка логова под чердаками", "Дозорная Мей",
                "Осмотри вентиляционные окна под северными чердаками. Отметь входы в логово и следы на карнизах. Пока пост дозора ждёт внизу, держись крыш.",
                "План логова и зарисовка знака.", Talent.Trail | Talent.Stealth | Talent.Investigation, new AdventurerStats(3, 9, 0, 10, 6, 3), GuildRank.D, 4, 32,
                "На решётке нашлась насечка, повторяющая зубцы ключа Никсы. План передали дозорной у выхода.",
                "Стропило просело, и из-под земли донёсся рёв. Дозор вывел разведчицу по запасному карнизу.",
                proof: Proof(GuildProof.Kind.Document, "План северных чердаков", "Отметила два хода и насечку на решётке. У моего ключа зубцы точно такой формы.", 34)),
            Mission("След на крыше проклятых руин", "Архив гильдии",
                "Сверь насечку на крыше с архивным листом 43 К. Дозор прикроет лестницу, руновед примет зарисовки у выхода. Если на камне вспыхнет знак, подай сигнал и отступи.",
                "План наружных печатей и записка наставника.", Talent.Trail | Talent.Stealth | Talent.Investigation, new AdventurerStats(4, 10, 0, 10, 7, 3), GuildRank.C, 5, 42,
                "Ключ открыл потайную нишу с донесением наставника. Он ушёл вслед за теми, кто расшатывает печати. План их следующего перехода передали гильдии.",
                "На крыше ожил защитный знак. Дозор вывел разведчицу к лестнице, а руновед оставил метку для новой попытки.",
                proof: Proof(GuildProof.Kind.Document, "Записка наставника", "У моего ключа всё-таки нашлась дверь. В нише было письмо наставника. На обороте он указал следующий переход.", 35))
        };
    }
}
