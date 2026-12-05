using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        public const string FangName = "Ренар Вельт";
        [SerializeField] private Visitor fangVisitor;
        public void ConfigureFang(Visitor visitor) => fangVisitor = visitor;
        private static bool IsFang(Visitor visitor) => visitor?.actor && visitor.actor.Profile.name == FangName;

        private enum FangCardCheck { Unchecked, Absent, Apologized }
        private FangCardCheck fangCardCheck;
        private bool FangCheckComplete => fangCardCheck != FangCardCheck.Unchecked;

        private GuildToken? PresentedTokenFor(Visitor visitor) => IsFang(visitor)
            ? new GuildToken(271, GuildRank.A, FangName) : FindMember(visitor.actor)?.token;

        private bool CheckingFangCard => panel == Panel.Registry && AtCounter && IsFang(visitors[activeVisitor])
            && visits[activeVisitor] == VisitStatus.Visiting && heldToken.HasValue;
        private bool CanSearchFangRegister => CheckingFangCard && registerSpreadOpen && cardPlace == CardPlace.Hand
            && registerRank == heldToken.Value.rank;

        private void SearchFangRegister()
        {
            if (!CanSearchFangRegister) return;
            GuildToken card = heldToken.Value;
            bool listed = registerPages.Exists(page => page.token.number == card.number && NameMatches(page.name, card.name));
            if (listed) return;
            fangCardCheck = FangCardCheck.Absent;
            bookFeedback = "Ренар Вельт, № 271. В разделе ранга A записи нет.";
        }

        private void TellFangWrongGuild()
        {
            if (panel != Panel.Visitor || !AtCounter || !IsFang(visitors[activeVisitor]) ||
                visits[activeVisitor] != VisitStatus.Visiting || fangCardCheck != FangCardCheck.Absent) return;
            fangCardCheck = FangCardCheck.Apologized;
            ReclaimPresentedCard();
        }

        private void FinishFangFarewell()
        {
            if (AtCounter && IsFang(visitors[activeVisitor]) && fangCardCheck == FangCardCheck.Apologized)
                DismissWithoutMission(countRefusal: false);
        }

        private void DrawFangConversation(Visitor visitor, float width, float height)
        {
            Rect box = NovelBounds(width, height);
            bool leaving = fangCardCheck == FangCardCheck.Apologized;
            bool issued = visits[activeVisitor] == VisitStatus.Issued;
            string line = leaving ? "Постойте… красный дракон на вывеске? А мне в «Серебряный клык», через площадь. Прошу простить. Доброй смены!"
                : issued ? "Договорились. Возьму лист с собой. Ещё засветло буду на месте."
                : visitor.request;
            DrawNovelLine(box, visitor.actor, line, visitorGreeting: !leaving && !issued);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                if (leaving || issued)
                {
                    BeginReplies(box, 1);
                    if (Reply(box, 0, "Счастливого пути."))
                    {
                        if (leaving) FinishFangFarewell(); else SetPanel(Panel.None);
                        return;
                    }
                }
                else
                {
                    BeginReplies(box, FangCheckComplete ? 4 : 3);
                    int row = 0;
                    if (FangCheckComplete && Reply(box, row++, "Вас нет в книге. Вы из другой гильдии.")) { TellFangWrongGuild(); return; }
                    if (Reply(box, row++, "Подобрать поручение.")) { OpenMissions(); return; }
                    if (Reply(box, row++, heldToken.HasValue ? "Взять удостоверение." : "Попросить удостоверение."))
                    {
                        if (CardOnCounter) InspectPresentedCard(); else TakeGuildToken(visitor);
                        return;
                    }
                    if (Reply(box, row, "Подходящих поручений сейчас нет.")) { DismissWithoutMission(); return; }
                }
            }
            if (NovelClose(box))
            {
                if (leaving) FinishFangFarewell(); else SetPanel(Panel.None);
            }
        }
    }
}
