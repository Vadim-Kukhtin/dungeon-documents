using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum Submission { Editing, FinishingText, Signing }
        private Submission submission;
        private ApplicationAutograph applicationAutograph;
        private Vector3 signatureApproach;
        private float signatureStartOpacity, signatureStartedAt;
        private const float LowerPenTime = .21f, SignTime = .88f, LiftPenTime = .20f, SignedPause = .20f;
        private static readonly Rect ApplicationSignatureArea = Rect.MinMaxRect(ApplicationAutograph.Origin.x - 62,
            ApplicationAutograph.Origin.y, ApplicationAutograph.Origin.x + ApplicationAutograph.Size.x,
            ApplicationAutograph.Origin.y + ApplicationAutograph.Size.y);

        private void BeginApplicationSignature()
        {
            applicationAutograph ??= new ApplicationAutograph();
            applicationAutograph.Begin(administratorInk);
            signatureStartOpacity = quillOpacity;
            signatureApproach = quillOpacity > .05f ? applicationNib
                : applicationPage.InkPoint(ApplicationAutograph.Origin + applicationAutograph.Tip + new Vector2(28,25));
            signatureStartedAt = Time.time;
            submission = Submission.Signing;
        }

        private void DrawApplicationSignature()
        {
            float age = Time.time - signatureStartedAt;
            float progress = Mathf.Clamp01((age - LowerPenTime) / SignTime);
            if (applicationAutograph.Advance(progress)) PlayQuillStroke();
            applicationPage.DrawInk(view, ApplicationAutograph.Origin, ApplicationAutograph.Size,
                applicationAutograph.Ink.Texture, GlyphTop, GlyphBottom,bottom:GuildApplicationParchment.WritingHeight);
            Vector3 tip = applicationPage.InkPoint(ApplicationAutograph.Origin + applicationAutograph.Tip);
            float approach = Mathf.SmoothStep(0, 1, age / LowerPenTime);
            float lift = Mathf.SmoothStep(0, 1, (age-LowerPenTime-SignTime) / LiftPenTime);
            applicationNib = Vector3.Lerp(signatureApproach, tip, approach)
                + Vector3.up * (.016f * Mathf.Sin(approach * Mathf.PI) + .025f * lift);
            quillOpacity = Mathf.Lerp(signatureStartOpacity, 1, approach) * (1-lift);
        }

        private sealed class ApplicationAutograph
        {
            internal static readonly Vector2 Size = new Vector2(204,60);
            internal static readonly Vector2 Origin = new Vector2(GuildApplicationParchment.WritingWidth-Size.x-12,
                GuildApplicationParchment.WritingHeight-Size.y);
            internal readonly GuildInkSurface Ink;
            internal ApplicationAutograph() : this(Size, 2) { }
            internal ApplicationAutograph(Vector2 size, float density) =>
                Ink = new GuildInkSurface((int)size.x, (int)size.y, density);
            internal Vector2 Tip { get; private set; }
            internal bool Complete => next == segments.Count;

            private struct Segment
            {
                internal Vector2 from, to;
                internal float start, length, width;
            }

            private readonly List<Segment> segments = new List<Segment>();
            private float total, scale, drawnFraction;
            private int next;
            private Vector2 offset;

            private void ResetPath()
            {
                segments.Clear();
                Ink.Clear();
                next = 0;
                drawnFraction = total = 0;
            }

            internal void BeginLedger(StrokeData[] strokes)
            {
                ResetPath();
                foreach (var stroke in strokes)
                {
                    if (stroke?.points == null || stroke.points.Length == 0) continue;
                    Vector2 previous = Vector2.Scale(stroke.points[0], LedgerInkSize);
                    if (segments.Count > 0) Add(segments[segments.Count - 1].to, previous, 0);
                    foreach (Vector2 point in stroke.points)
                    {
                        Vector2 end = Vector2.Scale(point, LedgerInkSize);
                        Add(previous, end, LedgerNibWidth);
                        previous = end;
                    }
                }
                Tip = segments.Count > 0 ? segments[0].from : LedgerInkSize * .5f;
            }

            internal void Begin(List<List<Vector2>> strokes)
            {
                ResetPath();
                FitSignature(strokes, Size, out scale, out offset);
                foreach (var stroke in strokes)
                {
                    if (stroke.Count == 0) continue;
                    Vector2 first = SignaturePixels(stroke[0])*scale+offset;
                    if (segments.Count > 0) Add(segments[segments.Count-1].to,first,0);
                    for (int i=0; i<stroke.Count; i++) TraceSignature(stroke,i,AddInk);
                }
                Tip = segments.Count > 0 ? segments[0].from : Size*.5f;
            }

            private void AddInk(Vector2 from,Vector2 to,float width) =>
                Add(from*scale+offset,to*scale+offset,Mathf.Clamp(width*scale,1.35f,2.4f));

            private void Add(Vector2 from,Vector2 to,float width)
            {
                // A lifted nib travels faster between strokes and leaves the paper clean.
                float length = Mathf.Max(.6f,Vector2.Distance(from,to)*(width==0 ? .42f : 1));
                segments.Add(new Segment { from=from, to=to, width=width, start=total, length=length });
                total += length;
            }

            internal bool Advance(float progress)
            {
                float stop = total*progress;
                bool wroteInk = false;
                while (next < segments.Count)
                {
                    Segment segment = segments[next];
                    float fraction = progress>=1 ? 1 : Mathf.Clamp01((stop-segment.start)/segment.length);
                    if (fraction <= drawnFraction) break;
                    Vector2 end = Vector2.Lerp(segment.from,segment.to,fraction);
                    Tip = end;
                    if (segment.width > 0)
                    {
                        Ink.Line(Vector2.Lerp(segment.from,segment.to,drawnFraction),end,segment.width);
                        wroteInk = true;
                    }
                    else
                        Tip += Vector2.up*(-4*Mathf.Sin(fraction*Mathf.PI));
                    drawnFraction = fraction;
                    if (fraction < 1) break;
                    next++;
                    drawnFraction = 0;
                }
                Ink.Upload();
                return wroteInk;
            }
        }
    }
}
