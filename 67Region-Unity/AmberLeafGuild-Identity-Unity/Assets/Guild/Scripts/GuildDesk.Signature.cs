using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const int SignatureWidth = 808;
        private const int SignatureHeight = 184;
        private GuildInkSurface signaturePaper;
        private bool retraceSignature = true;
        private bool signatureHeld;
        private bool signatureInside;
        private Vector2 previousPointer;
        private int signatureControl;
        private float signatureHintBegan;
        private bool ShowSignatureHint => panel == Panel.Signature && !signatureHeld && !HasSignature;
        private static readonly Color HintYellow = new Color32(255, 216, 70, 255);
        private static readonly Color SignatureArrow = new Color32(195, 154, 117, 255);
        private static readonly Vector2[] SignatureExample =
        {
            new(18,51), new(27,43), new(40,28), new(52,18), new(60,16),
            new(63,21), new(60,31), new(51,45), new(40,56), new(33,58),
            new(30,54), new(33,48), new(43,43), new(57,41), new(69,39),
            new(76,38), new(75,46), new(81,46), new(93,36), new(97,36),
            new(96,44), new(102,44), new(115,36), new(123,38), new(134,39), new(147,34)
        };

        private void DrawSignatureHint(Rect contract, Rect pad)
        {
            if (Event.current.type != EventType.Repaint) return;
            const float hintWidth = 218;
            var card = new Rect(contract.xMin - 35 - hintWidth, pad.center.y - 67, hintWidth, 134);
            var sample = new Rect(card.x + 15, card.y + 15, 188, 72);
            float elapsed = Time.unscaledTime - signatureHintBegan;
            float phase = Mathf.Repeat(elapsed, 3.2f);
            bool pressed = phase >= .33f && phase < 2f;
            float drawn = Mathf.Clamp01((phase - .33f) / 1.57f) * (SignatureExample.Length - 1);
            int segment = Mathf.Min(Mathf.FloorToInt(drawn), SignatureExample.Length - 2);
            float inkOpacity = 1f - Mathf.InverseLerp(2.9f, 3.2f, phase);
            Color sampleInk = new Color(Ink.r, Ink.g, Ink.b, inkOpacity);

            Frame(card, false);
            Fill(sample, Ivory, parchment);
            Stroke(sample, DocumentRule);
            Fill(new Rect(sample.x + 11, sample.y + 57, sample.width - 22, 1), DocumentRule);
            for (int i = 0; i < segment; i++)
                DrawHintLine(sample.position + SignatureExample[i], sample.position + SignatureExample[i + 1], 2.4f, sampleInk);
            Vector2 nib = sample.position + Vector2.Lerp(SignatureExample[segment], SignatureExample[segment + 1], drawn - segment);
            if (drawn > segment)
                DrawHintLine(sample.position + SignatureExample[segment], nib, 2.4f, sampleInk);
            if (pressed) Diamond(nib.x, nib.y, 3.5f, HintYellow);
            DrawHintMouse(nib + new Vector2(10, -9), pressed);

            var button = new Rect(card.x + 16, card.y + 98, 38, 21);
            if (pressed)
            {
                Fill(button, HintYellow);
                Label(button, "ЛКМ", center, 13, Ink);
            }
            else Key(button, "ЛКМ");
            Label(new Rect(button.xMax + 9, button.y - 1, 140, 23), "Удерживай и веди", caption, 14, Ivory);

            float shift = 4f * Mathf.Sin(elapsed * 5f);
            var tip = new Vector2(pad.xMin + 13 + shift, pad.center.y);
            Vector2 tail = new Vector2(card.xMax + 10, tip.y);
            DrawHintLine(tail, tip, 7, SignatureArrow);
            DrawHintLine(tip + new Vector2(-18, -11), tip, 7, SignatureArrow);
            DrawHintLine(tip + new Vector2(-18, 11), tip, 7, SignatureArrow);
        }

        private static void DrawHintLine(Vector2 start, Vector2 end, float thickness, Color color)
        {
            Vector2 delta = end - start;
            Matrix4x4 before = GUI.matrix;
            Quaternion rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = before * Matrix4x4.TRS(start, rotation, Vector3.one);
            Fill(new Rect(-thickness * .25f, -thickness * .5f, delta.magnitude + thickness * .5f, thickness), color);
            GUI.matrix = before;
        }

        private static Vector2 SignaturePixels(Vector2 point) =>
            new Vector2(point.x * SignatureWidth, point.y * SignatureHeight);

        private static void FitSignature(System.Collections.Generic.List<System.Collections.Generic.List<Vector2>> strokes,
            Vector2 size, out float scale, out Vector2 offset)
        {
            Vector2 min = new Vector2(SignatureWidth, SignatureHeight), max = Vector2.zero;
            foreach (var stroke in strokes)
                foreach (Vector2 sample in stroke)
                {
                    Vector2 point = SignaturePixels(sample);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            Vector2 extent = max - min;
            scale = Mathf.Min((size.x - 12) / Mathf.Max(1, extent.x), (size.y - 10) / Mathf.Max(1, extent.y));
            offset = (size - extent * scale) * .5f - min * scale;
        }

        private void TraceSignature(System.Collections.Generic.List<Vector2> stroke, int index) =>
            TraceSignature(stroke, index, signaturePaper.Line);

        private static void TraceSignature(System.Collections.Generic.List<Vector2> stroke, int index,
            System.Action<Vector2, Vector2, float> line)
        {
            Vector2 a = SignaturePixels(stroke[Mathf.Max(index - 1, 0)]);
            Vector2 b = SignaturePixels(stroke[index]);
            Vector2 d = b - a;
            float width = 2.3f + .55f * Mathf.Abs(d.normalized.y);
            if (index < 2 || d.sqrMagnitude < 9)
            {
                line(a, b, width);
                return;
            }
            Vector2 incoming = a - SignaturePixels(stroke[index - 2]);
            float alignment = Vector2.Dot(incoming.normalized, d.normalized);
            if (alignment <= .15f)
            {
                line(a, b, width);
                return;
            }
            // Round a flowing turn between samples. Sharp changes of direction keep their corner.
            float reach = Mathf.Min(9, Mathf.Min(incoming.magnitude, d.magnitude) * .45f);
            Vector2 control = a + incoming.normalized * reach;
            Vector2 previous = a;
            int steps = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / 3), 2, 12);
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector2 point = Vector2.Lerp(Vector2.Lerp(a, control, t), Vector2.Lerp(control, b, t), t);
                line(previous, point, width);
                previous = point;
            }
        }

        private void DrawSignature(Rect area)
        {
            if (Event.current.type != EventType.Repaint || administratorInk.Count == 0) return;
            signaturePaper ??= new GuildInkSurface(SignatureWidth, SignatureHeight, 1.5f);
            if (retraceSignature)
            {
                signaturePaper.Clear();
                foreach (var stroke in administratorInk)
                    for (int i = 0; i < stroke.Count; i++)
                        TraceSignature(stroke, i);
                retraceSignature = false;
            }
            signaturePaper.Upload();
            Fill(area, Ink, signaturePaper.Texture);
        }

        private void ReleaseLiftedSignature()
        {
            if (signatureHeld || signatureControl == 0) return;
            if (GUIUtility.hotControl == signatureControl) GUIUtility.hotControl = 0;
            signatureControl = 0;
        }

        private void ReadSignature(Rect area)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(0x451eca, FocusType.Passive);
            Vector2 position = new Vector2((paperPointer.x - area.x) / area.width,
                                           (paperPointer.y - area.y) / area.height);
            EventType type = e.GetTypeForControl(id);
            if (type == EventType.MouseDown && e.button == 0 && area.Contains(paperPointer))
            {
                GUIUtility.hotControl = signatureControl = id;
                signatureHeld = signatureInside = true;
                previousPointer = position;
                RecordSignaturePoint(position, true);
                e.Use();
            }
            else if (signatureHeld && (type == EventType.MouseDrag || (e.rawType == EventType.MouseUp && e.button == 0)))
            {
                ExtendSignature(position);
                if (e.rawType == EventType.MouseUp)
                {
                    signatureHeld = false;
                    signatureControl = GUIUtility.hotControl = 0;
                }
                e.Use();
            }
            else if (signatureHeld && e.rawType == EventType.Ignore)
                signatureHeld = false;
        }

        private void ExtendSignature(Vector2 next)
        {
            Vector2 start = previousPointer;
            previousPointer = next;
            Vector2 delta = next - start;
            float entry = 0, exit = 1;
            // Clip the motion to the pad. Lift the nib outside so two visits to an edge never join.
            bool crosses = ClipSignatureAxis(start.x, delta.x, ref entry, ref exit)
                        && ClipSignatureAxis(start.y, delta.y, ref entry, ref exit);
            if (crosses)
            {
                if (!signatureInside) RecordSignaturePoint(start + delta * entry, true);
                RecordSignaturePoint(start + delta * exit, false);
            }
            signatureInside = next.x >= 0 && next.x <= 1 && next.y >= 0 && next.y <= 1;
        }

        private static bool ClipSignatureAxis(float p, float d, ref float entry, ref float exit)
        {
            if (Mathf.Abs(d) < .000001f) return p >= 0 && p <= 1;
            float a = -p / d, b = (1 - p) / d;
            entry = Mathf.Max(entry, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return entry <= exit;
        }

        private void UndoSignature()
        {
            if (administratorInk.Count == 0) return;
            var stroke = administratorInk[administratorInk.Count - 1];
            signaturePointCount -= stroke.Count;
            for (int i = 1; i < stroke.Count; i++)
                signatureInkLength -= SignaturePixels(stroke[i] - stroke[i - 1]).magnitude / SignatureWidth;
            administratorInk.RemoveAt(administratorInk.Count - 1);
            signatureInkLength = administratorInk.Count == 0 ? 0 : Mathf.Max(0, signatureInkLength);
            retraceSignature = true;
        }
    }
}
