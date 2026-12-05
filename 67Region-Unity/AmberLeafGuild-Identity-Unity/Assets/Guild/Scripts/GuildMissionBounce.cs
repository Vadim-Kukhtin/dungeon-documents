using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildMissionBounce
    {
        private const int Reflections = 5;
        private const float Epsilon = .00001f;
        private readonly Vector2[] points = new Vector2[Reflections + 2];
        private readonly float[] lengths = new float[Reflections + 2];

        internal GuildMissionBounce(GuildMission.Attempt attempt, bool revealLanding)
        {
            var outline = new Vector2[AdventurerStats.Count];
            for (int i = 0; i < outline.Length; i++)
                outline[i] = GuildMission.Axis(i) * (attempt.requirements.Value(i) / (float)AdventurerStats.Maximum);

            // On a clerk's ruling the customer may dispute the report tomorrow.
            // Animate the rebounds up to the rim without showing the actual landing.
            points[0] = revealLanding ? attempt.landing : attempt.boundary;
            points[1] = attempt.boundary;
            Vector2 direction = Reflect(attempt.boundary.normalized, outline, attempt.edge);
            float spreadSquared = 0;
            for (int i = 2; i < points.Length; i++)
            {
                Vector2 origin = points[i - 1];
                if (Inside(outline, origin + direction * .00015f) && Trace(outline, origin, direction, out Vector2 impact, out int edge))
                {
                    points[i] = impact;
                    direction = Reflect(direction, outline, edge);
                }
                else
                {
                    // At a corner, retreat down a ray that lies in the star-shaped contour.
                    Vector2 inward = origin.sqrMagnitude > Epsilon ? origin * .24f : attempt.boundary * .24f;
                    points[i] = inward;
                    direction = inward.normalized;
                }
                spreadSquared = Mathf.Max(spreadSquared, (points[i] - attempt.boundary).sqrMagnitude);
            }

            // Grazing a sharp corner can place every reflection on almost the same pixel.
            // A diameter runs through the centre and stays inside even a concave mission zone.
            int opposite = outline.Length / 2;
            int widest = 0;
            for (int i = 1; i < opposite; i++)
                if ((outline[i] - outline[i + opposite]).sqrMagnitude > (outline[widest] - outline[widest + opposite]).sqrMagnitude)
                    widest = i;
            const float minReach = .25f;
            if (spreadSquared < minReach * minReach * (outline[widest] - outline[widest + opposite]).sqrMagnitude)
            {
                points[2] = Vector2.zero;
                for (int i = 3; i < points.Length; i++)
                    points[i] = (i % 2 == 1) ? outline[widest] : outline[widest + opposite];
            }

            for (int i = 1; i < points.Length; i++)
                lengths[i] = lengths[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        internal Vector2 Position(float travel)
        {
            if (travel >= 1) return points[0];
            float distance = lengths[lengths.Length - 1] * Mathf.Pow(1 - Mathf.Clamp01(travel), 1.4f);
            for (int i = 1; i < lengths.Length; i++)
            {
                if (distance <= lengths[i])
                    return Vector2.Lerp(points[i - 1], points[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], distance));
            }
            return points[points.Length - 1];
        }

        private static bool Trace(Vector2[] outline, Vector2 origin, Vector2 direction, out Vector2 impact, out int edge)
        {
            float closest = float.PositiveInfinity;
            edge = -1;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 start = outline[i];
                Vector2 side = outline[(i + 1) % outline.Length] - start;
                float divisor = Cross(direction, side);
                if (Mathf.Abs(divisor) < Epsilon) continue;
                Vector2 delta = start - origin;
                float fraction = Cross(delta, direction) / divisor;
                float distance = Cross(delta, side) / divisor;
                if (fraction < 0 || fraction > 1 || distance <= Epsilon || distance >= closest) continue;
                closest = distance;
                edge = i;
            }
            impact = edge >= 0 ? origin + direction * closest : origin;
            return edge >= 0;
        }

        private static bool Inside(Vector2[] outline, Vector2 point)
        {
            bool inside = false;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 from = outline[i];
                Vector2 to = outline[(i + 1) % outline.Length];
                if ((from.y > point.y) == (to.y > point.y)) continue;
                if (point.x < from.x + (to.x - from.x) * (point.y - from.y) / (to.y - from.y)) inside = !inside;
            }
            return inside;
        }

        private static Vector2 Reflect(Vector2 direction, Vector2[] outline, int edge)
        {
            Vector2 side = outline[(edge + 1) % outline.Length] - outline[edge];
            return Vector2.Reflect(direction, new Vector2(-side.y, side.x).normalized);
        }

        private static float Cross(Vector2 left, Vector2 right) => left.x * right.y - left.y * right.x;
    }
}
