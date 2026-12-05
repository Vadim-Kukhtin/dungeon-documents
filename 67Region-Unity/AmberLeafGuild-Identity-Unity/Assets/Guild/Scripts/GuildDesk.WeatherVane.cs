using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum VaneStage { Missing, BobSearching, TimNeeded, TimSearching, Broken, BranRepairing, Repaired, Delivered, Thanked }
        public const string ChiefName = "Глава гильдии";
        [SerializeField] private Visitor chiefVisitor;
        public void ConfigureChief(Visitor guest) => chiefVisitor = guest;
        private bool IsChief(Visitor guest) => chiefVisitor?.actor && guest?.actor == chiefVisitor.actor;

        private static bool SelectedWeekRequest(int stamp)
        {
            if (stamp == 557) return true;
            foreach (var delivery in WeekDeliveries)
                if (System.Array.IndexOf(delivery, stamp) >= 0) return true;
            return false;
        }

        private void TakeBobVane()
        {
            if (!NarrativeWeek || week.vane != VaneStage.Missing || dayNumber != 1 ||
                !AtCounter || !IsBob(visitors[activeVisitor])) { OpenMissions(); return; }
            Dispatch(contractById[556], 1, .37f, 1);
        }

        private void PrepareVaneTrip(Expedition trip)
        {
            int stamp = trip.mission.proof.stamp;
            if (!NarrativeWeek || stamp is not (556 or 557)) return;
            bool hen = IsBob(trip.visitor);
            trip.departureOdds = new GuildMission.Odds(hen ? 0 : 1, 0);
            trip.attempt = trip.mission.Roll(trip.departureOdds, trip.departureStats, hen ? 1 : .35f, .4f, 1);
            trip.openToSecondJob = false;
            week.vane = hen ? VaneStage.BobSearching : stamp == 556 ? VaneStage.TimSearching : VaneStage.BranRepairing;
        }

        private void ScheduleVaneReturn(Expedition trip)
        {
            if (!NarrativeWeek || trip.mission.proof.stamp is not (556 or 557)) return;
            bool hen = IsBob(trip.visitor);
            trip.returnDay = hen ? 2 : dayNumber;
            trip.returnMinute = hen ? 480 : Mathf.Min(1190, daylight.CurrentMinutes + (Tim(trip.visitor) ? 90 : 120));
        }

        private void ReceiveVaneReport(Expedition trip)
        {
            if (!NarrativeWeek) return;
            if (trip.mission.proof.stamp == 556 && IsBob(trip.visitor) && week.vane == VaneStage.BobSearching)
                week.vane = VaneStage.TimNeeded;
            if (trip.mission.proof.stamp == 556 && Tim(trip.visitor) && week.vane == VaneStage.TimSearching)
                week.vane = VaneStage.Broken;
            if (trip.mission.proof.stamp == 557 && week.vane == VaneStage.BranRepairing)
                week.vane = VaneStage.Repaired;
        }

        private bool DrawVaneConversation(Visitor guest, Rect box)
        {
            if (!NarrativeWeek) return false;
            if (IsChief(guest))
            {
                DrawNovelLine(box, guest.actor, "Вчера отдал жене флюгер. Знаешь, что она первым делом сделала? Выбежала на улицу смотреть, куда повернётся петух! Спасибо тебе, Тиму и Брану. Подарок удался.");
                DrawNovelReader(box);
                if (ChoicesReady)
                {
                    BeginReplies(box, 1);
                    if (Reply(box, 0, "Передам ребятам. С праздником!"))
                    {
                        ThankChief();
                    }
                }
                return true;
            }
            if (!outstanding.TryGetValue(guest.actor, out var trip))
                return DrawVaneOffer(guest, box);
            if (!trip.resolved || trip.mission.proof.stamp is not (556 or 557) || trip.ProofPending) return false;
            bool hen = IsBob(guest);
            string line = hen ? "Блоп! На листке был петух. Вот, гляди, живая! Я плохо читаю. Лучше дай мне полы убрать. Или объедки съесть."
                : Tim(guest) ? "Одна половинка торчала из водостока. Вторую я нашёл внизу под решёткой. Смотри, края сходятся! Может, ещё удастся починить?"
                : "Принимай петуха. Шов с изнанки, с крыши и не разглядишь. А стрелка теперь крутится даже от дыхания.";
            DrawNovelLine(box, guest.actor, line, rememberVisitorLine: false);
            if (NovelClose(box)) { StepBackFromInteraction(); return true; }
            DrawNovelReader(box);
            if (!ChoicesReady) return true;
            bool translate = hen && !BobLanguageKnown && CreatureClipReceived;
            // The global dialogue controls add the clip whenever this speaker can be decoded.
            BeginReplies(box, translate ? 0 : 1);
            if (!translate && Reply(box, 0, hen ? "Это курица. Оставим поручение на доске." :
                Tim(guest) ? "Принять обе половинки." : "Принять флюгер.")) AcceptReport(guest);
            return true;
        }

        private bool DrawVaneOffer(Visitor guest, Rect box)
        {
            bool search = week.vane == VaneStage.TimNeeded && dayNumber == 2 && Tim(guest);
            bool repair = week.vane == VaneStage.Broken && dayNumber == 3 && guest.actor.Profile.name == "Бран";
            if (!search && !repair) return false;
            string mark = search ? "vane_tim_offer" : "vane_bran_offer";
            if (promotionOffered || WeekDialogueFlag(mark) || !CanAssign(guest) ||
                !contractById.TryGetValue(search ? 556 : 557, out var mission) || !IsAvailable(mission) || !TimMayTake(guest, mission)) return false;
            DrawNovelLine(box, guest.actor, search
                ? "На листке нарисован медный петух? По дороге сюда я видел, как что-то медное застряло у водостока. Дашь мне поискать?"
                : "Дай взглянуть на излом. Медь хорошая, обе половины на месте. Возьмусь, если отдашь мне заказ.");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box, 2);
                if (Reply(box, 0, search ? "Поручить Тиму поиск флюгера." : "Передать Брану обе половинки."))
                    Dispatch(mission, .4f, .5f, 1);
                else if (Reply(box, 1, "Обсудить другие дела."))
                {
                    MarkWeekDialogue(mark);
                    ResetNovel();
                }
            }
            return true;
        }

        private bool DrawIrmaVaneHandoff(Rect box)
        {
            if (!NarrativeWeek || dayNumber != 4 || tutorialStep != TutorialStep.MorningBriefing || week.vane != VaneStage.Repaired) return false;
            DrawNovelLine(box, mentor, "Так вот он какой! Даже хвост у петуха цел. Глава гильдии будет доволен. Давай сюда, я сама отнесу ему подарок.");
            DrawNovelReader(box);
            if (ChoicesReady)
            {
                BeginReplies(box, 1);
                if (Reply(box, 0, "Передать флюгер Ирме.")) HandVaneToIrma();
            }
            return true;
        }

        private void HandVaneToIrma()
        {
            if (dayNumber != 4 || week.vane != VaneStage.Repaired) return;
            week.vane = VaneStage.Delivered;
            ResetNovel();
        }

        private void ThankChief()
        {
            week.vane = VaneStage.Thanked;
            DismissWithoutMission(false);
        }

        private GuildWeatherVane counterVane;
        private void PoseVaneStory()
        {
            bool story = NarrativeWeek && !guildClosed;
            var stage = story ? week.vane : VaneStage.Missing;
            if (bobVisitor?.actor && bobVisitor.actor.Slime)
                bobVisitor.actor.Slime.CarriesHen = stage == VaneStage.BobSearching && dayNumber >= 2;
            bool showingReturn = AtCounter && outstanding.TryGetValue(visitors[activeVisitor].actor, out var report) &&
                report.resolved && report.mission.proof.stamp is 556 or 557;
            bool broken = stage == VaneStage.Broken || stage == VaneStage.TimSearching && showingReturn;
            bool whole = stage == VaneStage.Repaired || stage == VaneStage.BranRepairing && showingReturn;
            if (!whole && !broken)
            {
                if (counterVane && counterVane.gameObject.activeSelf) counterVane.gameObject.SetActive(false);
                return;
            }
            if (!counterVane)
            {
                var prop = new GameObject("Медный флюгер");
                prop.transform.SetParent(transform, false);
                counterVane = prop.AddComponent<GuildWeatherVane>();
            }
            counterVane.transform.position = showingReturn ? guestSpot.position + new Vector3(-.25f, 1.14f, .46f)
                : BobSeat + new Vector3(-1.03f, .025f, .05f);
            counterVane.gameObject.SetActive(true);
            counterVane.SetBroken(broken);
        }
    }
}