using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        [Serializable] private sealed class CastPerson
        {
            public string name, profession, strengths, weaknesses;
        }

        [Serializable] private sealed class CastJobLine
        {
            public string name, remark, departure;
            public int quest;
        }

        [Serializable] private sealed class CastDialogue
        {
            public CastPerson[] people;
            public CastJobLine[] jobs;
        }

        private readonly Dictionary<string, CastPerson> castPeople = new(StringComparer.Ordinal);
        private readonly Dictionary<(string, int), CastJobLine> castJobs = new();

        private void LoadCastLines()
        {
            if (castPeople.Count != 0) return;
            var script = JsonUtility.FromJson<CastDialogue>(Resources.Load<TextAsset>("Guild/CastDialogue").text);
            foreach (var person in script.people) castPeople.Add(person.name, person);
            foreach (var line in script.jobs) castJobs.Add((line.name, line.quest), line);
        }

        private string CastPersonalLine(GuildActor actor, int field)
        {
            if (!NarrativeWeek || field < 1 || field > 3) return null;
            LoadCastLines();
            if (!castPeople.TryGetValue(actor.Profile.name, out var person)) return null;
            return field == 1 ? person.profession : field == 2 ? person.strengths : person.weaknesses;
        }

        private CastJobLine CastJobSpeech(Visitor visitor, GuildMission mission)
        {
            int number = NarrativeQuestNumber(mission);
            if (!NarrativeWeek || number == 0) return null;
            LoadCastLines();
            castJobs.TryGetValue((visitor.actor.Profile.name, number), out var line);
            return line;
        }
    }
}
