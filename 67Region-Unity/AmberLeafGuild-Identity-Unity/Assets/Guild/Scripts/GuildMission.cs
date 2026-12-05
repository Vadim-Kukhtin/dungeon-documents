using System;
using UnityEngine;

namespace AmberLeaf
{
    [Flags]
    public enum Talent
    {
        None = 0, Trail = 1, Talk = 2, Guard = 4, Runes = 8, Craft = 16, Fire = 32, Flight = 64,
        Cleaning = 128, Eating = 256, Sewers = 512, Kitchen = 1024, Investigation = 2048, Curses = 4096, Stealth = 8192
    }

    [Serializable]
    public struct AdventurerStats
    {
        public const int Count = 6;
        public const int Maximum = 10;

        [Range(0, Maximum)] public int strength;
        [Range(0, Maximum)] public int agility;
        [Range(0, Maximum)] public int magic;
        [Range(0, Maximum)] public int attention;
        [Range(0, Maximum)] public int endurance;
        [Range(0, Maximum)] public int speech;

        public AdventurerStats(int strength, int agility, int magic, int attention, int endurance, int speech)
        {
            this.strength = strength;
            this.agility = agility;
            this.magic = magic;
            this.attention = attention;
            this.endurance = endurance;
            this.speech = speech;
        }

