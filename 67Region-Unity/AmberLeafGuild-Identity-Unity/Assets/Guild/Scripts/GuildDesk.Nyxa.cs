using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        public const string NyxaName = "Никса";
        private const int NyxaWallet = 29, NyxaLetter = 30, NyxaCat = 31, NyxaRats = 32, NyxaTrail = 33, NyxaDen = 34, NyxaRuins = 35;
        private const string NyxaRankQuestion = "F? Это шутка такая? Я по крышам бегала ещё до того, как научилась читать. Замки открываю быстрее, чем ты банку с чернилами. Дай мне наряд D. Ну или хотя бы E. И даже не думай шутить про котят.";
        private const string NyxaRankDenial = "Да-да, правила. Я уже слышала. Ладно, поищем работу моего ранга.";
        private const string NyxaArchiveRequest = "На воске выцарапан номер. Сначала я прочла «34», но след от печати зеркальный. Номер из архива — 43 К. Он есть и на ключе, под кольцом.";
        private const string NyxaFarewell = "В первый день ты оставила подземелье кому-то опытнее. Наверное, именно поэтому у меня до сих пор осталось девять жизней. Если понадобится помощь — зови. Только никому не рассказывай.";
        [SerializeField] private Visitor nyxaVisitor;
        [SerializeField] private GuildMission[] nyxaMissions = Array.Empty<GuildMission>();
        private bool nyxaRankTalk, nyxaTrialFirst, nyxaTrusted, nyxaArchiveChecked;
        private OfferReply nyxaReply;
        private GuildMission nyxaRejected;
        private string nyxaResponse, nyxaProfileNote;

        public void ConfigureNyxa(Visitor visitor, GuildMission[] jobs)
        {
            nyxaVisitor = visitor;
            nyxaMissions = jobs;
        }

        private bool IsNyxa(Visitor visitor) => visitor != null && nyxaVisitor?.actor && visitor.actor == nyxaVisitor.actor;

        private void InstallNyxa()
        {
            if (!nyxaVisitor?.actor) return;
            int first = missions.Length;
            Array.Resize(ref missions, first + nyxaMissions.Length);
            Array.Copy(nyxaMissions, 0, missions, first, nyxaMissions.Length);
            RegisterVisitorFaces(nyxaVisitor);
        }

        private static bool NyxaCase(GuildMission mission) => mission.proof.stamp >= NyxaTrail && mission.proof.stamp <= NyxaRuins;

        private bool NyxaMayOffer(GuildMission mission)
        {
            int stamp = mission.proof.stamp;
            if (stamp < NyxaWallet || stamp > NyxaRuins) return true;
            if (dayNumber < 2) return false;
            return stamp != NyxaRuins || (nyxaArchiveChecked && CreditedToNyxa(NyxaDen));
        }

        private OfferReply NyxaOpinion(Visitor visitor, GuildMission mission)
        {
            Member member = FindMember(visitor.actor);
            if (member == null || mission.rank > member.token.rank) return OfferReply.TooDangerous;
            const Talent interests = Talent.Trail | Talent.Stealth | Talent.Investigation;
            if (mission.canKill || (mission.required & ~visitor.actor.Profile.talents) != 0
                || (mission.required & interests) == 0) return OfferReply.DifferentJob;
            return OfferReply.Accept;
        }

        private string NyxaRemark(Visitor visitor, GuildMission mission)
        {
            if (NyxaOpinion(visitor, mission) == OfferReply.TooDangerous)
                return "Вот это уже настоящая работа. Я вижу ранг на листе. Думаешь, я не справлюсь?";
            return mission.proof.stamp switch
            {
                NyxaWallet => "Кошелёк с подвеской звенит. Если утащили наверх, ищи, где на крыше есть мягкая подкладка.",
                NyxaLetter => "А можно по крышам? На этой улице с утра заняты оба прохода.",
                NyxaCat => "Это расизм какой-то. Ладно, карниз сухой. Тучку можно снять с крыши.",
                NyxaRats => "Ты сейчас серьёзно? Даже ловушки мельник просит расставить самим рабочим.",
                NyxaTrail => "На схеме пропущен навес. Кто рисовал, смотрел с земли. Связной может уйти сверху.",
                NyxaDen => "Про лестницу в наряде написали дважды. Значит, там уже пробовали пройти. Проверю карниз с другой стороны.",
                NyxaRuins => "Дозорный держит лестницу, руновед принимает копии. Я ни на шаг не уйду с крыши.",
                _ => NyxaOpinion(visitor, mission) == OfferReply.DifferentJob
                    ? "Я разведчица. Дай взглянуть, что надо делать, когда доберёмся."
                    : "Ладно. Посмотрим, где заметнее всего следы."
            };
        }

        private string NyxaBlockLine(OfferReply reason, GuildMission mission) => reason == OfferReply.TooDangerous
            ? "Наконец-то ты поверила в мои способности! А… выдача закрыта до повышения. Да-да, правила. Я уже слышала."
            : mission.proof.stamp == NyxaRats ? "Ты сейчас серьёзно? Мельнику нужен грузчик." : "Мне по силам разведка и поиск. Этот наряд лучше отдать другому.";

        private void DeclineNyxaOrder(GuildMission mission, OfferReply reason)
        {
            nyxaReply = reason;
            nyxaRejected = mission;
            nyxaResponse = NyxaBlockLine(reason, mission);
            selectedSupply = Supply.None;
            SetPanel(Panel.Visitor);
            ShowVisitorOrder(mission, false);
        }

        private static string NyxaAcceptanceLine(GuildMission mission) => mission.proof.stamp switch
        {
            NyxaWallet => "Кошелёк с крыши сам не слезет. Схожу по следу, пока его не смыло.",
            NyxaCat => "Лестницу оставьте дома. Кто из нас лучше лазает, мы с ней ещё посмотрим.",
            NyxaTrail => "Вот теперь интересно. Сниму оттиск, пока кто-нибудь снова не потрогал печать.",
            NyxaDen => "Я пойду первой. Передай дозору, чтобы дождались моего знака.",
            NyxaRuins => "Ключ у меня. Осмотрю руины засветло.",
            _ => "Лист можно сложить? У меня для таких дел карман под самым сердцем."
        };

        private void AcceptNyxaOrder(GuildMission mission)
        {
            nyxaReply = OfferReply.Accept;
            nyxaRejected = null;
            ShowVisitorOrder(mission, true);
        }

        private void DrawNyxaRankTalk(Visitor visitor, float width, float height)
        {
            Rect box = NovelBounds(width, height);
            DrawNovelLine(box, visitor.actor, NyxaRankQuestion, pageLength: 138);
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box, 3);
                if (Reply(box, 0, "Начнёшь с F, как и все.")) AnswerNyxaRank(false);
                if (Reply(box, 1, "Проверим твои навыки на деле.")) AnswerNyxaRank(true);
                if (Reply(box, 2, "Посмотреть требования E и D.")) AnswerNyxaRank(false, review: true);
            }
            if (NovelClose(box)) SetPanel(Panel.None);
        }

        private void AnswerNyxaRank(bool trial, bool review = false)
        {
            nyxaRankTalk = false;
            nyxaTrialFirst = trial;
            nyxaTrusted |= trial;
            nyxaResponse = trial ? "Ха! Вот это уже разговор. Покажи, где нужен глазастый следопыт." :
                review ? NyxaRankDenial : "Какая же скучная у вас гильдия… Ладно, какие наряды на F?";
            if (review)
            {
                OpenMissions();
                int row = boardRows.FindIndex(m => m.proof.stamp == NyxaDen);
                if (row >= 0) PickBoardRow(row);
            }
        }

        private bool CreditedToNyxa(int stamp)
        {
            foreach (var entry in campaignNews)
                if (entry.report != null && IsNyxa(entry.report.visitor) && entry.report.mission.proof.stamp == stamp && entry.report.outcome == GuildMission.Outcome.Success)
                    return true;
            return false;
        }

        private bool NyxaArchiveReady => !nyxaArchiveChecked && CreditedToNyxa(NyxaTrail);

        private string NyxaGreeting(Visitor visitor)
        {
            if (nyxaResponse != null) return nyxaResponse;
            if (CreditedToNyxa(NyxaRuins))
                return nyxaTrusted ? NyxaFarewell : "Записку наставника передала в архив. Если дозору понадобится кто-нибудь на крышах, ты знаешь, где искать.";
            if (NyxaArchiveReady) return "У меня есть номер и ключ. Поднимем старое дело наставника?";
            if (nyxaArchiveChecked) return "Ключ должен подойти к нише. Нужны план северных чердаков и нужный ранг. Я умею ждать… почти.";
            return VisitorGreeting(visitor);
        }

        private void CheckNyxaArchive(bool correct)
        {
            if (!NyxaArchiveReady) return;
            if (!correct)
            {
                nyxaProfileNote = "34 К — ведомость о ремонте водостоков. Посмотри на знак на схеме. Номер отпечатался на воске зеркально: нужен 43 К.";
                return;
            }
            nyxaArchiveChecked = nyxaTrusted = true;
            nyxaProfileNote = "В деле 43 К есть план проклятых руин. На крыше отмечена ниша. Если на чердаках найдётся та же насечка, я знаю, куда идти с ключом.";
            campaignNews.Add(("День " + dayNumber + " · Никса · Дело 43 К. Расколотая печать на старой схеме ведёт к нише на крыше руин.", null));
            RefreshMissionOfficeBoard();
        }

        private void PoseNyxa(Visitor visitor)
        {
            Vector3 expression = Vector3.zero;
            if (AtCounter && panel == Panel.Visitor)
            {
                if (nyxaRankTalk) expression = new Vector3(-.35f, -.55f, -.8f);
                else if (nyxaReply != OfferReply.Accept) expression = new Vector3(-.3f, -.4f, -1);
                else if (visits[activeVisitor] == VisitStatus.Issued) expression = new Vector3(.2f, .8f, .52f);
                else if (outstanding.TryGetValue(visitor.actor, out Expedition report) && report.resolved && !report.requiresReceipt)
                    expression = report.outcome == GuildMission.Outcome.Success ? new Vector3(0, .45f, .2f) : new Vector3(.5f, -.6f, -.45f);
            }
            else if (AtCounter && panel == Panel.Missions && selectedMission != null)
                expression = new Vector3(.9f, .2f, .4f);
            else if (panel == Panel.Profile && nyxaProfileNote != null)
                expression = new Vector3(-.25f, .55f, .3f);
            visitor.actor.SetExpression(expression, 2);
        }
    }
}
