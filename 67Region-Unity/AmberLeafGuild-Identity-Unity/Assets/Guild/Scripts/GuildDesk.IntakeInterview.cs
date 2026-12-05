using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private static readonly string[] IntakeQuestions = { "Как записать имя?", "Какая специализация?", "В чём ваша сила?", "Что даётся трудно?" };

        private string applicationAnswer;
        private int answerTopic;
        private float answerVisibleUntil;

        private bool TryFieldQuestionRect(int row, float width, float height, out Rect rect)
        {
            const float buttonWidth = 102, gap = 10;
            float rowY = 94 + row * 33;
            Vector3 edge = view.WorldToScreenPoint(applicationPage.PaperEdgePoint(rowY, true));
            float x = edge.x / uiScale + gap;
            if (x + buttonWidth > width - 8)
            {
                edge = view.WorldToScreenPoint(applicationPage.PaperEdgePoint(rowY, false));
                x = edge.x / uiScale - gap - buttonWidth;
            }
            rect = new Rect(x, (Screen.height - edge.y) / uiScale - 14, buttonWidth, 28);
            return edge.z > view.nearClipPlane && rect.xMin >= 8 && rect.xMax <= width - 8
                && rect.yMin >= 92 && rect.yMax <= height - 12
                && !(showInkKeys && rect.Overlaps(new Rect(24, height * .5f - 97, 411, 197)));
        }

        private bool DrawFieldQuestions(float width, float height, bool correcting)
        {
            if (!AtCounter || !applicant || applicant != visitors[activeVisitor].actor || intakeRefundPending) return false;
            bool overButtons = false;
            int count = correcting ? 1 : IntakeQuestions.Length;
            for (int row = 0; row < count; row++)
            {
                if (!TryFieldQuestionRect(row, width, height, out Rect button)) continue;
                bool over = button.Contains(paperPointer);
                overButtons |= over;
                DrawBoundPanel(button, bindingArt, 7);
                if (over) Stroke(button, Gold);
                Label(button, "Уточнить", center, 16, over ? Gold : Ivory);
                if (!ClickNamedControl(IntakeQuestions[row], over)) continue;
                FocusIntakeField(row);
                applicationAnswer = HeardSpeech(applicant.Profile.name, SpokenIntakeAnswer(visitors[activeVisitor], row));
                answerTopic = row;
                answerVisibleUntil = 0;
                lastLine = null;
            }

            bool overAnswer = DrawFieldAnswer(width, correcting);
            return overButtons || overAnswer;
        }

        private bool DrawFieldAnswer(float width, bool correcting)
        {
            if (applicationAnswer == null) return false;
            string speaker = applicant.Profile.name;
            if (!VoiceDialogue(speaker, applicationAnswer)) return false;
            if (Event.current.type == EventType.Repaint && answerVisibleUntil == 0)
            {
                intake.askedTopics |= 1 << answerTopic;
                answerVisibleUntil = Time.unscaledTime + Mathf.Max(5, applicationAnswer.Length / 13f);
            }
            if (answerVisibleUntil == 0) return false;
            if (Time.unscaledTime >= answerVisibleUntil && !npcSpeech.Busy)
            {
                applicationAnswer = null;
                return false;
            }

            const float left = 478;
            float right = ApplicationSignButton(width, correcting).x - (CanCrumpleApplication ? 193 : 14);
            float boxWidth = Mathf.Min(690, right - left);
            body.fontSize = 18;
            buttonCaption.text = applicationAnswer;
            float lines = body.CalcHeight(buttonCaption, boxWidth - 32);
            var box = new Rect((left + right - boxWidth) * .5f, 20, boxWidth, 40 + lines);
            DrawBoundPanel(box, bindingArt, 10);
            Label(new Rect(box.x + 16, box.y + 5, box.width - 32, 24), speaker, heading, 20, Gold);
            Label(new Rect(box.x + 16, box.y + 29, box.width - 32, lines + 2), applicationAnswer, body, 18, Ivory);
            return box.Contains(paperPointer);
        }

        private string SpokenIntakeAnswer(Visitor visitor, int question)
        {
            // The group's application describes the whole party rather than the leader's individual skills.
            if (visitor.companions.Length == 0)
            {
                var personal = CastPersonalLine(visitor.actor, question);
                if (personal != null) return personal;
            }
            return IntakeAnswer(visitor, question);
        }

        private string IntakeAnswer(Visitor visitor, int question)
        {
            if(question==0) return visitor.companions.Length>0 ? "Мы записываемся отрядом. Пиши: «Три искры». За отряд отвечаю я, Бруна."
                : "Меня зовут "+visitor.name+". Так и запиши в книге.";
            (string job,string good,string bad) = visitor.actor.Profile.name switch {
                "Тим" => ("Запиши меня курьером-разведчиком. Бегаю быстро, а дорогу обратно всегда отмечаю мелом.",
                    "Храбрости хватает. А когда все паникуют, я считаю вдохи и продолжаю бежать. Думаю, я стрессоустойчив.",
                    "Плохо ориентируюсь без карты. И слишком легко верю тому, кто обещает показать короткую дорогу."),
                "Бруна" => ("Мы разведывательный отряд. Я держу передний ряд, Лиэль смотрит сверху, Ная читает руны.",
                    "За храбрость ручаюсь. И мы прикрываем друг друга, даже когда всё идёт наперекос.",
                    "Терпения у нас маловато. В тесных подземельях Лиэль почти негде развернуть крылья."),
                "Руна" => ("Моя специальность — огненная магия. Запиши «пиромант». Лучше всего работаю под открытым небом.",
                    "Смелость и решительность. Если промок фитиль, мне хватит одной искры.",
                    "Бываю импульсивной. С оценкой безопасного расстояния иногда тоже промахиваюсь."),
                NyxaName => ("Запиши «городская разведчица». Ищу пропавших, хожу по крышам и читаю следы там, где толпа всё затоптала.",
                    "Ловкость и внимательность. У дверей я заметила на косяке старую отметку дозора. Люди на неё месяцами смотрят и не видят.",
                    "Нетерпелива. В воду полезу разве что за своим ключом. На открытом месте мне нужна возможность отступить."),
                "Аурен" => ("Я паладин. Обычно меня нанимают для охраны людей.",
                    "Выдержка и сострадание. Когда вокруг давка, я первым делом ищу тех, кто упал.",
                    "Тяжёлые доспехи мешают плавать. И я медлю, когда приходится выбирать, кого спасать первым."),
                "Варден" => ("Моя служба — дозор. Запишите: рыцарь-страж.",
                    "Дисциплина и стойкость. Даже ночью могу часами держать один проход.",
                    "Я плохо переношу тесноту и не умею просить о помощи."),
                "Мира" => ("Я следопыт. Вожу людей лесными тропами и читаю следы.",
                    "Наблюдательность и терпение. Могу целое утро ждать одну нужную птицу.",
                    "Избегаю людных мест. В городском шуме быстро теряю нить разговора."),
                "Бран" => ("Я ремесленник-механик. Возьмусь и за шлюз, и за колокольный подвес.",
                    "Упорство и аккуратность. Дважды проверяю крепления, прежде чем доверить им чужую жизнь.",
                    "Боюсь высоты. А незавершённую работу мне трудно оставить даже при опасности."),
                "Селин" => ("Я руновед. Разбираю старые печати и наношу зачарованные тропы на карту.",
                    "Сосредоточенность и любознательность. Могу часами распутывать один знак.",
                    "Под давлением тороплюсь и путаю символы. В ближнем бою нужен напарник."),
                _ => ("Моя специализация — "+visitor.role+". "+visitor.actor.Profile.experience,
                    visitor.actor.Profile.experience,visitor.actor.Profile.caution)
            };
            return question==1 ? job : question==2 ? good : bad;
        }

        private void DrawIntakeInterview(float width,float height)
        {
            Visitor v=visitors[activeVisitor];
            Rect box=NovelBounds(width,height);
            DrawNovelLine(box,v.actor,SpokenIntakeAnswer(v,intakeTopic));
            if(Event.current.type==EventType.Repaint) intake.askedTopics |= 1<<intakeTopic;
            DrawNovelReader(box);
            if(ChoicesReady)
            {
                BeginReplies(box,IntakeQuestions.Length);
                if (Reply(box,0,"Назад.")) { GreetVisitor(); return; }
                int row=1;
                for(int i=0;i<IntakeQuestions.Length;i++)
                {
                    if(i==intakeTopic) continue;
                    if(Reply(box,row++,IntakeQuestions[i])) { intakeTopic=i; return; }
                }
            }
        }
    }
}