        public static string Label(int index) => index switch
        {
            0 => "Сила",
            1 => "Ловкость",
            2 => "Магия",
            3 => "Внимание",
            4 => "Стойкость",
            5 => "Общение",
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public int Value(int index) => index switch
        {
            0 => strength,
            1 => agility,
            2 => magic,
            3 => attention,
            4 => endurance,
            5 => speech,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        public bool TryImprove(int index, out int previous)
        {
            previous = Value(index);
            if (previous >= Maximum) return false;
            Set(index, previous + 1);
            return true;
        }

        internal void Set(int index, int value)
        {
            switch (index)
            {
                case 0: strength = value; break;
                case 1: agility = value; break;
                case 2: magic = value; break;
                case 3: attention = value; break;
                case 4: endurance = value; break;
                case 5: speech = value; break;
            }
        }

        internal AdventurerStats ForMission()
        {
            AdventurerStats result = this;
            bool zeroUsed = false;
            for (int i = 0; i < Count; i++)
            {
                int value = Mathf.Clamp(Value(i), 0, Maximum);
                if (value == 0)
                {
                    if (zeroUsed) value = 1;
                    zeroUsed = true;
                }
                result.Set(i, value);
            }
            return result;
        }

        public AdventurerStats BestOf(AdventurerStats other) => new AdventurerStats(
            Mathf.Max(strength, other.strength), Mathf.Max(agility, other.agility), Mathf.Max(magic, other.magic),
            Mathf.Max(attention, other.attention), Mathf.Max(endurance, other.endurance), Mathf.Max(speech, other.speech));
    }

    [Serializable]
    public sealed class AdventurerProfile
    {
        public string name;
        public string role;
        public Talent talents;
        public AdventurerStats stats;
        [TextArea] public string history;
        [TextArea] public string experience;
        [TextArea] public string caution;
    }

    [Serializable]
    public sealed class GuildMission
    {
        public string title;
        public string client;
        public string delivery;
        internal bool OralReport => proof?.kind == GuildProof.Kind.Oral;
        internal bool NeedsClientSignature => !OralReport && proof?.UsesItems != true;
        internal string ReturnInstructions => NeedsClientSignature ? "Верните этот лист с подписью заказчика." : delivery;
        [TextArea] public string brief;
        public Talent required;
        internal bool needsAnyTalent;

        internal Talent MissingTalents(Talent available) =>
            needsAnyTalent && (available & required) != 0 ? Talent.None : required & ~available;
        [SerializeField] private AdventurerStats requirements;
        public GuildRank rank;
        public int danger;
        public bool canKill;
        public int fee;
        internal int GuildShare => fee / 5 + (fee % 5 == 0 ? 0 : 1);
        internal int AdventurerShare => fee - GuildShare;
        [TextArea] public string success;
        [TextArea] public string failure;
        public GuildProof proof;

        public AdventurerStats Requirements
        {
            get => requirements.ForMission();
            set => requirements = value.ForMission();
        }

        public enum Outcome { Success, Failure, Death }

        internal readonly struct Attempt
        {
            public readonly AdventurerStats requirements;
            public readonly int edge;
            public readonly Vector2 boundary;
            public readonly Vector2 landing;
            public readonly Outcome outcome;

            public Attempt(AdventurerStats requirements, int edge, Vector2 boundary, Vector2 landing, Outcome outcome)
            {
                this.requirements = requirements;
                this.edge = edge;
                this.boundary = boundary;
                this.landing = landing;
                this.outcome = outcome;
            }
        }

        public readonly struct Odds
        {
            public const int FullCoverageTenths = 1000;
            public readonly double Coverage;
            internal readonly float DeathOnMiss;
            public int SuccessTenths => Coverage >= 1 ? FullCoverageTenths
                : Coverage <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt((float)(Coverage * FullCoverageTenths)), 1, FullCoverageTenths - 1);
            public int DeathTenths => Mathf.Min(FullCoverageTenths - SuccessTenths,
                Mathf.RoundToInt((float)((1 - Coverage) * DeathOnMiss * FullCoverageTenths)));
            public int FailureTenths => FullCoverageTenths - SuccessTenths - DeathTenths;

            internal Odds(double coverage, float deathOnMiss)
            {
                Coverage = coverage;
                DeathOnMiss = deathOnMiss;
            }

            public static string Percent(int tenths) => tenths % 10 == 0
                ? tenths / 10 + "%" : tenths / 10 + "," + tenths % 10 + "%";
        }

        internal Attempt Roll(Odds odds, AdventurerStats stats, float areaSample, float bearing, float dangerSample)
        {
            AdventurerStats targets = Requirements;
            SampleMissionEdge(targets, bearing, out int axis, out double along);
            int next = (axis + 1) % AdventurerStats.Count;
            double first = (1 - along) * targets.Value(axis);
            double second = along * targets.Value(next);
            Vector2 boundary = (Axis(axis) * (float)first + Axis(next) * (float)second) / AdventurerStats.Maximum;

            // A uniform area sample needs a square root along the ray from the center.
            double radius = Math.Sqrt(Mathf.Clamp01(areaSample));
            double boundaryLoad = FractionOfStat(first, ChartValue(stats, axis)) + FractionOfStat(second, ChartValue(stats, next));
            bool covered = odds.Coverage >= 1
                || (odds.Coverage > 0 && !double.IsPositiveInfinity(boundaryLoad) && radius * boundaryLoad <= 1);
            Outcome outcome = covered ? Outcome.Success
                : dangerSample < odds.DeathOnMiss ? Outcome.Death : Outcome.Failure;
            return new Attempt(targets, axis, boundary, boundary * (float)radius, outcome);
        }

        internal static Vector2 Axis(int index)
        {
            float angle = 2 * Mathf.PI * index / AdventurerStats.Count;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private static double FractionOfStat(double needed, int available)
        {
            if (available > 0) return needed / available;
            return needed == 0 ? 0 : double.PositiveInfinity;
        }

        private static int ChartValue(AdventurerStats stats, int axis) =>
            Mathf.Clamp(stats.Value(axis), 0, AdventurerStats.Maximum);

        private static int SectorWeight(AdventurerStats stats, int axis) =>
            stats.Value(axis) * stats.Value((axis + 1) % AdventurerStats.Count);

        private static void SampleMissionEdge(AdventurerStats targets, float bearing, out int axis, out double along)
        {
            // All sectors have the same angle. The product of the two radii is proportional to area.
            int total = 0;
            for (int i = 0; i < AdventurerStats.Count; i++) total += SectorWeight(targets, i);
            double choice = Math.Min((double)Mathf.Clamp01(bearing) * total, total - .000001);
            for (axis = 0; axis < AdventurerStats.Count; axis++)
            {
                int weight = SectorWeight(targets, axis);
                if (choice < weight)
                {
                    along = choice / weight;
                    return;
                }
                choice -= weight;
            }
            throw new InvalidOperationException("The mission contour has no eligible edge.");
        }

        private static double AreaCoverage(AdventurerStats targets, AdventurerStats stats)
        {
            int total = 0;
            double covered = 0;
            for (int axis = 0; axis < AdventurerStats.Count; axis++)
            {
                int weight = SectorWeight(targets, axis);
                if (weight == 0) continue;
                int next = (axis + 1) % AdventurerStats.Count;
                total += weight;
                covered += weight * SectorCoverage(targets.Value(axis), targets.Value(next), ChartValue(stats, axis), ChartValue(stats, next));
            }
            return covered / total;
        }

        private static double SectorCoverage(int neededFirst, int neededSecond, int availableFirst, int availableSecond)
        {
            if (availableFirst == 0 || availableSecond == 0) return 0;
            if (availableFirst >= neededFirst && availableSecond >= neededSecond) return 1;
            if (availableFirst <= neededFirst && availableSecond <= neededSecond)
                return (double)availableFirst * availableSecond / (neededFirst * neededSecond);

            double first = (double)neededFirst / availableFirst;
            double second = (double)neededSecond / availableSecond;
            double high = Math.Max(first, second);
            double low = Math.Min(first, second);
            // The two sloping edges cross. Subtract the uncovered corner triangle.
            return 1 - (1 - 1 / high) * (high - 1) / (high - low);
        }

        public Odds Estimate(Talent talents, GuildRank adventurerRank, AdventurerStats stats)
        {
            AdventurerStats targets = Requirements;
            double coverage = AreaCoverage(targets, stats);
            if (coverage >= 1 || !canKill) return new Odds(coverage, 0);

            int deficit = 0;
            int advantage = 0;
            for (int i = 0; i < AdventurerStats.Count; i++)
            {
                int requirement = targets.Value(i);
                if (requirement == 0) continue;
                int difference = ChartValue(stats, i) - requirement;
                deficit += Mathf.Max(0, -difference);
                if (requirement > 1) advantage += Mathf.Max(0, difference);
            }
            advantage = Mathf.Min(5, advantage);

            int matches = Count(required & talents);
            int missing = Count(MissingTalents(talents));
            if (needsAnyTalent) { matches = Math.Min(matches, 1); missing = Math.Min(missing, 1); }
            int gap = (int)adventurerRank - (int)rank;
            int deathOnMiss = Mathf.Clamp(2 + danger * 3 + deficit * 6 + Mathf.Max(0, -gap) * 4 + missing * 3
                - matches * 4 - Mathf.Max(0, gap) * 2 - advantage, 1, 72);
            return new Odds(coverage, deathOnMiss / 100f);
        }

        private static int Count(Talent talents)
        {
            int bits = (int)talents;
            int count = 0;
            while (bits != 0)
            {
                bits &= bits - 1;
                count++;
            }
            return count;
        }

        public static string TalentNames(Talent talents, bool alternatives = false)
        {
            string[] names = { "Следопытство", "Переговоры", "Защита", "Руны", "Ремесло", "Огонь", "Полёт",
                "Уборка", "Поедание", "Канализация", "Кухонная работа", "Расследование", "Проклятия", "Скрытность" };
            var labels = new System.Collections.Generic.List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                if (((int)talents & (1 << i)) != 0) labels.Add(names[i]);
            }
            return string.Join(alternatives ? " или " : " · ", labels);
        }
    }
}
