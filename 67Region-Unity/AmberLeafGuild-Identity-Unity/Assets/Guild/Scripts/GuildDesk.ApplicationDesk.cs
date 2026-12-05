using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private GuildApplicationParchment applicationPage;
        private Vector3 applicationNib;
        private bool writingHandReady;
        private float quillOpacity;
        private bool returnCursorToInk, trackingPaperMouse;
        private Vector2 lastPaperMouse, quillPointer;
        private bool AutomaticQuill => activeMark != PaperMark.None || submission != Submission.Editing || completedLetters < applicationInk.Length;
        private GuildInkSurface formMarks;
        private Texture2D letterhead;
        private bool marksDirty = true, chartZoom;
        private const float ReadingZoom = .52f;
        private float paperZoom = ReadingZoom;
        private Vector2 zoomFocus = new Vector2(350,207);
        private static readonly Vector2 PlotCentre = new Vector2(544,292);
        private static Vector2 PlotDot(int axis,int level)
        {
            Vector2 dir = GuildMission.Axis(axis);
            return PlotCentre + new Vector2(dir.x,-dir.y)*(7 + level*4.65f);
        }
        private static readonly Vector4 GlyphTop = new Vector4(0,1,1,1), GlyphBottom = new Vector4(0,0,1,0);

        private void GetApplicationView(out Vector3 eye,out Quaternion rotation)
        {
            // Lean over the counter. Keep the page and the optional keyboard in separate parts of the view.
            float ui = Mathf.Min(Screen.width/1440f, Screen.height/810f);
            float logicalWidth = Screen.width/ui;
            float pageWidth = showInkKeys ? Mathf.Min(830, logicalWidth-590) : Mathf.Min(1000, logicalWidth*.70f);
            float tan = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f);
            float depth = GuildApplicationParchment.Width / (2 * tan * view.aspect * pageWidth/logicalWidth);
            float centreX = showInkKeys ? .5f + 180f/logicalWidth : .5f;
            float zoom = chartZoom ? 1 : paperZoom;
            float detail = Mathf.SmoothStep(0,1,Mathf.InverseLerp(ReadingZoom,1,zoom));
            rotation = Quaternion.Euler(Mathf.Lerp(38,68,Mathf.Clamp01(zoom/ReadingZoom)),180,0);
            var offset = new Vector3((centreX-.5f)*2*tan*view.aspect, .08f*tan, 1) * depth;
            offset *= zoom <= ReadingZoom ? Mathf.Lerp(2.7f,1,zoom/ReadingZoom) : Mathf.Lerp(1,.37f,detail);
            Vector3 target = Vector3.Lerp(applicationPage.sheet.position,applicationPage.InkPoint(chartZoom ? PlotCentre : zoomFocus),detail);
            eye = target - rotation * offset;
        }

        private void PoseApplicationDesk(float dt)
        {
            GetApplicationView(out var eye,out var rotation);
            float weight = 1 - Mathf.Exp(-dt * 6.8f);
            view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position,eye,weight),
                Quaternion.Slerp(view.transform.rotation,rotation,weight));
            if (!writingHandReady && Vector3.Distance(view.transform.position,eye)<.12f)
            {
                writingHandReady = true;
                deskQuill.ShowInWell(false);
            }
            DrawInkOnCounter();
            if (activeMark != PaperMark.None) DrawMarkStroke();
            if (submission == Submission.Signing) DrawApplicationSignature();
            if (returnCursorToInk && !AutomaticQuill)
            {
                AnchorPaperCursor(applicationNib);
                returnCursorToInk = false;
            }
        }

        private void AnchorPaperCursor(Vector3 world)
        {
            Vector3 end=view.WorldToScreenPoint(world);
            if (end.z<=view.nearClipPlane) return;
            var mouse=Input.mousePosition;
            lastPaperMouse=new Vector2(Mathf.Clamp(mouse.x,0,Screen.width-1),Mathf.Clamp(Screen.height-mouse.y,0,Screen.height-1));
            quillPointer=new Vector2(Mathf.Clamp(end.x,0,Screen.width-1),Mathf.Clamp(Screen.height-end.y,0,Screen.height-1));
            trackingPaperMouse=true;
        }

        private void DrawInkOnCounter()
        {
            if (intake == null) return;
            letterhead ??= Resources.Load<Texture2D>("Guild/IntakeLetterhead");
            var pageSize = new Vector2(GuildApplicationParchment.WritingWidth,GuildApplicationParchment.WritingHeight);
            applicationPage.DrawInk(view,Vector2.zero,pageSize,letterhead,GlyphTop,GlyphBottom,bottom:pageSize.y,printed:true);
            formMarks ??= new GuildInkSurface(700,415,2);
            if (marksDirty)
            {
                formMarks.Clear();
                for (int i=0;i<5;i++)
                {
                    if ((intake.elements & (1<<i))==0 || (activeMark==PaperMark.Check && markIndex==i)) continue;
                    Vector2 p = ElementBox(i).position;
                    formMarks.Line(p+new Vector2(2,6),p+new Vector2(6,11),2.3f);
                    formMarks.Line(p+new Vector2(6,11),p+new Vector2(14,0),2.3f);
                }
                DrawFiledHatching();
                for (int i=0;i<6;i++)
                {
                    int n=InkedLevel(i);
                    if(n < 0) continue;
                    Vector2 p=intake.dots != null && i<intake.dots.Length && intake.dots[i]!=Vector2.zero ? intake.dots[i] : PlotDot(i,n);
                    if (activeMark==PaperMark.Dot && markIndex==i) p=previousDot;
                    formMarks.Line(p,p,4.8f);
                }
                PreservePlotZero(formMarks, PlotCentre);
                formMarks.Upload();
                marksDirty=false;
            }
            applicationPage.DrawInk(view,Vector2.zero,pageSize,formMarks.Texture,GlyphTop,GlyphBottom,bottom:pageSize.y);
            quillOpacity=0;
            penAlphabet ??= new GuildPenAlphabet();
            for (int row=0;row<4;row++) DrawFormEntry(row);
        }

        private static Rect ElementBox(int i) => new Rect(30+i%2*101,271+i/2*24,93,16);

        private struct FormLineLayout
        {
            public string text;
            public int wrapAt;
            public float scale;
        }
        private readonly FormLineLayout[] formLineLayouts = new FormLineLayout[4];

        private static float LetterAdvance(char c, GuildPenAlphabet.Glyph glyph) => c == ' ' ? 6 : (glyph?.Advance ?? 13) + 1;

        private FormLineLayout MeasureFormLine(int row, string text)
        {
            ref FormLineLayout layout = ref formLineLayouts[row];
            if (ReferenceEquals(layout.text, text)) return layout;
            const float width = 482;
            float total = 0;
            foreach (char c in text) total += LetterAdvance(c, penAlphabet.Find(c));
            layout.text = text;
            layout.wrapAt = text.Length;
            layout.scale = Mathf.Min(1.13f, width / Mathf.Max(1, total));
            // More than 48 physical letters means corrections share this ruled field.
            // Two baselines keep a heavily corrected line legible within the same field.
            if (text.Length > 48 && layout.scale < .63f)
            {
                float first = 0;
                int i = 0;
                while (i < text.Length)
                {
                    float step = LetterAdvance(text[i], penAlphabet.Find(text[i]));
                    if (first + step * .5f >= total * .5f) break;
                    first += step;
                    i++;
                }
                layout.wrapAt = i;
                layout.scale = Mathf.Min(.65f, width / Mathf.Max(first, total - first));
            }
            return layout;
        }

        private void DrawFormEntry(int row)
        {
            string value = intake.WrittenLine(row);
            FormLineLayout layout = MeasureFormLine(row, value);
            bool focused=panel==Panel.Application && row==selectedField;
            int finished = focused ? Mathf.Min(value.Length, completedLetters) : value.Length;
            int visible = Mathf.Min(value.Length, finished + 1);
            float scale = layout.scale;
            Vector2 at=new Vector2(184,78+row*33);
            float strikeStart = -1;
            if (focused && value.Length == 0) applicationNib = applicationPage.InkPoint(at + new Vector2(0,18)*scale);
            if(focused && submission==Submission.Editing)
                applicationPage.DrawInk(view,new Vector2(173,87+row*33),new Vector2(2,11),Texture2D.whiteTexture,GlyphTop,GlyphBottom);
            for(int i=0;i<visible;i++)
            {
                if (i == layout.wrapAt) at = new Vector2(184, at.y + 16);
                char c=value[i];
                var glyph=penAlphabet.Find(c);
                bool tracing=focused && i==completedLetters;
                float trace=tracing ? Mathf.Clamp01(letterProgress) : 1;
                Vector2 tip = new Vector2(8,15);
                if(glyph!=null && c!=' ')
                {
                    Texture tex = tracing ? penAlphabet.Trace(glyph,trace,out tip) : glyph.Finished;
                    if(!tracing) tip=glyph.End;
                    applicationPage.DrawInk(view,at,Vector2.one*(GuildPenAlphabet.CellWidth*scale),tex,GlyphTop,GlyphBottom);
                }
                else if(c!=' ')
                {
                    regularFont.RequestCharactersInTexture(c.ToString(),32);
                    if(regularFont.GetCharacterInfo(c,out CharacterInfo ch,32) && ch.glyphWidth>0 && ch.glyphHeight>0)
                    {
                        var top=new Vector4(ch.uvTopLeft.x,ch.uvTopLeft.y,ch.uvTopRight.x,ch.uvTopRight.y);
                        var bottom=new Vector4(ch.uvBottomLeft.x,ch.uvBottomLeft.y,ch.uvBottomRight.x,ch.uvBottomRight.y);
                        float unit=scale*.56f;
                        tip = new Vector2(ch.glyphWidth*.56f*trace,18);
                        applicationPage.DrawInk(view,at+new Vector2(ch.minX*unit,20*scale-ch.maxY*unit),new Vector2(ch.glyphWidth,ch.glyphHeight)*unit,regularFont.material.mainTexture,top,bottom,trace);
                    }
                }
                else tip = new Vector2(6*trace,18);
                if(focused && i==visible-1 && submission!=Submission.Signing)
                {
                    applicationNib=applicationPage.InkPoint(at+tip*scale);
                    quillOpacity=1;
                }
                bool crossed = i < finished && intake.IsCrossedOut(row, i);
                if (crossed && strikeStart < 0) strikeStart = at.x;
                at.x += LetterAdvance(c, glyph) * scale;
                if (crossed && (i + 1 == finished || i + 1 == layout.wrapAt || !intake.IsCrossedOut(row, i + 1)))
                {
                    applicationPage.DrawStrike(view, new Vector2(strikeStart, at.y), at.x - strikeStart, scale);
                    strikeStart = -1;
                }
            }
        }

        // Keep ordinary mouse travel one-to-one. Near a window edge consume the remaining
        // offset from the last stroke so every button stays reachable at any resolution.
        private static float MoveQuillAxis(float position, float previous, float mouse, float limit)
        {
            if (mouse == previous) return Mathf.Clamp(position, 0, limit);
            float distance = Mathf.Abs(mouse-previous);
            float edge = mouse > previous ? limit : 0;
            float available = Mathf.Abs(edge-previous);
            float direct = Mathf.Clamp(available-limit*.08f, 0, distance);
            float next = Mathf.Clamp(position + Mathf.Sign(mouse-previous)*direct, 0, limit);
            return Mathf.Lerp(next, edge, (distance-direct)/Mathf.Max(.001f,available-direct));
        }

        private Vector2 TrackPaperMouse(Vector2 raw)
        {
            raw.x = Mathf.Clamp(raw.x,0,Screen.width-1);
            raw.y = Mathf.Clamp(raw.y,0,Screen.height-1);
            if (!trackingPaperMouse) quillPointer = raw;
            else quillPointer = new Vector2(MoveQuillAxis(quillPointer.x,lastPaperMouse.x,raw.x,Screen.width-1),
                MoveQuillAxis(quillPointer.y,lastPaperMouse.y,raw.y,Screen.height-1));
            lastPaperMouse = raw;
            trackingPaperMouse = true;
            return quillPointer;
        }

        private void DrawCounterQuill()
        {
            if (Event.current.type != EventType.Repaint || !writingHandReady || panel != Panel.Application || !Application.isFocused) return;
            Vector2 tip = paperPointer;
            if (AutomaticQuill)
            {
                Vector3 nib = view.WorldToScreenPoint(applicationNib);
                if (quillOpacity <= 0 || nib.z <= view.nearClipPlane) return;
                tip = new Vector2(nib.x,Screen.height-nib.y)/uiScale;
            }
            var matrix=GUI.matrix;
            if (activeMark!=PaperMark.None)
            {
                float press=Mathf.Clamp01((Time.time-markStarted)/.32f);
                GUIUtility.RotateAroundPivot(-8*Mathf.Sin(press*Mathf.PI),tip);
            }
            DrawWritingHand(tip, 180, AutomaticQuill ? quillOpacity : 1);
            GUI.matrix=matrix;
        }
    }
}
