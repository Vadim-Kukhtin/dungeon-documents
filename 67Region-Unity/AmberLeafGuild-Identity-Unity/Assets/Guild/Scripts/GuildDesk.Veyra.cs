using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        public const string VeyraName = "Вейра";
        private const int VeyraFirstLead = 20;
        private const int VeyraLastLead = 25;
        private const int VeyraTower = 28;
        private enum OfferReply { Accept, DifferentJob, TooDangerous }
        private const string VeyraNo = "Ты серьёзно? Подбери что-нибудь другое.";
        private const string VeyraDanger = "Я могу проверить следы. Уничтожать источник в одиночку — нет.";
        private const string VeyraAccepted = "Начну с заказчика. Хочу услышать, что он опустил в заявке.";
        private const string VeyraCorrection = "Это по моей части. Остальные бумаги можешь убрать.";
        private const string VeyraSign = "Вот знак из донесений. Видишь разрыв в кольце? Такой же был на печати под башней, где я выросла.";
        private const string VeyraCompare = "Линии совпадают, вплоть до разрыва. Я отмечу на карте северный вход. Собери отряд и отправь его к печати.";

        [SerializeField] private Visitor veyraVisitor;
        [SerializeField] private Transform veyraMap;
        [SerializeField] private GuildMission[] veyraMissions = Array.Empty<GuildMission>();
        private OfferReply veyraReply;
        private bool veyraHeard, veyraCompared, veyraReplaced;
        private float veyraMapStart;
        private string veyraProfileNote;

        public void ConfigureVeyra(Visitor visitor, Transform map, GuildMission[] jobs)
        {
            veyraVisitor = visitor;
            veyraMap = map;
            veyraMissions = jobs;
        }

        private bool IsVeyra(Visitor visitor) => visitor != null && veyraVisitor?.actor && visitor.actor == veyraVisitor.actor;

        private void InstallVeyra()
        {
            if (!veyraVisitor?.actor) return;
            int start = missions.Length;
            Array.Resize(ref missions, start + veyraMissions.Length);
            Array.Copy(veyraMissions, 0, missions, start, veyraMissions.Length);
            RegisterVisitorFaces(veyraVisitor);
        }

        private void SeedVeyra()
        {
            if (veyraVisitor?.actor && FindMember(veyraVisitor.actor) == null)
                AddMember(veyraVisitor, new GuildToken(nextTokenNumber++, veyraVisitor.initialRank, veyraVisitor.name));
        }

        private OfferReply VeyraOpinion(GuildMission mission)
        {
            Member member = FindMember(veyraVisitor.actor);
            if (member == null || mission.rank > member.token.rank || mission.rank > GuildRank.D || mission.proof.stamp == VeyraTower)
                return OfferReply.TooDangerous;
            const Talent work = Talent.Trail | Talent.Investigation | Talent.Curses | Talent.Stealth;
            Talent skills = veyraVisitor.actor.Profile.talents;
            return (mission.required & work) != 0 && (mission.required & ~skills) == 0
                ? OfferReply.Accept : OfferReply.DifferentJob;
        }

        private string VeyraResponse(GuildMission mission) => veyraReply switch
        {
            OfferReply.DifferentJob => VeyraNo,
            OfferReply.TooDangerous => VeyraDanger,
            _ when veyraReplaced => VeyraCorrection,
            _ when mission?.proof.stamp == VeyraFirstLead => "Последний фонарь на улице, говоришь? Начну там, пока следы свежие.",
            _ => VeyraAccepted
        };

        private string VeyraRemark(GuildMission mission) => VeyraOpinion(mission) switch
        {
            OfferReply.TooDangerous => "Тут стоит прочитать последнюю строчку. Осмотр и бой — разные поручения.",
            OfferReply.DifferentJob => "Этот наряд выглядит знакомо. Только где здесь расследование?",
            _ when mission.proof.stamp == VeyraFirstLead => "Сторож не дошёл до последнего фонаря. С него и начну.",
            _ => "Покажи условия. Надо знать, где заканчивается разведка."
        };

        private bool VeyraMayOffer(GuildMission mission)
        {
            int stamp = mission.proof.stamp;
            if (stamp < VeyraFirstLead || stamp > VeyraTower) return true;
            return dayNumber > 1 && (stamp != VeyraTower || veyraCompared);
        }

        private bool CanSendTowerParty(Visitor visitor, GuildMission mission)
        {
            Member member = FindMember(visitor.actor);
            if (member == null || member.token.rank < mission.rank || (mission.required & ~PartyTalents(visitor)) != 0) return false;
            return Array.Exists(visitor.companions, companion => !deceased.Contains(companion));
        }

        private bool VeyraSignReady
        {
            get
            {
                if (veyraCompared) return false;
                int leads = 0;
                foreach (var entry in campaignNews)
                {
                    Expedition report = entry.report;
                    if (report == null || !IsVeyra(report.visitor) || report.outcome != GuildMission.Outcome.Success) continue;
                    int stamp = report.mission.proof.stamp;
                    if (stamp >= VeyraFirstLead && stamp <= VeyraLastLead && ++leads >= (veyraHeard ? 2 : 3))
                        return true;
                }
                return false;
            }
        }

        private string VeyraGreeting()
        {
            if (completed.Contains(contractById[VeyraTower]))
                return "На карте отмечены три ослабевшие печати. Я оставила копию в архиве. Если снова увидишь разомкнутый круг, позови меня.";
            if (veyraCompared) return "Карта у тебя. Кто пойдёт к башне, пусть держится отмеченной дороги и не трогает печать до осмотра.";
            return VeyraSignReady ? "Я принесла донесения. В каждом один и тот же знак. Сверим их, пока зал ещё пуст?" : veyraVisitor.request;
        }

        private void CompareVeyraReports()
        {
            if (!VeyraSignReady) return;
            veyraCompared = true;
            veyraProfileNote = VeyraCompare;
            campaignNews.Add(("День " + dayNumber + " · Вейра · Знак из донесений совпал с печатью под сторожевой башней. На доске наряд для отряда.", null));
            RefreshMissionOfficeBoard();
        }

        private void ShowVeyraMap(Visitor visitor)
        {
            if (!IsVeyra(visitor) || !veyraMap || veyraMap.gameObject.activeSelf || IsServed(visits[activeVisitor])) return;
            veyraMapStart = Time.unscaledTime;
            veyraMap.gameObject.SetActive(true);
            PoseVeyraMap();
        }

        private void PoseVeyraMap()
        {
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - veyraMapStart) / .52f));
            Vector3 target = guestSpot.position + new Vector3(.48f, 1.275f, 1.55f);
            Vector3 from = guestSpot.position + new Vector3(.28f, 1.26f, .30f);
            veyraMap.SetPositionAndRotation(Vector3.Lerp(from, target, t) + Vector3.up * (.07f * Mathf.Sin(t * Mathf.PI)),
                Quaternion.Euler(0, 0, Mathf.Lerp(42, 71, t)));
        }

        private void PoseVeyra(Visitor visitor)
        {
            if (veyraMap && veyraMap.gameObject.activeSelf) PoseVeyraMap();
            Vector3 expression = Vector3.zero;
            if (AtCounter && panel == Panel.Missions && selectedMission != null)
                expression.x = 1;
            else if (AtCounter && panel == Panel.Visitor)
            {
                float since = Time.unscaledTime - veyraMapStart;
                expression.x = since < .64f ? Mathf.Sin(since * Mathf.PI / .64f) * .8f : 0;
                if (veyraReply != OfferReply.Accept) expression.z = veyraReply == OfferReply.TooDangerous ? -1 : 1;
                else if (visits[activeVisitor] == VisitStatus.Issued) expression.y = veyraReplaced ? 1 : .58f;
                else if (outstanding.TryGetValue(visitor.actor, out Expedition report) && report.resolved && !report.requiresReceipt)
                    expression.y = report.outcome == GuildMission.Outcome.Success ? .45f : -.82f;
            }
            if (panel == Panel.Profile && veyraProfileNote != null)
                expression = veyraCompared ? new Vector3(.45f, .4f, -.3f) : new Vector3(-.3f, .3f, .7f);
            visitor.actor.SetExpression(expression);
        }
    }
}
