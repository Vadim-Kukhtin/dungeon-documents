using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float TrackFadeSeconds = 1.4f;
        private readonly System.Random musicRandom = new System.Random();
        private AudioSource hallMusic;
        private AudioClip[] hallTracks;
        private int nextTrackIndex;
        private float hallMusicGain;
        private enum DeskCue
        {
            Step, StepB, Seal, Cord, DeskBell, PageTurnA, PageTurnB, Quill, Coins, Achievement,
            PaperLift, PaperPlace, PaperCrumple, PaperThrow, PaperImpact, BoardPin,
            Basket, CardHandle, DoorOpen, DoorClose, OrbReveal, HexPulse
        }
        private readonly AudioClip[] deskCues = new AudioClip[(int)DeskCue.HexPulse + 1];
        private AudioSource hexAudio;
        private bool nextStepB, nextPageB;
        private float nextQuillAt, nextPageAt;
        private int lastCoinSoundFrame = -1;
        private float walked, musicLevel;

        private void StartHallAudio()
        {
            musicLevel = Mathf.Clamp01(GuildPreferences.Read("GuildMusic", .38f));
            hallMusic = gameObject.AddComponent<AudioSource>();
            hallMusic.playOnAwake = false;
            hallMusic.spatialBlend = 0;
            hallMusic.volume = 0;
            hallTracks = Resources.LoadAll<AudioClip>("Guild/Music");
            nextTrackIndex = hallTracks.Length;
            foreach (DeskCue cue in System.Enum.GetValues(typeof(DeskCue)))
                deskCues[(int)cue] = Resources.Load<AudioClip>("Guild/Audio/" + cue);
            hexAudio = gameObject.AddComponent<AudioSource>();
            hexAudio.playOnAwake = false;
            hexAudio.volume = .12f;
            hexAudio.clip = deskCues[(int)DeskCue.HexPulse];
        }

        private void PlayDeskSound(DeskCue cue, float volume) => sound.PlayOneShot(deskCues[(int)cue], volume);

        private void PlayPaperLift() => PlayDeskSound(DeskCue.PaperLift, .40f);
        private void PlayPaperPlace() => PlayDeskSound(DeskCue.PaperPlace, .44f);
        private void PlayPaperCrumple() => PlayDeskSound(DeskCue.PaperCrumple, .40f);
        private void PlayPaperThrow() => PlayDeskSound(DeskCue.PaperThrow, .19f);
        private void PlayPaperImpact() => PlayDeskSound(DeskCue.PaperImpact, .14f);
        private void PlayBasket() => PlayDeskSound(DeskCue.Basket, .24f);
        private void PlayBoardPin() => PlayDeskSound(DeskCue.BoardPin, .30f);
        private void PlayCardHandle() => PlayDeskSound(DeskCue.CardHandle, .33f);
        private void PlayCoins()
        {
            // A single settlement can credit both a commission and an enrollment fee.
            if (lastCoinSoundFrame == Time.frameCount) return;
            lastCoinSoundFrame = Time.frameCount;
            PlayDeskSound(DeskCue.Coins, .50f);
        }

        private void PlayDoorOpen() => PlayDeskSound(DeskCue.DoorOpen, .21f);
        private void PlayDoorClose() => PlayDeskSound(DeskCue.DoorClose, .16f);

        private void PlayPageTurn()
        {
            if (Time.unscaledTime < nextPageAt) return;
            PlayDeskSound(nextPageB ? DeskCue.PageTurnB : DeskCue.PageTurnA, .42f);
            nextPageB = !nextPageB;
            nextPageAt = Time.unscaledTime + .14f;
        }

        private void PlayQuillStroke()
        {
            if (Time.unscaledTime < nextQuillAt) return;
            PlayDeskSound(DeskCue.Quill, .16f);
            nextQuillAt = Time.unscaledTime + .23f;
        }

        private void MixHallMusic()
        {
            if (coverIntro || hallTracks.Length == 0 || AudioListener.pause) return;
            if (!hallMusic.isPlaying)
            {
                if (hallMusic.clip && hallMusic.clip.loadState == AudioDataLoadState.Loading) return;
                PlayNextHallTrack();
            }

            bool foreground = npcSpeech.Busy || (!ControlMenuOpen && panel != Panel.None && panel != Panel.Cover);
            float blend = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 1.1f);
            hallMusicGain = Mathf.Lerp(hallMusicGain, musicLevel * (foreground ? .18f : .34f), blend);
            AudioClip track = hallMusic.clip;
            int sample = hallMusic.timeSamples;
            float edgeSeconds = Mathf.Min(sample, track.samples - sample) / (float)track.frequency;
            hallMusic.volume = musicLevel == 0 ? 0 : hallMusicGain * Mathf.SmoothStep(0, 1, edgeSeconds / TrackFadeSeconds);
        }

        private void PlayNextHallTrack()
        {
            if (nextTrackIndex == hallTracks.Length)
            {
                for (int i = hallTracks.Length - 1; i > 0; i--)
                {
                    int j = musicRandom.Next(i + 1);
                    (hallTracks[i], hallTracks[j]) = (hallTracks[j], hallTracks[i]);
                }
                if (hallTracks.Length > 1 && hallTracks[0] == hallMusic.clip)
                {
                    int j = musicRandom.Next(1, hallTracks.Length);
                    (hallTracks[0], hallTracks[j]) = (hallTracks[j], hallTracks[0]);
                }
                nextTrackIndex = 0;
            }
            hallMusic.volume = 0;
            hallMusic.clip = hallTracks[nextTrackIndex++];
            hallMusic.Play();
        }

        private void Footfall(GuildActor walker, float distance)
        {
            walked += distance;
            if (walked < .96f) return;
            walked %= .96f;
            float near = Mathf.InverseLerp(outside.position.z, guestSpot.position.z, walker.transform.position.z);
            PlayDeskSound(nextStepB ? DeskCue.StepB : DeskCue.Step, Mathf.Lerp(.07f, .30f, near));
            nextStepB = !nextStepB;
        }
    }
}
