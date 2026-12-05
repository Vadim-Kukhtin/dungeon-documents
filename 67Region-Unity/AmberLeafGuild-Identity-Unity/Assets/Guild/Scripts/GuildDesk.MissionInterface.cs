using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly Color MissingStat = new Color32(126, 40, 37, 255);
        private static readonly Color MissingStatBackground = new Color32(167, 65, 51, 48);
        private const float PracticeRowHeight = 24;
        private const float CampaignRowHeight = 37;
        private GuildMissionRadar missionRadar;

        private void OnDestroy()
        {
            focusOutline?.Dispose();
            missionOffice?.Dispose();
            ClearLoosePapers();
            paperThrow?.Dispose();
            throwGrip?.Dispose();
            ReleaseProofTable();
            cardGrip?.Dispose();
            registerCardView?.Dispose();
            deskRegister?.Dispose();
            applicationPage?.Dispose();
            formMarks?.Dispose();
            markStroke?.Dispose();
            hatchInk?.Dispose();
            foreach (var material in instrumentMetals.Values) Destroy(material);
            if (idlePinMesh) Destroy(idlePinMesh);
            applicationAutograph?.Ink.Dispose();
            ledgerAutograph?.Ink.Dispose();
            if (identity != null) Destroy(identity.gameObject);
            signaturePaper?.Dispose();
            ledgerCancellationInk?.Dispose();
            foreach (var preview in ledgerSignatures) preview.surface?.Dispose();
            autographs.Dispose();
            penAlphabet?.Dispose();
            if (writingPaper != null) Destroy(writingPaper);
            missionRadar?.Dispose();
            clipCipherSphere?.Dispose();
            if (outcomeDot != null) Destroy(outcomeDot);
        }

        private static readonly string[] ProfileQuestions = { "Что привело тебя сюда?", "Что у тебя получается?", "Чего стоит опасаться?" };

        private void DrawProfile(float width, float height)
        {
            Visitor visitor = visitors[activeVisitor];
            GuildActor speaker = profileSpeaker == 0 ? visitor.actor : visitor.companions[profileSpeaker - 1];
            AdventurerProfile person = speaker.Profile;
            bool veyra = IsVeyra(visitor);
            bool nyxa = IsNyxa(visitor);
            string answer = veyra && veyraProfileNote != null ? veyraProfileNote :
                nyxa && nyxaProfileNote != null ? nyxaProfileNote :
                profileTopic == 0 ? person.history :
                CastPersonalLine(speaker, profileTopic + 1) ?? (profileTopic == 1 ? person.experience : person.caution);
            bool group = visitor.companions.Length > 0;
            Rect box = NovelBounds(width,height);
            DrawNovelLine(box,speaker,answer);
            DrawNovelReader(box);

            if (ChoicesReady)
            {
                int count=ProfileQuestions.Length;
                foreach (var other in visitor.companions)
                    if (!deceased.Contains(other)) count++;
                bool listen = veyra && !veyraHeard && veyraProfileNote == null && profileTopic == 0;
                bool sign = veyra && VeyraSignReady;
                bool nyxaArchive = nyxa && NyxaArchiveReady;
                bool chooseFile = nyxaArchive && nyxaProfileNote != null;
                if (listen) count++;
                if (sign) count++;
                if (nyxaArchive) count += chooseFile ? 2 : 1;
                BeginReplies(box,count);
                if (Reply(box,0,"Вернуться к делу.")) { SetPanel(Panel.Visitor); return; }
                int row=1;
                if (chooseFile)
                {
                    if (Reply(box,row++,"Открыть дело 43 К.")) { CheckNyxaArchive(true); return; }
                    if (Reply(box,row++,"Открыть дело 34 К.")) { CheckNyxaArchive(false); return; }
                }
                else if (nyxaArchive && Reply(box,row++,"Сверить номер с архивом."))
                {
                    nyxaProfileNote = NyxaArchiveRequest;
                    return;
                }
                if (sign && Reply(box,row++,veyraProfileNote == VeyraSign ? "Сопоставить знак с донесениями." : "Посмотреть знак в донесениях."))
                {
                    if (veyraProfileNote == VeyraSign) CompareVeyraReports();
                    else veyraProfileNote = VeyraSign;
                    return;
                }
                if (listen && Reply(box,row++,"Здесь судят по поступкам."))
                {
                    veyraHeard = true;
                    veyraProfileNote = "Звучит непривычно. Спасибо. Если найду ещё один такой знак, принесу тебе.";
                    return;
                }
                for (int i=0;i<ProfileQuestions.Length;i++)
                {
                    if(i==profileTopic) continue;
                    if(Reply(box,row++,ProfileQuestions[i])) { profileTopic=i; veyraProfileNote=nyxaProfileNote=null; return; }
                }
                if (group)
                {
                    for (int i=0;i<=visitor.companions.Length;i++)
                    {
                        GuildActor other=i==0 ? visitor.actor : visitor.companions[i-1];
                        if(i==profileSpeaker || deceased.Contains(other)) continue;
                        if(Reply(box,row++,other.Profile.name+", расскажи о себе.")) { profileSpeaker=i; profileTopic=0; return; }
                    }
                }
            }
            if(NovelClose(box)) SetPanel(Panel.Visitor);
        }

        private void DrawMissionRadar(Vector2 plot, AdventurerStats stats, GuildMission mission)
        {
            AdventurerStats requirements = mission?.Requirements ?? default;
            DrawRadarTexture(plot, 1, stats, requirements);
            for (int i = 0; i < AdventurerStats.Count; i++)
            {
                Vector2 axis = GuildMission.Axis(i);
                Vector2 label = plot + new Vector2(axis.x, -axis.y) * GuildMissionRadar.BadgeRadius;
                int target = requirements.Value(i);
                int current = stats.Value(i);
                bool shortfall = current < target;
                string values = mission == null ? current.ToString() : current + " / " + target;
                if (i == 0)
                {
                    var top = new Rect(label.x - 55, label.y - 39, 110, 23);
                    if (shortfall) Fill(top, MissingStatBackground);
                    Label(top, AdventurerStats.Label(i) + "   " + values, center, 16, shortfall ? MissingStat : Ink);
                    continue;
                }
                label.x += axis.x * 33;
                Label(new Rect(label.x - 69, label.y + 12, 138, 19), AdventurerStats.Label(i), center, 15, Ink);
                var numbers = new Rect(label.x - 29, label.y + 31, 58, 20);
                if (shortfall) Fill(numbers, MissingStatBackground);
                Label(numbers, values, center, 16, shortfall ? MissingStat : SoftInk);
            }
        }

        private void DrawRadarTexture(Vector2 plot, float scale, AdventurerStats stats, AdventurerStats requirements,
            float statsReveal = 1, float requirementsReveal = 1)
        {
            if (Event.current.type != EventType.Repaint) return;
            missionRadar ??= new GuildMissionRadar();
            float size = GuildMissionRadar.Diameter * scale;
            GUI.DrawTexture(new Rect(plot.x - size * .5f, plot.y - size * .5f, size, size),
                missionRadar.GetTexture(stats, requirements, statsReveal, requirementsReveal));
        }

        private void DrawTalentMatch(float x, ref float y, Talent talents, string status, Color tint, bool alternatives = false)
        {
            if (talents == Talent.None) return;
            string names = GuildMission.TalentNames(talents, alternatives);
            const float nameWidth = 257;
            body.fontSize = 14;
            float rowHeight = Mathf.Max(23, body.CalcHeight(new GUIContent(names), nameWidth) + 5);
            Label(new Rect(x, y - 3, 57, 20), status, caption, 14, tint);
            Label(new Rect(x + 60, y, nameWidth, rowHeight), names, body, 14, tint);
            y += rowHeight;
        }

        private void StatCard(Rect box, string title, string value, Color tint)
        {
            Fill(box, new Color32(201, 159, 104, 100));
            Stroke(box, new Color32(157, 106, 71, 150));
            Label(new Rect(box.x + 7, box.y + 2, box.width - 14, 20), title, caption, 13, tint);
            Label(new Rect(box.x + 7, box.y + 20, box.width - 14, 29), value, heading, 25, tint);
        }

        private void DrawCampaign(float height)
        {
            var box = new Rect(34, height - 658, 748, 557);
            Frame(box, true);
            Label(new Rect(box.x + 27, box.y + 17, 638, 48), "Сводка заданий", heading, 38, Ink);
            var list = new Rect(box.x + 27, box.y + 113, 692, 364);
            int count = outstanding.Count + campaignNews.Count;
            float contentHeight = count * CampaignRowHeight;
            int creditedCount = 0;
            foreach (var entry in campaignNews)
            {
                contentHeight += PracticeRows(entry.report) * PracticeRowHeight;
                if (entry.report?.Credited == true) creditedCount++;
            }
            Label(new Rect(box.x + 28, box.y + 70, 647, 26), "Открыто " + outstanding.Count + "   ·   Зачтено " + creditedCount
                + "   ·   Потери " + deceased.Count, caption, 17, Burgundy);
            newsScroll = GUI.BeginScrollView(list, newsScroll, new Rect(0, 0, 672, Mathf.Max(list.height, contentHeight)));
            float row = 0;
            foreach (Expedition expedition in outstanding.Values)
            {
                string status = expedition.resolved ? "Ожидается отчёт" : "В пути";
                string supply = expedition.supply == Supply.None ? "" : " · " + SupplyName(expedition.supply);
                CampaignLine(ref row, status + " · " + expedition.visitor.name + " · " + expedition.mission.title + supply);
            }
            for (int i = campaignNews.Count - 1; i >= 0; i--)
            {
                var entry = campaignNews[i];
                CampaignLine(ref row, entry.summary, entry.report);
            }
            if (count == 0)
                Label(new Rect(0, 1, 665, 35), "Отправленные авантюристы и новости о них появятся здесь.", caption, 16, SoftInk);
            GUI.EndScrollView();
            Panel back = guildClosed ? Panel.Results : Panel.Journal;
            if (Button(new Rect(box.x + 27, box.y + 501, 248, 34), guildClosed ? "К итогам" : "К журналу"))
                SetPanel(back);
            DrawSubpanelClose(box, back);
        }

        private void CampaignLine(ref float y, string text, Expedition report = null)
        {
            Fill(new Rect(0, y, 670, 1), new Color32(164, 112, 75, 185));
            Label(new Rect(8, y + 1, report == null ? 661 : 584, 35), text, caption, 16, Ink);
            if (report != null && Button(new Rect(598, y + 7, 66, 24), "Итог"))
                OpenMissionOutcome(report, Panel.Campaign);
            y += CampaignRowHeight;
            int rows = PracticeRows(report);
            if (rows == 0) return;
            DrawPracticeRows(16, y - 3, 643, report);
            y += rows * PracticeRowHeight;
        }

        private static int PracticeRows(Expedition report) => report?.gains.Count ?? 0;

        private void DrawPracticeReport(Rect box, Expedition report)
        {
            Fill(box, new Color32(128, 143, 89, 48));
            Stroke(box, new Color32(130, 129, 82, 160));
            Label(new Rect(box.x + 12, box.y + 6, 229, 28), "Рост характеристик", heading, 25, Ink);
            Fill(new Rect(box.x + 12, box.y + 35, box.width - 24, 1), new Color32(130, 129, 82, 145));
            DrawPracticeRows(box.x + 12, box.y + 40, box.width - 24, report);
        }

        private void DrawPracticeRows(float x, float y, float width, Expedition report)
        {
            foreach (StatGain gain in report.gains)
            {
                Diamond(x + 5, y + PracticeRowHeight * .5f, 6, Moss);
                Label(new Rect(x + 16, y, width - 100, PracticeRowHeight),
                    gain.name + "  ·  " + AdventurerStats.Label(gain.stat), caption, 15, Ink);
                Label(new Rect(x + width - 82, y, 78, PracticeRowHeight),
                    gain.previous + " → " + (gain.previous + 1), heading, 22, Moss);
                y += PracticeRowHeight;
            }
        }

        private bool Choice(Rect box, string text, bool selected)
        {
            if (!selected) return Button(box, text);
            Fill(box, new Color32(197, 155, 94, 178));
            Stroke(box, Burgundy);
            Label(box, text, center, 16, Ink);
            return GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        private void DrawSubpanelClose(Rect box, Panel back)
        {
            if (Button(new Rect(box.xMax - 41, box.y + 16, 25, 25), "×"))
                SetPanel(back);
        }
    }
}
