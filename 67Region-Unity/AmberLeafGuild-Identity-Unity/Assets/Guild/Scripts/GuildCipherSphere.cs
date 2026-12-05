using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    // Orthographic anamorphosis: ink strokes occupy different depths in the crystal.
    // From the decoding angle their projections meet to form the original handwriting.
    internal sealed class GuildCipherSphere : IDisposable
    {
        private const int Canvas = 512;
        private const float LensRadius = .81f;
        private static readonly int Pose = Shader.PropertyToID("_CipherPose");
        private static readonly int Clarity = Shader.PropertyToID("_Clarity");
        private static readonly int GlassShadow = Shader.PropertyToID("_GlassShadow");
        private static readonly int GlassLight = Shader.PropertyToID("_GlassLight");
        private static readonly Vector3[][] BobInscription = MakeInscription("ПРИВЕТ,", "Я БОБ");
        private static readonly Vector3[][] ElvishInscription = MakeInscription("ДОБРЫЙ", "ДЕНЬ");
        private static readonly Vector3[][] InfernalInscription = MakeInscription("Я", "ВЕЙРА");
        private readonly Material glass;
        private GuildInkSurface ink;
        private RenderTexture image;
        private float previousYaw, previousPitch, previousBlend;
        private bool painted;
        private ClipLanguage previousLanguage;

        internal GuildCipherSphere()
        {
            glass = new Material(Resources.Load<Shader>("Guild/CipherSphere")) { hideFlags = HideFlags.HideAndDontSave };
        }

        internal void Draw(Rect bounds, ClipLanguage language, float yawDegrees, float pitchDegrees, float solvedBlend)
        {
            if (Event.current.type != EventType.Repaint || bounds.width <= 0 || bounds.height <= 0) return;
            float side = Mathf.Min(bounds.width, bounds.height);
            var square = new Rect(bounds.center.x - side * .5f, bounds.center.y - side * .5f, side, side);
            int pixels = Mathf.Clamp(Mathf.CeilToInt(side * GUI.matrix.GetColumn(0).magnitude / 64f) * 64, 384, 896);
            if (image == null || image.width != pixels)
            {
                ReleaseCanvas();
                ink = new GuildInkSurface(Canvas, Canvas, pixels / (float)Canvas);
                image = new RenderTexture(pixels, pixels, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "Сфера клипсы", hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
            }
            if (!image.IsCreated()) { image.Create(); painted = false; }
            solvedBlend = Mathf.Clamp01(solvedBlend);
            bool changed = !painted || language != previousLanguage;
            if (changed)
            {
                var (shadow, light) = language switch
                {
                    ClipLanguage.Elvish => (new Vector3(.035f,.111f,.082f), new Vector3(.17f,.39f,.24f)),
                    ClipLanguage.Infernal => (new Vector3(.13f,.026f,.075f), new Vector3(.46f,.15f,.23f)),
                    _ => (new Vector3(.036f,.085f,.14f), new Vector3(.105f,.32f,.36f))
                };
                glass.SetVector(GlassShadow, shadow);
                glass.SetVector(GlassLight, light);
                previousLanguage = language;
            }
            bool rotated = changed || previousYaw != yawDegrees || previousPitch != pitchDegrees;
            if (rotated)
            {
                Vector3[][] inscription = language switch
                {
                    ClipLanguage.Elvish => ElvishInscription,
                    ClipLanguage.Infernal => InfernalInscription,
                    _ => BobInscription
                };
                DrawInscription(inscription, Quaternion.Euler(-pitchDegrees, yawDegrees, 0));
                previousPitch = pitchDegrees;
                previousYaw = yawDegrees;
            }
            if (rotated || previousBlend != solvedBlend)
            {
                glass.SetVector(Pose, new Vector4(Mathf.Sin(yawDegrees * Mathf.Deg2Rad),
                    Mathf.Sin(pitchDegrees * Mathf.Deg2Rad), 0, 0));
                glass.SetFloat(Clarity, solvedBlend);
                RenderTexture previous = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(ink.Texture, image, glass);
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
                previousBlend = solvedBlend;
                painted = true;
            }
            GUI.DrawTexture(square, image, ScaleMode.StretchToFill, true);
        }

        private void DrawInscription(Vector3[][] inscription, Quaternion rotation)
        {
            ink.Clear();
            foreach (Vector3[] stroke in inscription)
            {
                Vector3 first = rotation * stroke[0];
                Vector2 from = InkPoint(first);
                for (int i = 1; i < stroke.Length; i++)
                {
                    Vector3 point = rotation * stroke[i];
                    Vector2 to = InkPoint(point);
                    // Broad upright strokes, finer crossbars and slightly finer distant ink.
                    float upright = Mathf.Abs(stroke[i].y - stroke[i-1].y) /
                        Mathf.Max(.001f, Vector2.Distance((Vector2)stroke[i], (Vector2)stroke[i-1]));
                    float nib = 1.75f + .95f * upright + .35f * point.z;
                    ink.Line(from, to, nib);
                    from = to;
                }
            }
            ink.Upload();
        }

        private static Vector2 InkPoint(Vector3 p) =>
            new Vector2(1f + p.x * LensRadius, 1f + p.y * LensRadius) * (Canvas * .5f);

        private static Vector3[][] MakeInscription(string firstLine, string secondLine)
        {
            var strokes = new List<Vector3[]>();
            AddLine(firstLine, -.40f);
            AddLine(secondLine, .095f);
            return strokes.ToArray();

            void AddLine(string text, float top)
            {
                const float unit = .0275f;
                int width = 0;
                foreach (char ch in text) width += Advance(ch);
                float x = -(width - 2) * .5f;
                foreach (char ch in text)
                {
                    switch (ch)
                    {
                        case 'П':
                            Stroke(0,12, 1.1f,11.5f, 1.2f,1);
                            Stroke(0,.8f, 4.2f,.45f, 7,.6f);
                            Stroke(7,.7f, 6.8f,11.5f, 8,12);
                            break;
                        case 'Р':
                            Stem(); UpperBowl(); break;
                        case 'Й':
                            Stroke(2.3f,-2.1f, 3.3f,-1.25f, 4.8f,-1.1f, 6.2f,-2.1f);
                            goto case 'И';
                        case 'И':
                            Stroke(0,.5f, 1,.9f, .8f,12);
                            Stroke(1,11.8f, 4.2f,6.2f, 7,.4f);
                            Stroke(7,.5f, 6.9f,11.7f, 8,12);
                            break;
                        case 'В':
                            Stem(); UpperBowl(); LowerBowl(); break;
                        case 'Е':
                            Stem();
                            Stroke(1,.7f, 7,.45f, 7.4f,1.7f);
                            Stroke(1,6.2f, 6.1f,5.9f);
                            Stroke(1,11.8f, 7,11.6f, 7.7f,10.4f);
                            break;
                        case 'Т':
                            Stroke(0,1.8f, .5f,.7f, 7.6f,.4f, 8.1f,1.4f);
                            Stroke(4,.65f, 3.8f,11.6f, 5,12);
                            break;
                        case ',':
                            Stroke(1,10.8f, 1.5f,11.8f, .4f,13.8f);
                            break;
                        case 'Я':
                            Stroke(7,.5f, 7,11.5f, 8,12);
                            Stroke(7,.6f, 4,.5f, 1.8f,1.4f, .6f,3.2f, .8f,4.9f, 2.6f,6.1f, 6.9f,6.2f);
                            Stroke(4,6.2f, 1.5f,10.3f, 0,12);
                            break;
                        case 'А':
                            Stroke(0,12, 1,11, 4.1f,.45f);
                            Stroke(4.1f,.45f, 7.2f,11.5f, 8.2f,12);
                            Stroke(1.9f,7.6f, 6.1f,7.45f);
                            break;
                        case 'Д':
                            Stroke(1,11.6f, 2.1f,9.5f, 3,5.4f, 3.3f,.7f);
                            Stroke(2.4f,.7f, 7,.5f, 6.8f,11.7f);
                            Stroke(-.35f,14, -.25f,11.8f, 8.5f,11.65f, 8.5f,14);
                            break;
                        case 'Н':
                            Stem();
                            Stroke(1.1f,6.2f, 6.9f,5.8f);
                            Stroke(6.8f,.55f, 7.3f,.7f, 7,11.7f, 8,12);
                            break;
                        case 'Ы':
                            Stroke(-.4f,.55f, .7f,.7f, .45f,11.75f);
                            Stroke(.6f,6.15f, 3.2f,6.15f, 4.6f,7.1f, 5.1f,8.65f, 4.6f,10.35f, 3.3f,11.6f, .5f,11.8f);
                            Stroke(6.7f,.65f, 8.05f,.7f, 7.85f,11.65f, 8.7f,12);
                            break;
                        case 'Ь':
                            Stem(); LowerBowl(); break;
                        case 'Б':
                            Stem(); LowerBowl();
                            Stroke(1,.7f, 6.8f,.45f, 7.4f,0);
                            break;
                        case 'О':
                            Stroke(4.5f,.4f, 2.6f,.8f, 1.1f,2.9f, .6f,6.1f, 1.1f,9.5f, 2.2f,11.2f, 4,12);
                            Stroke(4,12, 6,11.4f, 7.3f,9.3f, 7.7f,5.7f, 7.1f,2.6f, 6,.95f, 4.5f,.4f);
                            break;
                    }
                    x += Advance(ch);
                }

                void Stem() => Stroke(0,.65f, 1.25f,.7f, 1,11.75f, .1f,12);
                void UpperBowl() => Stroke(1,.7f, 4.9f,.6f, 6.55f,1.3f, 7.15f,3f, 6.7f,4.65f, 5.1f,5.75f, 1.1f,6.2f);
                void LowerBowl() => Stroke(1,6.2f, 4.9f,6.1f, 6.75f,6.95f, 7.5f,8.65f, 7.05f,10.4f, 5.55f,11.55f, 3.4f,11.95f, 1,11.75f);

                void Stroke(params float[] xy)
                {
                    int index = strokes.Count;
                    var path = new Vector3[xy.Length / 2];
                    float maxRadiusSquared = 0;
                    for (int i = 0; i < path.Length; i++)
                    {
                        path[i] = new Vector3((x + xy[i * 2]) * unit, top + xy[i * 2 + 1] * unit, 0);
                        maxRadiusSquared = Mathf.Max(maxRadiusSquared, path[i].sqrMagnitude);
                    }
                    float depthRange = Mathf.Sqrt(Mathf.Max(0, .94f * .94f - maxRadiusSquared));
                    // A low-discrepancy depth sequence splits neighbouring strokes into distinct layers.
                    float depth = (Mathf.Repeat(.31f + index * .618034f, 1f) * 2f - 1f) * .90f;
                    for (int i = 0; i < path.Length; i++)
                    {
                        float bend = Mathf.Sin(i * Mathf.PI / (path.Length - 1)) * .08f;
                        path[i].z = (depth + bend) * depthRange;
                    }
                    strokes.Add(path);
                }
            }
        }

        private static int Advance(char ch) => ch == ',' ? 4 : ch == ' ' ? 5 : 10;

        private void ReleaseCanvas()
        {
            ink?.Dispose();
            ink = null;
            if (image != null) { image.Release(); UnityEngine.Object.Destroy(image); image = null; }
            painted = false;
        }

        public void Dispose()
        {
            ReleaseCanvas();
            UnityEngine.Object.Destroy(glass);
        }
    }
}
