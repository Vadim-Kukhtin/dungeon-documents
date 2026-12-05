using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable] private sealed class WeekChoice
        {
            public string label, flag, condition, once;
            public int next;
        }
        [Serializable] private sealed class WeekBeat
        {
            public string text, speaker, prompt, condition, effect;
            public int next, yes;
            public bool presentsCard;
            public WeekChoice[] choices;
        }
        [Serializable] private sealed class WeekScene
        {
            public string id;
            public int start;
            public string[] guests;
            public string guestCondition;
            public WeekBeat[] nodes;
        }
        [Serializable] private sealed class WeekReaction
        {
            public string actor, speaker, text;
            public int quest;
            public bool refused;
        }
        [Serializable] private sealed class WeekScript
        {
            public WeekScene[] scenes;
            public WeekReaction[] reactions;
        }

        [Serializable] private sealed class WeekBookmark
        {
            public string scene, key;
            public int position, lastSpeakerBeat = -1, readBeat, pagesRead;
            public bool finished;
        }

        [Serializable] private sealed class WeekDialogueSave
        {
            public WeekBookmark[] bookmarks;
            public string[] flags;
            public string interlude;
            public int interludeDay,interludeVisit;
        }

        private WeekScript weekScript;
        private string weekInterlude;
        private int weekInterludeDay, weekInterludeVisit;
        private float weekCheckingSince;
        private readonly Dictionary<string, WeekScene> weekScenes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, WeekBookmark> weekBookmarks = new(StringComparer.Ordinal);
        private readonly HashSet<string> weekDialogueFlags = new(StringComparer.Ordinal);

        private void LoadWeekScript()
        {
            if (weekScript != null) return;
            weekScript = JsonUtility.FromJson<WeekScript>(Resources.Load<TextAsset>("Guild/WeekDialogue").text);
            foreach (WeekScene scene in weekScript.scenes) weekScenes.Add(scene.id, scene);
        }

        private void MarkWeekDialogue(string key)
        {
            if (!string.IsNullOrEmpty(key)) weekDialogueFlags.Add(key);
        }

        private bool WeekDialogueFlag(string key) => weekDialogueFlags.Contains(key);

        private WeekDialogueSave SaveWeekDialogue() => new()
        {
            bookmarks = new List<WeekBookmark>(weekBookmarks.Values).ToArray(),
            flags = new List<string>(weekDialogueFlags).ToArray(),
            interlude=weekInterlude, interludeDay=weekInterludeDay, interludeVisit=weekInterludeVisit
        };

        private void RestoreWeekDialogue(WeekDialogueSave data)
        {
            weekRepairsSpoken = null;
            weekInterlude=string.IsNullOrEmpty(data?.interlude) ? null : data.interlude;
            weekInterludeDay=data?.interludeDay ?? 0;
            weekInterludeVisit=data?.interludeVisit ?? -1;
            weekBookmarks.Clear();
            weekDialogueFlags.Clear();
            if (data?.flags != null) foreach (string flag in data.flags) MarkWeekDialogue(flag);
            if (data?.bookmarks == null) return;
            LoadWeekScript();
            foreach (WeekBookmark item in data.bookmarks)
            {
                if (item == null || item.scene == null || !weekScenes.TryGetValue(item.scene, out var scene)) continue;
                if (item.position < 0 || item.position >= scene.nodes.Length) item.position = scene.start;
                if (item.lastSpeakerBeat < 0 || item.lastSpeakerBeat >= scene.nodes.Length) item.lastSpeakerBeat = -1;
                weekBookmarks[string.IsNullOrEmpty(item.key) ? item.scene : item.key] = item;
            }
        }

        private string WeekMorningLine(int day)
        {
            LoadWeekScript();
            if (!weekScenes.TryGetValue("D" + day + "_01", out var scene)) return "";
            return scene.nodes[scene.start].text;
        }

        private static string WeekDisplayName(string name) => name switch
        {
            "Аурен" => "Аруен",
            AldricName => "Альдрик",
            _ => name
        };

        private static string WeekActorId(string name) => name switch
        {
            "Аруен" => "Аурен",
            "Альдрик" => AldricName,
            _ => name
        };

        private GuildActor WeekSpeaker(string name, GuildActor fallback)
        {
            if (name == "{исполнитель}") return fallback;
            if (name == MentorName) return mentor;
            if (actorById.TryGetValue(WeekActorId(name), out var actor)) return actor;
            return fallback;
        }

        // A scene guest shares the conversation but keeps a separate visit and commission.
        private GuildActor weekSceneGuest;

        private void StageWeekSceneGuests(WeekScene scene, GuildActor lead)
        {
            if (scene.guests == null || !AtCounter || panel != Panel.Visitor || visitors[activeVisitor].actor != lead ||
                !WeekDialogueCondition(scene.guestCondition)) return;
            foreach (string name in scene.guests)
            {
                GuildActor guest = WeekSpeaker(name, lead);
                if (guest == lead || guest == weekSceneGuest || !NarrativeActorFree(guest.Profile.name)) continue;
                ShowWeekGuest(lead, guest);
            }
        }

        private void ShowWeekGuest(GuildActor lead, GuildActor guest)
        {
            ClearWeekSceneGuest();
            weekSceneGuest = guest;
            guest.gameObject.SetActive(true);
            PoseWeekGuest(lead, false);
        }

        private void PoseWeekGuest(GuildActor lead, bool departing)
        {
            Vector3 at = lead.transform.position;
            float spread = Mathf.InverseLerp(threshold.position.z, guestSpot.position.z - 1f, at.z);
            weekSceneGuest.transform.position = at + new Vector3(Mathf.Lerp(.36f, 1.34f, spread), 0, -.19f);
            weekSceneGuest.Pose(view, guestVelocity, Time.time, departing, dayNumber);
            weekSceneGuest.SetTint(daylight.PaperTint);
            weekSceneGuest.SetOpacity(CourtyardOpacity(at));
        }

        private void ClearWeekSceneGuest()
        {
            if (weekSceneGuest) weekSceneGuest.gameObject.SetActive(false);
            weekSceneGuest = null;
        }

        private string WeekOfferReaction(Visitor visitor, GuildMission mission) => WeekReactionFor(visitor,mission,false)?.text;
        private string WeekRefusalReaction(Visitor visitor, GuildMission mission) => WeekReactionFor(visitor,mission,true)?.text;
        private WeekReaction WeekReactionFor(Visitor visitor, GuildMission mission, bool refused)
        {
            int quest = NarrativeQuestNumber(mission);
            if (!NarrativeWeek || quest == 0) return null;
            LoadWeekScript();
            string name = WeekDisplayName(visitor.actor.Profile.name);
            foreach (WeekReaction reaction in weekScript.reactions)
                if (reaction.actor == name && reaction.quest == quest && reaction.refused == refused) return reaction;
            return null;
        }

        private bool WeekQuestOnBoard(int number) =>
            contractById.TryGetValue(500 + number, out GuildMission mission) && IsAvailable(mission);

        private int BobWorkDays()
        {
            int days = 0;
            foreach (var page in ledgerRows.Values)
            {
                foreach (var row in page)
                {
                    if (row.name == bobVisitor.name && row.action == LedgerAction.Completed)
                    {
                        days++;
                        break;
                    }
                }
            }
            return days;
        }

        private bool WeekDialogueCondition(string condition)
        {
            switch (condition)
            {
                case null: case "": return true;
                case "tim_cleaning": return NarrativeQuestIssued(1) && !NarrativeQuestSucceeded(1);
                case "cleaning_available": return IsNewApplicant && WeekTim(visitors[activeVisitor]) && !TimFeeSponsored && !weekCast.timCleanupReported;
                case "can_waive_tim_fee": return IsNewApplicant && WeekTim(visitors[activeVisitor]) && !TimFeeSponsored &&
                    !weekCast.timCleanupReported && !weekCast.timFeeCollected && !WeekDialogueFlag("tim_cleanup_agreed") &&
                    !WeekDialogueFlag("D1_02#0#0"); // Earlier saves marked the cleaning agreement as a one-time reply.
                case "tim_owes_cleanup": return AtCounter && TimNeedsCleaning(visitors[activeVisitor]);
                case "sponsor_tim_fee": return TimFeeSponsored;
                case "met_aldric": return NarrativeAldricFirstVisit > 0;
                case "aldric_deferred": return NarrativeAldricDeferred;
                case "bob_job": case "no_bob_job":
                    bool job = false;
                    foreach (GuildMission mission in missions)
                        if (NarrativeQuestNumber(mission) > 0 && IsAvailable(mission) && BobAccepts(mission)) { job = true; break; }
                    return job == (condition == "bob_job");
                case "bob_two": return BobWorkDays() >= 2;
                case "bob_not_two": return BobWorkDays() < 2;
                case "stage_repaired": return NarrativeQuestSucceeded(27);
                case "infernal_known": return InfernalKnown;
                case "asked_cathedral": return WeekDialogueFlag("D2_05#0#2") || weekCast.aldrikAskedAboutDisappearance;
                case "nyxa_free": return NarrativeActorFree(NyxaName) && FindMember(nyxaVisitor.actor) != null;
                case "selin_free": return NarrativeActorFree("Селин");
                case "mentor_present": return WeekDialogueFlag("fireworks_mentor") && NarrativeActorFree("Селин");
                case "escort_possible": return WeekQuestOnBoard(54) && NarrativeActorFree("Варден") && NarrativeActorFree("Аурен");
                case "tim_success":
                    foreach (var item in campaignNews)
                        if (item.report?.visitor.actor.Profile.name == "Тим" && item.report.outcome == GuildMission.Outcome.Success) return true;
                    return false;
                default: return WeekDialogueFlag(condition);
            }
        }

        private string WeekRepairs()
        {
            var lines = new List<string>();
            if (NarrativeQuestSucceeded(27) || NarrativeQuestSucceeded(38)) lines.Add("Сцена готова.");
            if (NarrativeQuestSucceeded(39) || NarrativeQuestSucceeded(49)) lines.Add("Фонари работают.");
            if (NarrativeQuestSucceeded(19)) lines.Add("Часы идут.");
            if (NarrativeQuestSucceeded(50)) lines.Add("Маяк закрепили.");
            lines.Add(lines.Count == 4 ? "Лет двадцать не встречал Ночь путеводных огней с чистыми руками. Сегодня, глядишь, повезёт."
                : "Что успели, то починили. Остальное после праздника.");
            return string.Join(" ", lines);
        }

        private string WeekGuestScene(Visitor visitor, Conversation stage)
        {
            string name = WeekDisplayName(visitor.actor.Profile.name);
            int order = issuedToday.TryGetValue(activeVisitor, out var issued) ? NarrativeQuestNumber(issued) : 0;
            if (visits[activeVisitor] == VisitStatus.Reported && reportsToday.TryGetValue(activeVisitor, out var filed) && filed.outcome == GuildMission.Outcome.Success && !filed.ProofPending)
            {
                int quest = NarrativeQuestNumber(filed.mission);
                if (quest == 58 && WeekHeirFound && !WeekSceneFinished("Q058_report")) return "Q058_report";

            }
            if (dayNumber == 5 && IsAldric(visitor) && weekCast.doubleCardsFiled && WeekHeirFound && !WeekSceneFinished("D5_09A"))
                return "D5_09A";
            if (stage == Conversation.Done && order != 0)
            {
                return (name, order) switch
                {

                    ("Руна",13) => "Q013_offer", ("Никса",14) => "Q014_offer", ("Тим",4) => "Q004_offer",
                    ("Варден",32) => "Q032_offer", ("Тим",45) => "Q045_offer", ("Бруна",50) => "Q050_offer",
                    ("Аруен",54) => "Q054_offer", _ => null
                };
            }
            if (stage == Conversation.Report)
            {
                Expedition report = outstanding[visitor.actor];
                if (report.outcome != GuildMission.Outcome.Success) return null;
                // Let the clerk read the sheet and make a decision before a story scene corroborates it.
                if (report.requiresReceipt && (!report.receiptChecked || !report.Credited || !report.HasReceiptSignature)) return null;
                return (name,NarrativeQuestNumber(report.mission)) switch
                {
                    ("Тим",1) => "D1_06", ("Никса",14) => "Q014_report", ("Тим",4) => "Q004_report",
                    ("Бруна",8) => "Q008_report", ("Бруна",9) => "Q009_report", ("Бруна",10) => "Q010_report",
                    ("Вейра",51) => "Q051_report", _ => null
                };
            }
            if (stage == Conversation.Done)
            {
                if (name == "Боб" && dayNumber == 5 && mostRecentReport?.outcome == GuildMission.Outcome.Success && mostRecentReport.Credited && BobWorkDays() >= 4) return "D5_04_report";
                return null;
            }
            if (stage is not (Conversation.Enrollment or Conversation.Quest or Conversation.Aldric)) return null;
            if (stage == Conversation.Quest && IsBob(visitor) && !BobLanguageKnown) return "D1_04";
            if (stage == Conversation.Quest && (TimNeedsCleaning(visitor) || dayNumber == 1 && WeekTim(visitor) && TimFeeSponsored && !weekCast.timCleanupReported))
                return "D1_06_card";
            if (dayNumber == 2 && name == "Никса" && stage == Conversation.Quest && !WeekSceneFinished("D2_03_card"))
                return "D2_03_card";
            if (dayNumber >= 4 && NarrativeAldricFirstVisit > 0 && (name is "Селин" or "Альдрик") &&
                (dayNumber > 4 || WeekSceneFinished("D4_07")) && !WeekSceneFinished("D4_07_council") &&
                NarrativeActorFree(AldricName) && NarrativeActorFree("Селин"))
                return "D4_07_council";
            if (dayNumber == 5 && (name is "Варден" or "Аруен") && WeekSceneFinished("D5_03") &&
                !WeekSceneFinished("D5_03_escort") && WeekDialogueCondition("escort_possible"))
                return "D5_03_escort";
            return (dayNumber,name) switch
            {
                (1,"Тим") when stage == Conversation.Enrollment && !TimHasEarnedFee(visitor) => "D1_02",
                (1,"Бруна") => "D1_03", (1,"Боб") => "D1_04", (1,"Бран") => "D1_05",
                (2,"Руна") => "D2_02", (2,"Никса") => "D2_03", (2,"Боб") => "D2_04",
                (2,"Альдрик") => "D2_05", (2,"Тим") => "D2_06",
                (3,"Аруен") => "D3_02", (3,"Варден") => "D3_03", (3,"Боб") => "D3_04", (3,"Вейра") => "D3_05",
                (4,"Мира") => "D4_02", (4,"Селин") => "D4_03", (4,"Боб") => "D4_04",
                (4,"Руна") when NarrativeQuestIssued(13) => "D4_05",
                (4,"Бран") => "D4_06", (4,"Альдрик") => "D4_07",
                (5,"Тим") => "D5_02", (5,"Аруен") => "D5_03", (5,"Варден") when WeekDialogueCondition("escort_possible") => "D5_03",
                (5,"Боб") => "D5_04", (5,"Бруна") => "D5_05",
                (5,"Вейра") when WeekDialogueCondition("nyxa_free") => "D5_06",
                (5,"Никса") when NarrativeActorFree(VeyraName) => "D5_06",
                (5,"Руна") when NarrativeQuestIssued(13) && !WeekDialogueFlag("fireworks_cancelled") => "D5_07",
                (5,"Бран") => "D5_08", (5,"Альдрик") => "D5_09", _ => null
            };
        }

        private bool WeekSceneFinished(string id) => weekBookmarks.TryGetValue(id,out var mark) && mark.finished;

        private bool BeginWeekInterlude(string type, Visitor visitor)
        {
            if (!NarrativeWeek) return false;
            LoadWeekScript();
            string id=type+"_"+WeekDisplayName(visitor.actor.Profile.name);
            if (!weekScenes.ContainsKey(id) || WeekSceneFinished(id+"@"+dayNumber+"/"+activeVisitor)) return false;
            weekInterlude=id;
            weekInterludeDay=dayNumber;
            weekInterludeVisit=activeVisitor;
            ResetNovel();
            return true;
        }

        private void TellVisitorNoWork(Visitor visitor)
        {
            if (!BeginWeekInterlude("nowork", visitor)) DismissWithoutMission();
        }

        private void FinishWeekInterlude()
        {
            bool sendHome=weekInterlude.StartsWith("nowork_",StringComparison.Ordinal);
            bool resumeBoard = weekInterlude == "family_Альдрик";
            weekInterlude=null;
            if (sendHome) DismissWithoutMission();
            if (resumeBoard)
            {
                MarkWeekDialogue("aldric_family_asked");
                OpenMissions();
                int index = boardRows.FindIndex(m => NarrativeQuestNumber(m) == 58);
                if (index >= 0) PickBoardRow(index);
            }
        }

        private void WeekCheckPanelChanged(Panel next)
        {
            if (!NarrativeWeek || !AtCounter || !greeted) return;
            bool wasChecking=panel is Panel.Registry or Panel.CardInspection;
            bool checking=next is Panel.Registry or Panel.CardInspection;
            if (checking && !wasChecking) weekCheckingSince=Time.time;
            if (wasChecking && !checking && (heldToken.HasValue || IsAldric(visitors[activeVisitor])) &&
                Time.time-weekCheckingSince>=12f)
                BeginWeekInterlude("checking",visitors[activeVisitor]);
        }

        private bool DrawWeekVisitorDialogue(Visitor visitor,float width,float height)
        {
            if (!NarrativeWeek) return false;
            if (weekInterlude != null)
            {
                if (weekInterludeDay == dayNumber && weekInterludeVisit == activeVisitor)
                    return DrawWeekScene(NovelBounds(width,height),weekInterlude,visitor.actor,FinishWeekInterlude,
                        weekInterlude+"@"+dayNumber+"/"+activeVisitor);
                weekInterlude=null;
            }
            string scene = WeekGuestScene(visitor, CurrentConversation(visitor));
            return scene != null && DrawWeekScene(NovelBounds(width,height), scene, visitor.actor);
        }

        private int ResolveWeekNode(WeekScene scene, int index)
        {
            while (index >= 0)
            {
                WeekBeat node = scene.nodes[index];
                if (string.IsNullOrEmpty(node.condition)) break;
                index = WeekDialogueCondition(node.condition) ? node.yes : node.next;
            }
            return index;
        }

        private void WeekDialogueEffect(string effect)
        {
            switch (effect)
            {
                case "bob_takes_vane": TakeBobVane(); break;
                case "open_missions": OpenMissions(); break;
                case "no_work": TellVisitorNoWork(visitors[activeVisitor]); break;
                case "register_tim": BeginApplication(visitors[activeVisitor]); break;
                case "cleaning": IssueTimCleaning(visitors[activeVisitor]); break;
                case "aldric_check": BeginNarrativeAldricCheck(); break;
                case "aldric_defer": DeferNarrativeAldric(); break;
                case "aldric_orders": OpenAldricOrders(); break;
                case "dual_cards": OpenNarrativeDoubleCards(); break;
            }
        }

        private void MoveWeekScene(WeekScene script, WeekBookmark mark, int next, Action finished)
        {
            next = ResolveWeekNode(script,next);
            if (next >= 0 && string.IsNullOrEmpty(script.nodes[next].effect))
            {
                mark.position = next;
                return;
            }
            mark.finished = true;
            if (next >= 0) WeekDialogueEffect(script.nodes[next].effect);
            finished?.Invoke();
            // Suppress the legacy opening greeting when the service controls take over.
            if (panel == Panel.Visitor) legacyVisitorGreetingSeen = true;
            ResetNovel();
        }

        private bool DrawWeekScene(Rect box,string sceneId,GuildActor fallback,Action finished = null,string bookmarkKey = null)
        {
            LoadWeekScript();
            if (!weekScenes.TryGetValue(sceneId, out WeekScene scene)) return false;
            bookmarkKey ??= sceneId;
            if (!weekBookmarks.TryGetValue(bookmarkKey, out WeekBookmark mark))
            {
                mark = new WeekBookmark { scene=sceneId, key=bookmarkKey, position=scene.start };
                weekBookmarks.Add(bookmarkKey,mark);
            }
            if (mark.finished)
            {
                finished?.Invoke();
                return false;
            }
            int position = ResolveWeekNode(scene,mark.position);
            if (position < 0)
            {
                MoveWeekScene(scene,mark,-1,finished);
                return true;
            }
            WeekBeat current = scene.nodes[position];
            if (!string.IsNullOrEmpty(current.effect))
            {
                MoveWeekScene(scene,mark,position,finished);
                return true;
            }
            if (current.presentsCard && AtCounter)
            {
                TakeGuildToken(visitors[activeVisitor], announce: false);
                if (FinishedCardReply(box, WeekSpeaker(current.speaker, fallback), current.text))
                {
                    MoveWeekScene(scene, mark, current.next, finished);
                    SetPanel(Panel.None);
                }
                return true;
            }
            WeekBeat speech = null;
            if (!string.IsNullOrEmpty(current.speaker))
            {
                mark.lastSpeakerBeat = position;
                speech = current;
            }
            else if (mark.lastSpeakerBeat >= 0) speech = scene.nodes[mark.lastSpeakerBeat];
            StageWeekSceneGuests(scene, fallback);
            GuildActor actor = speech == null ? fallback : WeekSpeaker(speech.speaker,fallback);
            string words = speech?.text ?? "";
            if (words == "{repairs}") words = weekRepairsSpoken ??= WeekRepairs();
            int beatNumber = mark.lastSpeakerBeat + 1;
            if (mark.readBeat != beatNumber)
            {
                mark.readBeat = beatNumber;
                mark.pagesRead = 0;
                ResetNovel();
            }
            DrawNovelLine(box,actor,words,rememberVisitorLine:false,pagesAlreadyRead:mark.pagesRead);
            if (PageComplete) mark.pagesRead = Mathf.Max(mark.pagesRead, novelPage + 1);
            DrawNovelReader(box);
            if (!ChoicesReady) return true;

            int advance = current == speech ? ResolveWeekNode(scene,current.next) : position;
            WeekBeat optionNode = advance >= 0 ? scene.nodes[advance] : null;
            if (optionNode?.choices is { Length: > 0 })
            {
                int count = 0;
                foreach (WeekChoice choice in optionNode.choices)
                    if (WeekChoiceVisible(choice)) count++;
                BeginReplies(box,count);
                int row = 0;
                foreach (WeekChoice choice in optionNode.choices)
                {
                    if (!WeekChoiceVisible(choice) || !Reply(box,row++,choice.label)) continue;
                    MarkWeekDialogue(choice.flag);
                    MarkWeekDialogue(choice.once);
                    if (sceneId == "D1_04" && count == 2 && !string.IsNullOrEmpty(choice.once)) EarnAchievement("Бульк");
                    MoveWeekScene(scene,mark,choice.next,finished);
                    break;
                }
            }
            else
            {
                BeginReplies(box,1);
                bool prompt = !string.IsNullOrEmpty(optionNode?.prompt);
                if (Reply(box,0,prompt ? optionNode.prompt : advance < 0 && sceneId == "D1_01" ? "Подписать договор." : "Дальше."))
                    MoveWeekScene(scene,mark,prompt ? optionNode.next : advance,finished);
            }
            return true;
        }

        private string weekRepairsSpoken;
        private bool WeekChoiceVisible(WeekChoice choice) =>
            (string.IsNullOrEmpty(choice.once) || !WeekDialogueFlag(choice.once)) && WeekDialogueCondition(choice.condition);
    }
}