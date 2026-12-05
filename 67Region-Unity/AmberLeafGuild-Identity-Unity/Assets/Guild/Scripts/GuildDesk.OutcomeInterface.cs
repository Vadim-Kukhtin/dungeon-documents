using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float RequirementsStart = .82f;
        private const float MarkerStart = 1.62f;
        private const float OutcomeRevealAt = 3.85f;
        private const float OutcomeRadarScale = 1.35f;

        private Expedition outcomePreview;
        private GuildMissionBounce outcomeBounce;
        private Panel outcomeBack;
        private float outcomeStartedAt;
        private Texture2D outcomeDot;

        private float OutcomeElapsed => Mathf.Max(0, Time.time - outcomeStartedAt);

        private void OpenMissionOutcome(Expedition expedition, Panel back)
        {
            expedition.outcomeShown = true;
            showingAudit = false;
            outcomePreview = expedition;
            outcomeBounce = new GuildMissionBounce(expedition.attempt, revealLanding: !expedition.HasReceiptRuling);
            outcomeBack = back;
            outcomeStartedAt = Time.time;
            SetPanel(Panel.MissionOutcome);
        }

        private void ContinueMissionOutcome()
        {
            if (HasOutcome(OutcomeElapsed))
                CloseMissionOutcome();
            else
                outcomeStartedAt = Time.time - OutcomeRevealAt;
        }

        private void CloseMissionOutcome()
        {
            outcomePreview = null;
            outcomeBounce = null;
            SetPanel(outcomeBack);
        }

        private static bool HasOutcome(float elapsed) => elapsed >= OutcomeRevealAt - .0001f;

        private void DrawMissionOutcome(float width, float height)
        {
            Expedition expedition = outcomePreview;
            if (showingAudit) { DrawAudit(width, height, expedition); return; }
            float elapsed = OutcomeElapsed;
            bool revealed = HasOutcome(elapsed);
            float statsReveal = Mathf.SmoothStep(0, 1, (elapsed - .11f) / .68f);
            float requirementsReveal = Mathf.SmoothStep(0, 1, (elapsed - RequirementsStart) / (MarkerStart - RequirementsStart));
            int chance = Mathf.RoundToInt(expedition.departureOdds.SuccessTenths * requirementsReveal);

            Fill(new Rect(0, 0, width, height), new Color(.07f, .041f, .031f, .72f));
            var box = new Rect((width - 650) * .5f, (height - 639) * .5f + 5, 650, 639);
            Frame(box, true);
            var title = new Rect(box.x + 18, box.y + 17, box.width - 36, 75);
            Fill(title, Color.white, darkGrain);
            Stroke(title, new Color32(157, 105, 59, 255));
            Label(new Rect(title.x + 17, title.y + 7, title.width - 34, 23), "ОТЧЁТ  ·  " + expedition.visitor.name, caption, 14, Gold);
            Label(new Rect(title.x + 17, title.y + 29, title.width - 34, 40), expedition.mission.title, heading, 32, Ivory);

            var plot = new Vector2(box.center.x, box.y + 277);
            DrawRadarTexture(plot, OutcomeRadarScale, expedition.departureStats, expedition.attempt.requirements,
                statsReveal, requirementsReveal);
            for (int i = 0; i < AdventurerStats.Count; i++)
            {
                Vector2 axis = GuildMission.Axis(i);
                Vector2 at = plot + new Vector2(axis.x, -axis.y) * (GuildMissionRadar.BadgeRadius * OutcomeRadarScale);
                if (Mathf.Abs(axis.x) < .01f)
                    at.y -= axis.y * 30;
                else
                    at.x += Mathf.Sign(axis.x) * 71;
                Label(new Rect(at.x - 55, at.y - 11, 110, 22), AdventurerStats.Label(i), center, 15, Ink);
            }
            if (elapsed >= MarkerStart && (!revealed || !expedition.HasReceiptRuling))
                DrawOutcomeMarker(plot, expedition, elapsed, revealed);

            Diamond(box.x + 35, box.y + 452, 7, Moss);
            Label(new Rect(box.x + 48, box.y + 441, 159, 22), "Реальные силы", caption, 14, Ink);
            Diamond(box.xMax - 163, box.y + 452, 7, new Color32(167, 109, 34, 255));
            Label(new Rect(box.xMax - 150, box.y + 441, 126, 22), "Зона задания", caption, 14, Ink);

            bool differs = expedition.registryChanceTenths.HasValue &&
                expedition.registryChanceTenths.Value != expedition.departureOdds.SuccessTenths;
            var badge = new Rect(box.center.x + (differs ? 8 : -126), box.y + 472, 252, 49);
            if (differs)
            {
                var record = new Rect(box.center.x-260,badge.y,252,badge.height);
                Stroke(record,DocumentRule);
                Label(new Rect(record.x+14,record.y+4,139,37),"По реестру",caption,15,SoftInk);
                Label(new Rect(record.x+158,record.y+3,91,39),GuildMission.Odds.Percent(expedition.registryChanceTenths.Value),heading,31,Ink);
            }
            Fill(badge, new Color32(203, 147, 63, 255));
            Stroke(badge, SoftInk);
            Fill(new Rect(badge.x + 4, badge.yMax - 6, badge.width - 8, 3), new Color32(149, 100, 53, 255));
            Fill(new Rect(badge.x + 4, badge.yMax - 6, (badge.width - 8) * (chance / (float)GuildMission.Odds.FullCoverageTenths), 3), Ivory);
            Label(new Rect(badge.x + 13, badge.y + 4, 148, 37), "Фактический шанс", caption, 15, Ink);
            Label(new Rect(badge.x + 158, badge.y + 3, 91, 39), GuildMission.Odds.Percent(chance), heading, 33, Ink);

            DrawOutcomeStatus(new Rect(box.x + 18, box.y + 533, box.width - 36, 42), expedition, elapsed, revealed);
            if (revealed && expedition.ItemProof && expedition.verdict != Verdict.Pending
                && Button(new Rect(box.x + 21, box.y + 586, 186, 35), "Сверка заказчика"))
                showingAudit = true;
            string action = revealed ? (outcomeBack == Panel.Campaign ? "К сводке  ·  E" : "К отчёту  ·  E") : "Показать итог  ·  E";
            if (Button(new Rect(box.center.x - 108, box.y + 586, 216, 35), action))
                ContinueMissionOutcome();
        }

        private void DrawOutcomeStatus(Rect box, Expedition expedition, float elapsed, bool revealed)
        {
            if (!revealed)
            {
                string status = elapsed < RequirementsStart ? "Характеристики при отправке"
                    : elapsed < MarkerStart ? "Сравниваем с требованиями" : expedition.HasReceiptRuling ? "Оформляем решение" : "Проверяем попадание";
                Label(box, status, center, 16, SoftInk);
                return;
            }

            string totem = expedition.usedTotem && expedition.outcome == GuildMission.Outcome.Failure ? " · тотем спас жизнь" : "";
            if (expedition.HasReceiptRuling)
            {
                Fill(box, expedition.Credited ? Moss : Burgundy);
                string document = expedition.HasReceiptSignature ? "" : " · лист без подписи";
                Label(box, ReportStatus(expedition) + document + totem, center, 19, Ivory);
                return;
            }

            string result = expedition.outcome switch
            {
                GuildMission.Outcome.Success when expedition.forgotClientSignature => "Работа выполнена · нет подписи заказчика",
                GuildMission.Outcome.Success when !expedition.Credited && !expedition.ProofPending => "Работа выполнена · отчёт отклонён",
                GuildMission.Outcome.Success => "Поручение выполнено",
                GuildMission.Outcome.Failure when CaughtForgery(expedition) => "Поручение провалено · подлог раскрыт",
                GuildMission.Outcome.Failure => "Поручение провалено",
                _ => "Провал · Потери · " + expedition.casualty.DisplayName
            };
            Color light = OutcomeColor(expedition.outcome);
            Color dark = expedition.outcome == GuildMission.Outcome.Success
                ? new Color32(38, 75, 54, 255)
                : new Color32(108, 45, 49, 255);
            Fill(box, dark);
            Stroke(box, light);
            Label(box, result + totem, center, 19, Ivory);
        }

        private void DrawOutcomeMarker(Vector2 plot, Expedition expedition, float elapsed, bool revealed)
        {
            if (Event.current.type != EventType.Repaint) return;
            outcomeDot ??= MakeOutcomeDot();
            float travel = Mathf.Clamp01((elapsed - MarkerStart) / (OutcomeRevealAt - MarkerStart));
            Vector2 point = OutcomeMarkerPosition(plot, travel);
            if (!revealed)
            {
                for (int i = 5; i > 0; i--)
                {
                    float t = travel - .021f * i;
                    if (t > 0)
                        OutcomeCircle(OutcomeMarkerPosition(plot, t), 5 - i * .45f,
                            new Color(.97f, .77f, .44f, .30f - .04f * i));
                }
                float pulse = .5f + .5f * Mathf.Sin(elapsed * 16);
                OutcomeCircle(point, 18 + pulse * 5, new Color(.98f, .71f, .32f, .19f));
                OutcomeCircle(point, 12, Ivory);
                OutcomeCircle(point, 8, new Color32(39, 86, 85, 255));
                return;
            }

            float impact = Mathf.Clamp01((elapsed - OutcomeRevealAt) / .3f);
            Color seal = OutcomeColor(expedition.outcome);
            Color glow = seal;
            glow.a = (1 - impact) * .44f;
            OutcomeCircle(point, 34 + impact * 31, glow);
            float size = 29 + 6 * Mathf.Sin(Mathf.PI * impact);
            OutcomeCircle(point, size, Ivory);
            OutcomeCircle(point, size - 4, seal);
            if (expedition.outcome == GuildMission.Outcome.Success)
            {
                SealStroke(point + new Vector2(-7, 0), point + new Vector2(-2, 5));
                SealStroke(point + new Vector2(-2, 5), point + new Vector2(8, -6));
            }
            else
            {
                SealStroke(point + new Vector2(-6, -6), point + new Vector2(6, 6));
                SealStroke(point + new Vector2(-6, 6), point + new Vector2(6, -6));
            }
        }

        private static Color OutcomeColor(GuildMission.Outcome outcome) => outcome switch
        {
            GuildMission.Outcome.Success => GuildMissionRadar.Success,
            GuildMission.Outcome.Failure => GuildMissionRadar.Failure,
            _ => GuildMissionRadar.Loss
        };

        private Vector2 OutcomeMarkerPosition(Vector2 plot, float travel)
        {
            Vector2 point = outcomeBounce.Position(travel);
            return plot + new Vector2(point.x, -point.y) * (GuildMissionRadar.PlotRadius * OutcomeRadarScale);
        }

        private void OutcomeCircle(Vector2 at, float size, Color color) =>
            Fill(new Rect(at.x - size * .5f, at.y - size * .5f, size, size), color, outcomeDot);

        private static void SealStroke(Vector2 start, Vector2 end)
        {
            Vector2 edge = end - start;
            Matrix4x4 before = GUI.matrix;
            Quaternion rotation = Quaternion.Euler(0, 0, Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg);
            // Rotate in the outcome window's coordinates and then apply the UI scale.
            GUI.matrix = before * Matrix4x4.TRS(new Vector3(start.x, start.y, 0), rotation, Vector3.one);
            Fill(new Rect(-1, -1.45f, edge.magnitude + 2, 2.9f), Ink);
            GUI.matrix = before;
        }

        private static Texture2D MakeOutcomeDot()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Печать исхода",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            var center = Vector2.one * (size * .5f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float edge = size * .5f - .75f - (new Vector2(x + .5f, y + .5f) - center).magnitude;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(edge) * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
