using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float CipherSnapAngle = 5f;
        private const float CipherReadTime = .85f;
        private GuildCipherSphere clipCipherSphere;
        private GUIStyle cipherTitle;
        private ClipLanguage cipherLanguage;
        private Panel cipherReturnPanel;
        // Indexed by ClipLanguage. Irma's sample needs a mostly vertical turn,
        // Bob's a broad horizontal sweep, and Veyra's a diagonal in the opposite direction.
        private static readonly Vector2[] CipherStarts = { new(68f, -20f), new(-26f, 46f), new(-78f, -58f) };
        private readonly Vector2[] cipherRotations = (Vector2[])CipherStarts.Clone();
        private float cipherYaw => cipherRotations[(int)cipherLanguage].x;
        private float cipherPitch => cipherRotations[(int)cipherLanguage].y;
        private float cipherSolvedAt = -1f;
        private bool cipherDragging;
        private Vector2 cipherPointer;

        private void BeginClipCipher(ClipLanguage language = ClipLanguage.Bob)
        {
            if (!CreatureClipReceived || KnowsClipLanguage(language)) return;
            if (language == ClipLanguage.Elvish)
            {
                if (!CanTuneIrmaClip) return;
            }
            else if (!CanTuneVisitorClip || VisitorClipLanguage != language) return;

            OpenCipherSphere(language);
        }

        private void OpenCipherSphere(ClipLanguage language)
        {
            cipherLanguage = language;
            cipherReturnPanel = panel;
            cipherSolvedAt = -1f;
            cipherDragging = false;
            SetPanel(Panel.ClipCipher);
        }

        private void CloseClipCipher()
        {
            if (adminActivity == AdminActivity.Cipher) ReturnToAdmin();
            else SetPanel(cipherReturnPanel);
        }

        private void RollCipherStarts(int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < CipherStarts.Length; i++)
                cipherRotations[i] = CipherStarts[i] + new Vector2(random.Next(-6, 7), random.Next(-6, 7));
        }

        private void RestoreCipherRotations(Vector2[] saved)
        {
            for (int i = 0; i < cipherRotations.Length; i++)
            {
                Vector2 pose = saved != null && i < saved.Length ? saved[i] : CipherStarts[i];
                cipherRotations[i] = pose.x >= -180f && pose.x <= 180f && pose.y >= -80f && pose.y <= 80f
                    ? pose : CipherStarts[i];
            }
        }

        // A fast drag can pass through the reading angle between two GUI events.
        // Restrict the path to the horizontal band, then check if it crosses any full turn.
        private static bool CrossesCipherAlignment(Vector2 from, Vector2 turn)
        {
            if (turn == Vector2.zero) return false;
            float enter = 0f, exit = 1f;
            if (Mathf.Abs(turn.y) < .0001f)
            {
                if (Mathf.Abs(from.y) > CipherSnapAngle) return false;
            }
            else
            {
                float a = (-CipherSnapAngle - from.y) / turn.y;
                float b = (CipherSnapAngle - from.y) / turn.y;
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                if (enter > exit) return false;
            }
            float firstYaw = from.x + turn.x * enter, lastYaw = from.x + turn.x * exit;
            return Mathf.Ceil((Mathf.Min(firstYaw, lastYaw) - CipherSnapAngle) / 360f) <=
                Mathf.Floor((Mathf.Max(firstYaw, lastYaw) + CipherSnapAngle) / 360f);
        }

        private static Rect ClipCipherSphereBounds(float width, float height)
        {
            float size = Mathf.Min(540f, width - 96f, height - 230f);
            return new Rect((width - size) * .5f, (height - size) * .5f - 10f, size, size);
        }

        private static Rect ClipCipherReturnRect(float width, float height)
        {
            Rect sphere = ClipCipherSphereBounds(width, height);
            return new Rect((width - 204f) * .5f, sphere.yMax + 48f, 204f, 41f);
        }

        private void ReadCipherDrag(Rect bounds)
        {
            Event e = Event.current;
            // The desk captures this pointer before applying the resolution-dependent GUI matrix.
            Vector2 mouse = paperPointer;
            if (e.type == EventType.MouseDown && e.button == 0 &&
                cipherSolvedAt < 0f && (mouse - bounds.center).sqrMagnitude <= bounds.width * bounds.width * .23f)
            {
                cipherPointer = mouse;
                cipherDragging = true;
                e.Use();
            }
            else if (cipherDragging && e.button == 0 &&
                     (e.rawType == EventType.MouseDrag || e.rawType == EventType.MouseUp))
            {
                Vector2 turn = (mouse - cipherPointer) * (180f / bounds.width);
                cipherPointer = mouse;
                Vector2 from = cipherRotations[(int)cipherLanguage];
                var pose = new Vector2(Mathf.DeltaAngle(0f, from.x + turn.x), Mathf.Clamp(from.y + turn.y, -80f, 80f));
                bool aligned = CrossesCipherAlignment(from, turn);
                cipherRotations[(int)cipherLanguage] = aligned ? Vector2.ClampMagnitude(pose, CipherSnapAngle) : pose;
                if (aligned)
                {
                    cipherSolvedAt = Time.unscaledTime;
                    cipherDragging = false;
                    LearnClipLanguage(cipherLanguage);
                    PlayDeskSound(DeskCue.OrbReveal, .30f);
                }
                if (e.rawType == EventType.MouseUp) cipherDragging = false;
                e.Use();
            }
        }

        private void DrawClipCipher(float width, float height)
        {
            Rect sphere = ClipCipherSphereBounds(width, height);
            Rect plate = new Rect(sphere.x - 52f, sphere.y - 64f, sphere.width + 104f, sphere.height + 168f);
            Fill(new Rect(0, 0, width, height), new Color32(27, 17, 24, 178));
            Frame(plate, false);
            cipherTitle ??= MakeStyle(titleFont, TextAnchor.MiddleCenter, false);
            string title = cipherLanguage switch
            {
                ClipLanguage.Elvish => "Эльфийский язык",
                ClipLanguage.Infernal => "Инфернальный язык",
                _ => "Язык Боба"
            };
            Label(new Rect(plate.x + 15f, plate.y + 13f, plate.width - 30f, 44f), title, cipherTitle, 34, Ivory);

            ReadCipherDrag(sphere);
            bool solved = cipherSolvedAt >= 0f;
            float elapsed = Time.unscaledTime - cipherSolvedAt;
            float settle = solved ? Mathf.SmoothStep(0f, 1f, elapsed / .30f) : 0f;
            if (Event.current.type == EventType.Repaint)
            {
                clipCipherSphere ??= new GuildCipherSphere();
                clipCipherSphere.Draw(sphere, cipherLanguage, cipherYaw * (1f - settle), cipherPitch * (1f - settle), settle);
            }

            string hint = !solved ? "Удерживай ЛКМ и вращай сферу, чтобы совместить знаки." : cipherLanguage switch
            {
                ClipLanguage.Elvish => "Теперь ты понимаешь эльфийскую речь.",
                ClipLanguage.Infernal => "Теперь ты понимаешь инфернальную речь.",
                _ => "Теперь ты понимаешь Боба."
            };
            Label(new Rect(plate.x + 10f, sphere.yMax + 1f, plate.width - 20f, 39f), hint, center, 19, Ivory);
            if ((!solved || elapsed >= CipherReadTime) &&
                BoundDialogueButton(ClipCipherReturnRect(width, height), adminActivity == AdminActivity.Cipher ? "К админ-панели" : solved ? "К разговору" : "Отложить клипсу"))
                CloseClipCipher();
        }
    }
}
