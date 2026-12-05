using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float LettersPerSecond = 43f;
        private const float ReplyDelay = .10f;
        private const float ReplySlideTime = .20f;
        private Texture2D dialogueArt, replyArt;
        private GUIStyle novelHeadingStyle, novelLineStyle, replyMeasureStyle;
        private readonly GUIContent novelMeasure = new();
        private string measuredPage, visibleLine;
        private Vector2 measuredLineSize;
        private float measuredLineScale;
        private int measuredFontSize, renderedLetters;
        private float deskFieldOfView;
        private int selectedReply, replyCount, pressedReply = -1, pendingReply = -1;
        private float replyRevealStarted = float.PositiveInfinity;
        private Vector2 lastReplyPointer;
        private string novelText, novelSpeaker, novelSourceText;
        private string[] novelPages = Array.Empty<string>();
        private int novelPage;
        private float pageBegan;
        private bool pageStarted, pageRevealed, pageSkipped, novelSpaceHeld, quickNovelAdvance;
        private readonly Dictionary<string, int> visitorLineProgress = new(StringComparer.Ordinal);
        private bool legacyVisitorGreetingSeen, novelRemembersLine;
        private Vector2 practiceScroll;

        private static bool IsDialoguePanel(Panel screen) => screen == Panel.IntakeInterview || screen == Panel.Visitor
            || screen == Panel.Profile || screen == Panel.Tutorial || screen == Panel.MentorHelp;
        private bool IsNovelPanel => IsDialoguePanel(panel);
        private static bool NovelKeyDown => Input.GetKeyDown(KeyCode.E)
            || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        private string PageText => novelPages[novelPage];
        private int VisibleLetters
        {
            get
            {
                if (!pageStarted) return 0;
                int length = PageText.Length;
                if (pageRevealed || length == 0) return length;
                if (npcSpeech.TryGetPlaybackProgress(novelSpeaker, PageText, out float progress))
                    return 1 + Mathf.FloorToInt((length - 1) * progress);
                return Mathf.Min(length, 1 + Mathf.FloorToInt((Time.time - pageBegan) * LettersPerSecond));
            }
        }
        private bool PageComplete => novelPages.Length > 0 && pageStarted && VisibleLetters == PageText.Length;
        private bool PageAdvanceReady => PageComplete && (pageSkipped || !npcSpeech.Enabled || string.IsNullOrWhiteSpace(PageText) ||
            lastSpeaker == novelSpeaker && lastLine == PageText && !npcSpeech.Speaking(novelSpeaker, PageText));
        private bool ChoicesReady => (PageAdvanceReady || quickNovelAdvance && PageComplete) && novelPage + 1 == novelPages.Length;

        // Keep short sentences together. Long sentences break at a word boundary near a spoken pause.
        private static string[] DialoguePages(string text, int target)
        {
            var result = new List<string>();
            string rest = (text ?? "").Trim();
            while (rest.Length > target)
            {
                int best = 0, space = 0;
                for (int i = 1; i <= target; i++)
                {
                    if (!char.IsWhiteSpace(rest[i])) continue;
                    space = i;
                    int p = i - 1;
                    if (p > 0 && (rest[p] == '»' || rest[p] == '”')) p--;
                    if (".!?…".IndexOf(rest[p]) >= 0) best = i;
                }
                int cut = best > 0 ? best : space;
                if (cut == 0) cut = rest.IndexOf(' ', target);
                if (cut < 0) break;
                result.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            result.Add(rest);
            return result.ToArray();
        }

        private void BeginNovelLine(string speaker, string text, int pageLength, bool visitorGreeting, bool rememberVisitorLine, int pagesAlreadyRead)
        {
            text ??= "";
            string spoken = HeardSpeech(speaker, text);
            if (text == novelSourceText && spoken == novelText && speaker == novelSpeaker &&
                rememberVisitorLine == novelRemembersLine && novelPages.Length > 0) return;
            // Different questions can sound identical until the clerk obtains the clip.
            novelSourceText = text;
            novelText = spoken;
            novelSpeaker = speaker;
            novelRemembersLine = rememberVisitorLine;
            novelPages = DialoguePages(novelText, pageLength);
            ResetReplies();
            int seenPages = pagesAlreadyRead;
            if (panel == Panel.Visitor && rememberVisitorLine)
            {
                visitorLineProgress.TryGetValue(novelSourceText, out seenPages);
                if (legacyVisitorGreetingSeen && visitorGreeting)
                {
                    visitorLineProgress[novelSourceText] = seenPages = novelPages.Length;
                    legacyVisitorGreetingSeen = false;
                }
            }
            novelPage = Mathf.Min(seenPages, novelPages.Length - 1);
            pageSkipped = seenPages >= novelPages.Length;
            pageStarted = pageRevealed = pageSkipped;
            pageBegan = Time.time;
            practiceScroll = Vector2.zero;
            lastLine = null;
            if (pageSkipped) npcSpeech.Stop();
        }

        private void StartNovelPage()
        {
            if (Event.current.type != EventType.Repaint || pageSkipped) return;
            bool ready = VoiceDialogue(novelSpeaker, PageText);
            if (pageStarted || !ready) return;
            pageStarted = true;
            pageBegan = Time.time;
            if (panel == Panel.Visitor && novelRemembersLine && novelText.Length > 0)
                visitorLineProgress[novelSourceText] = novelPage + 1;
        }

        private void ResetNovel()
        {
            ResetReplies();
            pageStarted = pageRevealed = pageSkipped = false;
            novelPages = Array.Empty<string>();
            novelText = novelSpeaker = novelSourceText = null;
        }

        private void AdvanceNovel(bool quick = false)
        {
            if (novelPages.Length == 0 || !pageStarted) return;
            if (!PageComplete) { pageRevealed = true; return; }
            if (!quick && !PageAdvanceReady) return;
            if (novelPage + 1 < novelPages.Length)
            {
                ResetReplies();
                novelPage++;
                pageStarted = pageRevealed = false;
                pageBegan = Time.time;
                lastLine = null;
                return;
            }
            if (quick) quickNovelAdvance = true;
            else
            {
                int visible = VisibleReplyCount;
                if (visible > 0) pendingReply = Mathf.Min(selectedReply, visible - 1);
            }
        }

        private void HandleNovelQuickInput(Event input)
        {
            if (novelPages.Length == 0) return;
            if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Space)
            {
                input.Use();
                if (novelSpaceHeld) return;
                novelSpaceHeld = true;
            }
            else if (input.type == EventType.MouseDown && input.button == 0) input.Use();
            else return;
            AdvanceNovel(quick: true);
        }

        private void ResetReplies()
        {
            selectedReply = replyCount = 0;
            pressedReply = pendingReply = -1;
            replyRevealStarted = float.PositiveInfinity;
            quickNovelAdvance = false;
            lastReplyPointer = paperPointer;
        }

        private static Rect NovelBounds(float width, float height)
        {
            float w = Mathf.Min(width-40, 1392);
            return new Rect((width-w)*.5f,height-338,w,324);
        }

        private void FrameNovelSpeaker(float blend, bool ordering = false)
        {
            bool mentorSpeaking = ordering || panel == Panel.Tutorial || panel == Panel.MentorHelp ||
                panel == Panel.ClipCipher && cipherReturnPanel == Panel.Tutorial;
            GuildActor lead = mentorSpeaking ? mentor : visitors[activeVisitor].actor;
            bool party = !mentorSpeaking && visitors[activeVisitor].companions.Length > 0;
            bool slime = lead.Slime != null;
            bool sharedScene = !mentorSpeaking && weekSceneGuest;
            Vector3 focus = sharedScene ? (lead.FaceTarget + weekSceneGuest.FaceTarget) * .5f : lead.FaceTarget;
            float fov = Mathf.Min(deskFieldOfView,ordering || slime ? 42f : party || sharedScene ? 41f : 30f);
            const float widescreen = 16f / 9f;
            if (!mentorSpeaking && (MentorCanHelp || sharedScene) && view.aspect < widescreen)
            {
                // Preserve space for both characters when the window narrows.
                float halfWidth = Mathf.Tan(fov * Mathf.Deg2Rad * .5f) * widescreen;
                fov = Mathf.Min(deskFieldOfView, 2f * Mathf.Atan(halfWidth / view.aspect) * Mathf.Rad2Deg);
            }
            view.fieldOfView = Mathf.Lerp(view.fieldOfView,fov,blend);
            // Leave the catalogue or replies clear while keeping the speaker on screen.
            float tan = Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
            float horizontal = ordering ? -.73f : sharedScene ? -.12f : slime ? -.16f : .10f;
            var offset = new Vector3(horizontal*tan*view.aspect,.11f*tan,1);
            Quaternion aim = Quaternion.LookRotation(focus-view.transform.position,Vector3.up)
                * Quaternion.Inverse(Quaternion.LookRotation(offset,Vector3.up));
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation,aim,blend);
        }

        private static Rect PaperText(Rect box)
        {
            float scale = box.height / 724f;
            return Rect.MinMaxRect(box.x+506*scale+14,box.y+278*scale+14,box.xMax-62,box.yMax-40);
        }

        private static Rect ReplyRect(Rect box, int index, int count)
        {
            const float pitch = 46, w = 506;
            float bottom = box.y + box.height * .327f - 7;
            return new Rect(box.xMax-w-7,bottom-(count-index)*pitch,w,pitch-3);
        }

        private int VisibleReplyCount
        {
            get
            {
                float elapsed = Time.unscaledTime - replyRevealStarted;
                return elapsed > 0 ? Mathf.Min(replyCount, Mathf.CeilToInt(elapsed / ReplyDelay)) : 0;
            }
        }

        private float ReplyProgress(int index) =>
            Mathf.Clamp01((Time.unscaledTime - replyRevealStarted - index * ReplyDelay) / ReplySlideTime);

        private Rect AnimatedReplyRect(Rect box, int index, float progress)
        {
            Rect row = ReplyRect(box,index,replyCount);
            row.x += 72 * Mathf.Pow(1 - progress, 3);
            return row;
        }

        private void BeginReplies(Rect box, int count)
        {
            if (ChoicesReady && CanTuneVisitorClip) count++;
            if (ChoicesReady && CanSuggestPromotion) count++;
            bool quickWhileSpeaking = quickNovelAdvance && !PageAdvanceReady;
            if (quickNovelAdvance)
            {
                quickNovelAdvance = false;
                if (count == 1) pendingReply = 0;
            }
            bool newChoices = replyCount != count;
            if (newChoices)
            {
                pressedReply = -1;
                replyRevealStarted = float.PositiveInfinity;
            }
            replyCount = count;
            if (!quickWhileSpeaking && float.IsPositiveInfinity(replyRevealStarted))
                replyRevealStarted = Time.unscaledTime;
            selectedReply = Mathf.Clamp(selectedReply,0,count-1);
            if (!newChoices && (paperPointer-lastReplyPointer).sqrMagnitude < .1f) return;
            lastReplyPointer = paperPointer;
            int visible = VisibleReplyCount;
            for (int i=0;i<visible;i++)
                if (AnimatedReplyRect(box,i,ReplyProgress(i)).Contains(paperPointer)) selectedReply=i;
        }

        private bool Reply(Rect box, int index, string text)
        {
            float progress = ReplyProgress(index);
            Rect row = AnimatedReplyRect(box,index,progress);
            Event e = Event.current;
            bool over = progress > 0 && row.Contains(paperPointer);
            if (e.type == EventType.MouseDown && e.button == 0 && over)
            {
                selectedReply = pressedReply = index;
                e.Use();
            }
            bool clicked = pendingReply == index;
            if (pressedReply == index && e.rawType == EventType.MouseUp && e.button == 0)
            {
                clicked = over;
                pressedReply = -1;
                e.Use();
            }
            if (clicked)
            {
                ResetReplies();
                return true;
            }
            if (progress <= 0 || e.type != EventType.Repaint) return false;

            // The two strips occupy different bands of the same illustrated sheet.
            bool highlighted = selectedReply == index;
            Rect uv = highlighted ? new Rect(.011f,.241f,.978f,.212f) : new Rect(.011f,.549f,.978f,.212f);
            Color tint = GUI.color;
            Color fadedTint = tint;
            fadedTint.a *= Mathf.SmoothStep(0,1,progress);
            GUI.color = fadedTint;
            GUI.DrawTextureWithTexCoords(row,replyArt,uv);
            var label = new Rect(row.x+57,row.y+1,row.width-81,row.height-3);
            int fontSize = 24;
            if (text.Length > 33)
            {
                replyMeasureStyle ??= MakeStyle(titleFont,TextAnchor.MiddleLeft,false);
                novelMeasure.text = text;
                replyMeasureStyle.fontSize = fontSize;
                while (replyMeasureStyle.fontSize > 14 && replyMeasureStyle.CalcSize(novelMeasure).x > label.width)
                    replyMeasureStyle.fontSize--;
                fontSize = replyMeasureStyle.fontSize;
            }
            Label(label,text,heading,fontSize,Ink);
            GUI.color = tint;
            return false;
        }

        private void DrawNovelLine(Rect box, GuildActor actor, string speech, int pageLength = 182, bool visitorGreeting = false, bool rememberVisitorLine = true, int pagesAlreadyRead = 0)
        {
            BeginNovelLine(actor == mentor ? MentorName : actor.Profile.name, speech, pageLength, visitorGreeting, rememberVisitorLine, pagesAlreadyRead);
            StartNovelPage();
            if (Event.current.type != EventType.Repaint) return;
            float scale = box.height / 724f;
            DrawNovelPortrait(box, actor, scale);
            // Stretch only the unornamented parchment between the quill and the right corner.
            float left = 1030*scale, right = 312*scale;
            float seam = .6f/uiScale;
            GUI.DrawTextureWithTexCoords(new Rect(box.x,box.y,left+seam,box.height),dialogueArt,new Rect(0,0,1030f/2172,1));
            GUI.DrawTextureWithTexCoords(new Rect(box.x+left,box.y,box.width-left-right+seam,box.height),dialogueArt,new Rect(1030f/2172,0,830f/2172,1));
            GUI.DrawTextureWithTexCoords(new Rect(box.xMax-right,box.y,right,box.height),dialogueArt,new Rect(1860f/2172,0,312f/2172,1));

            novelHeadingStyle ??= MakeStyle(titleFont,TextAnchor.MiddleCenter,false);
            novelLineStyle ??= MakeStyle(titleFont,TextAnchor.UpperLeft,true);
            novelLineStyle.richText = true;
            var plaque = new Rect(box.x+636*scale,box.y+145*scale,250*scale,100*scale);
            novelHeadingStyle.fontSize=35;
            novelMeasure.text = actor == aldricVisitor?.actor ? "Альдрик" : NarrativeWeek ? WeekDisplayName(novelSpeaker) : novelSpeaker;
            while(novelHeadingStyle.fontSize>18 && novelHeadingStyle.CalcSize(novelMeasure).x>plaque.width) novelHeadingStyle.fontSize--;
            Label(plaque,novelMeasure.text,novelHeadingStyle,novelHeadingStyle.fontSize,Ink);

            var line = PaperText(box);
            if (pageSkipped && rememberVisitorLine) return;
            if (!pageStarted)
            {
                if (Time.time - pageBegan > .35f)
                    Label(line,"Готовится озвучка…",body,17,SoftInk);
                return;
            }
            int visible = VisibleLetters;
            string page = PageText;
            if (measuredPage != page || measuredLineSize != line.size || measuredLineScale != uiScale)
            {
                measuredPage = page;
                measuredLineSize = line.size;
                measuredLineScale = uiScale;
                novelMeasure.text = page;
                novelLineStyle.fontSize = 34;
                while (novelLineStyle.fontSize > 22 && novelLineStyle.CalcHeight(novelMeasure,line.width) > line.height)
                    novelLineStyle.fontSize--;
                measuredFontSize = novelLineStyle.fontSize;
                renderedLetters = -1;
            }
            if (renderedLetters != visible)
            {
                renderedLetters = visible;
                visibleLine = visible == page.Length ? page :
                    page.Substring(0,visible) + "<color=#00000000>" + page.Substring(visible) + "</color>";
            }
            Label(line,visibleLine,novelLineStyle,measuredFontSize,Ink);
        }

        // Four overlapping bands fit entirely behind the gilded rim and cover its transparent
        // portrait opening. All bands sample the same continuous, static bust on the front sprite.
        private static readonly Rect[] PortraitBands = {
            Rect.MinMaxRect(134,140,349,176), Rect.MinMaxRect(71,175,414,242),
            Rect.MinMaxRect(39,241,453,586), Rect.MinMaxRect(92,585,423,638)
        };

        private void DrawNovelPortrait(Rect box, GuildActor actor, float scale)
        {
            Sprite sprite = actor.Portrait;
            bool mentorPortrait = actor == mentor;
            Rect area=sprite.rect;
            bool slime = sprite.name == GuildSlime.ArtName;
            bool nyxa = sprite.name == "Nyxa";
            float cropH=slime ? area.width*500/415f/.84f : Mathf.Min(area.height*(mentorPortrait ? .36f : nyxa ? .35f : .25f),area.width*500/415f);
            float cropW=cropH*415/500f;
            float cropTop=area.yMax+(slime ? (cropH-area.height)*.60f : nyxa ? cropH*.13f : mentorPortrait ? cropH*.12f : 0)-1;
            float portraitCenterX = sprite.name == "RenarVelt" ? area.x + area.width * .46f : area.center.x;
            Texture2D atlas=sprite.texture;
            foreach (Rect band in PortraitBands)
            {
                var r=new Rect(box.x+band.x*scale,box.y+band.y*scale,band.width*scale,band.height*scale);
                Fill(r,new Color32(144,83,65,255),parchment);
                var uv=new Rect((portraitCenterX+((band.x-39)/415f-.5f)*cropW)/atlas.width,
                    (cropTop-(band.yMax-139)/500f*cropH)/atlas.height,
                    band.width/415f*cropW/atlas.width,band.height/500f*cropH/atlas.height);
                GUI.DrawTextureWithTexCoords(r,atlas,uv);
            }
            if (slime && actor.Slime.CarriesHen && actor.Slime.HenTexture)
            {
                float w = area.width * .255f, h = area.height * .43f;
                var at = new Rect(box.x + (39 + ((area.x + area.width * .53f - w / 2 - portraitCenterX) / cropW + .5f) * 415) * scale,
                    box.y + (139 + (cropTop - area.y - area.height * (.296f + .005f * Mathf.Sin(3.2f * Time.time)) - h / 2) / cropH * 500) * scale,
                    w / cropW * 415 * scale, h / cropH * 500 * scale);
                var tint = GUI.color;
                GUI.color = tint * new Color(.88f,.95f,1,.78f);
                GUI.DrawTexture(at, actor.Slime.HenTexture);
                GUI.color = tint;
            }
            if (slime && actor.Slime.WornCap is Sprite cap)
            {
                float width = area.width * GuildSlime.CapWidth;
                float height = width * cap.rect.height / cap.rect.width;
                float x = area.x + area.width * GuildSlime.CapCenterX - width / 2;
                float y = area.y + area.height * GuildSlime.CapBottom + height;
                var placement = new Rect(box.x + (39 + ((x - portraitCenterX) / cropW + .5f) * 415) * scale,
                    box.y + (139 + (cropTop - y) / cropH * 500) * scale,
                    width / cropW * 415 * scale, height / cropH * 500 * scale);
                GUI.DrawTexture(placement, cap.texture, ScaleMode.StretchToFill);
            }
        }

        private void DrawNovelReader(Rect box)
        {
            Event e=Event.current;
            if (ChoicesReady)
            {
                int visible = VisibleReplyCount;
                if (visible>0 && e.type==EventType.KeyDown &&
                    (e.keyCode==KeyCode.DownArrow || e.keyCode==KeyCode.UpArrow))
                {
                    selectedReply=(selectedReply+(e.keyCode==KeyCode.DownArrow ? 1 : visible-1))%visible;
                    lastReplyPointer=paperPointer;
                    e.Use();
                }
                return;
            }
            if (!PageAdvanceReady) return;
            BeginReplies(box, 1);
            if (Reply(box, 0, "Дальше.")) AdvanceNovel();
        }

        private bool NovelClose(Rect box)
        {
            var r = new Rect(box.xMax-63,box.y+box.height*.43f+2,31,32);
            Label(r,"×",center,23,SoftInk);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
    }
}
