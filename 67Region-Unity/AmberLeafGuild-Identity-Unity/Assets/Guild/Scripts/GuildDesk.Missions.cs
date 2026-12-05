using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const int KitPrice = 8;
        private int reserve, suppliesSpent;
        private Supply selectedSupply;

        private void PayMissionReward(Expedition expedition)
        {
            GuildMission mission = expedition.mission;
            if (NarrativeWeek && NarrativeQuestNumber(mission) == 1 && Tim(expedition.visitor))
            {
                if (weekCast.timFeeSalaryDay > 0) expedition.visitor.actor.MissionEarnings += EnrollmentFee;
                else CollectTimFee();
                ReceiveGold(5);
                return;
            }
            if (NarrativeWeek && NarrativeQuestNumber(mission) == 23 && IsEscortLead(expedition.visitor.actor.Profile.name)
                && expedition.visitor.actor.Profile.name != "Варден") return;
            // For a registered party the leader collects the single party reward.
            expedition.visitor.actor.MissionEarnings += mission.AdventurerShare;
            // Earlier builds already deposited the entire fee when issuing the mission.
            if (expedition.payOnCompletion) ReceiveGold(mission.GuildShare);
            else if (mission.fee > 0) PlayCoins();
        }

        private void ReceiveGold(int amount)
        {
            treasury += amount;
            ChangeReserve(amount);
        }

        private void ChangeReserve(int amount)
        {
            if (amount == 0) return;
            reserve += amount;
            PlayCoins();
            ShowGoldGain(amount);
        }

        private bool CanPackSupply(GuildMission mission, Supply supply) => supply switch
        {
            Supply.None => true,
            Supply.RescueKit => mission != null && mission.canKill && (SupplyCount(supply) > 0 || reserve >= KitPrice),
            _ => mission != null && SupplyCount(supply) > 0
        };

        private Supply SupplyFor(GuildMission mission) =>
            mission == selectedMission && CanPackSupply(mission, selectedSupply) ? selectedSupply : Supply.None;

        private static AdventurerStats WithSupply(AdventurerStats stats, Supply supply)
        {
            switch (supply)
            {
                case Supply.Lantern: stats.TryImprove(3, out _); break;
                case Supply.Cloak: stats.TryImprove(4, out _); break;
                case Supply.Elixir: stats.TryImprove(2, out _); break;
            }
            return stats;
        }

        private void PackSupply(Supply supply)
        {
            if (supply == Supply.None) return;
            if (SupplyCount(supply) > 0) supplyStock[(int)supply]--;
            else if (supply == Supply.RescueKit)
            {
                ChangeReserve(-KitPrice);
                suppliesSpent += KitPrice;
            }
        }

        private readonly struct StatGain
        {
            public readonly string name;
            public readonly int stat;
            public readonly int previous;

            public StatGain(string name, int stat, int previous)
            {
                this.name = name;
                this.stat = stat;
                this.previous = previous;
            }
        }

        private sealed class Expedition
        {
            public Visitor visitor;
            public GuildMission mission;
            public GuildMission.Attempt attempt;
            public GuildMission.Outcome outcome => attempt.outcome;
            public GuildMission.Odds departureOdds;
            public int? registryChanceTenths;
            public AdventurerStats departureStats;
            public int issuedDay, returnDay, returnMinute;
            public bool secondJob, openToSecondJob;
            public Supply supply;
            public bool resolved;
            public bool payOnCompletion = true;
            public int returnVisitDay;
            public bool outcomeShown, usedTotem;
            public GuildActor casualty;
            public Evidence evidence;
            public Verdict verdict;
            public int alteredItem;
            public bool unpacked;
            public int markedItems;
            public int goodItems;
            public bool requiresReceipt, receiptChecked, receiptMatches;
            public Verdict receiptRuling;
            public bool forgotClientSignature;
            public int receiptSourceDay;
            public bool ReceiptPending => requiresReceipt && !receiptChecked;
            public bool ItemProof => evidence != Evidence.None && mission.proof.UsesItems;
            public bool ItemProofPending => ItemProof && verdict == Verdict.Pending;
            public bool ProofPending => ReceiptPending || ItemProofPending;
            public bool ForgedReceipt => requiresReceipt && outcome == GuildMission.Outcome.Failure
                && evidence is Evidence.FirstInvalid or Evidence.SecondInvalid;
            public bool HasReceiptSignature => requiresReceipt
                && (outcome == GuildMission.Outcome.Success && !forgotClientSignature || ForgedReceipt);
            public bool HasReceiptRuling => requiresReceipt && receiptChecked && receiptRuling != Verdict.Pending;
            // Archived reports with no explicit ruling keep the payout rules used when they were filed.
            public bool Credited => HasReceiptRuling ? receiptRuling == Verdict.Accept : outcome == GuildMission.Outcome.Success
                && (!requiresReceipt || receiptChecked && HasReceiptSignature && receiptMatches)
                && (!mission.proof.UsesItems || evidence == Evidence.Genuine && verdict == Verdict.Accept);
            // Older saved reports can contain permanent gains already applied in a previous version.
            public readonly List<StatGain> gains = new List<StatGain>();
        }

        [SerializeField] private GuildMission[] missions;
        private readonly Dictionary<GuildActor, Expedition> outstanding = new Dictionary<GuildActor, Expedition>();
        private readonly HashSet<GuildMission> completed = new HashSet<GuildMission>();
        private readonly HashSet<GuildActor> deceased = new HashSet<GuildActor>();
        private readonly List<(string summary, Expedition report)> campaignNews = new List<(string, Expedition)>();
        private readonly List<GuildMission> offers = new List<GuildMission>();
        private int totalFailed;
        private int totalDead;
        private int profileSpeaker;
        private int profileTopic;
        private GuildMission selectedMission;
        private readonly Dictionary<int, GuildMission> issuedToday = new Dictionary<int, GuildMission>();
        private readonly Dictionary<int, Expedition> reportsToday = new Dictionary<int, Expedition>();
        private Expedition mostRecentReport;
        private GuildMission lastIssued;
        private Vector2 missionScroll;
        private Vector2 newsScroll;

        private bool CanOfferSecondJob()
        {
            if (!AtCounter || visits[activeVisitor] != VisitStatus.Reported || daylight.CurrentMinutes >= 1200 ||
                boardMissions.Count == 0 || !reportsToday.TryGetValue(activeVisitor, out Expedition report))
                return false;
            if (NarrativeWeek && ((dayNumber == 2 && week.vane == VaneStage.TimNeeded && Tim(report.visitor))
                || (dayNumber == 3 && week.vane == VaneStage.Broken && report.visitor.actor.Profile.name == "Бран")))
                return HasAssignmentPermission(report.visitor);
            return report.issuedDay == dayNumber && !report.secondJob && report.openToSecondJob &&
                report.outcome == GuildMission.Outcome.Success && report.Credited &&
                !(WeekTim(report.visitor) && NarrativeQuestNumber(report.mission) == 1) &&
                HasAssignmentPermission(report.visitor) && (boardMissions.Count > 1 || TimMayTake(report.visitor, boardMissions[0]));
        }

        private void OfferSecondJob()
        {
            if (CanOfferSecondJob()) OpenMissions();
        }

        private bool CanAssign(Visitor visitor) => AtCounter && (visits[activeVisitor] == VisitStatus.Visiting
            ? HasAssignmentPermission(visitor) : CanOfferSecondJob());

        private bool HasAssignmentPermission(Visitor visitor) =>
            !IsChief(visitor) && !IsRaven(visitor) && (IsFang(visitor) ? fangCardCheck != FangCardCheck.Apologized : NarrativeWeek ? WeekCanAssign(visitor) :
                FindMember(visitor.actor) != null || IsAldric(visitor) && aldricOrdersOpen && !aldricDecisionMade)
            && !outstanding.ContainsKey(visitor.actor) && !deceased.Contains(visitor.actor);

        private void OpenMissions()
        {
            if (!CanAssign(visitors[activeVisitor])) return;
            Visitor visitor = visitors[activeVisitor];
            bool aldric = IsAldric(visitor);
            ClearCommissionDiscussion();
            offers.Clear();
            selectedSupply = Supply.None;
            foreach (GuildMission mission in missions)
            {
                if (!TimMayTake(visitor, mission)) continue;
                if (IsAvailable(mission) && (NarrativeWeek || !aldric || CanOfferToAldric(mission))) offers.Add(mission);
            }
            boardStats = StatsOnRecord(visitor,PartyStats(visitor));
            boardOdds.Clear();
            foreach (GuildMission offer in offers) boardOdds[offer] = Estimate(visitor, offer, boardStats);
            offers.Sort((left, right) =>
            {
                if (IsBob(visitor))
                {
                    int suitability = BobAccepts(right).CompareTo(BobAccepts(left));
                    if (suitability != 0) return suitability;
                }
                if (IsVeyra(visitor))
                {
                    int suitability = VeyraOpinion(left).CompareTo(VeyraOpinion(right));
                    if (suitability != 0) return suitability;
                }
                if (IsNyxa(visitor))
                {
                    int suitability = NyxaOpinion(visitor, left).CompareTo(NyxaOpinion(visitor, right));
                    if (suitability != 0) return suitability;
                    int personal = (nyxaTrialFirst && right.proof.stamp == NyxaWallet || NyxaCase(right))
                        .CompareTo(nyxaTrialFirst && left.proof.stamp == NyxaWallet || NyxaCase(left));
                    if (personal != 0) return personal;
                }
                int match = boardOdds[right].Coverage.CompareTo(boardOdds[left].Coverage);
                return match != 0 ? match : left.proof.stamp.CompareTo(right.proof.stamp);
            });
            selectedMission = null;
            FilterBoard(BoardFilter.All);
            SetPanel(Panel.Missions);
        }

        private bool IsAvailable(GuildMission mission)
        {
            if (NarrativeWeek && !SelectedWeekRequest(mission.proof.stamp)) return false;
            if (NarrativeWeek != IsWeekStamp(mission.proof.stamp)) return false;
            if (NarrativeWeek && NarrativeQuestNumber(mission) is 13 or 14 && NarrativeQuestIssued(NarrativeQuestNumber(mission))) return false;
            if (!WasPinned(mission) || !VeyraMayOffer(mission) || !NyxaMayOffer(mission) || !AldricMayOffer(mission) ||
                completed.Contains(mission) || reportNotices.Exists(n => (n.reopen || n.foreignFiled) && n.contract == mission.proof.stamp)) return false;
            foreach (Expedition expedition in outstanding.Values)
            {
                if (expedition.mission == mission) return false;
            }
            return true;
        }

        private Talent PartyTalents(Visitor visitor)
        {
            Talent talents = visitor.actor.Profile.talents;
            foreach (GuildActor companion in visitor.companions)
            {
                if (!deceased.Contains(companion))
                    talents |= companion.Profile.talents;
            }
            return talents;
        }

        private AdventurerStats StatsOnRecord(Visitor visitor, AdventurerStats current) =>
            filedForms.TryGetValue(visitor.actor,out var form) ? form.RegistryStats(current) : current;

        private GuildMission.Odds Estimate(Visitor visitor, GuildMission mission, AdventurerStats stats, Supply supply = Supply.None)
        {
            GuildMission.Odds odds = mission.Estimate(PartyTalents(visitor), CommissionRank(visitor), WithSupply(stats, supply));
            return supply == Supply.RescueKit ? new GuildMission.Odds(odds.Coverage, odds.DeathOnMiss * .5f) : odds;
        }

        private AdventurerStats PartyStats(Visitor visitor)
        {
            AdventurerStats stats = visitor.actor.Profile.stats;
            foreach (GuildActor companion in visitor.companions)
                if (!deceased.Contains(companion)) stats = stats.BestOf(companion.Profile.stats);
            return stats;
        }

        private void DispatchSelected()
        {
            if (panel != Panel.Missions || selectedMission == null) return;
            Dispatch(selectedMission, Random.value, Random.value, Random.value, signatureRoll: RollSignaturePercent());
        }

        private void Dispatch(GuildMission mission, float areaSample, float bearing, float dangerSample, Persuasion? argument = null, float signatureRoll = 100f)
        {
            if (!AtCounter || !CanAssign(visitors[activeVisitor]) || !IsAvailable(mission)) return;
            Visitor visitor = visitors[activeVisitor];
            bool aldric = IsAldric(visitor);
            if (aldric && (panel != Panel.Missions || (NarrativeWeek ? !NarrativeAldricPermit : !CanOfferToAldric(mission)))) return;
            if (IsFang(visitor) && mission.rank < GuildRank.A && NarrativeQuestNumber(mission) != 57)
            {
                discussedMission = mission;
                discussionLine = "Я берусь за поручения от ранга А. Покажешь что-нибудь посложнее?";
                SetPanel(Panel.Visitor);
                ShowVisitorOrder(mission, false);
                return;
            }
            if (NarrativeWeek)
            {
                if (!TimMayTake(visitor, mission)) return;
                string refusal = WeekDecline(visitor, mission, SupplyFor(mission), argument);
                if (refusal != null)
                {
                    RecordWeekOfferRefusal(visitor, mission);
                    discussedMission = mission;
                    discussionLine = refusal;
                    SetPanel(Panel.Visitor);
                    ShowVisitorOrder(mission, false);
                    return;
                }
            }
            bool nyxa = IsNyxa(visitor);
            if (NyxaCase(mission) && !nyxa) return;
            if (mission.proof.stamp == VeyraTower && !CanSendTowerParty(visitor, mission)) return;
            Supply packed = SupplyFor(mission);
            bool higherRank = mission.rank > CommissionRank(visitor);
            if (!NarrativeWeek && higherRank && !AcceptsHigherRank(visitor, mission, packed) &&
                !(argument.HasValue && CanPersuade(visitor, mission, packed, argument.Value)))
            {
                DiscussHigherRank(visitor, mission, packed, argument);
                return;
            }
            bool slime = IsBob(visitor);
            if (!NarrativeWeek && slime && !higherRank && !BobAccepts(mission))
            {
                RefuseBobOrder(mission);
                return;
            }
            bool veyra = IsVeyra(visitor);
            if (veyra)
            {
                OfferReply previous = veyraReply;
                veyraReply = NarrativeWeek || higherRank ? OfferReply.Accept : VeyraOpinion(mission);
                if (veyraReply != OfferReply.Accept)
                {
                    selectedSupply = Supply.None;
                    SetPanel(Panel.Visitor);
                    ShowVisitorOrder(mission, false);
                    return;
                }
                veyraReplaced = previous != OfferReply.Accept;
            }
            if (!NarrativeWeek && nyxa && !higherRank)
            {
                OfferReply reply = NyxaOpinion(visitor, mission);
                if (reply != OfferReply.Accept)
                {
                    DeclineNyxaOrder(mission, reply);
                    return;
                }
            }
            ClearCommissionDiscussion();
            if (IsFang(visitor)) QueueFangNotice(mission);
            else BookExpedition(visitor, mission, packed, areaSample, bearing, dangerSample, signatureRoll);
            RefreshMissionOfficeBoard();
            visits[activeVisitor] = VisitStatus.Issued;
            issuedToday[activeVisitor] = mission;
            lastIssued = mission;
            PackSupply(packed);
            selectedSupply = Supply.None;
            totalIssued++;
            ReclaimPresentedCard();
            SetPanel(Panel.Visitor);
            if (slime) AcceptBobOrder(mission);
            if (veyra)
            {
                veyraMap.gameObject.SetActive(false);
                ShowVisitorOrder(mission, true);
            }
            if (nyxa) AcceptNyxaOrder(mission);
            if (aldric)
            {
                RecordAldricException(mission);
                ShowVisitorOrder(mission, true);
            }
            else if ((IsFang(visitor) || argument.HasValue) && !slime && !veyra && !nyxa)
                ShowVisitorOrder(mission, true);
            Notify("Поручение выдано");
        }

        private void BookExpedition(Visitor visitor, GuildMission mission, Supply packed, float areaSample, float bearing,
            float dangerSample, float signatureRoll)
        {
            AdventurerStats party = PartyStats(visitor);
            AdventurerStats departureStats = WithSupply(party, packed);
            GuildMission.Odds departureOdds = Estimate(visitor, mission, party, packed);
            var expedition = new Expedition
            {
                visitor = visitor, mission = mission, supply = packed,
                issuedDay = dayNumber, secondJob = visits[activeVisitor] == VisitStatus.Reported,
                openToSecondJob = visits[activeVisitor] == VisitStatus.Visiting && Random.value < .4f,
                departureStats = departureStats, departureOdds = departureOdds,
                registryChanceTenths = Estimate(visitor,mission,StatsOnRecord(visitor,party),packed).SuccessTenths,
                attempt = mission.Roll(departureOdds, departureStats, areaSample, bearing, dangerSample)
            };
            if (NarrativeWeek && NarrativeQuestNumber(mission) == 1 && Tim(visitor))
            {
                expedition.departureOdds = new GuildMission.Odds(1, 0);
                expedition.registryChanceTenths = GuildMission.Odds.FullCoverageTenths;
                expedition.attempt = mission.Roll(expedition.departureOdds, departureStats, 0, bearing, 1);
            }
            PrepareVaneTrip(expedition);
            if (resurrectionTotem && expedition.outcome == GuildMission.Outcome.Death)
                UseResurrectionTotem(expedition,Random.value);
            ScheduleExpeditionReturn(expedition);
            ScheduleVaneReturn(expedition);
            expedition.evidence = PickEvidence(mission, expedition.outcome, visitor.bluffChance, Random.Range(0, 100));
            SetReceiptRequirement(expedition, dayNumber, signatureRoll);
            if (expedition.evidence == Evidence.FirstInvalid || expedition.evidence == Evidence.SecondInvalid)
                expedition.alteredItem = mission.proof.kind == GuildProof.Kind.Document
                    ? (expedition.evidence == Evidence.FirstInvalid ? 0 : 1)
                    : Random.Range(0, mission.proof.ItemCount);
            outstanding.Add(visitor.actor, expedition);
        }

        private void AdvanceExpeditions()
        {
            var noSurvivors = new List<GuildActor>();
            foreach (Expedition expedition in outstanding.Values)
            {
                if (expedition.resolved || !NarrativeReturnDue(expedition)) continue;
                expedition.resolved = true;
                if (expedition.outcome == GuildMission.Outcome.Success)
                {
                    if (!expedition.ProofPending && !expedition.mission.OralReport) completed.Add(expedition.mission);
                }
                else if (expedition.outcome == GuildMission.Outcome.Death)
                {
                    GuildActor casualty = expedition.visitor.actor;
                    foreach (GuildActor companion in expedition.visitor.companions)
                    {
                        if (!deceased.Contains(companion))
                        {
                            casualty = companion;
                            break;
                        }
                    }
                    expedition.casualty = casualty;
                    deceased.Add(casualty);
                    casualty.gameObject.SetActive(false);
                    totalDead++;
                    morningLosses.Add(expedition);
                    if (casualty == expedition.visitor.actor)
                        noSurvivors.Add(casualty);
                }
            }
            foreach (GuildActor actor in noSurvivors)
                outstanding.Remove(actor);
        }

        private string ReportText(Expedition expedition)
        {
            if (expedition.outcome == GuildMission.Outcome.Success) return expedition.mission.success;
            if (expedition.casualty != null)
                return "Мы вернулись не все. В донесении о гибели — " + expedition.casualty.DisplayName + ". Поручение пришлось оставить.";
            return expedition.mission.failure;
        }

        private void OpenProfile()
        {
            profileSpeaker = 0;
            profileTopic = 0;
            veyraProfileNote = null;
            nyxaProfileNote = null;
            SetPanel(Panel.Profile);
        }

        private void OpenCampaign()
        {
            newsScroll = Vector2.zero;
            SetPanel(Panel.Campaign);
        }

        private void DismissWithoutMission(bool countRefusal = true)
        {
            if (AtCounter && visits[activeVisitor] == VisitStatus.Reported)
            {
                ClearCommissionDiscussion();
                SetPanel(Panel.None);
                return;
            }
            if (!AtCounter || visits[activeVisitor] != VisitStatus.Visiting) return;
            if (NarrativeWeek && countRefusal) week.refusals++;
            visits[activeVisitor] = VisitStatus.Missed;
            queueStage = QueueStage.SteppingAside;
            ReclaimPresentedCard();
            SetPanel(Panel.None);
        }

    }
}
