using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        public const string AldricName = "Альдрик Вальд";
        private const int AldricFirstContract = 36, AldricLastContract = 38;
        private const int AldricOldNumber = 73;
        private const string AldricMissingCard = "Удостоверение? Потерял по дороге. Или оставил в брюхе какого-нибудь чудовища. Альдрик Вальд, Седой Волк. Загляни в книгу. Моё имя там должно быть.";
        private const string AldricRefusal = "Правила, правила… Переживут даже конец света. Ладно, не буду задерживать.";

        [SerializeField] private Visitor aldricVisitor;
        [SerializeField] private GuildMission[] aldricMissions = Array.Empty<GuildMission>();
        private bool aldricDecisionMade, aldricAskedForCard, aldricOrdersOpen, aldricDeclined;

        public void ConfigureAldric(Visitor visitor, GuildMission[] jobs)
        {
            aldricVisitor = visitor;
            aldricMissions = jobs;
        }

        private bool IsAldric(Visitor visitor) => visitor != null && aldricVisitor?.actor && visitor.actor == aldricVisitor.actor;

        private void InstallAldric()
        {
            if (!aldricVisitor?.actor) return;
            int first = missions.Length;
            Array.Resize(ref missions, first + aldricMissions.Length);
            Array.Copy(aldricMissions, 0, missions, first, aldricMissions.Length);
            RegisterVisitorFaces(aldricVisitor);
        }

        private void SeedAldricHistory()
        {
            if (!aldricVisitor?.actor || AldricOldRecord != null) return;
            registry.Add(new Member
            {
                actor = aldricVisitor.actor, name = AldricName,
                token = new GuildToken(AldricOldNumber, GuildRank.A, AldricName), historical = true
            });
        }

        private Member AldricOldRecord => registry.Find(member => member.historical && member.actor == aldricVisitor?.actor);

        private bool AldricScheduled => dayNumber > 1 && aldricVisitor?.actor &&
            (!aldricDecisionMade || outstanding.ContainsKey(aldricVisitor.actor));

        private bool AldricMayOffer(GuildMission mission)
        {
            int id = mission.proof.stamp;
            return id < AldricFirstContract || id > AldricLastContract || dayNumber > 1;
        }

        private bool CanOfferToAldric(GuildMission mission) => (aldricOrdersOpen || NarrativeWeek && NarrativeAldricVerified) && mission.rank <= aldricVisitor.initialRank && !NyxaCase(mission);

        private GuildRank CommissionRank(Visitor visitor) => FindMember(visitor.actor)?.token.rank ?? visitor.initialRank;

        private void OpenAldricOrders()
        {
            if (!AtCounter || visits[activeVisitor] != VisitStatus.Visiting || !IsAldric(visitors[activeVisitor]) || !NarrativeWeek && aldricDecisionMade) return;
            aldricAskedForCard = true;
            aldricOrdersOpen = true;
            OpenMissions();
        }

        private void OpenAldricRecord()
        {
            aldricAskedForCard = true;
            TurnToRegister(Panel.Registry);
            SetRegisterSpread(true);
            SelectRegisterRank(GuildRank.A, AldricOldRecord);
        }

        private void DeclineAldric()
        {
            if (aldricDecisionMade) return;
            aldricDecisionMade = aldricDeclined = true;
            aldricOrdersOpen = false;
        }

        private void RecordAldricException(GuildMission mission)
        {
            if (!NarrativeWeek) aldricDecisionMade = true;
            aldricOrdersOpen = false;
            if (NarrativeWeek && NarrativeAldricVerified) return;
            campaignNews.Add(("День " + dayNumber + " · Выдано без удостоверения · " + AldricName + " · " + mission.title, null));
        }

        private void PoseAldric(Visitor visitor)
        {
            Vector3 expression = Vector3.zero;
            if (AtCounter && panel == Panel.Visitor)
                expression = aldricDeclined ? new Vector3(-.25f, -.45f, 0) : aldricAskedForCard ?
                    new Vector3(.15f, .34f, 1) : new Vector3(0, .35f, 0);
            else if (AtCounter && panel == Panel.Missions && selectedMission != null)
                expression = new Vector3(.68f, .22f, 0);
            visitor.actor.SetExpression(expression, 3);
        }

        private void DrawAldricConversation(Visitor visitor, float width, float height)
        {
            if (NarrativeWeek) { DrawWeekAldric(visitor,width,height); return; }
            Rect box = NovelBounds(width, height);
            string line = aldricDeclined ? AldricRefusal : aldricAskedForCard ? AldricMissingCard : visitor.request;
            DrawNovelLine(box, visitor.actor, line, visitorGreeting: !aldricDeclined && !aldricAskedForCard);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                if (aldricDeclined)
                {
                    BeginReplies(box, 1);
                    if (Reply(box, 0, "Попрощаться.")) { DismissWithoutMission(); return; }
                }
                else
                {
                    BeginReplies(box, aldricAskedForCard ? 3 : 4);
                    int row = 0;
                    if (!aldricAskedForCard && Reply(box, row++, "Попросить удостоверение.")) { aldricAskedForCard = true; return; }
                    if (Reply(box, row++, "Свериться с книгой учёта.")) { OpenAldricRecord(); return; }
                    if (Reply(box, row++, "Подобрать поручение.")) { OpenAldricOrders(); return; }
                    if (Reply(box, row, "Отказать без удостоверения.")) { DeclineAldric(); return; }
                }
            }
            if (NovelClose(box))
            {
                if (aldricDeclined) DismissWithoutMission();
                else SetPanel(Panel.None);
            }
        }
    }
}
