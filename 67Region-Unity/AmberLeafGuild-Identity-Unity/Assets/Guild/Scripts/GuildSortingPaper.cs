namespace AmberLeaf
{
    // Loose papers travel in Irma's delivery but never enter the catalogue of assignable missions.
    internal sealed class GuildSortingPaper
    {
        internal const int Colander = 801, Soup = 803, Letter = 805;
        internal readonly int day;
        internal readonly string heading, signOff, remark;
        internal readonly GuildMission sheet;
        internal bool IsNote => heading != null;

        private GuildSortingPaper(int stamp, int day, string title, string sender, string body,
            string remark, string heading = null, string signOff = null)
        {
            this.day = day;
            this.heading = heading;
            this.signOff = signOff;
            this.remark = remark;
            sheet = new GuildMission { title = title, client = sender, brief = body, rank = GuildRank.F,
                fee = 0, proof = new GuildProof { stamp = stamp, kind = GuildProof.Kind.Document } };
        }

        private static readonly GuildSortingPaper joke = new(Colander, 1, "Пересчитать дырки в дуршлаге", "Ирма",
            "Повар уверяет, что из дуршлага пропала дырка. Пересчитайте оставшиеся и доложите, какая именно потерялась.",
            "Погоди, а награду ты посмотрела? Ноль золотых! За такие деньги никто не будет работать. Я тебя проверяла. Выброси лист.");
        private static readonly GuildSortingPaper recipe = new(Soup, 3, "Похлёбка с лисичками", "Из тетради Ирмы",
            "На четыре миски хватит двух горстей лисичек, одной луковицы и трёх картофелин.\n\nОбжарь лук и грибы в сливочном масле. Долей бульон, добавь картошку и вари, пока она не станет мягкой.",
            "Это же мой рецепт! Видно, переписывала его на кухне и сунула в стопку. Выброси, пожалуйста, у меня в тетради есть копия.",
            "КУХОННАЯ ТЕТРАДЬ", "Укроп клади уже в миску. Ирма");
        private static readonly GuildSortingPaper loveLetter = new(Letter, 5, "Дорогая Ирма!", "Лично Ирме",
            "Каждое утро я прохожу мимо твоего окна. Вчера ты помахала мне рукой, а я от смущения поклонился фонарю.\n\nЕсли увидишь на подоконнике веточку рябины, знай, от кого она.",
            "Ох, это мне… И опять без имени. Давай без объявления на всю гильдию. Выброси письмо, пожалуйста.",
            "ЛИЧНО В РУКИ", "Твой тайный поклонник");

        internal static GuildSortingPaper ForStamp(int stamp) => stamp switch
        {
            Colander => joke, Soup => recipe, Letter => loveLetter, _ => null
        };

        internal static GuildSortingPaper MorningNote(int day) => day switch
        {
            3 => recipe, 5 => loveLetter, _ => null
        };
    }
}
