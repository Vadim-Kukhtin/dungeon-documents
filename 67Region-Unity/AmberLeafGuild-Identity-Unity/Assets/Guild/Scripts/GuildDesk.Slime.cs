using System;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [SerializeField] private Visitor bobVisitor;
        [SerializeField] private GuildMission[] bobMissions = Array.Empty<GuildMission>();
        private GuildMission bobRejected;
        private bool bobAcceptedReplacement, bobOrderOnDesk, bobTakingOrder;
        private float bobOrderBegan;

        public void ConfigureBob(Visitor visitor, GuildMission[] jobs)
        {
            bobVisitor = visitor;
            bobMissions = jobs;
        }

        private bool IsBob(Visitor visitor) => bobVisitor?.actor && visitor.actor == bobVisitor.actor;

        private bool BobAccepts(GuildMission mission)
        {
            Member member = FindMember(bobVisitor.actor);
            Talent skills = bobVisitor.actor.Profile.talents;
            return member != null && mission.rank <= member.token.rank && mission.required != Talent.None &&
                (mission.required & ~skills) == Talent.None;
        }

        private void InstallBobRuntime()
        {
            if (!bobVisitor?.actor) return;
            int end = missions.Length;
            Array.Resize(ref missions, end + bobMissions.Length);
            Array.Copy(bobMissions, 0, missions, end, bobMissions.Length);
            RegisterVisitorFaces(bobVisitor);
        }

        private void SeedBob()
        {
            if (bobVisitor?.actor && FindMember(bobVisitor.actor) == null)
                AddMember(bobVisitor, new GuildToken(nextTokenNumber++, bobVisitor.initialRank, bobVisitor.name));
        }

        private Vector3 BobSeat => guestSpot.position + new Vector3(.55f, 1.235f, 1.22f);

        private bool ClimbToBobSeat(GuildActor guest, float dt)
        {
            GuildSlime slime = guest.Slime;
            if (!slime.Climbing)
            {
                Vector3 foot = guestSpot.position + new Vector3(.55f, 0, .78f);
                if (!MoveGuest(guest, foot, dt)) return false;
                slime.BeginCounterClimb();
            }
            bool seated = slime.ClimbCounter(BobSeat, dt, out bool firstPeep);
            if (firstPeep && npcSpeech.Enabled) sound.PlayOneShot(slime.Sound(GuildSlime.Cue.Peek), .32f * npcSpeech.Level);
            return seated;
        }

        private void RefuseBobOrder(GuildMission mission)
        {
            bobRejected = mission;
            selectedSupply = Supply.None;
            bobVisitor.actor.Slime.Respond(false);
            SetPanel(Panel.Visitor);
            ShowBobOrder(mission, false);
        }

        private void AcceptBobOrder(GuildMission mission)
        {
            bobAcceptedReplacement = bobRejected != null;
            bobRejected = null;
            bobVisitor.actor.Slime.Respond(true);
            ShowBobOrder(mission, true);
        }

        private Vector3 BobPaperBySeal => BobSeat + new Vector3(-.20f, .014f, .20f);
        private Vector3 BobPaperByClerk => BobSeat + new Vector3(.31f, .012f, .50f);

        private void ShowBobOrder(GuildMission mission, bool taken)
        {
            bobTakingOrder = taken;
            bobOrderBegan = Time.unscaledTime;
            bobOrderOnDesk = true;
            if (taken) PlayPaperLift();
            else PlayPaperPlace();
            missionOffice.ShowInHand(mission, new Pose(taken ? BobPaperByClerk : BobPaperBySeal, Quaternion.Euler(0, 164, 0)));
            missionOffice.held.localScale = Vector3.one * .63f;
        }

        private void PoseBobOrder()
        {
            if (!bobOrderOnDesk) return;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - bobOrderBegan) / .54f));
            Vector3 from = bobTakingOrder ? BobPaperByClerk : BobPaperBySeal;
            Vector3 target = bobTakingOrder ? BobPaperBySeal : BobPaperByClerk;
            missionOffice.held.SetPositionAndRotation(Vector3.Lerp(from, target, t), Quaternion.Euler(0, 164 + 13 * t, 0));
            if (bobTakingOrder && t >= 1) HideBobOrder();
        }

        private void HideBobOrder()
        {
            if (!bobOrderOnDesk) return;
            bobOrderOnDesk = false;
            missionOffice.held.gameObject.SetActive(false);
        }

        private void OpenVisitorRecord(Visitor visitor)
        {
            Member member = FindMember(visitor.actor);
            TurnToRegister(Panel.Registry);
            SetRegisterSpread(true);
            SelectRegisterRank(member.token.rank, member);
        }
    }
}
