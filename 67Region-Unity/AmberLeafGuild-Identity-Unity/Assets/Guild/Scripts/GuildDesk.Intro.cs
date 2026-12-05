using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const long CoverIntroTitleFrame = 350;
        private static bool coverIntroAttempted;
        private VideoPlayer coverIntro;
        private AudioSource coverIntroAudio;
        private float coverIntroDeadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCoverIntro() => coverIntroAttempted = false;

        private void StartCoverIntro()
        {
            if (coverIntroAttempted) return;
            coverIntroAttempted = true;
            string path = Path.Combine(Application.streamingAssetsPath, "intro2.mp4");
            if (!File.Exists(path)) return;

            coverIntroAudio = gameObject.AddComponent<AudioSource>();
            coverIntroAudio.playOnAwake = false;
            coverIntroAudio.spatialBlend = 0;

            coverIntro = gameObject.AddComponent<VideoPlayer>();
            coverIntro.playOnAwake = false;
            coverIntro.source = VideoSource.Url;
            coverIntro.url = path;
            coverIntro.renderMode = VideoRenderMode.APIOnly;
            coverIntro.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            coverIntro.waitForFirstFrame = true;
            coverIntro.skipOnDrop = true;
            coverIntro.audioOutputMode = VideoAudioOutputMode.AudioSource;
            coverIntro.controlledAudioTrackCount = 1;
            coverIntro.EnableAudioTrack(0, true);
            coverIntro.SetTargetAudioSource(0, coverIntroAudio);
            coverIntro.prepareCompleted += PlayCoverIntro;
            coverIntro.loopPointReached += FinishCoverIntro;
            coverIntro.errorReceived += FailCoverIntro;
            coverIntroDeadline = Time.realtimeSinceStartup + 8f;
            coverIntro.Prepare();
        }

        private void PlayCoverIntro(VideoPlayer player)
        {
            if (coverIntro != player) return;
            // A missing decoder callback must not leave the game on a black screen.
            coverIntroDeadline = Time.realtimeSinceStartup + Mathf.Max(10f, (float)player.length + 5f);
            player.Play();
        }

        private void FinishCoverIntro(VideoPlayer player)
        {
            if (coverIntro == player) StopCoverIntro();
        }

        private void FailCoverIntro(VideoPlayer player, string error)
        {
            if (coverIntro != player) return;
            Debug.LogWarning("Intro video: " + error);
            StopCoverIntro();
        }

        private void StopCoverIntro()
        {
            if (!coverIntro) return;
            var player = coverIntro;
            coverIntro = null;
            player.prepareCompleted -= PlayCoverIntro;
            player.loopPointReached -= FinishCoverIntro;
            player.errorReceived -= FailCoverIntro;
            player.Stop();
            coverIntroAudio.Stop();
            Destroy(player);
            Destroy(coverIntroAudio);
            coverIntroAudio = null;
            // Do not forward input from the last video frame to any cover button.
            settingsClosedFrame = Time.frameCount;
        }

        private void DrawCoverIntro(float width, float height)
        {
            if (Event.current.type != EventType.Repaint) return;
            var area = new Rect(0, 0, width, height);
            Fill(area, Color.black);
            long frame = coverIntro.frame;
            if (frame >= 0 && coverIntro.texture)
            {
                // The scene cuts to a black title card. Keep the entire logo in view.
                var scale = frame < CoverIntroTitleFrame ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit;
                GUI.DrawTexture(area, coverIntro.texture, scale);
            }

            var hint = new Rect(width - 212, height - 61, 170, 33);
            Fill(hint, new Color(0, 0, 0, .7f));
            Label(hint, "Esc  ·  Пропустить", center, 17, Ivory);
        }
    }
}
