using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private GuildPenAlphabet penAlphabet;
        private Texture2D writingHand;
        private Texture2D writingPaper;
        private int completedLetters;
        private float letterProgress;
        private bool showInkKeys;
        private void AdvancePen(float delta)
        {
            penAlphabet ??= new GuildPenAlphabet();
            float remaining = Mathf.Min(delta, .12f);
            while (completedLetters < applicationInk.Length && remaining > 0)
            {
                char letter = applicationInk[completedLetters];
                var glyph = penAlphabet.Find(letter);
                float duration = glyph == null ? .095f : Mathf.Clamp(.07f + glyph.Length * .0023f, .11f, .24f);
                float catchUp = Mathf.Clamp(1f + (applicationInk.Length - completedLetters - 1) * .28f, 1f, 9f);
                duration /= catchUp;
                float used = Mathf.Min(remaining, (1 - letterProgress) * duration);
                if (letterProgress == 0 && used > 0 && !char.IsWhiteSpace(letter)) PlayQuillStroke();
                letterProgress += used / duration;
                remaining -= used;
                if (letterProgress < .9999f) break;
                letterProgress = 0;
                completedLetters++;
            }
            if (submission == Submission.FinishingText && completedLetters == applicationInk.Length) BeginApplicationSignature();
        }

        private void ResetPen()
        {
            completedLetters = 0;
            letterProgress = 0;
            returnCursorToInk = false;
            submission = Submission.Editing;
        }

        private void DrawWritingHand(Vector2 nib, float size, float opacity)
        {
            if (!writingHand) writingHand = Resources.Load<Texture2D>("Guild/WritingHand");
            if (!writingHand) return;
            // Measured at the dark point of the metal nib in the transparent source sprite.
            var rect = new Rect(nib.x - size * .0558f, nib.y - size * .670f, size, size);
            Fill(rect, new Color(1, 1, 1, opacity), writingHand);
        }

        private void BlankSheet(Rect sheet)
        {
            writingPaper ??= Texture("Писчая бумага", new Color32(248, 232, 197, 255), 5, 3);
            Fill(new Rect(sheet.x + 4, sheet.y + 5, sheet.width, sheet.height), new Color(0, 0, 0, .27f));
            Fill(new Rect(sheet.x + 2, sheet.y + 2, sheet.width, sheet.height), new Color32(201, 172, 129, 255));
            Fill(sheet, Color.white, writingPaper);
        }
    }
}
