using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum PaperMark { None, Check, Dot }
        private PaperMark activeMark;
        private Vector2 markFrom, markAt, previousDot;
        private int markIndex, previousLevel;
        private float markStarted;
        private GuildInkSurface markStroke, hatchInk;
        private static readonly Vector2 StampSize = new Vector2(24,24);
        private static readonly Vector2 HatchSize = new Vector2(116,116);
        private readonly List<(Vector2 from, Vector2 to)> filedStrokes = new();
        private readonly List<(Vector2 from, Vector2 to)> newStrokes = new();

        private void StartMark(PaperMark kind,int index,Vector2 click,Vector2 at)
        {
            activeMark=kind;
            markIndex=index;
            markFrom=click;
            markAt=at;
            markStarted=Time.time;
            returnCursorToInk=marksDirty=true;
        }

        // Parallel strokes use the same spacing and origin on every sector of the page.
        // Intersect each stroke with the triangle edges so it cannot cross the recorded contour.
        private static void HatchTriangle(List<(Vector2 from, Vector2 to)> strokes,Vector2 a,Vector2 b,Vector2 c)
        {
            static float Row(Vector2 p) => p.y + .74f*p.x;
            if (Row(a)>Row(b)) (a,b)=(b,a);
            if (Row(b)>Row(c)) (b,c)=(c,b);
            if (Row(a)>Row(b)) (a,b)=(b,a);
            float low=Row(a), middle=Row(b), high=Row(c);
            const float spacing=4f;
            for (int row=Mathf.CeilToInt(low/spacing); row*spacing<high; row++)
            {
                float y=row*spacing;
                Vector2 start=Vector2.Lerp(a,c,Mathf.InverseLerp(low,high,y));
                Vector2 end=y<middle ? Vector2.Lerp(a,b,Mathf.InverseLerp(low,middle,y))
                    : Vector2.Lerp(b,c,Mathf.InverseLerp(middle,high,y));
                if ((start-end).sqrMagnitude<.12f) continue;
                strokes.Add((row%2==0)==(start.x<end.x) ? (start,end) : (end,start));
            }
        }

        private static Vector2 HatchVertex(int axis,int level) => PlotDot(axis,Mathf.Max(0,level));

        private void PrepareHatch(int axis,int previous,int next)
        {
            previousLevel=previous;
            previousDot=intake.dots!=null && axis<intake.dots.Length && intake.dots[axis]!=Vector2.zero
                ? intake.dots[axis] : HatchVertex(axis,previous);
            int left=(axis+5)%6, right=(axis+1)%6;
            Vector2 oldTip=HatchVertex(axis,previous), newTip=HatchVertex(axis,next);
            newStrokes.Clear();
            HatchTriangle(newStrokes,HatchVertex(left,intake.marks[left]),oldTip,newTip);
            HatchTriangle(newStrokes,oldTip,newTip,HatchVertex(right,intake.marks[right]));
        }

        private int InkedLevel(int axis) =>
            activeMark==PaperMark.Dot && markIndex==axis ? previousLevel : intake.marks[axis];

        // Keep the printed zero legible under both the moving nib and the finished hatching.
        private static void PreservePlotZero(GuildInkSurface surface, Vector2 centre)
        {
            surface.ClearRect(new Rect(centre.x - 3, centre.y - 4, 6, 8));
        }

        private void DrawFiledHatching()
        {
            filedStrokes.Clear();
            for (int i=0;i<AdventurerStats.Count;i++)
            {
                int next=(i+1)%AdventurerStats.Count;
                int a=InkedLevel(i), b=InkedLevel(next);
                if (a<0 && b<0) continue;
                Vector2 first=HatchVertex(i,a), second=HatchVertex(next,b);
                HatchTriangle(filedStrokes,PlotCentre,first,second);
                formMarks.Line(first,second,.85f);
            }
            foreach (var stroke in filedStrokes) formMarks.Line(stroke.from,stroke.to,.76f);
        }

        private void DrawMarkStroke()
        {
            float age=Time.time-markStarted;
            if (activeMark==PaperMark.Dot)
            {
                DrawStatStroke(age);
                return;
            }
            float approach=Mathf.SmoothStep(0,1,age/.19f);
            float amount=Mathf.Clamp01((age-.19f)/.34f);
            Vector2 tip=Vector2.Lerp(markFrom,markAt,approach);
            if (age>.19f)
            {
                if (amount < 1) PlayQuillStroke();
                markStroke ??= new GuildInkSurface(24,24,3);
                markStroke.Clear();
                Vector2 start=new Vector2(5,10), origin=markAt-start;
                Vector2 corner=start+new Vector2(4,5), end=start+new Vector2(12,-6);
                float first=Mathf.Clamp01(amount/.33f);
                Vector2 localTip=Vector2.Lerp(start,corner,first);
                markStroke.Line(start,localTip,2.3f);
                if (first>=1)
                {
                    localTip=Vector2.Lerp(corner,end,Mathf.InverseLerp(.33f,1,amount));
                    markStroke.Line(corner,localTip,2.3f);
                }
                tip=origin+localTip;
                markStroke.Upload();
                applicationPage.DrawInk(view,origin,StampSize,markStroke.Texture,GlyphTop,GlyphBottom,bottom:GuildApplicationParchment.WritingHeight);
            }
            applicationNib=applicationPage.InkPoint(tip)+applicationPage.sheet.up*(Mathf.Sin(approach*Mathf.PI)*.009f);
            quillOpacity=1;
            if (amount>=1) FinishMark();
        }

        private void DrawStatStroke(float age)
        {
            hatchInk ??= new GuildInkSurface((int)HatchSize.x,(int)HatchSize.y,3);
            Vector2 origin=PlotCentre-HatchSize*.5f;
            float duration=Mathf.Min(.65f,.022f*newStrokes.Count);
            float contactAt=.09f+duration+.09f;
            Vector2 first=newStrokes.Count>0 ? newStrokes[0].from : markAt;
            Vector2 tip=Vector2.Lerp(markFrom,first,Mathf.SmoothStep(0,1,age/.09f));
            float progress=duration>0 ? Mathf.Clamp01((age-.09f)/duration)*newStrokes.Count : 0;
            hatchInk.Clear();
            for (int i=0;i<newStrokes.Count && i<progress;i++)
            {
                var stroke=newStrokes[i];
                tip=Vector2.Lerp(stroke.from,stroke.to,Mathf.Clamp01(progress-i));
                hatchInk.Line(stroke.from-origin,tip-origin,.76f);
            }
            if (age>=.09f+duration)
                tip=Vector2.Lerp(tip,markAt,Mathf.SmoothStep(0,1,(age-.09f-duration)/.09f));
            float press=Mathf.Clamp01((age-contactAt)/.1f);
            if ((progress > 0 && progress < newStrokes.Count) || (press > 0 && press < 1))
                PlayQuillStroke();
            if (press>0) hatchInk.Line(markAt-origin,markAt-origin,4.8f*press);
            PreservePlotZero(hatchInk, PlotCentre - origin);
            hatchInk.Upload();
            applicationPage.DrawInk(view,origin,HatchSize,hatchInk.Texture,GlyphTop,GlyphBottom,bottom:GuildApplicationParchment.WritingHeight);
            applicationNib=applicationPage.InkPoint(tip);
            quillOpacity=1;
            if (press>=1) FinishMark();
        }

        private void FinishMark()
        {
            activeMark=PaperMark.None;
            marksDirty=true;
        }
    }
}
