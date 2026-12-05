using System;
using UnityEngine;

namespace AmberLeaf
{
    // Top-left coordinates in paper units. A rounded, antialiased nib works at every UI scale.
    internal sealed class GuildInkSurface : IDisposable
    {
        internal readonly Texture2D Texture;
        private readonly byte[] coverageMask;
        private readonly int stride, rows;
        private readonly float scale;
        private bool dirty = true;

        internal GuildInkSurface(int width, int height, float scale)
        {
            this.scale = scale;
            stride = Mathf.CeilToInt(width * scale);
            rows = Mathf.CeilToInt(height * scale);
            // The page shader and GUI supply the ink colour. Only nib coverage changes.
            Texture = new Texture2D(stride, rows, TextureFormat.Alpha8, false)
            {
                name = "Чернила на бумаге", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            coverageMask = new byte[stride * rows];
        }

        internal void Clear()
        {
            Array.Clear(coverageMask, 0, coverageMask.Length);
            dirty = true;
        }

        internal void Line(Vector2 from, Vector2 to, float width)
        {
            Vector2 a = from * scale;
            Vector2 b = to * scale;
            Vector2 ab = b - a;
            float inverseLength = ab.sqrMagnitude > .0001f ? 1f / ab.sqrMagnitude : 0;
            float r = width * scale * .5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1));
            int x1 = Mathf.Min(stride - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1));
            int y1 = Mathf.Min(rows - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector2 p = new Vector2(x + .5f, y + .5f) - a;
                float t = Mathf.Clamp01(Vector2.Dot(p, ab) * inverseLength);
                byte coverage = (byte)(255 * Mathf.Clamp01(r + .5f - (p - ab * t).magnitude));
                int at = (rows - 1 - y) * stride + x;
                if (coverage > coverageMask[at]) coverageMask[at] = coverage;
            }
            dirty = true;
        }

        internal void ClearRect(Rect rect)
        {
            int left = Mathf.Clamp(Mathf.FloorToInt(rect.xMin * scale), 0, stride);
            int right = Mathf.Clamp(Mathf.CeilToInt(rect.xMax * scale), 0, stride);
            int top = Mathf.Clamp(Mathf.FloorToInt(rect.yMin * scale), 0, rows);
            int bottom = Mathf.Clamp(Mathf.CeilToInt(rect.yMax * scale), 0, rows);
            for (int y = top; y < bottom; y++)
                Array.Clear(coverageMask, (rows - 1 - y) * stride + left, right - left);
            dirty = true;
        }

        internal void Upload()
        {
            if (!dirty) return;
            Texture.SetPixelData(coverageMask, 0);
            Texture.Apply(false, false);
            dirty = false;
        }

        public void Dispose() => UnityEngine.Object.Destroy(Texture);
    }
}
