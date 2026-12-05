using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        public const string RavenName = "Ван Рейвен";
        private const int RavenBookPrice = 10, RavenTotemPrice = 20, RavenBookStock = 4;
        private const float PortalDuration = .85f;
        [SerializeField] private Visitor ravenVisitor;
        private int ravenDay, ravenBooksSold, guildStudyBooks, ravenQuestion;
        private bool ravenVisited, ravenTotemSold, resurrectionTotem;
        private string ravenShopMessage;
        private Texture2D ravenBookArt, ravenTotemArt;
        private GuildRavenPortal ravenPortal;

        public void ConfigureRaven(Visitor visitor) => ravenVisitor = visitor;
        private bool IsRaven(Visitor visitor) => ravenVisitor?.actor && visitor?.actor == ravenVisitor.actor;

        private void InsertRavenVisit()
        {
            if (!ravenVisitor?.actor) return;
            if (ravenDay == 0) ravenDay = UnityEngine.Random.Range(3,5);
            if (dayNumber != ravenDay || ravenVisited || Array.Exists(visitors,IsRaven)) return;
            // Take the first slot so a busy shift cannot push the encounter past closing.
            DayPeriod period = visitors.Length == 0 ? DayPeriod.Morning : visitors[0].period;
            Array.Resize(ref visitors,visitors.Length+1);
            Array.Copy(visitors,0,visitors,1,visitors.Length-1);
            visitors[0] = ravenVisitor.AtPeriod(period);
        }

        private void RestoreRavenStock(DayBook book)
        {
            if (ravenPortal) Destroy(ravenPortal.gameObject);
            ravenPortal = null;
            ravenDay = book.ravenDay is 3 or 4 ? book.ravenDay :
                book.day >= 3 ? 4 : 3 + (fangSlotSeed & 1);
            ravenVisited = book.ravenVisited;
            ravenBooksSold = Mathf.Clamp(book.ravenBooksSold,0,RavenBookStock);
            guildStudyBooks = Mathf.Clamp(book.guildStudyBooks,0,ravenBooksSold);
            ravenTotemSold = book.ravenTotemSold;
            resurrectionTotem = ravenTotemSold && book.resurrectionTotem;
        }

        private void RestoreLegacyRavenSlot(DayBook book)
        {
            if (book.ravenDay != 0 || !ravenVisitor?.actor || guildClosed || dayNumber != ravenDay ||
                ravenVisited || Array.Exists(visitors,IsRaven)) return;
            // Old mid-shift saves keep their indices, reports and visits intact.
            Array.Resize(ref visitors,visitors.Length+1);
            visitors[^1] = ravenVisitor.AtPeriod(DayPeriod.Evening);
            Array.Resize(ref visits,visitors.Length);
            if (queueStage == QueueStage.Finished) queueStage = QueueStage.AwaitingSlot;
        }

        private void StartRavenPortal(bool arriving)
        {
            queueStage = arriving ? QueueStage.RavenAppearing : QueueStage.RavenVanishing;
            arrivalDelay = PortalDuration;
            ravenVisitor.actor.transform.position = guestSpot.position;
            ravenVisitor.actor.gameObject.SetActive(true);
            SetVisitorOpacity(ravenVisitor,arriving ? 0 : 1);
            PlayDeskSound(DeskCue.OrbReveal,.38f);
            UpdateRavenPortal(ravenVisitor,0);
        }

        private void UpdateRavenPortal(Visitor visitor,float deltaTime)
        {
            if (!ravenPortal) ravenPortal = GuildRavenPortal.Create(guestSpot.position);
            bool entering = queueStage == QueueStage.RavenAppearing;
            arrivalDelay = Mathf.Max(0,arrivalDelay-deltaTime);
            float progress = 1 - arrivalDelay / PortalDuration;
            float opacity = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.82f,progress));
            SetVisitorOpacity(visitor,entering ? opacity : 1-opacity);
            ravenPortal.Draw(progress,entering);
            if (arrivalDelay > 0) return;
            Destroy(ravenPortal.gameObject);
            ravenPortal = null;
            if (entering) queueStage = QueueStage.Ready;
            else FinishVisitorTurn(visitor);
        }

        private void DrawRavenConversation(Visitor visitor,float width,float height)
        {
            var box = NovelBounds(width,height);
            string line = ravenQuestion switch
            {
                1 => "Мы нашли библиотеку во льду. Полки стоят вверх дном, а на столе до сих пор дымится чашка. Мои товарищи остались там. Я обещал вернуться, пока чай ещё горячий.",
                2 => "У каждой книги свой читатель. Кому-то эти упражнения укрепят руку, кому-то помогут подмечать мелочи. Выбери имя в своей книге учёта, а потом нужную характеристику.",
                _ => visitor.request
            };
            DrawNovelLine(box,visitor.actor,line,visitorGreeting: ravenQuestion == 0);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box,ravenQuestion == 0 ? 4 : 3);
                int row = 0;
                if (Reply(box,row++,"Посмотреть товары."))
                {
                    ravenShopMessage = null;
                    SetPanel(Panel.RavenShop);
                    return;
                }
                if (ravenQuestion != 1 && Reply(box,row++,"Что вы нашли в пустоши?")) { ravenQuestion = 1; return; }
                if (ravenQuestion != 2 && Reply(box,row++,"Чему учат эти книги?")) { ravenQuestion = 2; return; }
                if (Reply(box,row,"Счастливого пути, Ван.")) { DismissWithoutMission(false); return; }
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private bool BuyFromRaven(bool totem)
        {
            if (panel != Panel.RavenShop || !AtCounter || !IsRaven(visitors[activeVisitor])) return false;
            int price = totem ? RavenTotemPrice : RavenBookPrice;
            if (reserve < price || (totem ? ravenTotemSold : ravenBooksSold >= RavenBookStock)) return false;
            ChangeReserve(-price);
            suppliesSpent += price;
            if (totem)
            {
                ravenTotemSold = resurrectionTotem = true;
                ravenShopMessage = "Тотем теперь хранится в гильдии.";
            }
            else
            {
                ravenBooksSold++;
                guildStudyBooks++;
                ravenShopMessage = "Открой личное дело и выбери характеристику.";
            }
            return true;
        }

        private void UseResurrectionTotem(Expedition expedition,float secondRoll)
        {
            if (!resurrectionTotem || expedition.outcome != GuildMission.Outcome.Death) return;
            resurrectionTotem = false;
            expedition.usedTotem = true;
            if (secondRoll < expedition.departureOdds.DeathOnMiss) return;
            var attempt = expedition.attempt;
            expedition.attempt = new GuildMission.Attempt(attempt.requirements,attempt.edge,attempt.boundary,attempt.landing,GuildMission.Outcome.Failure);
        }

        private void DrawRavenShop(float width,float height)
        {
            var box = new Rect(width-570,(height-496)*.5f,535,496);
            Frame(box,true);
            Label(new Rect(box.x+24,box.y+16,box.width-48,35),"Находки Ван Рейвена",heading,30,Ink);
            if (!shopCoin) shopCoin = Resources.Load<Texture2D>("Guild/UI/Shop/Coin");
            if (!ravenBookArt) ravenBookArt = Resources.Load<Texture2D>("Guild/UI/Shop/FrostBook");
            if (!ravenTotemArt) ravenTotemArt = Resources.Load<Texture2D>("Guild/UI/Shop/FoxTotem");
            Label(new Rect(box.x+24,box.y+54,61,26),"Казна",caption,17,SoftInk);
            DrawShopCoins(new Rect(box.x+87,box.y+52,135,29),reserve,Ink,21);
            DrawRavenGood(new Rect(box.x+24,box.y+89,box.width-48,144),false);
            DrawRavenGood(new Rect(box.x+24,box.y+239,box.width-48,144),true);
            if (ravenShopMessage != null)
                Label(new Rect(box.x+25,box.y+391,box.width-50,31),ravenShopMessage,caption,16,Moss);
            if (ShopButton(new Rect(box.x+24,box.yMax-58,205,39),"raven-back","К разговору",true,false,18))
                SetPanel(Panel.Visitor);
        }

        private void DrawRavenGood(Rect row,bool totem)
        {
            Fill(new Rect(row.x,row.y,row.width,1),DocumentRule);
            var art = totem ? ravenTotemArt : ravenBookArt;
            if (art) GUI.DrawTexture(new Rect(row.x,row.y+11,98,110),art,ScaleMode.ScaleToFit);
            float x = row.x+110, w = row.width-110;
            Label(new Rect(x,row.y+5,w,31),totem ? "Тотем воскрешения" : "Книга развития",heading,23,Ink);
            string detail = totem ? "Хранится в гильдии. Один раз повторяет смертельный бросок авантюриста." :
                "Даёт одно очко на выбранную характеристику в личном деле.";
            Label(new Rect(x,row.y+37,w,47),detail,body,16,SoftInk);
            int stock = totem ? (ravenTotemSold ? 0 : 1) : RavenBookStock-ravenBooksSold;
            int price = totem ? RavenTotemPrice : RavenBookPrice;
            DrawShopCoins(new Rect(x,row.y+89,97,30),price,Ink,20);
            Label(new Rect(x+99,row.y+90,100,29),"Осталось " + stock,caption,15,SoftInk);
            bool canBuy = stock > 0 && reserve >= price;
            if (ShopButton(new Rect(row.xMax-162,row.y+86,162,39),totem ? "raven-totem" : "raven-book",
                stock == 0 ? "Продано" : canBuy ? "Купить" : "Мало золота",canBuy,false,17)) BuyFromRaven(totem);
        }
    }
}
