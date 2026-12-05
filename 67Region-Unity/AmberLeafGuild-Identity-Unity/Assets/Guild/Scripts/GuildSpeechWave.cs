using System;
using System.Collections.Generic;

namespace AmberLeaf
{
    internal static class GuildSpeechWave
    {
        internal static IEnumerable<string> Phrases(string text)
        {
            const int max = 140;
            string remaining = text.Trim();
            while (remaining.Length > max)
            {
                int sentence = -1, clause = -1, word = -1;
                for (int i = 1; i <= max; i++)
                {
                    if (!char.IsWhiteSpace(remaining[i])) continue;
                    word = i;
                    int ending = i - 1;
                    while (ending > 0 && "»”\")".IndexOf(remaining[ending]) >= 0) ending--;
                    if (i >= 36 && ".!?…".IndexOf(remaining[ending]) >= 0) sentence = i;
                    if (i >= 79 && ",;:—".IndexOf(remaining[ending]) >= 0) clause = i;
                }
                int cut = sentence >= 0 ? sentence : clause >= 0 ? clause : word;
                if (cut < 0)
                {
                    cut = max + 1;
                    while (cut < remaining.Length && !char.IsWhiteSpace(remaining[cut])) cut++;
                }
                yield return remaining.Substring(0, cut).TrimEnd();
                remaining = remaining.Substring(cut).TrimStart();
            }
            if (remaining.Length != 0) yield return remaining;
        }

        internal static int SpeechStart(float[] samples, int sampleRate)
        {
            int window = Math.Max(1, sampleRate / 200);
            int limit = Math.Min(samples.Length, sampleRate * 9 / 10);
            for (int start = 0; start + window <= limit; start += window)
            {
                double energy = 0;
                for (int i = start; i < start + window; i++) energy += samples[i] * samples[i];
                if (energy > window * .0003 * .0003)
                    return Math.Max(0, start - sampleRate / 10);
            }
            return 0;
        }

        internal static float[] ChangeTempo(float[] samples, int rate, float tempo)
        {
            int window = rate * 56 / 1000;
            int overlap = rate * 20 / 1000;
            if (samples.Length < window * 3 || Math.Abs(tempo - 1) < .02f) return samples;
            int length = (int)Math.Round(samples.Length / tempo);
            if (length < window * 2) return samples;

            var result = new float[length];
            Array.Copy(samples, result, window);
            int endIn = samples.Length - window, endOut = result.Length - window;
            int passes = (int)Math.Ceiling(endOut / (double)(window - overlap));
            int previousOut = 0;
            // Align each crossfade by waveform similarity. Keep the first and last windows anchored.
            for (int pass = 1; pass <= passes; pass++)
            {
                int output = endOut * pass / passes;
                int shared = previousOut + window - output;
                int input = pass == passes ? endIn : Match(samples, result, output, shared, endIn * pass / passes, endIn, rate);
                for (int i = 0; i < shared; i++)
                {
                    float mix = (i + 1f) / (shared + 1);
                    result[output + i] += (samples[input + i] - result[output + i]) * mix;
                }
                Array.Copy(samples, input + shared, result, output + shared, window - shared);
                previousOut = output;
            }
            return result;
        }

        private static int Match(float[] input, float[] output, int at, int overlap, int expected, int last, int rate)
        {
            int best = expected, radius = rate / 125, step = Math.Max(1, rate / 5000);
            double targetPower = 0;
            for (int k = 0; k < overlap; k += 4) targetPower += output[at + k] * output[at + k];
            if (targetPower < 1e-8) return best;
            double bestScore = double.NegativeInfinity;
            for (int p = Math.Max(0, expected - radius); p <= Math.Min(last, expected + radius); p += step)
            {
                double product = 0, power = 0;
                for (int k = 0; k < overlap; k += 4)
                {
                    float value = input[p + k];
                    product += output[at + k] * value;
                    power += value * value;
                }
                double score = product / Math.Sqrt(targetPower * power + 1e-12) - .045 * Math.Abs(p - expected) / radius;
                if (score > bestScore) { best = p; bestScore = score; }
            }
            return best;
        }

        internal const float BlopSeconds = .20f, BlopStartHz = 490f, BlopEndHz = 185f;

        private static float BubbleTone(double phase)
        {
            return (float)(Math.Sin(phase) + .21 * Math.Sin(phase * 2) + .065 * Math.Sin(phase * 3));
        }

        internal static float[] Chirps(int rate, params (float seconds, float start, float end)[] notes)
        {
            int length = 0;
            foreach (var note in notes) length += (int)Math.Round(note.seconds * rate);
            var samples = new float[length];
            int offset = 0;
            foreach (var note in notes)
            {
                int count = (int)Math.Round(note.seconds * rate);
                double phase = 0;
                for (int i = 0; i < count && note.start > 0; i++)
                {
                    float t = i / (float)(count - 1);
                    float hz = note.start + (note.end - note.start) * (t * t * (3 - 2 * t));
                    double seconds = i / (double)rate;
                    phase += hz * (1 + .024 * Math.Sin(seconds * 93.6)) * (2 * Math.PI / rate);
                    samples[offset + i] = (float)(Math.Sin(t * Math.PI) * .26) * BubbleTone(phase);
                }
                offset += count;
            }
            return samples;
        }

        // Keep the consonants dry. Each voiced syllable excites the same descending tone as Bob's native blop.
        internal static void AddSlimeTimbre(float[] samples, int rate)
        {
            double low = 0, envelope = 0, average = 0, phase = 0;
            double lowPass = 1 - Math.Exp(-2 * Math.PI * 780 / rate);
            double fast = 1 - Math.Exp(-1.0 / (.009 * rate)), slow = 1 - Math.Exp(-1.0 / (.055 * rate));
            double ringLow = 0, ringBand = 0;
            int sweep = (int)(BlopSeconds * rate), age = sweep;
            bool rising = false;
            for (int i = 0; i < samples.Length; i++)
            {
                float dry = samples[i];
                low += lowPass * (dry - low);
                envelope += fast * (Math.Abs(low) - envelope);
                average += slow * (envelope - average);
                bool onset = envelope > average * 1.32 + .002;
                if (onset && !rising && age >= rate / 12) age = 0;
                rising = onset;
                double t = Math.Min(1, age++ / (double)sweep);
                double hz = BlopStartHz + (BlopEndHz - BlopStartHz) * t * t * (3 - 2 * t);
                double step = hz * 2 * Math.PI / rate;
                phase += step;
                ringBand += step * (low - ringLow - .9 * ringBand);
                ringLow += step * ringBand;
                double wet = .25 * ringBand + .28 * envelope * BubbleTone(phase);
                samples[i] = (float)Math.Max(-1, Math.Min(1, .94 * dry + wet));
            }
        }

        internal static void AddGrain(float[] samples, float amount)
        {
            if (amount <= 0) return;
            for (int i = 0; i < samples.Length; i++)
            {
                float value = samples[i];
                float driven = 2.4f * value;
                float rounded = driven / (1 + Math.Abs(driven));
                samples[i] = value + amount * (rounded - value);
            }
        }
    }
}
