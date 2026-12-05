using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private readonly List<Member> registerPages = new List<Member>();
        private readonly List<GuildMission> registerHistory = new List<GuildMission>();
        private GuildRank registerRank;
        private int registerIndex, registerPerson = -1;
        private bool registerOpened, registerSpreadOpen;
        private Vector2 registerScroll;
        private GUIStyle registerNameStyle, registerCoverTitle;
        private GuildRegisterPrint deskRegister;

        private Member CurrentRegisterPage => registerIndex >= 0 && registerIndex < registerPages.Count ? registerPages[registerIndex] : null;

        private void SetRegisterSpread(bool open)
        {
            if (open && !registerSpreadOpen) PlayPageTurn();
            else if (!open && registerSpreadOpen && panel == Panel.Registry) PlayDeskSound(DeskCue.Seal, .15f);
            registerSpreadOpen=open;
            deskRegister?.SetOpen(open);
        }

        private void OpenRegisterPages()
        {
            Member bookmark = CurrentRegisterPage;
            Member current = bookmark != null && registry.Contains(bookmark) ? bookmark :
                bookmark != null ? FindMember(bookmark.actor) : null;
            GuildRank rank = current?.token.rank ?? (registerOpened || registry.Count == 0 ? registerRank : registry[0].token.rank);
            SelectRegisterRank(rank,current);
            registerOpened = true;
        }

        private void SelectRegisterRank(GuildRank rank, Member bookmark = null)
        {
            registerRank = rank;
            registerPages.Clear();
            foreach (Member member in registry)
                if (member.token.rank == rank) registerPages.Add(member);
            SelectRegisterPage(Mathf.Max(0,registerPages.IndexOf(bookmark)));
        }

        private void SelectRegisterPage(int index)
        {
            registerIndex = index;
            registerPerson = -1;
            registerScroll = Vector2.zero;
            if (!cardMatched && heldToken.HasValue) bookFeedback=null;
            registerHistory.Clear();
            Member page = CurrentRegisterPage;
            // Accepted reports already belong to the named party in the saved shift book.
            for (int i = campaignNews.Count - 1; page != null && !page.historical && i >= 0; i--)
            {
                Expedition report = campaignNews[i].report;
                if (report != null && report.visitor.actor == page.actor && report.Credited)
                    registerHistory.Add(report.mission);
            }
            PrintRegisterPage();
        }

        private void PrintRegisterPage()
        {
            Member page = CurrentRegisterPage;
            deskRegister?.Show(registerRank,page?.token.number ?? 0,page==null ? null : RegisterSubject.Portrait,
                page!=null && registerPerson<0 ? RegisterOwner.companions : null,
                page==null ? "" : RegisterField(0),page==null ? "" : RegisterField(1),
                page==null ? "" : RegisterField(2),page==null ? "" : RegisterField(3),registerHistory,page?.historical==true);
        }

        private void RegistryPageKeys()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) TurnRegisterPage(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) TurnRegisterPage(1);
        }

        private Visitor RegisterOwner => visitorById[CurrentRegisterPage.actor.Profile.name];
        private GuildActor RegisterSubject => registerPerson <= 0 ? CurrentRegisterPage.actor : RegisterOwner.companions[registerPerson-1];

        private string RegisterField(int field)
        {
            Member page = CurrentRegisterPage;
            if (registerPerson < 0 && filedForms.TryGetValue(page.actor,out var form) &&
                form.lines != null && field < form.lines.Length && !string.IsNullOrWhiteSpace(form.lines[field]))
                return form.lines[field];
            if (registerPerson < 0 && RegisterOwner.companions.Length > 0)
            {
                if (field == 0) return page.name;
                if (field == 1) return RegisterOwner.role;
                return IntakeAnswer(RegisterOwner,field);
            }
            if (NarrativeWeek && field == 3 && page.historical && page.actor == aldricVisitor?.actor)
                return "Чёрный собор. Не вернулся с последнего поручения. Отчёт отсутствует.";
            AdventurerProfile person = RegisterSubject.Profile;
            return field switch { 0 => registerPerson < 0 ? page.name : person.name, 1 => person.role,
                2 => person.experience, _ => person.caution };
        }

        private static Rect RegisterTab(Rect book,GuildRank rank,bool active)
        {
            int index=(int)GuildRank.S-(int)rank;
            const float step=51;
            return new Rect(book.xMax-5,book.y+27+index*step,active ? 68 : 53,step-5);
        }

        private void DrawRegisterTabs(Rect book, bool enabled)
        {
            const int tabs = (int)GuildRank.S + 1;
            for (int i = 0; i < tabs; i++)
            {
                GuildRank rank = (GuildRank)((int)GuildRank.S-i);
                bool active = registerSpreadOpen && rank == registerRank;
                Rect tab=RegisterTab(book,rank,active);
                Fill(tab,active ? Ivory : (Color)GuildCard.RankColor(rank));
                Stroke(tab,active ? SoftInk : Gold);
                Label(tab,rank.ToString(),center,active ? 25 : 20,active ? Ink : Color.white);
                if (active) Fill(new Rect(tab.xMax-5,tab.y+4,3,tab.height-8),Burgundy);
                Event input=Event.current;
                if (enabled && input.type==EventType.MouseDown && input.button==0 && tab.Contains(paperPointer))
                {
                    input.Use();
                    if (!active) PressRegisterTab(rank);
                }
            }
        }

        private static Rect RegisterPageButtonBounds(Rect book,int direction)
        {
            const float margin=37, width=140;
            return new Rect(direction<0 ? book.x+margin : book.xMax-margin-width,book.yMax-62,width,40);
        }

        private void DrawRegisterPager(Rect book,bool browse)
        {
            Rect previous=RegisterPageButtonBounds(book,-1);
            Rect next=RegisterPageButtonBounds(book,1);
            DrawRegisterPageButton(previous,-1,browse && registerIndex>0);
            DrawRegisterPageButton(next,1,browse && registerIndex+1<registerPages.Count);
            string count=registerPages.Count==0 ? "Ранг "+registerRank : "Лист "+(registerIndex+1)+" из "+registerPages.Count;
            Label(new Rect(previous.xMax+18,previous.y,book.center.x-previous.xMax-48,previous.height),count,caption,16,SoftInk);
        }

        private void DrawRegisterPageButton(Rect box,int direction,bool enabled)
        {
            Event input = Event.current;
            bool hovered=box.Contains(paperPointer);
            if (enabled)
            {
                DrawBoundPanel(box,bindingArt,12);
                if (hovered) Stroke(box,Gold);
            }
            else
            {
                Fill(box,new Color32(225,207,177,255));
                Stroke(box,new Color32(195,171,137,255));
            }
            Color ink=enabled ? Ivory : new Color32(146,124,99,255);
            bool back=direction<0;
            var arrow=new Rect(back ? box.x+10 : box.xMax-40,box.y,30,box.height);
            var word=new Rect(back ? arrow.xMax : box.x+8,box.y,box.width-48,box.height);
            Label(arrow,back ? "←" : "→",center,25,ink);
            Label(word,back ? "Назад" : "Вперёд",center,16,ink);
            if (hovered && input.type==EventType.MouseDown && input.button==0)
            {
                input.Use();
                if (enabled) TurnRegisterPage(direction);
            }
        }

        private static Rect RegisterBounds(float width,float height) =>
            new Rect((width-1088)*.5f,(height-588)*.5f+16,1088,588);

        private Rect RegisterBookBounds(float width,float height,bool checking)
        {
            var spread=RegisterBounds(width,height);
            if (registerSpreadOpen) return spread;
            const float coverWidth=476;
            return new Rect(spread.center.x-coverWidth*.5f-(checking ? 212 : 0),
                spread.y+11,coverWidth,spread.height-22);
        }

        private static Rect RegisterActionRect(Rect bar) => new Rect(bar.xMax-412,bar.y+8,225,36);

        private void DrawRegistry(float width,float height)
        {
            bool checking=CardService;
            bool open=registerSpreadOpen;
            Rect spread=RegisterBounds(width,height);
            Rect book=RegisterBookBounds(width,height,checking);
            var bar=new Rect(spread.x,spread.yMax+8,spread.width,52);
            if(checking && cardPlace==CardPlace.Delivery)
            {
                DrawBoundPanel(bar,bindingArt,18);
                Label(bar,"Посетитель забирает удостоверение",center,17,Ivory);
                return;
            }
            if(checking) CardPointer(width,height,bar);
            Fill(new Rect(0,0,width,height),new Color32(37,20,19,76));
            bool browse=!checking || !cardMatched;
            DrawRegisterTabs(book,browse);
            if (open) DrawRegisterSpread(book);
            else DrawRegisterCover(book);

            if (Event.current.type==EventType.ScrollWheel && Event.current.delta.y>0)
            {
                Event.current.Use();
                StepAwayFromRegister();
                return;
            }
            if (checking)
                registerCardView?.Draw(new Rect(0,0,width,height));
            if (open) DrawRegisterPager(book,browse);
            if (checking)
            {
                DrawRegisterCheck(bar);
            }
            else if (NarrativeWeek && weekCast.compareArchive && AtCounter && IsAldric(visitors[activeVisitor])) DrawArchiveVerification(bar);
            else
            {
                if (Button(new Rect(spread.center.x-98,bar.y+4,196,36),returnToVisitor ? "К разговору" : "Отойти")) LeaveRegister();
                DrawRegisterHand(spread,height);
            }
        }

        private void DrawRegisterCover(Rect book)
        {
            Frame(book,false);
            var design = new Rect(book.x+24,book.y+24,book.width-48,book.height-48);
            Stroke(design,DocumentRule);
            GUI.DrawTexture(new Rect(book.center.x-92,book.y+118,184,181),guildSeal,ScaleMode.ScaleToFit);
            registerCoverTitle ??= MakeStyle(titleFont,TextAnchor.MiddleCenter,false);
            Label(new Rect(design.x,book.y+312,design.width,65),GuildRegisterPrint.CoverTitle,registerCoverTitle,48,Ivory);
            Label(new Rect(design.x,book.y+370,design.width,52),GuildRegisterPrint.CoverSubtitle,registerCoverTitle,32,Ivory);
        }

        private void DrawRegisterSpread(Rect book)
        {
            Frame(book,true);
            float spine = book.center.x;
            Fill(new Rect(spine-10,book.y+10,20,book.height-20),new Color32(99,58,28,17));
            Fill(new Rect(spine-4,book.y+9,8,book.height-18),new Color32(99,58,28,26));
            Fill(new Rect(spine,book.y+8,1,book.height-16),DocumentRule);
            float x = book.x+37, y = book.y, leaf = book.width*.5f-74;
            GUI.DrawTexture(new Rect(x,y+19,46,46),guildSeal,ScaleMode.ScaleToFit);
            Label(new Rect(x+57,y+15,leaf-57,20),Title.ToUpperInvariant(),caption,13,SoftInk);
            Label(new Rect(x+55,y+31,leaf-55,40),"Книга учёта",heading,32,Ink);
            Fill(new Rect(x,y+76,leaf,1),DocumentRule);
            if (CurrentRegisterPage == null)
                DrawEmptyRank(new Rect(x,y+170,leaf,150));
            else
            {
                DrawRegisterIdentity(new Rect(x,y+85,leaf,110));
                DrawRegisterProgress(new Rect(x,y+199,leaf,55));
                Visitor owner = RegisterOwner;
                if (owner.companions.Length > 0)
                {
                    int n = owner.companions.Length+2;
                    float step = (leaf+5)/n;
                    for (int i=-1;i<=owner.companions.Length;i++)
                    {
                        string name = i<0 ? "Отряд" : i==0 ? owner.actor.Profile.name : owner.companions[i-1].Profile.name;
                        if (Choice(new Rect(x+(i+1)*step,y+259,step-5,29),name,registerPerson==i) && registerPerson!=i)
                        {
                            registerPerson=i;
                            registerScroll=Vector2.zero;
                            PrintRegisterPage();
                        }
                    }
                }
                else
                {
                    Label(new Rect(x,y+256,79,30),"Навыки",heading,21,Ink);
                    Label(new Rect(x+82,y+256,leaf-82,30),GuildMission.TalentNames(owner.actor.Profile.talents),body,17,SoftInk);
                }
                DrawRegisterStats(new Rect(x,y+291,leaf,217));
                DrawRegisterNotes(new Rect(spine+38,y+29,leaf,479));
            }
            Fill(new Rect(x,y+516,leaf,1),DocumentRule);
            Fill(new Rect(spine+38,y+516,leaf,1),DocumentRule);
        }

        private void DrawRegisterCheck(Rect bar)
        {
            bool raised=cardPlace==CardPlace.Hand;
            DrawBoundPanel(bar,bindingArt,18);
            if (Button(new Rect(bar.x+10,bar.y+8,225,36),raised ? "Спрятать карточку" : "Поднять карточку  ·  ПКМ"))
                ToggleRegisterCard();
            string hint=!registerSpreadOpen ? "Откройте закладку ранга с удостоверения." :
                cardMatched && !raised ? "Сверено. Подними карточку, чтобы вернуть её." :
                bookFeedback ?? (raised ? "Сверь имя, номер и ранг.   Tab · Оборот" : "Открой закладку ранга с удостоверения.");
            Label(new Rect(bar.x+252,bar.y+4,411,44),hint,caption,15,Ivory);
            Rect action=RegisterActionRect(bar);
            if (cardMatched)
            {
                if (ActionButton(action,"Вернуть владельцу  ·  Enter",CanDeliver,SignedGreen)) StartDelivery();
            }
            else if (CheckingFangCard)
            {
                if (ActionButton(action,"Найти владельца в разделе",CanSearchFangRegister)) SearchFangRegister();
            }
            else if (registerSpreadOpen && raised && heldToken.HasValue && !NameMatches(heldToken.Value.name,visitors[activeVisitor].name) &&
                CurrentRegisterPage?.actor==visitors[activeVisitor].actor && !string.IsNullOrEmpty(bookFeedback))
            {
                if (Button(action,NameOnApplication(CurrentRegisterPage.actor)==null ? "Перевыпустить по реестру" : "Исправить имя в заявлении"))
                    ReviewCardName(CardPurpose.Replacement);
            }
            else if (ActionButton(action,"Сверить с этой записью",registerSpreadOpen && raised && CurrentRegisterPage!=null))
                CheckToken(CurrentRegisterPage);
            if (Button(new Rect(bar.xMax-175,bar.y+8,164,36),"К разговору")) LeaveRegister();
        }

        private void DrawEmptyRank(Rect area) =>
            Label(area,"В разделе ранга "+registerRank+" пока нет записей.",body,20,SoftInk);

        private AdventurerStats RegisterStats => registerPerson < 0
            ? StatsOnRecord(RegisterOwner, PartyStats(RegisterOwner))
            : RegisterSubject.Profile.stats;

        private bool CollectiveRegisterPage => registerPerson < 0 && RegisterOwner.companions.Length > 0;

        private void DrawRegisterProgress(Rect area)
        {
            Member page = CurrentRegisterPage;
            GuildRank rank = page.token.rank;
            if (page.historical)
            {
                Label(area, "Архивная запись", heading, 22, SoftInk);
                return;
            }
            GuildActor actor = RegisterSubject;
            int experience = CareerExperience(actor, rank);
            int level = 1 + experience / ExperiencePerLevel;
            int low = level, high = level, rankPoints = actor.RankExperience;
            if (CollectiveRegisterPage)
            {
                foreach (GuildActor companion in RegisterOwner.companions)
                {
                    if (deceased.Contains(companion)) continue;
                    int other = 1 + CareerExperience(companion, rank) / ExperiencePerLevel;
                    low = Mathf.Min(low, other);
                    high = Mathf.Max(high, other);
                    rankPoints = Mathf.Min(rankPoints, companion.RankExperience);
                }
            }
            float split = area.x + area.width * .46f;
            Label(new Rect(area.x,area.y,split-area.x,25),
                low == high ? "Уровень " + low : "Уровни " + low + "–" + high, heading, 22, Ink);
            string detail = CollectiveRegisterPage ? "Участники отряда" : experience % ExperiencePerLevel + " / " + ExperiencePerLevel + " опыта";
            Label(new Rect(area.x,area.y+25,split-area.x,21),detail,caption,15,SoftInk);
            var title = new Rect(split,area.y,area.xMax-split,25);
            if (rank == GuildRank.S || FixedStoryRank(page.actor))
            {
                Label(title,rank == GuildRank.S ? "Высший ранг S" : "Ранг " + rank,heading,22,Ink);
                if (rank != GuildRank.S)
                    Label(new Rect(split,area.y+25,title.width,21),"Ранг закреплён",caption,15,SoftInk);
                return;
            }
            int need = PromotionExperience(rank);
            Label(title,"До ранга " + (rank + 1),heading,22,Ink);
            Label(new Rect(split,area.y+25,title.width,21),rankPoints + " / " + need + " опыта",caption,15,SoftInk);
            var track = new Rect(split,area.yMax-5,title.width,4);
            Fill(track,new Color32(208,177,131,255));
            track.width *= Mathf.Clamp01((float)rankPoints / need);
            Fill(track,rankPoints >= need ? Moss : Burgundy);
        }

        private bool TryTrainRegisterStat(int axis)
        {
            if (panel != Panel.Registry || !registerSpreadOpen || CurrentRegisterPage == null ||
                CurrentRegisterPage.historical || CollectiveRegisterPage || CardService || axis < 0 || axis >= AdventurerStats.Count)
                return false;
            GuildActor actor = RegisterSubject;
            if (deceased.Contains(actor) || (actor.TrainingPoints <= 0 && guildStudyBooks <= 0) || !actor.Profile.stats.TryImprove(axis, out _)) return false;
            if (actor.TrainingPoints > 0) actor.TrainingPoints--;
            else guildStudyBooks--;
            return true;
        }

        private void DrawRegisterStats(Rect area)
        {
            Label(new Rect(area.x,area.y,180,27),"Характеристики",heading,22,Ink);
            GuildActor actor = RegisterSubject;
            bool train = !CurrentRegisterPage.historical && !CollectiveRegisterPage && !deceased.Contains(actor) && !CardService && (actor.TrainingPoints > 0 || guildStudyBooks > 0);
            if (train)
            {
                string available = actor.TrainingPoints > 0 ? "Очки развития  ·  " + actor.TrainingPoints : "Изучить книгу  ·  " + guildStudyBooks;
                if (actor.TrainingPoints > 0 && guildStudyBooks > 0) available += "   ·   Книги " + guildStudyBooks;
                Label(new Rect(area.x+190,area.y,area.width-190,27),available,caption,16,Moss);
            }
            Fill(new Rect(area.x,area.y+28,area.width,1),DocumentRule);
            Vector2 plot = new Vector2(area.center.x,area.y+122);
            AdventurerStats stats = RegisterStats;
            DrawRadarTexture(plot,.67f,stats,default,1,0);
            for (int i=0; i<AdventurerStats.Count; i++)
            {
                Vector2 axis = GuildMission.Axis(i);
                bool vertical = i == 0 || i == 3;
                float x = vertical ? plot.x-76 : axis.x > 0 ? plot.x+76 : plot.x-228;
                float y = vertical ? (i==0 ? plot.y-94 : plot.y+75) : plot.y-axis.y*70-12;
                var row = new Rect(x,y,152,23);
                bool improve = train && actor.Profile.stats.Value(i) < AdventurerStats.Maximum;
                Label(new Rect(row.x,row.y,row.width-(improve ? 28 : 0),row.height),
                    AdventurerStats.Label(i) + "  " + stats.Value(i),center,15,Ink);
                if (!improve) continue;
                var plus = new Rect(row.xMax-26,row.y,24,row.height);
                bool hover = plus.Contains(paperPointer);
                Fill(plus,hover ? Moss : Burgundy);
                Stroke(plus,Gold);
                Label(plus,"+",center,19,Ivory);
                Event input = Event.current;
                if (hover && input.type == EventType.MouseDown && input.button == 0)
                {
                    input.Use();
                    TryTrainRegisterStat(i);
                }
            }
        }

        private void DrawRegisterIdentity(Rect area)
        {
            Member page = CurrentRegisterPage;
            var portrait = new Rect(area.x,area.y,87,109);
            DrawBoundPanel(portrait,bindingArt,17);
            var photo = new Rect(portrait.x+5,portrait.y+5,portrait.width-10,portrait.height-10);
            Fill(photo,new Color32(127,91,66,255));
            if (registerPerson<0 && RegisterOwner.companions.Length==2)
            {
                var party=RegisterOwner;
                DrawPortrait(new Rect(photo.x+photo.width*.41f,photo.y+photo.height*.16f,photo.width*.58f,photo.height*.82f),party.companions[1].Portrait,.42f);
                DrawPortrait(new Rect(photo.x,photo.y+photo.height*.14f,photo.width*.62f,photo.height*.84f),party.actor.Portrait,.42f);
                DrawPortrait(new Rect(photo.x+photo.width*.39f,photo.y+photo.height*.015f,photo.width*.23f,photo.height*.25f),party.companions[0].Portrait,.71f);
            }
            else DrawPortrait(photo,RegisterSubject.Portrait,.40f);
            Stroke(photo,Gold);
            float x = portrait.xMax+14, w = area.xMax-x;
            string id = "№ " + page.token.number + "  ·  Ранг " + page.token.rank;
            if (page.historical) id += "  ·  Не вернулся";
            else if (deceased.Contains(RegisterSubject)) id += "  ·  Запись закрыта";
            Label(new Rect(x,area.y,w,22),id,caption,16,Burgundy);
            registerNameStyle ??= MakeStyle(titleFont,TextAnchor.MiddleLeft,true);
            registerNameStyle.richText = false;
            var name = new GUIContent(RegisterField(0));
            var title = new Rect(x,area.y+20,w,43);
            registerNameStyle.fontSize = 31;
            while (registerNameStyle.fontSize > 13 && registerNameStyle.CalcHeight(name,w) > title.height)
                registerNameStyle.fontSize--;
            Label(title,name.text,registerNameStyle,registerNameStyle.fontSize,Ink);
            bool differentName=registerPerson<0 && !NameMatches(name.text,page.name);
            Label(new Rect(x,title.yMax,w,differentName ? 27 : 43),RegisterField(1),body,17,SoftInk);
            if (differentName)
                Label(new Rect(x,area.yMax-20,w,20),"Имя для сверки  ·  "+page.name,caption,14,Burgundy);
        }

        private void DrawRegisterNotes(Rect area)
        {
            bool historical = CurrentRegisterPage.historical;
            float gutter=19,w=area.width-gutter-2;
            const int size=18, titleSize=25;
            string strength=RegisterField(2), weakness=RegisterField(3);
            body.fontSize=size;
            float strengthH=body.CalcHeight(new GUIContent(strength),w)+4;
            float weaknessH=body.CalcHeight(new GUIContent(weakness),w)+4;
            const float rowH=33, headingH=30;
            float second=headingH+strengthH+12, jobs=second+headingH+weaknessH+12;
            float listY=jobs+headingH+2;
            float h=historical ? jobs : listY+Mathf.Max(1,registerHistory.Count)*rowH+5;
            registerScroll=GUI.BeginScrollView(area,registerScroll,new Rect(0,0,w,Mathf.Max(h,area.height)));
            Label(new Rect(0,0,w,headingH),"Сильные стороны",heading,titleSize,Moss);
            Label(new Rect(0,headingH,w,strengthH),strength,body,size,Ink);
            Fill(new Rect(0,second-6,w,1),DocumentRule);
            Label(new Rect(0,second,w,headingH),historical ? "Последняя запись" : "Слабые стороны",heading,titleSize,Burgundy);
            Label(new Rect(0,second+headingH,w,weaknessH),weakness,body,size,Ink);
            if (historical)
            {
                GUI.EndScrollView();
                return;
            }
            Fill(new Rect(0,jobs-6,w,1),DocumentRule);
            string history=RegisterOwner.companions.Length>0 ? "Выполнено отрядом" : "Выполненные поручения";
            Label(new Rect(0,jobs,w,headingH),history+"  ·  "+registerHistory.Count,heading,titleSize,Ink);
            if (registerHistory.Count==0)
                Label(new Rect(0,listY,w,rowH),"Зачтённых поручений пока нет.",caption,size,SoftInk);
            for (int i=0;i<registerHistory.Count;i++)
            {
                GuildMission mission=registerHistory[i];
                float top=listY+i*rowH;
                DrawRank(new Rect(1,top+4,23,23),mission.rank,14);
                Label(new Rect(36,top,w-38,rowH-1),mission.title,caption,size,Ink);
                Fill(new Rect(0,top+rowH-1,w,1),DocumentRule);
            }
            GUI.EndScrollView();
        }
    }
}
