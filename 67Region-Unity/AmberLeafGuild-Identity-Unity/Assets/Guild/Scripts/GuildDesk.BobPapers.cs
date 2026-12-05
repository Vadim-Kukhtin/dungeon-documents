using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const string BobFirstDayPaperLine = "Блюп?";
        private const string BobPaperLine = "Это, кажется, твоё.";
        private enum BobPaperTrip { Arrival, Basket, Inhale, BackToAisle, Counter, Spit }

        [Serializable] private struct SavedLoosePaper
        {
            public Vector3 position;
            public int slot;
        }

        private sealed class LoosePaper
        {
            public Transform prop;
            public Vector3 rest;
            public int slot, destinationSlot;
        }

        private readonly List<LoosePaper> loosePapers = new();
        private readonly List<LoosePaper> bobCollectedPapers = new();
        private LoosePaper heldLoosePaper;
        private BobPaperTrip bobPaperTrip;
        private float bobPaperTime;
        private bool bobPaperLinePending, followBobPapers;

        private Vector3 CounterPaperPosition(int slot)
        {
            int layer = slot / 12;
            return BobSeat + new Vector3(.30f + slot % 4 * .113f + layer % 2 * .024f,
                GuildPaperThrow.Radius * (.85f + layer * 1.48f), .31f + slot % 12 / 4 * .114f);
        }

        private void AddLoosePaper(Vector3 position, int slot)
        {
            paperThrow ??= new GuildPaperThrow(missionOffice.basket);
            var paper = new LoosePaper { prop = paperThrow.CreateLoosePaper(position), rest = position, slot = slot };
            loosePapers.Add(paper);
            PlaceLoosePaper(paper);
        }

        private void PlaceLoosePaper(LoosePaper paper)
        {
            var prop = paper.prop;
            var target = prop.GetComponent<SphereCollider>();
            if (paper.slot >= 0)
            {
                paper.rest = CounterPaperPosition(paper.slot);
                if (!target)
                {
                    prop.gameObject.layer = GuildStation.Layer;
                    prop.gameObject.AddComponent<GuildStation>().station = GuildStation.Kind.LoosePaper;
                    target = prop.gameObject.AddComponent<SphereCollider>();
                    target.isTrigger = true;
                    target.radius = GuildPaperThrow.Radius * 1.38f;
                }
            }
            if (target) target.enabled = paper.slot >= 0;
            prop.position = paper.rest;
            prop.localScale = Vector3.one;
            prop.gameObject.SetActive(true);
        }

        private void PickUpLoosePaper(GuildStation station)
        {
            var paper = loosePapers.Find(item => item.slot >= 0 && item.prop == station.transform);
            if (paper == null || heldLoosePaper != null) return;
            heldLoosePaper = paper;
            throwingApplication = chargeHeld = false;
            throwPower = 0;
            paperThrow.PickUpBall(paper.prop);
            paper.prop.gameObject.SetActive(false);
            PlayPaperLift();
            SetPanel(Panel.PaperThrow);
            AimFromStanding(paperThrow.Rim);
        }

        private SavedLoosePaper[] CaptureLoosePapers()
        {
            // Ownership changes only on landing or after the last paper reaches the desk.
            return loosePapers.ConvertAll(p => new SavedLoosePaper { position = p.rest, slot = p.slot }).ToArray();
        }

        private void RestoreLoosePapers(SavedLoosePaper[] saved)
        {
            ClearLoosePapers();
            if (saved == null) return;
            foreach (var paper in saved) AddLoosePaper(paper.position, paper.slot);
        }

        private void ClearLoosePapers()
        {
            foreach (var paper in loosePapers)
                if (paper.prop)
                {
                    paper.prop.gameObject.SetActive(false);
                    Destroy(paper.prop.gameObject);
                }
            heldLoosePaper = null;
            loosePapers.Clear();
            bobCollectedPapers.Clear();
            bobPaperTrip = BobPaperTrip.Arrival;
            bobPaperLinePending = false;
        }

        private void ResetBobPaperVisit()
        {
            foreach (var paper in bobCollectedPapers) PlaceLoosePaper(paper);
            bobCollectedPapers.Clear();
            bobPaperTrip = BobPaperTrip.Arrival;
            bobPaperLinePending = false;
        }

        private bool ApproachBob(GuildActor bob, float dt)
        {
            if (bobPaperTrip == BobPaperTrip.Arrival)
            {
                foreach (var paper in loosePapers)
                    if (paper.slot < 0) bobCollectedPapers.Add(paper);
                followBobPapers = bobCollectedPapers.Count > 0 && panel == Panel.None;
                bobPaperTrip = bobCollectedPapers.Count > 0 ? BobPaperTrip.Basket : BobPaperTrip.Counter;
            }

            Vector3 mouth = bob.SlimeMouth;
            if (followBobPapers)
            {
                bool manualLook = Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > .1f ||
                    Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) ||
                    Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow);
                if (panel != Panel.None || manualLook)
                    followBobPapers = false;
                else AimFromStanding(mouth);
            }

            switch (bobPaperTrip)
            {
                case BobPaperTrip.Basket:
                    Vector3 besideBasket = missionOffice.basket.position + new Vector3(-.46f, 0, -.22f);
                    besideBasket.y = guestSpot.position.y;
                    if (MoveGuest(bob, besideBasket, dt))
                    {
                        bob.Slime.Respond(true);
                        PlayPaperLift();
                        bobPaperTime = 0;
                        bobPaperTrip = BobPaperTrip.Inhale;
                    }
                    return false;
                case BobPaperTrip.Inhale:
                    if (AnimateBobPapers(mouth, dt, false)) bobPaperTrip = BobPaperTrip.BackToAisle;
                    return false;
                case BobPaperTrip.BackToAisle:
                    Vector3 aisle = new Vector3(missionOffice.basket.position.x - 1.3f, guestSpot.position.y, guestSpot.position.z);
                    if (MoveGuest(bob, aisle, dt)) bobPaperTrip = BobPaperTrip.Counter;
                    return false;
                case BobPaperTrip.Counter:
                    if (!ClimbToBobSeat(bob, dt)) return false;
                    if (bobCollectedPapers.Count == 0) return true;
                    var occupied = new HashSet<int>();
                    foreach (var paper in loosePapers)
                        if (paper.slot >= 0) occupied.Add(paper.slot);
                    int slot = 0;
                    foreach (var paper in bobCollectedPapers)
                    {
                        while (occupied.Contains(slot)) slot++;
                        paper.destinationSlot = slot++;
                    }
                    bob.Slime.Respond(true);
                    PlayPaperPlace();
                    bobPaperTime = 0;
                    bobPaperTrip = BobPaperTrip.Spit;
                    return false;
                case BobPaperTrip.Spit:
                    if (!AnimateBobPapers(mouth, dt, true)) return false;
                    foreach (var paper in bobCollectedPapers)
                    {
                        paper.slot = paper.destinationSlot;
                        PlaceLoosePaper(paper);
                    }
                    bobCollectedPapers.Clear();
                    bobPaperLinePending = true;
                    return true;
                default:
                    return false;
            }
        }

        private bool AnimateBobPapers(Vector3 mouth, float dt, bool spitting)
        {
            bobPaperTime += dt;
            float duration = spitting ? .48f : .92f;
            float stagger = Mathf.Min(.13f, .65f / Mathf.Max(1, bobCollectedPapers.Count - 1));
            for (int i = 0; i < bobCollectedPapers.Count; i++)
            {
                var paper = bobCollectedPapers[i];
                float t = Mathf.Clamp01((bobPaperTime - i * stagger) / duration);
                bool visible = spitting ? t > 0 : t < 1;
                paper.prop.gameObject.SetActive(visible);
                if (!visible) continue;
                Vector3 start = spitting ? mouth : paper.rest;
                Vector3 end = spitting ? CounterPaperPosition(paper.destinationSlot) : mouth;
                float arc = Mathf.Sin(t * Mathf.PI);
                Vector3 offset = Vector3.up * (spitting ? .22f : .36f);
                if (!spitting) offset.x += .14f * Mathf.Sin(2 * Mathf.PI * t + i);
                paper.prop.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, t)) + offset * arc;
                paper.prop.localScale = Vector3.one * (spitting ? Mathf.Lerp(.13f, 1, t) : Mathf.Lerp(1, .13f, t));
                paper.prop.rotation = Quaternion.Euler(i * 41 + t * 310, i * 73 + t * 180, t * 64);
            }
            return bobPaperTime >= duration + (bobCollectedPapers.Count - 1) * stagger;
        }

        private void DrawBobPaperThanks(Visitor visitor, float width, float height)
        {
            Rect box = NovelBounds(width, height);
            DrawNovelLine(box, visitor.actor, dayNumber == 1 ? BobFirstDayPaperLine : BobPaperLine, rememberVisitorLine: false);
            DrawNovelReader(box);
            if (!ChoicesReady) return;
            BeginReplies(box, 1);
            if (Reply(box, 0, "Спасибо, Боб."))
            {
                bobPaperLinePending = false;
                GreetVisitor();
            }
        }
    }
}
