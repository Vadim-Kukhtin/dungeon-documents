using System;
using System.Linq;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        // Keep narrative IDs distinct from stamps in the original roster and procedural deliveries.
        private const int WeekStampBase = 500;
        private enum JobKind { Clean, Kitchen, Gather, Deliver, Craft, Hunt, Escort, Cellar, Explore, Runes, Fire, Search, Guard, Investigate, Curse, Talk, Duel, Install }

        private sealed class WeekJob
        {
            internal readonly int number, day, fee, hours;
            internal readonly string title, client, brief;
            internal readonly JobKind kind;
            internal readonly GuildRank rank;
            internal readonly AdventurerStats radar;
            internal WeekJob(int number, int day, string title, GuildRank rank, int fee, int hours,
                JobKind kind, string client, AdventurerStats radar, string brief)
            {
                this.number = number;
                this.day = day;
                this.title = title;
                this.rank = rank;
                this.fee = fee;
                this.hours = hours;
                this.kind = kind;
                this.client = client;
                this.radar = radar;
                this.brief = brief;
            }
            internal int Stamp => WeekStampBase + number;
        }

        // Radar axes: strength, agility, magic, attention, endurance, speech.
        private static readonly WeekJob[] WeekJobs =
        {
            new(1, 1, "Уборка главного зала гильдии", GuildRank.F, 8, 4, JobKind.Clean, "Ирма", new(2, 2, 0, 3, 2, 1),
                "Вымой главный зал, лестницу и пол под шкафами. Красное ведро оставь в кладовой."),
            new(2, 1, "Помощь в разделочном цехе", GuildRank.F, 6, 3, JobKind.Kitchen, "Городской мясник", new(3, 2, 0, 2, 3, 1),
                "Помоги убрать разделочные столы после утреннего привоза."),
            new(3, 1, "Очистка кухонных котлов", GuildRank.F, 5, 2, JobKind.Kitchen, "Повар гильдии", new(3, 1, 0, 1, 4, 1),
                "Отмой большие котлы до вечерней раздачи."),
            new(4, 1, "Камни для мозаики", GuildRank.F, 7, 3, JobKind.Gather, "Каменщик Ольмар", new(1, 3, 0, 4, 2, 1),
                "Принеси три целых гладких камня с двумя золотистыми прожилками с речной осыпи."),
            new(5, 1, "Доставка письма аптекарю", GuildRank.F, 5, 1, JobKind.Deliver, "Городская почта", new(1, 4, 0, 2, 1, 3),
                "Передай запечатанное письмо аптекарю и вернись с его подписью."),
            new(6, 1, "Ремонт складского подъёмника", GuildRank.E, 18, 4, JobKind.Craft, "Смотритель склада", new(5, 2, 0, 4, 3, 1),
                "Проверь цепь и тормоз складского подъёмника, затем испытай его без груза."),
            new(7, 1, "Замена замка в мастерской", GuildRank.E, 12, 2, JobKind.Craft, "Цех мастеров", new(2, 5, 0, 5, 2, 1),
                "Сними заевший замок и передай новый ключ хозяину мастерской."),
            new(8, 1, "Охота на лесных кабанов", GuildRank.D, 36, 24, JobKind.Hunt, "Городская стража", new(6, 4, 0, 4, 5, 1),
                "Кабаны разоряют посевы. Страже нужны три изогнутых клыка для сверки по образцу."),
            new(9, 1, "Сопровождение торговца", GuildRank.D, 42, 24, JobKind.Escort, "Торговая палата", new(4, 2, 0, 4, 5, 4),
                "Сопроводи торговца вместе с грузом до следующей заставы."),
            new(10, 1, "Зачистка подземных погребов", GuildRank.D, 30, 5, JobKind.Cellar, "Хозяин погребов", new(3, 5, 0, 4, 4, 1),
                "Осмотри тесные подвалы и выведи крыс из запасников."),
            new(11, 1, "Исследование старой башни", GuildRank.B, 95, 48, JobKind.Explore, "Городской архив", new(2, 6, 0, 6, 3, 1),
                "Запиши, какие пролёты уцелели в старой башне. Работать придётся на высоте."),
            new(12, 1, "Изучение древней печати", GuildRank.S, 240, 48, JobKind.Runes, "Городской архив", new(1, 3, 9, 8, 2, 1),
                "Сними оттиск древней печати и расшифруй знаки, сохранив узор целым."),
            new(13, 2, "Огненное созвездие", GuildRank.F, 18, 0, JobKind.Fire, "Праздничный комитет", new(1, 3, 6, 5, 2, 1),
                "В Ночь путеводных огней над площадью должна засиять звёздная стрела. До пятой смены испытай заклинание под открытым небом."),
            new(14, 2, "Поиск кошки госпожи Марты", GuildRank.F, 7, 3, JobKind.Search, "Госпожа Марта", new(1, 4, 0, 5, 1, 3),
                "Найди мою кошку и верни домой. Я подпишу лист, когда увижу её."),
            new(15, 2, "Уборка праздничной площади", GuildRank.F, 8, 3, JobKind.Clean, "Распорядитель площади", new(3, 1, 0, 2, 4, 1),
                "Очисти мостовую перед установкой праздничных лавок."),
            new(16, 2, "Очистка разделочных столов", GuildRank.F, 6, 2, JobKind.Kitchen, "Городской мясник", new(1, 3, 0, 3, 3, 1),
                "Отмой разделочные столы и убери обрезки после работы."),
            new(17, 2, "Доставка праздничных приглашений", GuildRank.F, 7, 2, JobKind.Deliver, "Праздничный комитет", new(1, 4, 0, 3, 1, 4),
                "Отнеси приглашения адресатам и собери отметки о вручении."),
            new(18, 2, "Хвоя для сигнальных жаровен", GuildRank.F, 6, 3, JobKind.Gather, "Городской садовник", new(2, 3, 0, 2, 3, 1),
                "Принеси три свежие еловые ветки с целыми верхушками. В сумерках фонарщики бросят их в сигнальные жаровни у ворот."),
            new(19, 2, "Ремонт механизма городских часов", GuildRank.E, 24, 24, JobKind.Craft, "Часовщик", new(1, 4, 0, 6, 2, 1),
                "Найди неисправность в механизме часов и проверь ход стрелок."),
            new(20, 2, "Поиск пропавшего торговца", GuildRank.D, 38, 24, JobKind.Search, "Торговая палата", new(1, 3, 0, 6, 3, 4),
                "Выясни, где в последний раз видели торговца, и пройди по его следу."),
            new(21, 2, "Охрана ночного каравана", GuildRank.B, 85, 24, JobKind.Guard, "Городская стража", new(5, 2, 0, 5, 7, 1),
                "Охраняй ночной караван на тракте. Наутро сдай рапорт."),
            new(22, 2, "Охота на горную химеру", GuildRank.A, 160, 48, JobKind.Hunt, "Городская стража", new(7, 5, 1, 4, 6, 0),
                "Химера спустилась к горной дороге. Принеси три когтя для проверки по образцу."),
            new(23, 3, "Фонарики для приюта", GuildRank.F, 8, 2, JobKind.Deliver, "Городской приют", new(2, 2, 0, 4, 1, 3),
                "Отнеси детям карманные фонарики для вечернего шествия. На каждом чехле вышито имя владельца."),
            new(24, 3, "Уборка склада праздничных товаров", GuildRank.F, 7, 3, JobKind.Clean, "Смотритель склада", new(3, 2, 0, 3, 3, 1),
                "Освободи и подмети проходы между праздничными товарами."),
            new(25, 3, "Помощь мяснику", GuildRank.F, 6, 2, JobKind.Kitchen, "Городской мясник", new(3, 2, 0, 3, 2, 1),
                "Помоги мяснику разобрать поставку и подготовить разделочный цех."),
            new(26, 3, "Поиск потерянного браслета", GuildRank.F, 9, 2, JobKind.Search, "Хозяйка браслета", new(1, 2, 0, 5, 1, 2),
                "У лавок потерялся серебряный браслет. Проверь дорогу до фонтана."),
            new(27, 3, "Ремонт праздничной сцены", GuildRank.E, 22, 4, JobKind.Craft, "Мастер сцены", new(4, 3, 0, 4, 4, 1),
                "До репетиции замени разбитые доски и проверь опоры сцены."),
            new(28, 3, "Поиск пропавшего посыльного", GuildRank.D, 40, 24, JobKind.Investigate, "Городская почта", new(1, 3, 0, 7, 2, 4),
                "Посыльный не дошёл до заставы. Расспроси свидетелей и отыщи след."),
            new(29, 3, "Проверка проклятого украшения", GuildRank.D, 32, 4, JobKind.Curse, "Городской ювелир", new(1, 2, 6, 5, 2, 1),
                "Проверь украшение на проклятие. До окончания осмотра его нельзя надевать."),
            new(30, 3, "Переговоры с торговой палатой", GuildRank.D, 40, 3, JobKind.Talk, "Торговая палата", new(1, 1, 0, 4, 1, 8),
                "Помоги лавочникам согласовать цену праздничных поставок."),
            new(31, 3, "Охрана праздничных поставок", GuildRank.C, 55, 5, JobKind.Guard, "Распорядитель площади", new(4, 2, 0, 5, 4, 3),
                "Проведи праздничные поставки со склада к лавкам."),
            new(32, 3, "Официальная дуэль", GuildRank.B, 70, 3, JobKind.Duel, "Распорядитель поединков", new(7, 5, 0, 2, 7, 1),
                "Выйди на официальный поединок по городским правилам."),
            new(33, 3, "Охота на пещерного тролля", GuildRank.A, 150, 48, JobKind.Hunt, "Городская стража", new(8, 3, 0, 3, 7, 1),
                "Тролль занял пещерный проход. Принеси три осколка его каменных наростов."),
            new(34, 4, "Уборка площади после репетиции", GuildRank.F, 9, 3, JobKind.Clean, "Распорядитель площади", new(2, 3, 0, 2, 4, 1),
                "Убери площадь после репетиции, пока не начался монтаж сцены."),
            new(35, 4, "Очистка кухонь праздничных лавок", GuildRank.F, 7, 2, JobKind.Kitchen, "Старшая повариха", new(3, 2, 0, 1, 4, 1),
                "Очисти жаровни и котлы в кухнях праздничных лавок."),
            new(36, 4, "Пропавшие звёздные подвески", GuildRank.F, 8, 2, JobKind.Search, "Праздничный комитет", new(2, 2, 0, 4, 1, 2),
                "У крайней лавки потерялся ящик с медными звёздами. Ими отмечают повороты на пути от ворот к площади."),
            new(37, 4, "Доставка праздничных костюмов", GuildRank.F, 8, 2, JobKind.Deliver, "Костюмер", new(1, 4, 0, 3, 2, 2),
                "Разнеси праздничные костюмы артистам до примерки."),
            new(38, 4, "Ремонт креплений праздничной сцены", GuildRank.E, 26, 4, JobKind.Craft, "Мастер сцены", new(5, 3, 0, 4, 3, 1),
                "Замени крепления праздничной сцены и проверь перила."),
            new(39, 4, "Настройка механических фонарей", GuildRank.E, 20, 3, JobKind.Craft, "Фонарщик", new(1, 4, 0, 5, 2, 2),
                "Настрой механизмы, чтобы фонари на площади зажглись одновременно."),
            new(40, 4, "Кража фонарных линз", GuildRank.D, 35, 4, JobKind.Investigate, "Городская стража", new(1, 2, 0, 6, 2, 5),
                "У фонарщика недостало коробки янтарных линз. Сверь записи кладовщика и выясни, кто забрал коробку."),
            new(41, 4, "Разведка дороги к лесопилке", GuildRank.C, 48, 5, JobKind.Explore, "Старшина лесопилки", new(1, 4, 0, 8, 4, 1),
                "Проверь старую лесную дорогу и отметь безопасный путь к лесопилке."),
            new(42, 4, "Ночная охрана городской площади", GuildRank.B, 65, 24, JobKind.Guard, "Городская стража", new(4, 2, 0, 6, 6, 2),
                "Прими ночной пост на площади и передай его утренней смене."),
            new(43, 4, "Поиск следов экспедиции", GuildRank.A, 130, 48, JobKind.Explore, "Городской архив", new(2, 4, 0, 7, 6, 1),
                "Отыщи след экспедиции и отметь последний известный привал."),
            new(44, 4, "Исследование аномальных рун", GuildRank.S, 220, 24, JobKind.Runes, "Городской архив", new(1, 4, 8, 7, 2, 1),
                "Осмотри аномальные руны и перепиши меняющиеся знаки."),
            new(45, 5, "Дорожные огни для горожан", GuildRank.F, 10, 3, JobKind.Deliver, "Праздничный комитет", new(2, 4, 0, 3, 3, 2),
                "До сумерек разнеси дорожные фонари по домам из списка. Жители зажгут их в окнах, чтобы указать путникам дорогу."),
            new(46, 5, "Уборка праздничных павильонов", GuildRank.F, 9, 3, JobKind.Clean, "Распорядитель площади", new(2, 2, 0, 3, 3, 2),
                "Подготовь праздничные павильоны к приходу гостей."),
            new(47, 5, "Помощь в праздничной кухне", GuildRank.F, 8, 2, JobKind.Kitchen, "Старшая повариха", new(2, 3, 0, 3, 2, 2),
                "Помоги разобрать продукты и прибрать рабочие столы праздничной кухни."),
            new(48, 5, "Поиск потерявшихся домашних животных", GuildRank.F, 12, 3, JobKind.Search, "Городская управа", new(1, 3, 0, 4, 2, 4),
                "Найди домашних животных, испугавшихся шума, и верни хозяевам."),
            new(49, 5, "Проверка праздничных фонарей", GuildRank.E, 20, 2, JobKind.Craft, "Фонарщик", new(2, 3, 0, 5, 3, 1),
                "Обойди праздничные фонари и проверь крепления и огни."),
            new(50, 5, "Путевой маяк на площади", GuildRank.D, 45, 3, JobKind.Install, "Распорядитель площади", new(5, 3, 0, 3, 5, 2),
                "Подними восьмиметровую мачту путевого маяка у сцены и закрепи растяжки. С верхней площадки должен быть виден тракт."),
            new(51, 5, "Пропавшие карманные фонарики", GuildRank.D, 35, 3, JobKind.Investigate, "Смотритель склада", new(1, 3, 0, 6, 2, 3),
                "Несколько именных фонариков не нашли при выдаче. Сверь бирки на чехлах с обозначениями складских ячеек."),
            new(52, 5, "Проверка безопасных маршрутов", GuildRank.C, 42, 3, JobKind.Explore, "Городская стража", new(1, 5, 0, 6, 3, 2),
                "Проверь пути от площади до ворот и отметь открытые проходы."),
            new(53, 5, "Охрана праздничной площади", GuildRank.B, 75, 5, JobKind.Guard, "Городская стража", new(3, 3, 0, 5, 5, 5),
                "Следи за порядком, когда фонарщики пойдут от ворот к площади. Оставь свободным проход к жаровням."),
            new(54, 5, "Сопровождение детей из приюта", GuildRank.F, 12, 4, JobKind.Escort, "Городской приют", new(2, 2, 0, 4, 3, 5),
                "Проводи двадцать семь детей из приюта на вечернее шествие. Нужны два сопровождающих."),
            new(55, 5, "Защита огненного созвездия", GuildRank.S, 80, 2, JobKind.Runes, "Праздничный комитет", new(1, 2, 8, 5, 4, 1),
                "Проверь руны звёздной стрелы и удерживай защитный круг над площадью, пока загорается созвездие."),
            new(56, 1, "Пропавший флюгер", GuildRank.F, 6, 24, JobKind.Search, "Глава гильдии", new(1, 3, 0, 4, 2, 2),
                "Я смастерил жене медный флюгер в виде петуха. Вчера оставил на верстаке, а сегодня его там нет. Помогите найти подарок."),
            new(57, 3, "Починить флюгер", GuildRank.E, 10, 3, JobKind.Craft, "Ирма", new(2, 5, 0, 4, 3, 1),
                "Тим вернул обе половинки медного петуха. Нужен мастер, который спаяет их и проверит, легко ли крутится стрелка."),
            new(58, 4, "Последняя воля", GuildRank.D, 35, 48, JobKind.Investigate, "Городской архив и нотариальная палата", new(1, 2, 0, 7, 2, 5),
                "Наследник участника Северной кампании жил в северном квартале. Фамилия Вальд, возраст старше 25 лет. Подтвердите личность и вручите уведомление. Конверт не вскрывать.")
        };

        private static readonly int[][] WeekDeliveries = {
            new[] { 501, 503, 504, 506, 508, 510, 556 },
            new[] { 513, 514, 515, 518, 519, 521, 522 },
            new[] { 523, 525, 527, 532, 533 },
            new[] { 534, 539, 543, 544, 558 },
            new[] { 547, 550, 551, 554, 555 }
        };

        private static bool IsWeekStamp(int stamp) => stamp > WeekStampBase && stamp <= WeekStampBase + WeekJobs.Length;
        private static WeekJob WeekJobFor(int stamp) => WeekJobs[stamp - WeekStampBase - 1];
        internal static string NarrativeContractLabel(GuildMission mission) => NarrativeQuestNumber(mission) != 0
            ? $"Q{NarrativeQuestNumber(mission):000}" : null;

        private static int NarrativeQuestNumber(GuildMission mission) => mission?.proof != null && IsWeekStamp(mission.proof.stamp)
            ? mission.proof.stamp - WeekStampBase : 0;
        private int[] NarrativeDayRequests(int day)
        {
            if (day < 1 || day > WeekDeliveries.Length) return Array.Empty<int>();
            int[] regular = WeekDeliveries[day - 1];
            if (day != 3 || week?.vane != VaneStage.Broken) return regular;
            return regular.Append(WeekStampBase + 57).ToArray();
        }

        private bool WeekHeirFound => NarrativeWeek && WeekDialogueFlag("heir_found");

        private void RestoreMissingMorningRequest()
        {
            if (!NarrativeWeek || tutorialStep != TutorialStep.MorningBriefing) return;
            int stamp = dayNumber switch { 4 => WeekStampBase + 58, _ => 0 };
            if (stamp == 0 || RequestLedgerDay(stamp).HasValue || requestDecisions.ContainsKey(stamp) ||
                incomingRequests.Contains(stamp)) return;
            RegisterDailyRequests(new[] { stamp });
            incomingRequests.Add(stamp);
            RecordNewRequest(contractById[stamp], dayNumber);
        }

        private void BeginWeekQuestLedger()
        {
            RegisterDailyRequests(NarrativeDayRequests(1));
            ledgerRows.Clear();
            foreach (int id in NarrativeDayRequests(1)) RecordNewRequest(contractById[id], 1);
        }

        // The stated minima are checked separately from the probability shown by the radar.
        private static AdventurerStats WeekMinimum(int number) => number switch
        {
            1 => new(0,0,0,0,2,0), 4 => new(0,0,0,4,0,0), 14 => new(0,4,0,5,0,0),
            13 => new(0,0,6,0,0,0), 6 => new(5,0,0,0,0,0), 8 => new(6,0,0,0,5,0),
            28 => new(0,0,0,7,0,0), 41 => new(0,0,0,8,0,0), 32 => new(7,0,0,0,7,0),
            21 => new(0,0,0,0,7,0), 30 => new(0,0,0,0,0,8), 12 => new(0,0,9,8,0,0),
            58 => new(0,0,0,7,0,0),
            _ => default
        };

        private static Talent WeekRequiredTalent(int number) => number switch
        {
            6 => Talent.Craft, 28 => Talent.Investigation, 41 => Talent.Trail, 21 => Talent.Guard,
            12 => Talent.Runes, 57 => Talent.Craft,
            58 => Talent.Investigation | Talent.Trail, _ => Talent.None
        };

        private static Talent WeekSuggestedTalent(JobKind kind) => kind switch
        {
            JobKind.Clean => Talent.Cleaning, JobKind.Kitchen => Talent.Kitchen,
            JobKind.Deliver or JobKind.Gather or JobKind.Search or JobKind.Explore => Talent.Trail,
            JobKind.Craft => Talent.Craft, JobKind.Hunt or JobKind.Cellar => Talent.Guard | Talent.Trail,
            JobKind.Guard or JobKind.Escort or JobKind.Duel or JobKind.Install => Talent.Guard,
            JobKind.Runes => Talent.Runes, JobKind.Fire => Talent.Fire, JobKind.Investigate => Talent.Investigation,
            JobKind.Curse => Talent.Curses, JobKind.Talk => Talent.Talk, _ => Talent.None
        };

        private static GuildMission CreateWeekRequest(int stamp)
        {
            WeekJob job = WeekJobFor(stamp);
            bool dangerous = job.kind is JobKind.Hunt or JobKind.Cellar || job.number is 11 or 21 or 43;
            GuildProof.Kind proof = job.number switch
            {
                1 or 56 or 57 => GuildProof.Kind.Oral,
                4 => GuildProof.Kind.StoneSamples,
                18 => GuildProof.Kind.FirBranches,
                _ when job.kind == JobKind.Hunt => GuildProof.Kind.Trophy,
                _ => GuildProof.Kind.Document
            };
            string delivery = proof == GuildProof.Kind.Trophy ? job.number switch
                {
                    8 => "Три целых изогнутых клыка кабана.",
                    22 => "Три целых когтя горной химеры.",
                    _ => "Три целых осколка наростов пещерного тролля."
                } : proof == GuildProof.Kind.StoneSamples ? "Три гладких камня с двумя золотистыми прожилками."
                : proof == GuildProof.Kind.FirBranches ? "Три свежие еловые ветки с целыми верхушками."
                : proof == GuildProof.Kind.Oral ? "Скажи администратору за стойкой, когда закончишь уборку."
                : "Лист с подписью заказчика.";
            string handIn = proof switch
            {
                GuildProof.Kind.Oral => "Всё вымыл. Можно уже ходить, пол высох.",
                GuildProof.Kind.FirBranches => "Вот три еловые ветки. Завернул, чтобы не помять верхушки.",
                GuildProof.Kind.StoneSamples => "Вот камни с речной осыпи. Смотри, как блестят жилки.",
                GuildProof.Kind.Trophy => "Трофеи в мешке. Развяжи шнурок и сверь их с образцом.",
                _ => "Вот лист, заказчик расписался."
            };
            if (job.number == 56) { delivery = "Принести флюгер в гильдию."; handIn = "Вот обе половинки медного петуха."; }
            if (job.number == 57) { delivery = "Вернуть отремонтированный флюгер Ирме."; handIn = "Стрелка снова крутится. Можно дарить."; }
            return new GuildMission
            {
                title = job.title, rank = job.rank, fee = job.fee, client = job.client,
                brief = job.brief, delivery = delivery,
                required = WeekSuggestedTalent(job.kind) | WeekRequiredTalent(job.number),
                needsAnyTalent = job.number == 58,
                Requirements = job.radar, canKill = dangerous, danger = dangerous ? 2 : 0,
                success = handIn,
                failure = proof == GuildProof.Kind.Document ? "Работу закончить не удалось. Возвращаю лист." : "С заданием не справился. Показать нечего.",
                proof = new GuildProof { kind = proof, stamp = stamp, name = proof == GuildProof.Kind.Document
                    ? "Лист заказчика" : proof == GuildProof.Kind.Trophy ? "Мешочек с трофеями" :
                    proof == GuildProof.Kind.FirBranches ? "Связка еловых веток" : proof == GuildProof.Kind.StoneSamples ? "Мешочек с камнями" : "",
                    claim = handIn }
            };
        }

        private bool NarrativeReturnDue(Expedition report) => report.returnDay < dayNumber ||
            report.returnDay == dayNumber && NarrativeReturnMinute(report) <= daylight.CurrentMinutes;

        private static int NarrativeReturnMinute(Expedition report) => Mathf.Max(480, report.returnMinute);

        // Ranges include the walk back to the guild and use the shift clock's five-minute ticks.
        private static (int min, int max) LocalTripMinutes(GuildMission mission, WeekJob job)
        {
            if (job != null)
            {
                if (job.number is 2 or 16 or 25) return (120, 180); // Butcher's workshop.
                return job.hours switch
                {
                    1 => (60, 90),
                    0 or 2 => (90, 150), // The festival rehearsal is a local errand.
                    3 => (150, 210),
                    4 => (180, 240),
                    _ => (240, 330)
                };
            }

            // Older campaigns use the original guild commissions and rotating district notices.
            if (mission.proof.stamp == 18) return (120, 180); // Butcher's order for Bob.
            if (mission.proof.stamp is 1 or NyxaLetter) return (50, 80);
            if ((mission.required & (Talent.Cleaning | Talent.Eating | Talent.Kitchen)) != 0) return (90, 180);
            if (mission.canKill) return (330, 630);
            if ((mission.required & (Talent.Craft | Talent.Runes | Talent.Guard)) != 0) return (180, 330);
            return (90, 210);
        }

        private void ScheduleExpeditionReturn(Expedition report)
        {
            int stamp = report.mission.proof.stamp;
            WeekJob job = IsWeekStamp(stamp) ? WeekJobFor(stamp) : null;
            int minute = daylight.CurrentMinutes;
            report.returnDay = dayNumber;
            if (job != null && job.hours >= 24)
            {
                // The archive counts the assignment day as the first of its two working days.
                report.returnDay += job.number == 58 ? 1 : job.hours / 24;
                report.returnMinute = job.number is 21 or 42 or 58 ? 480 : minute;
            }
            else
            {
                var range = LocalTripMinutes(report.mission, job);
                int duration = 5 * UnityEngine.Random.Range(range.min / 5, range.max / 5 + 1);
                int end = minute + duration;
                report.returnDay += end > 1200 ? 1 : 0;
                report.returnMinute = end > 1200 ? 480 : end;
            }
            if (report.outcome == GuildMission.Outcome.Death)
            {
                // Irma delivers casualties with the next available morning briefing.
                if (report.returnDay == dayNumber || report.returnMinute > 480) report.returnDay++;
                report.returnMinute = 480;
            }
        }
    }
}
