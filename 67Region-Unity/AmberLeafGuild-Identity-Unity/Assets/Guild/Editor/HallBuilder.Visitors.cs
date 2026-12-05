using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private GuildDesk.DaySchedule[] BuildSchedules(Transform people, Camera camera, Vector3 courtyard)
        {
            GuildActor tim = Actor(people, camera, "Тим", "Isekai", courtyard, 1.98f, 1);
            GuildActor bruna = Actor(people, camera, "Бруна", "PartyBarbarian", courtyard, 2.13f, 2);
            GuildActor liel = Actor(bruna.transform, camera, "Лиэль", "PartyFairy", new Vector3(.57f, bruna.Height * .65f, -.31f),
                .54f, 3, hovers: true);
            GuildActor naya = Actor(bruna.transform, camera, "Ная", "PartyMage", new Vector3(-1.04f, .01f, -.22f), 1.96f, 4);
            GuildActor warden = Actor(people, camera, "Варден", "DarkKnight", courtyard, 2.13f, 5);
            GuildActor auren = Actor(people, camera, "Аурен", "Paladin", courtyard, 2.12f, 6);
            GuildActor runa = Actor(people, camera, "Руна", "EmberWitch", courtyard, 2.04f, 7);
            GuildActor mira = Actor(people, camera, "Мира", "Ranger", courtyard, 1.99f, 1);
            GuildActor bran = Actor(people, camera, "Бран", "Dwarf", courtyard, 1.73f, 2);
            GuildActor seline = Actor(people, camera, "Селин", "Mage", courtyard, 2.08f, 3);
            WriteProfiles(tim, bruna, liel, naya, warden, auren, runa, mira, bran, seline);

            foreach (GuildActor actor in new[] { tim, bruna, warden, auren, runa, mira, bran, seline })
                actor.gameObject.SetActive(false);

            var party = Visit(bruna, DayPeriod.Day, GuildRank.D,
                "Бруна. За моей спиной Ная, а на плече Лиэль. Лист нужен один на троих. Что у тебя сегодня на доске?",
                complaint: "Бруна: «Мы “Три искры”. С такой записью Ная не выпустит нас за ворота. Возьми чистую карточку».", strict: true);
            party.name = "«Три искры»";
            party.role = "отряд";
            party.companions = new[] { liel, naya };

            var timVisit = Visit(tim, DayPeriod.Morning, GuildRank.F,
                "Я дорисовал на карте две улицы. Остался пустой угол у мельницы. Нет поручения в ту сторону? Карточку взял.",
                enrollment: "Я Тим. Вышел на пробежку, а очутился у ваших ворот. Хочу вступить в гильдию. Взнос у меня с собой.",
                complaint: "Хм, я вроде Тим. Ну ладно, в новом мире и имя почти новое. Но в книге ведь записано «Тим», да?",
                dictation: "Я, Тим, прошу принять меня в гильдию авантюристов. Хочу исследовать окрестности и найти дорогу домой.", bluffChance: 30);
            const string branGreeting = "Слышишь, как звякнуло? Это ключи в сумке. Годятся для всего, кроме чужих дверей. Что в городе сломалось?";
            return new[]
            {
                new GuildDesk.DaySchedule
                {
                    visits = new[]
                    {
                        timVisit,
                        party,
                        Visit(warden, DayPeriod.Evening, GuildRank.B, "До развода караула успею сделать один круг. Если есть письмо в дозорную башню, положи его сверху.",
                            complaint: "Меня зовут Варден. Прошу выдать новое удостоверение с моим именем.", strict: true, bluffChance: 0)
                    }
                },
                new GuildDesk.DaySchedule
                {
                    returnVisit = timVisit,
                    visits = new[]
                    {
                        Visit(bran, DayPeriod.Morning, GuildRank.E, branGreeting),
                        Visit(auren, DayPeriod.Day, GuildRank.A, "У дверей приюта всё спокойно. Пока дети на уроках, у меня свободны руки. Кому сегодня нужен щит?",
                            complaint: "Аурен, с буквой «у». Пожалуйста, выпиши новое удостоверение. Моё имя должно совпадать с книгой.", strict: true, bluffChance: 0),
                        Visit(runa, DayPeriod.Evening, GuildRank.F, "Здесь у вас низкий потолок. Посох я зачехлила, честно. Совет всё ещё ищет кого-нибудь на праздник?",
                            enrollment: "Я Руна. Совет просит зажечь звёзды над трактом, а я ещё не в гильдии. Вот взнос. Можно мне жетон?",
                            complaint: "Руна! Всего четыре буквы! Давай новый бланк, а этот отложим.", strict: true,
                            dictation: "Я, Руна, прошу принять меня в гильдию авантюристов. Умею обращаться с огнём и готова соблюдать правила гильдии.", bluffChance: 38)
                    }
                },
                new GuildDesk.DaySchedule
                {
                    visits = new[]
                    {
                        Visit(mira, DayPeriod.Morning, GuildRank.C, "Знаю тропы до лесопилки и старого дозора. Если надо разыскать человека или расспросить лесорубов, я готова."),
                        Visit(bran, DayPeriod.Day, GuildRank.E, branGreeting),
                        Visit(seline, DayPeriod.Evening, GuildRank.S, "Сегодня хорошая луна. Есть поручение, где нужно читать руны или искать что-то в зачарованном лесу?")
                    }
                }
            };
        }

        private void AddFang(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            Transform existing = people.Find(GuildDesk.FangName);
            var art = Resources.Load<Sprite>("Guild/RenarVelt");
            if (!art) throw new System.InvalidOperationException("Missing Renar Velt artwork.");
            GuildActor renar = existing ? existing.GetComponent<GuildActor>() :
                Actor(people, camera, GuildDesk.FangName, "RenarVelt", courtyard, 2.11f, 4.8f, sprite: art);
            Describe(renar, GuildDesk.FangName, "Следопыт", Talent.Trail | Talent.Guard | Talent.Investigation,
                new AdventurerStats(8, 9, 2, 7, 8, 5),
                "Я начинал проводником. Купцы всё спрашивали, скоро ли конец дороге. А мне с каждым разом хотелось уйти подальше.",
                "Вожу караваны через перевалы. В тумане дорогу ищу по воде: ручей всегда знает, с какой стороны спуск.",
                "После трёх ночей в седле начинаю путать лица. Дорогу пока ни разу не перепутал.");
            var visitor = Visit(renar, DayPeriod.Day, GuildRank.A,
                "Добрый день. Ренар Вельт, ранг А. Вчера вернулся с перевала. Что у нас сегодня на доске?", bluffChance: 0);
            visitor.startsRegistered = false;
            renar.gameObject.SetActive(false);
            desk.ConfigureFang(visitor);
        }

        public static void UpdateChiefInHall() =>
            UpdateHallVisitor((builder, desk, people, camera, at) => builder.AddChief(desk, people, camera, at));

        private void AddChief(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            Transform existing = people.Find(GuildDesk.ChiefName);
            var chief = existing ? existing.GetComponent<GuildActor>() :
                Actor(people, camera, GuildDesk.ChiefName, "GuildMaster", courtyard, 2.13f, 4.1f);
            Describe(chief, GuildDesk.ChiefName, "Глава гильдии", Talent.Craft,
                new AdventurerStats(7,5,3,8,7,9), "", "", "");
            var guest = Visit(chief, DayPeriod.Morning, GuildRank.A, "Я зашёл сказать спасибо за флюгер.");
            guest.startsRegistered = false;
            chief.gameObject.SetActive(false);
            desk.ConfigureChief(guest);
        }

        public static void UpdateRavenInHall() =>
            UpdateHallVisitor((builder, desk, people, camera, at) => builder.AddRaven(desk, people, camera, at));

        private void AddRaven(GuildDesk desk, Transform people, Camera camera, Vector3 courtyard)
        {
            Transform existing = people.Find(GuildDesk.RavenName);
            var sprite = Resources.Load<Sprite>("Guild/VanRaven");
            if (!sprite) throw new System.InvalidOperationException("Missing Van Raven artwork.");
            GuildActor raven = existing ? existing.GetComponent<GuildActor>() :
                Actor(people,camera,GuildDesk.RavenName,"VanRaven",courtyard,2.07f,3.8f,sprite: sprite);
            Describe(raven,GuildDesk.RavenName,"Исследователь ледяной пустоши",Talent.Trail | Talent.Runes,
                new AdventurerStats(5,7,9,8,7,6),"Вожу экспедиции за северный хребет.","Читаю старые руны.","Плохо переношу жару.");
            var visit = Visit(raven,DayPeriod.Day,GuildRank.A,
                "Ван Рейвен. Прости за иней на стойке! Мой отряд сейчас в ледяной пустоши. Мы нашли книги, да с такой поклажей по тонкому льду не пройдёшь. Купишь для своих?");
            visit.startsRegistered = false;
            raven.gameObject.SetActive(false);
            desk.ConfigureRaven(visit);
        }

        private static GuildDesk.Visitor Visit(GuildActor actor, DayPeriod period, GuildRank rank, string request,
            string enrollment = null, string complaint = null, bool strict = false, string dictation = null, int bluffChance = 20)
        {
            return new GuildDesk.Visitor
            {
                actor = actor, period = period, name = actor.Profile.name, role = actor.Profile.role,
                request = request, enrollment = enrollment, dictatedApplication = dictation, startsRegistered = string.IsNullOrEmpty(enrollment),
                initialRank = rank, cardComplaint = complaint, refusesMisspelledCard = strict, bluffChance = bluffChance
            };
        }
    }
}
