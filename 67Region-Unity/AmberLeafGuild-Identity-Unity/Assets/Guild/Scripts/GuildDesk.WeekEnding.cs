using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private enum HolidayShow { Lanterns, Fireworks, Rabbit }
        private enum WeekendBeat { Sign, Bob, Statistics, ReportNotice }
        private bool AtWeekEnding => panel is Panel.WeekFinale or Panel.DayOff;
        private HolidayShow holidayShow;
        private WeekendBeat weekendBeat;
        private float endingBeatAt;
        private string closingWords, weekHonours;
        private static readonly string[] WeekResultLabels = { "Регистрации", "Выполненные поручения", "Зарплата за пять смен", "Отказы посетителям", "Ошибки проверки", "Рабочие дни Боба" };
        private string[] weekResults;
        private string WeekendBobLine => HeardSpeech(GuildSlime.CharacterName, "Доброе утро. А. Выходной. Боб забыл.");

        private HolidayShow WeekHoliday()
        {
            if (!NarrativeQuestIssued(13) || WeekDialogueFlag("fireworks_cancelled")) return HolidayShow.Lanterns;
            return WeekDialogueFlag("fireworks_checked") || WeekDialogueFlag("fireworks_mentor") || NarrativeQuestSucceeded(55)
                ? HolidayShow.Fireworks : HolidayShow.Rabbit;
        }

        private void ShowWeekFinale()
        {
            holidayShow = WeekHoliday();
            string display = holidayShow switch
            {
                HolidayShow.Fireworks => "Руна зажгла над крышами золотую стрелу. Остриё смотрит прямо на тракт. Из окна напротив ей уже машут фонарём.",
                HolidayShow.Rabbit => "Огни сложились в розового кролика. Уши торчат прямо над трактом. По-моему, дорогу и так найдут.",
                _ => "На тракте появился запоздалый обоз. В одном окне зажгли фонарь, потом в другом. К самым воротам протянулась дорожка из огней."
            };
            if (NarrativeQuestSucceeded(50)) display += " Над площадью горит путевой маяк.";
            if (NarrativeQuestSucceeded(54)) display += " У ворот слышу знакомую считалку. Дети из приюта успели на шествие.";
            closingWords = "Пять дней. А ведь в понедельник я ещё не знала, куда ставить печать.\n\n" + display;
            if (WeekDialogueFlag("double_identity_revealed")) closingWords += "\n\nУберу оба удостоверения в ящик. Это проблема следующего рабочего дня.";
            if (holidayShow == HolidayShow.Fireworks)
            {
                EarnAchievement("Не всё то золото, что горит");
                EarnAchievement(GuidingStarHonour);
            }
            look = displayLook = Vector2.zero;
            view.transform.localPosition = standingEye;
            view.transform.localRotation = forwardView;
            view.fieldOfView = deskFieldOfView;
            endingBeatAt = Time.unscaledTime;
            SetPanel(Panel.WeekFinale);
        }

        private void BeginDayOff()
        {
            if (mentor) mentor.gameObject.SetActive(false);
            dayNumber = 6;
            guildClosed = true;
            queueStage = QueueStage.Finished;
            daylight.RestartDay();
            weekendBeat = week.finished ? WeekendBeat.Statistics : DueReportNotice != null ? WeekendBeat.ReportNotice : WeekendBeat.Sign;
            endingBeatAt = Time.unscaledTime;
            if (bobVisitor?.actor)
            {
                bobVisitor.actor.SetOpacity(1);
                bobVisitor.actor.transform.position = outside.position;
                bobVisitor.actor.gameObject.SetActive(weekendBeat == WeekendBeat.Sign);
            }
            SetPanel(Panel.DayOff);
            if (weekendBeat == WeekendBeat.ReportNotice) npcSpeech.Say(MentorName, DueReportNotice.line);
            if (week.finished) PrepareWeekResults();
        }

        private int EarnedWeekSalary => week.paidDays * 20 -
            (weekCast.timFeeSalaryDay > 0 && weekCast.timFeeSalaryDay <= week.paidDays ? EnrollmentFee : 0);

        private void PrepareWeekResults()
        {
            int done = ledgerRows.Values.Sum(rows => rows.Count(r => r.action == LedgerAction.Completed));
            weekResults = new[] { week.registrations.ToString(), done.ToString(), EarnedWeekSalary + " з.",
                week.refusals.ToString(), week.errors.ToString(), WorkedByBob().Count() + " из 5" };
            weekHonours = string.Join("   ·   ", week.achievements);
        }

        private void AdvanceWeekEnding()
        {
            if (DayTransitionActive) return;
            if (panel == Panel.WeekFinale) { StartShiftFade(); return; }
            if (weekendBeat == WeekendBeat.Statistics)
            {
                if (adminActivity == AdminActivity.Shift) ReturnToAdmin();
                else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            if (weekendBeat == WeekendBeat.ReportNotice)
            {
                AcknowledgeReportNotice();
                SaveClosedDay();
                if (DueReportNotice != null) npcSpeech.Say(MentorName, DueReportNotice.line);
                else
                {
                    npcSpeech.Stop();
                    weekendBeat = WeekendBeat.Sign;
                    if (bobVisitor?.actor) bobVisitor.actor.gameObject.SetActive(true);
                }
            }
            else if (weekendBeat == WeekendBeat.Sign)
            {
                weekendBeat = WeekendBeat.Bob;
                npcSpeech.Say(GuildSlime.CharacterName, WeekendBobLine);
            }
            else
            {
                week.finished = true;
                EarnAchievement("До понедельника");
                SaveClosedDay();
                if (checkpointMessage == "Ошибка записи · повторить") { week.finished = false; return; }
                weekendBeat = WeekendBeat.Statistics;
                npcSpeech.Stop();
                PrepareWeekResults();
            }
            endingBeatAt = Time.unscaledTime;
        }

        private void TickWeekEnding()
        {
            if (Time.unscaledTime - endingBeatAt > .2f && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
                AdvanceWeekEnding();
        }

        private void PoseWeekEnding()
        {
            if (panel != Panel.DayOff || !bobVisitor.actor.gameObject.activeSelf) return;
            GuildActor bob = bobVisitor.actor;
            Vector3 door = Vector3.Lerp(threshold.position, guestSpot.position, .12f);
            Vector3 target = weekendBeat == WeekendBeat.Statistics ? outside.position : door;
            var v = (target - bob.transform.position).normalized * WalkingSpeed;
            bob.transform.position = Vector3.MoveTowards(bob.transform.position, target, WalkingSpeed * Time.deltaTime);
            bob.Pose(view, v, Time.time, departing: weekendBeat == WeekendBeat.Statistics);
            if (weekendBeat == WeekendBeat.Statistics && bob.transform.position == target) bob.gameObject.SetActive(false);
        }

        private void DrawWeekEnding(float width, float height)
        {
            bool evening = panel == Panel.WeekFinale;
            if (evening && holidayShow != HolidayShow.Lanterns && Event.current.type == EventType.Repaint)
                DrawHolidayLights(width, height);
            Fill(new Rect(0,0,width,height), new Color(.10f,.055f,.06f,.32f));
            bool stats = !evening && weekendBeat == WeekendBeat.Statistics;
            bool notice = !evening && weekendBeat == WeekendBeat.ReportNotice;
            float h = stats ? 500 : evening ? 318 : notice ? 294 : 244;
            var card = new Rect((width-870)*.5f, stats ? (height-h)*.5f : height-h-38, 870, h);
            Frame(card, true);
            GUI.DrawTexture(new Rect(card.xMax-89,card.y+20,57,57), guildSeal,ScaleMode.ScaleToFit);
            string title = evening ? "Последняя печать" : stats ? "Испытательная неделя окончена" :
                notice ? MentorName : weekendBeat == WeekendBeat.Sign ? "Гильдия закрыта" : "Боб";
            Label(new Rect(card.x+36,card.y+20,735,55),title,heading,38,Ink);
            Fill(new Rect(card.x+36,card.y+78,798,1),DocumentRule);
            if (stats)
            {
                for (int i = 0; i < WeekResultLabels.Length; i++)
                {
                    float y = card.y + 101 + 46*i;
                    Label(new Rect(card.x+36,y,273,37),WeekResultLabels[i],body,19,Ink);
                    Label(new Rect(card.x+313,y,75,37),weekResults[i],heading,24,Burgundy);
                    Fill(new Rect(card.x+36,y+38,348,1),DocumentRule);
                }
                Label(new Rect(card.x+411,card.y+99,389,39),"Достижения",heading,27,Burgundy);
                Label(new Rect(card.x+411,card.y+144,397,260),weekHonours,body,18,SoftInk);
            }
            else
            {
                string text = evening ? closingWords : notice ? DueReportNotice.line : weekendBeat == WeekendBeat.Sign ?
                    "Гильдия «Красный Дракон». После Ночи путеводных огней у нас выходной. Если вернулись с тракта, оставьте фонарь у двери." :
                    WeekendBobLine;
                GuildActor speaker = notice ? mentor : !evening && weekendBeat == WeekendBeat.Bob ? bobVisitor.actor : null;
                if (speaker && speaker.Portrait)
                    GUI.DrawTexture(new Rect(card.x + 38,card.y + 85,85,75),speaker.Portrait.texture,ScaleMode.ScaleToFit);
                float indent = speaker ? 145 : 36;
                Label(new Rect(card.x+indent,card.y+88,838-indent,h-148),text,body,evening || notice ? 19 : 23,Ink);
            }
            string action = evening ? "Закрыть журнал" : stats ? "В главное меню" :
                notice ? "Понятно" : weekendBeat == WeekendBeat.Sign ? "Посмотреть, кто у двери" :
                checkpointMessage == "Ошибка записи · повторить" ? "Повторить сохранение" : "Итоги недели";
            if (Button(new Rect(card.xMax-310,card.yMax-61,274,39),action)) AdvanceWeekEnding();
        }

        // The spell appears in the fanlight over the guild doors, one star at a time.
        private static readonly Vector2[] GuidingArrow = {
            new(-42, 25), new(-27, 12), new(-40, 8), new(40, -27),
            new(24, 2), new(21, -10), new(-27, 12)
        };
        private static readonly Vector2[] RabbitStars = {
            new(-31, 16), new(-27, 0), new(-15, -6), new(-25, -42), new(-16, -38),
            new(-3, -9), new(7, -10), new(18, -42), new(24, -44), new(18, -4),
            new(34, 8), new(27, 20), new(5, 28), new(-18, 26), new(-31, 16)
        };

        private void DrawHolidayLights(float width, float height)
        {
            float elapsed = Time.unscaledTime - endingBeatAt;
            bool rabbit = holidayShow == HolidayShow.Rabbit;
            Vector2[] points = rabbit ? RabbitStars : GuidingArrow;
            Vector2 origin = new Vector2(width * .5f, height * .35f);
            float scale = height / 810f;
            Color flame = rabbit ? new Color(1f, .56f, .76f) : new Color(1f, .83f, .40f);
            for (int i = 0; i < points.Length; i++)
            {
                float light = Mathf.Clamp01(elapsed * 6f - i);
                if (light <= 0f) break;
                Vector2 star = origin + points[i] * scale;
                if (i > 0)
                {
                    Vector2 from = origin + points[i - 1] * scale;
                    DrawHintLine(from, Vector2.Lerp(from, star, light), 1.1f, new Color(flame.r, flame.g, flame.b, .65f));
                }
                float pulse = .9f + .1f * Mathf.Sin(elapsed * 2.5f + i);
                float radius = (i == 3 && !rabbit ? 5.2f : 3.4f) * pulse * light;
                DrawHintLine(star - Vector2.up * radius, star + Vector2.up * radius, 1.4f, flame);
                DrawHintLine(star - Vector2.right * radius, star + Vector2.right * radius, 1.4f, flame);
                Fill(new Rect(star.x - light, star.y - light, 2f * light, 2f * light), Color.white);
            }
        }
    }
}
