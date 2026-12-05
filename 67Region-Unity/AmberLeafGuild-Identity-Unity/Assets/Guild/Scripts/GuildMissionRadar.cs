using System;
using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildMissionRadar : IDisposable
    {
        internal const float Diameter = 240;
        internal const float BadgeRadius = 104;
        internal const float PlotRadius = 86;
        internal static readonly Color32 Present = new Color32(153, 220, 179, 255);
        internal static readonly Color32 Required = new Color32(255, 194, 94, 255);
        internal static readonly Color32 Success = new Color32(122, 233, 160, 255);
        internal static readonly Color32 Failure = new Color32(247, 127, 98, 255);
        internal static readonly Color32 Loss = new Color32(234, 108, 133, 255);

        private const int Size = 480;
        private const float Scale = Size / Diameter;
        private const int AnimationSteps = 48;
        private static readonly Color32 Ground = new Color32(43, 33, 31, 255);
        private static readonly Color32 Brass = new Color32(180, 134, 82, 255);
        private static readonly Color32 Grid = new Color32(107, 80, 60, 255);
        private static readonly Color32 Ivory = new Color32(249, 224, 178, 255);
        private static readonly Vector2 Origin = Vector2.one * (Size * .5f);

        private readonly Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "Диаграмма характеристик",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        private readonly Color32[] pixels = new Color32[Size * Size];
        private readonly Color32[] backdrop = new Color32[Size * Size];
        private readonly Vector2[] ring = new Vector2[AdventurerStats.Count];
        private readonly Vector2[] actual = new Vector2[AdventurerStats.Count];
        private readonly Vector2[] minimum = new Vector2[AdventurerStats.Count];
        private AdventurerStats previousStats;
        private AdventurerStats previousRequirements;
        private int previousStatsStep;
        private int previousRequirementsStep;
        private bool painted;

        internal Texture2D GetTexture(AdventurerStats stats, AdventurerStats requirements, float statsReveal, float requirementsReveal)
        {
            int statsStep = Mathf.RoundToInt(Mathf.Clamp01(statsReveal) * AnimationSteps);
            int requirementsStep = Mathf.RoundToInt(Mathf.Clamp01(requirementsReveal) * AnimationSteps);
            if (!painted) PaintBackdrop();
            if (!painted || previousStatsStep != statsStep || previousRequirementsStep != requirementsStep
                || !Same(stats, previousStats) || !Same(requirements, previousRequirements))
            {
                Paint(stats, requirements, (float)statsStep / AnimationSteps, (float)requirementsStep / AnimationSteps);
                previousStats = stats;
                previousRequirements = requirements;
                previousStatsStep = statsStep;
                previousRequirementsStep = requirementsStep;
                painted = true;
            }
            return texture;
        }

        private static bool Same(AdventurerStats left, AdventurerStats right)
        {
            for (int i = 0; i < AdventurerStats.Count; i++)
                if (left.Value(i) != right.Value(i)) return false;
            return true;
        }

        private void PaintBackdrop()
        {
            for (int i = 0; i < ring.Length; i++)
                ring[i] = Origin + GuildMission.Axis(i) * ((PlotRadius + 2) * Scale);
            FillPolygon(ring, Ground);
            Outline(ring, Brass, 3);
            for (int i = 0; i < ring.Length; i++)
                Line(Origin, Point(i, AdventurerStats.Maximum), Grid, 2);
            for (int stat = 2; stat <= AdventurerStats.Maximum; stat += 2)
            {
                for (int i = 0; i < ring.Length; i++) ring[i] = Point(i, stat);
                Outline(ring, Grid, 2);
            }

            for (int i = 0; i < ring.Length; i++)
                Badge(Origin + GuildMission.Axis(i) * (BadgeRadius * Scale), i);
            Array.Copy(pixels, backdrop, pixels.Length);
        }

        private void Paint(AdventurerStats stats, AdventurerStats requirements, float statsReveal, float requirementsReveal)
        {
            Array.Copy(backdrop, pixels, pixels.Length);
            if (statsReveal > 0)
            {
                for (int i = 0; i < actual.Length; i++)
                    actual[i] = Point(i, stats.Value(i) * statsReveal);
                FillPolygon(actual, new Color32(83, 163, 122, 128));
                Outline(actual, Present, 4);
                for (int i = 0; i < actual.Length; i++)
                    Disk(actual[i], 5.5f, Present);
            }
            if (requirementsReveal > 0) PaintRequirements(requirements, requirementsReveal);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private void PaintRequirements(AdventurerStats requirements, float reveal)
        {
            for (int i = 0; i < minimum.Length; i++)
                minimum[i] = Point(i, requirements.Value(i) * reveal);
            FillPolygon(minimum, new Color32(238, 184, 70, 54));
            for (int i = 0; i < minimum.Length; i++)
            {
                int next = (i + 1) % minimum.Length;
                if (minimum[i] != minimum[next])
                    DashedLine(minimum[i], minimum[next]);
            }
            for (int i = 0; i < minimum.Length; i++)
            {
                if (requirements.Value(i) <= 0) continue;
                Vector2 point = minimum[i];
                Diamond(point, 9, Required);
                Diamond(point, 4, Ground);
            }
        }

        private static Vector2 Point(int index, float value) =>
            Origin + GuildMission.Axis(index) * (PlotRadius * Scale * Mathf.Clamp01(value / AdventurerStats.Maximum));

        private void Badge(Vector2 p, int index)
        {
            Disk(p, 24, Brass);
            Disk(p, 21.5f, Ground);
            Disk(p, 18.5f, Grid);
            Disk(p, 16.5f, Ground);
            switch (index)
            {
                case 0:
                    Line(p + new Vector2(-7, -8), p + new Vector2(5, 6), Ivory, 4);
                    Line(p + new Vector2(-3, 9), p + new Vector2(10, 2), Ivory, 7);
                    break;
                case 1:
                    Glyph(p, new Vector2(-10, -7), new Vector2(-1, -7), new Vector2(7, 0), new Vector2(11, 9),
                        new Vector2(-1, 3), new Vector2(2, 0), new Vector2(-7, -3));
                    break;
                case 2:
                    Glyph(p, new Vector2(0, 11), new Vector2(3, 3), new Vector2(11, 0), new Vector2(3, -3),
                        new Vector2(0, -11), new Vector2(-3, -3), new Vector2(-11, 0), new Vector2(-3, 3), new Vector2(0, 11));
                    break;
                case 3:
                    Glyph(p, new Vector2(-11, 0), new Vector2(-5, 5), new Vector2(0, 7), new Vector2(5, 5),
                        new Vector2(11, 0), new Vector2(5, -5), new Vector2(0, -7), new Vector2(-5, -5), new Vector2(-11, 0));
                    Disk(p, 3.5f, Ivory);
                    break;
                case 4:
                    Glyph(p, new Vector2(-9, 9), new Vector2(9, 9), new Vector2(8, 0), new Vector2(5, -6), new Vector2(0, -10),
                        new Vector2(-5, -6), new Vector2(-8, 0), new Vector2(-9, 9));
                    break;
                case 5:
                    Glyph(p, new Vector2(-9, -4), new Vector2(-10, 3), new Vector2(-6, 8), new Vector2(6, 8), new Vector2(10, 4),
                        new Vector2(10, -2), new Vector2(5, -6), new Vector2(-2, -6), new Vector2(-8, -10), new Vector2(-6, -5),
                        new Vector2(-9, -4));
                    break;
            }
        }

        private void Glyph(Vector2 center, params Vector2[] offsets)
        {
            for (int i = 1; i < offsets.Length; i++)
                Line(center + offsets[i - 1], center + offsets[i], Ivory, 2.5f);
        }

        private void DashedLine(Vector2 start, Vector2 end)
        {
            Vector2 step = end - start;
            float length = step.magnitude;
            Vector2 direction = step / length;
            for (float offset = 0; offset < length; offset += 15)
                Line(start + direction * offset, start + direction * Mathf.Min(offset + 9, length), Required, 3);
        }

        private void Outline(Vector2[] points, Color32 color, float width)
        {
            for (int i = 0; i < points.Length; i++)
                Line(points[i], points[(i + 1) % points.Length], color, width);
        }

        private void FillPolygon(Vector2[] points, Color32 color)
        {
            // Fill paired crossings on each scan line, including concave profiles.
            var crossings = new float[AdventurerStats.Count];
            for (int y = 0; y < Size; y++)
            {
                float scan = y + .5f;
                int count = 0;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[(i + 1) % points.Length];
                    if ((a.y > scan) == (b.y > scan)) continue;
                    crossings[count++] = a.x + (scan - a.y) * (b.x - a.x) / (b.y - a.y);
                }
                Array.Sort(crossings, 0, count);
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int start = Mathf.CeilToInt(crossings[i] - .5f);
                    int end = Mathf.CeilToInt(crossings[i + 1] - .5f);
                    for (int x = start; x < end; x++) Put(x, y, color);
                }
            }
        }

        private void Line(Vector2 start, Vector2 end, Color32 color, float width)
        {
            float radius = width * .5f;
            float radiusSquared = radius * radius;
            Vector2 edge = end - start;
            float lengthSquared = Mathf.Max(edge.sqrMagnitude, .01f);
            int left = Mathf.FloorToInt(Mathf.Min(start.x, end.x) - radius);
            int right = Mathf.CeilToInt(Mathf.Max(start.x, end.x) + radius);
            int bottom = Mathf.FloorToInt(Mathf.Min(start.y, end.y) - radius);
            int top = Mathf.CeilToInt(Mathf.Max(start.y, end.y) + radius);
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                Vector2 offset = new Vector2(x + .5f, y + .5f) - start;
                float along = Mathf.Clamp01(Vector2.Dot(offset, edge) / lengthSquared);
                if ((offset - edge * along).sqrMagnitude <= radiusSquared) Put(x, y, color);
            }
        }

        private void Disk(Vector2 point, float radius, Color32 color) => Line(point, point, color, radius * 2);

        private void Diamond(Vector2 point, int radius, Color32 color)
        {
            for (int y = -radius; y <= radius; y++)
            {
                int span = radius - Mathf.Abs(y);
                for (int x = -span; x <= span; x++)
                    Put(Mathf.RoundToInt(point.x) + x, Mathf.RoundToInt(point.y) + y, color);
            }
        }

        private void Put(int x, int y, Color32 source)
        {
            int index = y * Size + x;
            if (source.a == byte.MaxValue)
            {
                pixels[index] = source;
                return;
            }
            Color32 ground = pixels[index];
            // Translucent ink is only used over the opaque chart.
            float alpha = source.a / 255f;
            pixels[index] = new Color32((byte)Mathf.Lerp(ground.r, source.r, alpha), (byte)Mathf.Lerp(ground.g, source.g, alpha),
                (byte)Mathf.Lerp(ground.b, source.b, alpha), ground.a);
        }

        public void Dispose() => UnityEngine.Object.Destroy(texture);
    }
}
