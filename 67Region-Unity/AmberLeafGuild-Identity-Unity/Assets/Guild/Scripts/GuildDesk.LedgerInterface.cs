using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private readonly GUIContent ledgerEntryText = new();
        private Texture2D daybreakArt;
        private GUIStyle dayTitleStyle;
        private sealed class LedgerRowLayout
        {
            internal List<LedgerRow> rows;
            internal int measured;
            internal float width, scale;
            internal float[] bottoms = new float[16];
            internal int day = -1;
            internal string date, number;
        }

        private readonly LedgerRowLayout[] ledgerLayouts = { new(), new() };
        private const int LedgerSignatureWidth = 412;
        private const int LedgerSignatureHeight = 34;
        private const float LedgerNibWidth = 2.15f;
        private static readonly Vector2 LedgerInkSize = new(LedgerSignatureWidth, LedgerSignatureHeight);

        private sealed class LedgerSignaturePreview
        {
            internal GuildInkSurface surface;
            internal StrokeData[] source;
        }

        private GuildInkSurface ledgerCancellationInk;
        private readonly LedgerSignaturePreview[] ledgerSignatures = { new(), new() };

        private static int LedgerSpreadStart(int day) => day - day % 2;

        private static bool IsLedgerDayVisible(int firstDay, int day) => day == firstDay || day == firstDay + 1;

        private void ViewLedgerDay(int day)
        {
            ledgerDay = LedgerSpreadStart(Mathf.Clamp(day, 0, dayNumber));
            ledgerPageOffsets = Vector2.zero;
        }

        private void TurnLedgerSpread(ref int firstDay, ref Vector2 offsets, int direction)
        {
            int next = Mathf.Clamp(firstDay + direction * 2, 0, LedgerSpreadStart(dayNumber));
            if (next == firstDay) return;
            firstDay = next;
            offsets = Vector2.zero;
            PlayPageTurn();
        }

        private void ReadLedgerArrows(ref int firstDay, ref Vector2 offsets)
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) TurnLedgerSpread(ref firstDay, ref offsets, -1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) TurnLedgerSpread(ref firstDay, ref offsets, 1);
        }

        private static Rect LedgerBookBounds(float width, float height) =>
            new Rect((width - 1270) * .5f, (height - 720) * .5f, 1270, 646);

        private static Rect LedgerToolbarBounds(Rect book) => new Rect(book.x, book.yMax + 16, book.width, 48);

        private static Rect LedgerLeafBounds(Rect book, bool right)
        {
            float start = right ? book.center.x + 27 : book.x + 33;
            float end = right ? book.xMax - 33 : book.center.x - 27;
            return Rect.MinMaxRect(start, book.y + 23, end, book.yMax - 21);
        }

        private static Rect LedgerSignatureBounds(Rect leaf) =>
            new Rect(leaf.x + 2, leaf.yMax - 68, Mathf.Min(leaf.width - 4, LedgerSignatureWidth), LedgerSignatureHeight);

        private void DrawLedger(float width, float height, bool closing)
        {
            Fill(new Rect(0, 0, width, height), new Color(.075f, .04f, .025f, .60f));
            Rect book = LedgerBookBounds(width, height);
            Label(new Rect(book.xMax - 159, book.y - 32, 159, 25), "Казна · " + reserve + " з.", center, 16, Ivory);
            DrawLedgerSpread(book, ledgerDay, ref ledgerPageOffsets, !closing && journalShowsExperience);
            Rect toolbar = LedgerToolbarBounds(book);
            Frame(toolbar, false);
            DrawLedgerTurnButtons(toolbar, ref ledgerDay, ref ledgerPageOffsets);
            if (closing) DrawLedgerClosingControls(toolbar);
            else DrawLedgerControls(toolbar);
            if (LedgerButton(new Rect(toolbar.xMax - 189, toolbar.y + 7, 127, 34), "К стойке", !LedgerPenActive)) SetPanel(Panel.None);
            if (closing && LedgerPenActive && Event.current.type == EventType.Repaint)
            {
                Rect area = LedgerSignatureBounds(LedgerLeafBounds(book, ledgerDay != dayNumber));
                Vector2 nib = area.position + Vector2.Scale(ledgerAutograph.Tip / LedgerInkSize, area.size);
                float lower = Mathf.SmoothStep(0, 1, ledgerPenElapsed / LowerPenTime);
                float lift = Mathf.SmoothStep(0, 1, (ledgerPenElapsed - LowerPenTime - SignTime) / LiftPenTime);
                float raised = 1 - lower + lift;
                DrawWritingHand(nib + new Vector2(16, -20) * raised, 180, 1 - raised);
            }
        }

        private void DrawLedgerControls(Rect bar)
        {
            float y = bar.y + 7, x = bar.x + 65;
            if (LedgerButton(new Rect(x, y, 124, 34), journalShowsExperience ? "Записи" : "Опыт"))
            {
                journalShowsExperience = !journalShowsExperience;
                PlayPageTurn();
            }
            if (signatureConfirmed && LedgerButton(new Rect(x + 134, y, 149, 34), "Мой договор"))
                SetPanel(Panel.ContractCopy);
            if (LedgerButton(new Rect(x + 293, y, 149, 34), "Дело стойки")) SetPanel(Panel.CounterCase);
            if (LedgerButton(new Rect(x + 452, y, 174, 34), "Сводка заданий")) OpenCampaign();
            if (CanCloseGuild && LedgerButton(new Rect(x + 639, y, 212, 34), "Завершить смену  ·  C")) CloseGuild();
        }

        private void DrawLedgerTurnButtons(Rect bar, ref int firstDay, ref Vector2 offsets)
        {
            if (LedgerButton(new Rect(bar.x + 8, bar.y + 7, 44, 34), "←", !LedgerPenActive && firstDay > 0))
                TurnLedgerSpread(ref firstDay, ref offsets, -1);
            if (LedgerButton(new Rect(bar.xMax - 52, bar.y + 7, 44, 34), "→", !LedgerPenActive && firstDay + 1 < dayNumber))
                TurnLedgerSpread(ref firstDay, ref offsets, 1);
        }

        private bool LedgerButton(Rect rect, string text, bool enabled = true, Color? tint = null)
        {
            bool over = enabled && rect.Contains(paperPointer);
            if (enabled && !tint.HasValue) DrawBoundPanel(rect, bindingArt, 12);
            else Fill(rect, enabled ? tint.Value : new Color32(173, 119, 78, 58));
            if (over)
            {
                Fill(rect, new Color32(230, 170, 102, 46));
                Stroke(rect, Gold);
            }
            Label(rect, text, center, 16, enabled ? Ivory : new Color32(203, 167, 132, 148));
            Event input = Event.current;
            return (input.type == EventType.MouseDown || input.rawType == EventType.MouseUp)
                && ClickNamedControl("journal " + text, over, enabled);
        }

        private void DrawLedgerSpread(Rect book, int firstDay, ref Vector2 offsets, bool experience = false)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Rect cover = Rect.MinMaxRect(book.x - 8, book.y + 5, book.xMax + 8, book.yMax + 9);
                Frame(cover, false);
                Fill(new Rect(book.x + 6, book.yMax - 4, book.width - 12, 9), new Color32(183, 137, 86, 255));
                for (int i = 0; i < 3; i++)
                    Fill(new Rect(book.x + 10, book.yMax + 2 * i, book.width - 20, 1), new Color32(106, 66, 38, 128));
                Frame(book, true);

                float spine = book.center.x;
                Fill(new Rect(spine - 21, book.y + 9, 42, book.height - 19), new Color32(107, 63, 30, 13));
                Fill(new Rect(spine - 11, book.y + 8, 22, book.height - 17), new Color32(107, 63, 30, 19));
                Fill(new Rect(spine - 4, book.y + 8, 8, book.height - 17), new Color32(107, 63, 30, 30));
                Fill(new Rect(spine, book.y + 7, 1, book.height - 14), new Color32(121, 79, 43, 120));
                Fill(new Rect(spine + 2, book.y + 9, 2, book.height - 20), new Color32(255, 244, 214, 86));
            }

            DrawLedgerLeaf(LedgerLeafBounds(book, false), firstDay, ref offsets.x, false, experience);
            DrawLedgerLeaf(LedgerLeafBounds(book, true), firstDay + 1, ref offsets.y, true, false);
        }

        private void DrawLedgerLeaf(Rect leaf, int day, ref float offset, bool right, bool experience)
        {
            LedgerRowLayout layout = ledgerLayouts[right ? 1 : 0];
            if (layout.day != day)
            {
                layout.day = day;
                layout.date = LedgerDate(day);
                layout.number = (day + 1).ToString();
            }
            bool dated = day <= dayNumber;
            var title = new Rect(leaf.x + 4, leaf.y + 1, leaf.width - 48, 43);
            if (experience) Label(title, "Опыт авантюристов", heading, 32, Ink);
            else if (dated) Label(title, layout.date, heading, 31, Ink);
            if (dated || experience)
                GUI.DrawTexture(new Rect(leaf.xMax - 38, leaf.y + 4, 34, 34), guildSeal, ScaleMode.ScaleToFit, true);
            Fill(new Rect(leaf.x, leaf.y + 49, leaf.width, 1), DocumentRule);

            float footer = leaf.yMax - 79;
            var entries = Rect.MinMaxRect(leaf.x, leaf.y + 60, leaf.xMax, footer - 13);
            if (experience) DrawExperienceJournal(entries);
            else DrawLedgerRows(entries, dated ? day : -1, ref offset, layout);
            Fill(new Rect(leaf.x, footer, leaf.width, 1), DocumentRule);
            if (day == dayNumber && LedgerPenActive && panel == Panel.Results)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    Rect area = LedgerSignatureBounds(leaf);
                    DrawLedgerSignatureRule(area);
                    Fill(area, Ink, ledgerAutograph.Ink.Texture);
                }
            }
            else if (!experience && dated && signedLedgerPages.TryGetValue(day, out StrokeData[] ink))
                DrawArchivedLedgerSignature(leaf, ink, ledgerSignatures[right ? 1 : 0]);
            if (dated)
            {
                float x = right ? leaf.xMax - 29 : leaf.x;
                Label(new Rect(x, leaf.yMax - 14, 29, 18), layout.number, center, 14, SoftInk);
            }
        }

        private void DrawLedgerRows(Rect table, int day, ref float offset, LedgerRowLayout layout)
        {
            Event evt = Event.current;
            bool repaint = evt.type == EventType.Repaint;
            if (!repaint && evt.type != EventType.ScrollWheel) return;
            const float headerHeight = 28;
            float width = table.width;
            bool compact = width < 495;
            float rowHeight = compact ? 49 : 45;
            float who = width * .22f, job = width * .44f, signature = width * .80f;
            ledgerRows.TryGetValue(day, out List<LedgerRow> rows);
            int count = rows?.Count ?? 0;
            var list = new Rect(table.x, table.y + headerHeight, width, table.height - headerHeight);
            if (!repaint && !list.Contains(paperPointer)) return;
            int typeSize = compact ? 14 : 16;
            if (layout.rows != rows || layout.width != width || layout.scale != uiScale || layout.measured > count)
            {
                layout.rows = rows;
                layout.measured = 0;
                layout.width = width;
                layout.scale = uiScale;
            }
            float desiredOffset = Mathf.Max(0, repaint ? offset : offset + evt.delta.y * 21);
            float bottom = layout.measured > 0 ? layout.bottoms[layout.measured - 1] : 0;
            // Journal rows are appended. Crossing out a row changes the ink, but keeps its text and height.
            // Measure only as far as this leaf can show, extending the prefix as the reader scrolls.
            if (layout.measured < count && bottom < desiredOffset + list.height)
            {
                body.fontSize = typeSize;
                while (layout.measured < count && bottom < desiredOffset + list.height)
                {
                    int i = layout.measured;
                    if (i == layout.bottoms.Length) Array.Resize(ref layout.bottoms, i * 2);
                    bottom += Mathf.Max(rowHeight, 12 + Mathf.Max(
                        LedgerTextHeight(rows[i].title, signature - job - 11),
                        LedgerTextHeight(rows[i].name, job - who - 11)));
                    layout.bottoms[i] = bottom;
                    layout.measured++;
                }
            }
            float maxScroll = Mathf.Max(0, bottom - list.height);
            offset = Mathf.Min(desiredOffset, maxScroll);
            if (!repaint)
            {
                if (maxScroll > 0 || layout.measured < count) evt.Use();
                return;
            }

            Fill(new Rect(table.x, table.y, width, headerHeight), new Color32(130, 72, 37, 41));
            int headerSize = compact ? 13 : 15;
            Label(new Rect(table.x + 6, table.y, who - 6, headerHeight), "Действие", caption, headerSize, Burgundy);
            Label(new Rect(table.x + who + 6, table.y, job - who - 6, headerHeight), "Авантюрист", caption, headerSize, Burgundy);
            Label(new Rect(table.x + job + 6, table.y, signature - job - 6, headerHeight), "Задание", caption, headerSize, Burgundy);
            Label(new Rect(table.x + signature + 6, table.y, width - signature - 6, headerHeight), "Подпись", caption, headerSize, Burgundy);

            GUI.BeginGroup(list);
            int found = Array.BinarySearch(layout.bottoms, 0, layout.measured, offset);
            int first = found < 0 ? ~found : found + 1;
            float y = (first == 0 ? 0 : layout.bottoms[first - 1]) - offset;
            for (int i = first; i < layout.measured && y < list.height; i++)
            {
                float nextY = layout.bottoms[i] - offset;
                float height = nextY - y;
                Fill(new Rect(0, y, width, 1), DocumentRule);
                LedgerRow row = rows[i];
                Color ink = row.crossed ? SoftInk : Ink;
                Label(new Rect(6, y + 5, who - 11, height - 6), LedgerActionName(row.action), body, typeSize - 1,
                    row.action == LedgerAction.Died ? Burgundy : ink);
                Label(new Rect(who + 6, y + 5, job - who - 11, height - 6), row.name ?? "", body, typeSize, ink);
                Label(new Rect(job + 6, y + 5, signature - job - 11, height - 6), row.title, body, typeSize, ink);
                var autograph = new Rect(signature + 7, y + 1, width - signature - 14, height - 5);
                if (!string.IsNullOrEmpty(row.signer)) DrawPrintedAutograph(autograph, row.signer, muted: row.crossed);
                else DrawSignature(autograph);
                if (row.crossed) DrawLedgerCancellation(y, height, signature, row.contract);
                y = nextY;
            }
            for (; y < list.height; y += rowHeight)
                Fill(new Rect(0, y, width, 1), DocumentRule);
            Fill(new Rect(who, 0, 1, list.height), DocumentRule);
            Fill(new Rect(job, 0, 1, list.height), DocumentRule);
            Fill(new Rect(signature, 0, 1, list.height), DocumentRule);
            GUI.EndGroup();
            Stroke(table, DocumentRule);
        }

        private void DrawLedgerCancellation(float y, float height, float signatureColumn, int contract)
        {
            if (ledgerCancellationInk == null)
            {
                // One nib mask for the long stroke, a lighter return and a short final stroke over the title.
                ledgerCancellationInk = new GuildInkSurface(400, 14, 1.5f);
                ledgerCancellationInk.Line(new Vector2(1, 7), new Vector2(213, 5), 1.8f);
                ledgerCancellationInk.Line(new Vector2(213, 5), new Vector2(399, 3), 1.4f);
                ledgerCancellationInk.Line(new Vector2(390, 4), new Vector2(85, 11), 1.2f);
                ledgerCancellationInk.Line(new Vector2(219, 12), new Vector2(363, 6), 1f);
                ledgerCancellationInk.Upload();
            }
            float inset = 2f * (contract % 5);
            float band = Mathf.Min(12f + inset * .3f, height * .33f);
            float x = 5f + inset;
            Fill(new Rect(x, y + height * .46f - band * .5f, signatureColumn - 7f - x, band),
                Burgundy, ledgerCancellationInk.Texture);
        }

        private float LedgerTextHeight(string value, float width)
        {
            ledgerEntryText.text = value ?? "";
            return body.CalcHeight(ledgerEntryText, width);
        }

        private static string LedgerActionName(LedgerAction action) => action switch
        {
            LedgerAction.New => "Новое задание",
            LedgerAction.Accepted => "Принял",
            LedgerAction.Completed => "Выполнил",
            LedgerAction.Failed => "Провалил",
            _ => "Погиб"
        };

        private void DrawPrintedAutograph(Rect area, string name, bool imitation = false, bool muted = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            Sprite autograph = autographs.Print(name, imitation);
            if (!autograph) return;
            Rect pixels = autograph.rect;
            Texture2D texture = autograph.texture;
            float scale = Mathf.Min(area.width / pixels.width, area.height / pixels.height);
            float height = pixels.height * scale;
            var destination = new Rect(area.x, area.center.y - height * .5f, pixels.width * scale, height);
            var uv = new Rect(pixels.x / texture.width, pixels.y / texture.height, pixels.width / texture.width, pixels.height / texture.height);
            Color previous = GUI.color;
            if (muted) GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * .60f);
            GUI.DrawTextureWithTexCoords(destination, texture, uv, true);
            GUI.color = previous;
        }

        private void DrawLedgerClosingControls(Rect bar)
        {
            bool current = IsLedgerDayVisible(ledgerDay, dayNumber);
            bool signed = signedLedgerPages.ContainsKey(dayNumber);
            string hint = !current ? "Открой страницу текущей смены" :
                GuestPresent ? "Дождись ухода посетителя" : !NarrativeWeek ? null :
                weekCast.timFeeSalaryDay == dayNumber ? "К выплате 12 з. · Взнос Тима −8 з." : "Зарплата за смену — 20 золотых";
            if (hint != null) Label(new Rect(bar.x + 65, bar.y + 7, 372, 34), hint, caption, 15, Ivory);
            string action = signed && checkpointMessage == "Ошибка записи · повторить"
                ? "Повторить сохранение" : "Закончить смену  ·  Enter";
            if (LedgerButton(new Rect(bar.xMax - 526, bar.y + 7, 322, 34), action,
                current && signed && !GuestPresent && !LedgerPenActive, SignedGreen))
                SignAndFinishShift();
        }

        private void DrawArchivedLedgerSignature(Rect leaf, StrokeData[] ink, LedgerSignaturePreview preview)
        {
            if (Event.current.type != EventType.Repaint) return;
            Rect area = LedgerSignatureBounds(leaf);
            DrawLedgerSignatureRule(area);
            if (preview.source != ink)
            {
                preview.surface ??= new GuildInkSurface(LedgerSignatureWidth, LedgerSignatureHeight, 1.5f);
                preview.surface.Clear();
                foreach (StrokeData stroke in ink)
                    for (int i = 0; i < stroke.points.Length; i++)
                        TraceLedgerSegment(preview.surface, stroke.points[Mathf.Max(0, i - 1)], stroke.points[i]);
                preview.surface.Upload();
                preview.source = ink;
            }
            Fill(area, Ink, preview.surface.Texture);
        }

        private void DrawLedgerSignatureRule(Rect area)
        {
            Fill(new Rect(area.x, area.yMax - 5, area.width, 1), DocumentRule);
            Label(new Rect(area.x, area.yMax - 3, area.width, 18), "Подпись администратора", caption, 13, SoftInk);
        }

        private static void TraceLedgerSegment(GuildInkSurface surface, Vector2 from, Vector2 to) =>
            surface.Line(Vector2.Scale(LedgerInkSize, from), Vector2.Scale(LedgerInkSize, to), LedgerNibWidth);

        private void DrawDayTransition(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            float elapsed = Time.unscaledTime - dayFadeAt;
            float fadeOut = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.86f, DayTransitionDuration, elapsed));
            float curtain = Mathf.SmoothStep(0, 1, elapsed / .48f) * fadeOut;
            var screen = new Rect(0, 0, width, height);
            if (!dayChangedDuringFade && elapsed < .48f) DrawLedger(width, height, true);
            Fill(screen, new Color(.045f, .037f, .059f, curtain));

            float dawn = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.23f, 1.12f, elapsed));
            if (daybreakArt)
            {
                Color previous = GUI.color;
                GUI.color = new Color(.85f, .82f, .84f, dawn * fadeOut);
                GUI.DrawTexture(screen, daybreakArt, ScaleMode.ScaleAndCrop);
                GUI.color = previous;
            }

            float reveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.52f, 1.12f, elapsed));
            float letters = reveal * fadeOut;
            float midX = width * .5f;
            float midY = height * .5f + (1 - reveal) * 9;
            dayTitleStyle ??= MakeStyle(titleFont, TextAnchor.MiddleCenter, false);
            var title = new Rect(0, midY - 110, width, 145);
            var shadow = new Color(.075f, .055f, .095f, .73f * letters);
            Label(new Rect(title.x, title.y + 3, width, title.height), transitionDayTitle, dayTitleStyle, 116, shadow);
            Label(title, transitionDayTitle, dayTitleStyle, 116, new Color(1, .94f, .8f, letters));

            float dateReveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.81f, 1.38f, elapsed));
            float dateAlpha = dateReveal * fadeOut;
            float dateY = midY + 57;
            var gold = new Color(1, .83f, .58f, dateAlpha);
            float lineLength = 65 * dateReveal;
            Fill(new Rect(midX - 105 - lineLength, dateY, lineLength, 1), gold);
            Fill(new Rect(midX + 105, dateY, lineLength, 1), gold);
            Diamond(midX - 96, dateY, 5, gold);
            Diamond(midX + 96, dateY, 5, gold);
            Label(new Rect(0, dateY - 21, width, 46), transitionDateText, center, 25, gold);
        }
    }
}
