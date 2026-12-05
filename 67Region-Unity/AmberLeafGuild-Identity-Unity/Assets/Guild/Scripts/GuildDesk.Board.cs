using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum BoardFilter { All, Covered, Safe }
        private static readonly string[] BoardTabs = { "Все", "100% успеха", "Без угрозы" };
        private static readonly float[] TabEdges = { 0, 64, 197, 320 };
        private BoardFilter boardFilter;
        private AdventurerStats boardStats;
        private readonly List<GuildMission> boardRows = new List<GuildMission>();
        private readonly Dictionary<GuildMission,GuildMission.Odds> boardOdds = new Dictionary<GuildMission,GuildMission.Odds>();
        private bool visitorPaperOnDesk, visitorTakingPaper;
        private float visitorPaperBegan;
        private Vector3 OrderAtGuest => guestSpot.position + new Vector3(.15f, 1.245f, 1.39f);
        private Vector3 OrderAtClerk => guestSpot.position + new Vector3(.16f, 1.249f, 1.97f);

        private void ShowVisitorOrder(GuildMission mission, bool taking)
        {
            visitorPaperBegan = Time.unscaledTime;
            visitorPaperOnDesk = true;
            visitorTakingPaper = taking;
            if (taking) PlayPaperLift();
            else PlayPaperPlace();
            missionOffice.ShowInHand(mission, new Pose(taking ? OrderAtClerk : OrderAtGuest, Quaternion.Euler(0, 164, 0)));
            missionOffice.held.localScale = Vector3.one * .67f;
        }

        private void PoseVisitorOrder()
        {
            if (!visitorPaperOnDesk) return;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - visitorPaperBegan) / .57f));
            float desk = visitorTakingPaper ? 1 - t : t;
            missionOffice.held.SetPositionAndRotation(Vector3.Lerp(OrderAtGuest, OrderAtClerk, desk), Quaternion.Euler(0, 164 + 9 * t, 0));
            if (visitorTakingPaper && t >= 1) HideVisitorOrder();
        }

        private void HideVisitorOrder()
        {
            if (!visitorPaperOnDesk) return;
            visitorPaperOnDesk = false;
            missionOffice.held.gameObject.SetActive(false);
        }

        private void StepBoardSelection(int direction)
        {
            if (boardRows.Count == 0) return;
            int index = Mathf.Clamp(boardRows.IndexOf(selectedMission) + direction, 0, boardRows.Count - 1);
            PickBoardRow(index);
        }

        private void PickBoardRow(int index)
        {
            if (selectedMission != boardRows[index]) selectedSupply = Supply.None;
            selectedMission = boardRows[index];
            float top = index * 48;
            missionScroll.y = Mathf.Clamp(missionScroll.y, Mathf.Max(0, top + 44 - 322), top);
        }

        private void FilterBoard(BoardFilter filter)
        {
            boardFilter = filter;
            boardRows.Clear();
            foreach (GuildMission m in offers)
            {
                if (filter == BoardFilter.Covered && boardOdds[m].Coverage < 1) continue;
                if (filter == BoardFilter.Safe && m.canKill) continue;
                boardRows.Add(m);
            }
            if (selectedMission == null || !boardRows.Contains(selectedMission))
            {
                selectedMission = boardRows.Count > 0 ? boardRows[0] : null;
                selectedSupply = Supply.None;
            }
            missionScroll = Vector2.zero;
        }

        private void DrawMissions(float width, float height)
        {
            Visitor visitor = visitors[activeVisitor];
            bool aldric = IsAldric(visitor) && (!NarrativeWeek || !NarrativeAldricVerified);
            var box = new Rect((width-1284)/2,(height-664)/2,1284,664);
            Fill(new Rect(0,0,width,height),new Color32(36,17,23,68));
            Frame(box,true);
            float x=box.x, y=box.y;
            var banner = new Rect(x+13,y+13,1258,76);
            DrawBoundPanel(banner,bindingArt,25);
            GUI.DrawTexture(new Rect(x+26,y+23,54,54),guildSeal,ScaleMode.ScaleToFit);
            Label(new Rect(x+91,y+23,321,52),"Доска поручений",heading,37,Ivory);
            string qualification = aldric ? "Заявленный ранг " + CommissionRank(visitor) + "    ·    Удостоверения нет" :
                "Ранг " + CommissionRank(visitor) + "    ·    " + GuildMission.TalentNames(PartyTalents(visitor));
            Label(new Rect(x+418,y+26,757,42),visitor.name+"    ·    "+qualification,caption,17,Gold);
            DrawSubpanelClose(box,Panel.Visitor);
            DrawBoardRows(box);
            Fill(new Rect(x+364,y+105,1,486),DocumentRule);
            Fill(new Rect(x+883,y+105,1,486),DocumentRule);
            GuildMission m=selectedMission;
            if (m!=null)
            {
                string contract = NarrativeContractLabel(m);
                Label(new Rect(x+387,y+107,477,24),contract == null ? m.client : contract + "   ·   " + m.client,caption,16,Burgundy);
                Label(new Rect(x+386,y+136,485,47),m.title,heading,30,Ink);
                Label(new Rect(x+388,y+193,468,83),"«"+m.brief+"»",body,17,Ink);
                Supply supply = SupplyFor(m);
                DrawMissionRadar(new Vector2(x+624,y+410),WithSupply(boardStats,supply),m);
                Diamond(x+425,y+570,8,GuildMissionRadar.Present);
                string legend = aldric ? "Оценка навыков" : supply > Supply.RescueKit ? "Реестр + снаряжение" : "По записи в реестре";
                Label(new Rect(x+439,y+553,190,34),legend,caption,15,Ink);
                Diamond(x+643,y+570,8,GuildMissionRadar.Required);
                Label(new Rect(x+657,y+553,198,34),"Нужно по заданию",caption,15,Ink);
                DrawCommissionTerms(box,visitor,m);
            }
            else
                Label(new Rect(x+395,y+212,452,115), offers.Count == 0
                    ? "На доске нет доступных поручений для этого авантюриста."
                    : "По этому фильтру поручений нет.", body,21,SoftInk);
            Fill(new Rect(x+26,y+602,1232,1),DocumentRule);
            if (Button(new Rect(x+26,y+615,143,34),"Назад")) SetPanel(Panel.Visitor);
            if (Button(new Rect(x+180,y+615,164,34),"Без поручения"))
            {
                if (aldric && !NarrativeWeek) { DeclineAldric(); SetPanel(Panel.Visitor); }
                else DismissWithoutMission();
                return;
            }
            if (m != null)
            {
                Label(new Rect(x+385,y+605,505,25), $"За выполнение  {m.fee} з.  ·  {MissionExperience(m.rank)} опыта", caption, 16, Ink);
                string recipient = visitor.companions.Length == 0 ? "Авантюристу" : "Отряду";
                Label(new Rect(x+385,y+630,505,24), NarrativeQuestNumber(m) == 1 ? "8 з. в счёт регистрации" :
                    NarrativeQuestNumber(m) == 23 && IsEscortLead(visitor.actor.Profile.name) && visitor.actor.Profile.name != "Варден"
                    ? "Награду вернуть приюту" : $"{recipient} {m.AdventurerShare} з.  ·  Гильдии {m.GuildShare} з.", caption, 15, SoftInk);
                bool needsParty = m.proof.stamp == VeyraTower && !CanSendTowerParty(visitor, m);
                bool needsNyxa = NyxaCase(m) && !IsNyxa(visitor);
                string action = NarrativeWeek ? "Предложить поручение  ·  Enter" : aldric ? "Выдать без удостоверения  ·  Enter" : needsParty ? "Нужен отряд со всеми навыками" :
                    needsNyxa ? "Личное поручение Никсы" : m.rank > CommissionRank(visitor) ? "Обсудить поручение  ·  Enter" :
                    IsNyxa(visitor) ? "Предложить Никсе  ·  Enter" :
                    IsBob(visitor) ? "Предложить Бобу  ·  Enter" : IsVeyra(visitor) ? "Предложить Вейре  ·  Enter" : "Выдать поручение  ·  Enter";
                if (ActionButton(new Rect(x+908,y+610,346,40),action,!needsParty && !needsNyxa,SignedGreen)) DispatchSelected();
            }
        }

        private void DrawBoardRows(Rect box)
        {
            float x=box.x+26, y=box.y;
            for (int i=0;i<3;i++)
                if (Choice(new Rect(x+TabEdges[i],y+112,TabEdges[i+1]-TabEdges[i]-4,33),BoardTabs[i],(int)boardFilter==i))
                    FilterBoard((BoardFilter)i);
            var list=new Rect(x,y+160,321,322);
            missionScroll=GUI.BeginScrollView(list,missionScroll,new Rect(0,0,298,Mathf.Max(list.height,boardRows.Count*48)));
            for (int i=0;i<boardRows.Count;i++)
            {
                GuildMission m=boardRows[i];
                var row=new Rect(0,i*48,297,44);
                bool selected=m==selectedMission;
                if (selected)
                {
                    DrawBoundPanel(row,bindingArt,12);
                    Fill(new Rect(0,row.y+2,3,40),Gold);
                }
                else Fill(row,new Color32(206,170,120,108));
                DrawRank(new Rect(7,row.y+9,25,25),m.rank,15);
                Label(new Rect(40,row.y+1,249,23),m.title,caption,15,selected ? Ivory : Ink);
                string line=GuildMission.Odds.Percent(boardOdds[m].SuccessTenths)+" успеха   ·   "+(m.canKill ? "угроза жизни" : "без угрозы жизни");
                Label(new Rect(40,row.y+23,249,18),line,caption,12,selected ? Gold : (m.canKill ? Burgundy : SoftInk));
                if(GUI.Button(row,GUIContent.none,GUIStyle.none) && !selected)
                {
                    PickBoardRow(i);
                }
            }
            GUI.EndScrollView();
            Fill(new Rect(x,y+499,319,1),DocumentRule);
            Label(new Rect(x,y+506,320,26),"В кассе гильдии   "+reserve+" з.",caption,16,Ink);
            DrawMissionSupply(x,y);
        }

        private void DrawMissionSupply(float x, float y)
        {
            bool canChoose = false;
            for (int i = 1; i < supplyStock.Length; i++) canChoose |= CanPackSupply(selectedMission,(Supply)i);
            Supply supply = SupplyFor(selectedMission);
            var slot = new Rect(x + 38, y + 540, 243, 33);
            Fill(slot, new Color32(203,164,108,87));
            Stroke(slot, DocumentRule);
            string label = supply == Supply.None ? "Без снаряжения" : SupplyName(supply);
            Label(slot,label,center,16,Ink);
            if (ActionButton(new Rect(x,y+540,34,33),"‹",canChoose)) CycleMissionSupply(-1);
            if (ActionButton(new Rect(x+285,y+540,34,33),"›",canChoose)) CycleMissionSupply(1);
            string effect = supply switch
            {
                Supply.RescueKit when SupplyCount(supply) == 0 => $"Риск гибели ×½   ·   {KitPrice} з.",
                Supply.RescueKit => $"Риск гибели ×½   ·   в запасе {SupplyCount(supply)}",
                Supply.Lantern => $"Внимание +1   ·   в запасе {SupplyCount(supply)}",
                Supply.Cloak => $"Стойкость +1   ·   в запасе {SupplyCount(supply)}",
                Supply.Elixir => $"Магия +1   ·   в запасе {SupplyCount(supply)}",
                _ => canChoose ? "Выбери один предмет для поручения." : "Снаряжение можно купить в магазине."
            };
            Label(new Rect(x,y+576,325,22),effect,caption,14,SoftInk);
        }

        private void CycleMissionSupply(int direction)
        {
            int index = (int)SupplyFor(selectedMission);
            do index = (index + direction + supplyStock.Length) % supplyStock.Length;
            while (!CanPackSupply(selectedMission,(Supply)index));
            selectedSupply = (Supply)index;
        }

        private void DrawCommissionTerms(Rect box, Visitor visitor, GuildMission m)
        {
            float x=box.x+906,y=box.y;
            Label(new Rect(x,y+105,347,34),"Что принести",heading,25,Ink);
            Label(new Rect(x,y+148,340,65),m.ReturnInstructions,body,17,Ink);
            Fill(new Rect(x,y+221,346,1),DocumentRule);
            float row=y+240;
            Talent talents=PartyTalents(visitor);
            DrawTalentMatch(x,ref row,m.required & talents,"Есть",Moss);
            DrawTalentMatch(x,ref row,m.MissingTalents(talents),m.needsAnyTalent ? "Нужен" : "Нужны",Burgundy,m.needsAnyTalent);
            string remark = BoardRemark(visitor, m, out GuildActor speaker);
            remark = HeardSpeech(speaker.Profile.name, remark);
            Label(new Rect(x,y+300,342,29),speaker.DisplayName,heading,22,Ink);
            bool askFamily = NarrativeWeek && NarrativeQuestNumber(m) == 58 && IsAldric(visitor) && !WeekDialogueFlag("aldric_family_asked");
            if (VoiceDialogue(speaker.Profile.name, remark))
                Label(new Rect(x,y+336,343,askFamily ? 70 : 107),"«"+remark+"»",body,17,SoftInk);
            if (askFamily && Button(new Rect(x,y+407,343,34),"Спросить о семье Вальдов.") && BeginWeekInterlude("family", visitor))
            {
                SetPanel(Panel.Visitor);
                return;
            }
            GuildMission.Odds odds=Estimate(visitor,m,boardStats,SupplyFor(m));
            var chance=new Rect(x,y+453,346,62);
            DrawBoundPanel(chance,bindingArt,19);
            Label(new Rect(x+17,chance.y+10,198,40),IsAldric(visitor) && (!NarrativeWeek || !NarrativeAldricVerified) ? "Прогноз задания" : "Прогноз реестра",caption,18,Gold);
            Label(new Rect(x+212,chance.y+4,122,51),GuildMission.Odds.Percent(odds.SuccessTenths),heading,36,Ivory);
            Label(new Rect(x,y+530,163,33),"Провал   "+GuildMission.Odds.Percent(odds.FailureTenths),caption,17,Ink);
            Label(new Rect(x+172,y+530,173,33),"Гибель   "+GuildMission.Odds.Percent(odds.DeathTenths),caption,17,odds.DeathTenths>0?Burgundy:Ink);
        }

        private string BoardRemark(Visitor visitor, GuildMission mission, out GuildActor speaker)
        {
            speaker = visitor.actor;
            if (NarrativeWeek)
            {
                string refusal = WeekDecline(visitor, mission, SupplyFor(mission), null);
                WeekReaction reaction = WeekReactionFor(visitor, mission, refusal != null);
                if (reaction != null && (refusal == null || reaction.text == refusal))
                {
                    speaker = WeekSpeaker(reaction.speaker, visitor.actor);
                    return reaction.text;
                }
                return refusal ?? CastJobSpeech(visitor, mission)?.remark ?? "Давайте посмотрим, какая работа нужна заказчику.";
            }
            if (IsBob(visitor)) return BobAccepts(mission) ? "Есть что прибрать? Боб берётся." : GuildSlime.Refusal;
            if (IsVeyra(visitor)) return VeyraRemark(mission);
            if (IsNyxa(visitor)) return NyxaRemark(visitor, mission);
            if (IsAldric(visitor)) return "Давно не разминал кости. Если подпишешь наряд, я заберу его сейчас.";
            foreach (GuildActor companion in visitor.companions)
                if (deceased.Contains(companion)) return "Нас стало меньше. Давай ещё раз сверим, кто прикроет проход и кто прочтёт знаки.";
            // The specialist giving the advice owns both the voice and the line on screen.
            foreach (GuildActor companion in visitor.companions)
            {
                if ((mission.required & Talent.Runes) != 0 && companion.Profile.name == "Ная")
                {
                    speaker = companion;
                    return "Дай взглянуть на знаки. Вот этот штрих стёрся. Я возьму кальку и сниму оттиск на месте.";
                }
                if ((mission.required & Talent.Runes) == 0 && (mission.required & (Talent.Flight | Talent.Trail)) != 0 && companion.Profile.name == "Лиэль")
                {
                    speaker = companion;
                    return "Я слетаю на разведку. С высоты тропу лучше видно. Бруна узнает мой свист, даже если мы разминёмся.";
                }
            }
            bool peril = mission.canKill;
            int contract = mission.proof.stamp;
            return visitor.actor.Profile.name switch
            {
                "Тим" when contract == 0 => "Это может быть та самая дверь. Возьму мел и отмечу, в какую сторону она открывается.",
                "Тим" => peril ? "Бежать я умею. А если на тропе придётся остановиться и драться, мне понадобится помощь." : "Я быстро сбегаю и всё запишу. Только дай карандаш покороче, длинный упирается в карман.",
                "Бруна" => peril ? "Лиэль первой осмотрит путь. Если ей придётся сложить крылья, вперёд пойду я." : "Я подержу, Ная разберётся с бумагами, Лиэль посмотрит сверху. Все трое в деле.",
                "Варден" when contract == 6 => "Я служил с этим дозором. Эльде лучше вручить письмо лично.",
                "Варден" => peril ? "Дайте схему отхода. Доспехи выдержат удар, но людей ещё надо вывести." : "Дорогу знаю. Если к моему возвращению сменится дежурный, оставьте запись в книге.",
                "Аурен" when contract == 1 => "Грета привязывает ключ к синему шнурку. С него и начну расспросы.",
                "Аурен" => peril ? "Щит возьму. Ещё оставлю у тебя имена тех, кто пойдёт рядом со мной." : "Сначала поговорю с заказчиком. Люди часто стесняются написать, что именно потеряли.",
                "Руна" when contract == 4 => "Три звезды? Уже придумала третью. Она раскроется прямо над часами!",
                "Руна" => peril ? "На открытом месте я справлюсь. Если нас прижмут под крышей, посох придётся убрать." : "Обещаю сначала прочитать поручение до конца. Даже мелкие строчки про огонь.",
                "Мира" when contract == 2 => "У дальнего фонаря тропа раздваивается. Проверю оба рукава, иначе последний воз свернёт в овраг.",
                "Мира" => peril ? "Возьму длинную верёвку. После дождя старой отметке на тропе верить нельзя." : "Покажи имя заказчика. Я отмечу в карте, у кого потом брать расписку.",
                "Бран" when contract == 3 => "Если с одного берега звон слышно, а с другого глухо, сперва погляжу на подвес.",
                "Бран" => peril ? "Только бы дали время поставить подпорку. На живом весу я ничего разбирать не стану." : "Положу в сумку щуп и мел. Удобнее сразу пометить, что уже осмотрел.",
                "Селин" when contract == 5 => "Если руна зовёт по имени, велите людям заткнуть уши. Имя я для отчёта перепишу сама.",
                "Селин" => peril ? "Оставлю знак у входа. Если он изменится, разворачиваемся и возвращаемся к стойке." : "Возьму чистую кальку. Что бы мы там ни нашли, в книге останется точный след.",
                _ => visitor.request
            };
        }

    }
}
