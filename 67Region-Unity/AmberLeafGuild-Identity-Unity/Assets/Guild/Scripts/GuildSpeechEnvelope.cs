using System;

namespace AmberLeaf
{
    internal sealed class GuildSpeechEnvelope
    {
        private readonly float[] levels;
        private readonly int stride;

        internal GuildSpeechEnvelope(float[] pcm, int sampleRate)
        {
            stride = Math.Max(1, sampleRate / 80);
            levels = new float[(pcm.Length + stride - 1) / stride];
            for (int i = 0; i < levels.Length; i++)
            {
                int start = i * stride, end = Math.Min(start + stride, pcm.Length);
                double energy = 0;
                for (int s = start; s < end; s++) energy += pcm[s] * pcm[s];
                levels[i] = (float)Math.Sqrt(energy / (end - start));
            }

            // Calibrate to this take so a soft-spoken fairy articulates as clearly as the guild master.
            var sorted = (float[])levels.Clone();
            Array.Sort(sorted);
            float loud = Math.Max(.018f, sorted[(int)((sorted.Length - 1) * .92f)]);
            float floor = Math.Max(.0022f, loud * .055f);
            float previous = 0;
            for (int i = 0; i < levels.Length; i++)
            {
                float energy = Math.Clamp((levels[i] - floor) / (loud - floor), 0f, 1f);
                float target = (float)Math.Sqrt(energy);
                previous += (target - previous) * (target > previous ? .66f : .46f);
                levels[i] = previous < .025f ? 0 : previous;
            }
        }

        internal float At(int sample)
        {
            if (sample < 0 || sample >= levels.Length * stride) return 0;
            int i = sample / stride;
            float next = i+1 < levels.Length ? levels[i+1] : 0;
            return levels[i] + (next-levels[i]) * ((sample % stride) / (float)stride);
        }
    }
}
