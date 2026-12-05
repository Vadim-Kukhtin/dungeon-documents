using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using SherpaOnnx;
using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildNpcSpeech : MonoBehaviour
    {
        private sealed class Line
        {
            public int version, speaker, sampleRate, startSample;
            public float speed, pitch, roughness;
            public bool slimeVoice;
            public string text, error;
            public float[] samples;
            public GuildSpeechEnvelope envelope;
        }

        private readonly object gate = new object();
        private readonly List<(Line line, AudioClip clip)> recent = new List<(Line, AudioClip)>();
        private readonly Dictionary<string, GuildActor> faces = new Dictionary<string, GuildActor>(StringComparer.Ordinal);
        private GuildActor speakerFace;
        private GuildSpeechEnvelope playingEnvelope;
        private AudioSource source;

        internal void RegisterFace(string character, GuildActor face)
        {
            if (face != null && !string.IsNullOrEmpty(character)) faces[character] = face;
        }
        private GuildVoiceSettings settings;
        private Thread worker;
        private string modelPath;
        private Line pending, ready;
        private bool warmupRequested;
        private volatile int version;
        private volatile bool quitting;
        private bool waiting;
        private float level;
        private string currentCharacter, currentText, pausedCharacter, pausedText;
        private int pausedSample, playbackStartSample;
        public bool Busy => waiting || source.isPlaying;
        internal bool Enabled => level > 0 && settings.volume > 0;
        internal bool Speaking(string character, string text) => Busy && currentCharacter == character && currentText == text;
        internal bool Preparing(string character, string text) => waiting && currentCharacter == character && currentText == text;

        internal bool TryGetPlaybackProgress(string character, string text, out float progress)
        {
            progress = 0;
            AudioClip clip = source.clip;
            if (!clip || currentCharacter != character || currentText != text) return false;
            progress = source.isPlaying ? Mathf.Clamp01((source.timeSamples - playbackStartSample) /
                (float)Mathf.Max(1, clip.samples - playbackStartSample)) : 1;
            return true;
        }
        public float Level
        {
            get => level;
            set
            {
                bool wasMuted = level == 0;
                level = Mathf.Clamp01(value);
                source.volume = level * settings.volume;
                if (level == 0 && Busy) Stop();
                if (wasMuted && source.volume > 0)
                {
                    lock (gate) { warmupRequested = true; Monitor.Pulse(gate); }
                }
            }
        }

        private void Awake()
        {
            settings = Resources.Load<GuildVoiceSettings>("Guild/VoiceSettings");
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.priority = 24;
            Level = GuildPreferences.Read("GuildVoiceVolume", 1);
            modelPath = Path.Combine(Application.streamingAssetsPath, "GuildSpeech");
            worker = new Thread(Synthesize) { IsBackground = true, Name = "Guild NPC speech" };
            worker.Start();
        }

        public void Say(string character, string text)
        {
            Stop();
            if (!Enabled || string.IsNullOrWhiteSpace(text)) return;
            currentCharacter = character;
            currentText = text;
            if (text.StartsWith(character + ":", StringComparison.Ordinal)) text = text.Substring(character.Length + 1);
            text = text.Trim().Replace("«", "").Replace("»", "").Replace("“", "").Replace("”", "")
                .Replace("от 80%", "от восьмидесяти процентов").Replace("ранга F", "ранга эф")
                .Replace("клавишей J", "клавишей джей").Replace("F2", "эф два");
            if (string.IsNullOrWhiteSpace(text)) return;
            faces.TryGetValue(character, out speakerFace);
            if (speakerFace && speakerFace.Slime && GuildSlime.IsBubbleSpeech(text))
            {
                source.clip = speakerFace.Slime.SpokenSound(text);
                source.pitch = 1;
                source.volume = level * settings.volume * .72f;
                playbackStartSample = 0;
                source.timeSamples = 0;
                source.Play();
                return;
            }
            GuildVoiceSettings.CharacterVoice voice = settings.ProfileFor(character);
            float pace = voice.pace > 0 ? Mathf.Clamp(voice.pace, .7f, 1.3f) : 1;
            var line = new Line { version = version, text = text, speaker = (int)voice.timbre, slimeVoice = character == GuildSlime.CharacterName,
                speed = Mathf.Clamp(settings.speed * pace, .65f, 1.75f), pitch = Mathf.Pow(2, voice.semitones / 12), roughness = voice.roughness };
            source.volume = level * settings.volume;
            for (int i = 0; i < recent.Count; i++)
            {
                var item = recent[i];
                if (item.line.text != text || item.line.speaker != line.speaker || item.line.slimeVoice != line.slimeVoice || item.line.speed != line.speed ||
                    item.line.pitch != line.pitch || item.line.roughness != line.roughness) continue;
                recent.RemoveAt(i);
                recent.Add(item);
                Play(item.line, item.clip);
                return;
            }
            lock (gate)
            {
                pending = line;
                waiting = true;
                Monitor.Pulse(gate);
            }
        }

        public void Stop()
        {
            lock (gate) { version++; pending = ready = null; }
            waiting = false;
            if (speakerFace != null) speakerFace.SetMouthOpening(0);
            speakerFace = null;
            playingEnvelope = null;
            source.Stop();
            source.clip = null;
        }

        internal void SuspendDialogue()
        {
            pausedText = Busy ? currentText : null;
            pausedCharacter = currentCharacter;
            pausedSample = source.isPlaying ? source.timeSamples : -1;
            Stop();
        }

        internal void ResumeDialogue()
        {
            Stop();
            if (pausedText == null) return;
            Say(pausedCharacter,pausedText);
            // A playing line is cached, including its lip-sync envelope. Pending lines are resubmitted.
            if (pausedSample >= 0 && source.isPlaying)
                source.timeSamples = Mathf.Min(pausedSample,source.clip.samples-1);
            pausedText = null;
        }

        private OfflineTts LoadModel()
        {
            var config = new OfflineTtsConfig();
            var model = config.Model.Supertonic;
            model.DurationPredictor = Path.Combine(modelPath, "duration_predictor.int8.onnx");
            model.TextEncoder = Path.Combine(modelPath, "text_encoder.int8.onnx");
            model.VectorEstimator = Path.Combine(modelPath, "vector_estimator.int8.onnx");
            model.Vocoder = Path.Combine(modelPath, "vocoder.int8.onnx");
            model.TtsJson = Path.Combine(modelPath, "tts.json");
            model.UnicodeIndexer = Path.Combine(modelPath, "unicode_indexer.bin");
            model.VoiceStyle = Path.Combine(modelPath, "voice.bin");
            foreach (var path in new[] { model.DurationPredictor, model.TextEncoder, model.VectorEstimator, model.Vocoder,
                model.TtsJson, model.UnicodeIndexer, model.VoiceStyle })
                if (!File.Exists(path)) throw new FileNotFoundException("Нет файла модели озвучки", path);
            config.Model.Supertonic = model;
            config.Model.Provider = "cpu";
            config.Model.NumThreads = Math.Min(4, Math.Max(1, Environment.ProcessorCount - 1));
            return new OfflineTts(config);
        }

        private void Synthesize()
        {
            OfflineTts synth = null;
            try
            {
                while (true)
                {
                    Line job;
                    lock (gate)
                    {
                        while (!quitting && pending == null && !warmupRequested) Monitor.Wait(gate);
                        if (quitting) return;
                        job = pending;
                        pending = null;
                        warmupRequested = false;
                    }
                    try
                    {
                        synth ??= LoadModel();
                        if (job == null || version != job.version) continue;
                        GenerateLine(synth, job);
                        if (job.version != version || quitting) continue;
                        job.startSample = GuildSpeechWave.SpeechStart(job.samples, job.sampleRate);
                        job.envelope = new GuildSpeechEnvelope(job.samples, job.sampleRate);
                    }
                    catch (Exception error)
                    {
                        // A failed warm-up is retried on the first line, where the usual error is reported.
                        if (job == null) continue;
                        job.error = error.Message;
                    }
                    lock (gate) { if (!quitting && job.version == version) ready = job; }
                }
            }
            finally { synth?.Dispose(); }
        }

        private void GenerateLine(OfflineTts synth, Line job)
        {
            var pcm = new List<float>();
            // A written "Блоп!" at the start of a translated line is still Bob's own syllable.
            bool startsWithBlop = job.slimeVoice && (job.text.StartsWith("Блоп! ", StringComparison.Ordinal) ||
                job.text.StartsWith("Блоп. ", StringComparison.Ordinal));
            string words = startsWithBlop ? job.text.Substring(6) : job.text;
            foreach (string phrase in GuildSpeechWave.Phrases(words))
            {
                float nativeSpeed = 1;
                float[] samples = GeneratePhrase(synth, job, phrase, nativeSpeed, 6);
                if (job.version != version || quitting) return;
                if (samples == null)
                {
                    nativeSpeed = .90f;
                    samples = GeneratePhrase(synth, job, phrase, nativeSpeed, 8);
                    if (job.version != version || quitting) return;
                }
                if (samples == null) throw new InvalidOperationException("Синтезатор вернул пустой фрагмент реплики");

                samples = GuildSpeechWave.ChangeTempo(samples, job.sampleRate, job.speed / (job.pitch * nativeSpeed));
                GuildSpeechWave.AddGrain(samples, job.roughness);
                if (job.slimeVoice) GuildSpeechWave.AddSlimeTimbre(samples, job.sampleRate);
                if (startsWithBlop && pcm.Count == 0)
                {
                    float startHz = GuildSpeechWave.BlopStartHz * (job.text[4] == '!' ? 1.25f : 1);
                    pcm.AddRange(GuildSpeechWave.Chirps(job.sampleRate, (GuildSpeechWave.BlopSeconds, startHz, GuildSpeechWave.BlopEndHz)));
                }
                int first = 0;
                if (pcm.Count > 0)
                {
                    pcm.AddRange(new float[job.sampleRate / 12]);
                    first = GuildSpeechWave.SpeechStart(samples, job.sampleRate);
                }
                for (int i = first; i < samples.Length; i++) pcm.Add(samples[i]);
            }
            if (pcm.Count == 0) throw new InvalidOperationException("Синтезатор вернул пустой звук");
            pcm.AddRange(new float[job.sampleRate / 12]);
            job.samples = pcm.ToArray();
        }

        private float[] GeneratePhrase(OfflineTts synth, Line job, string phrase, float nativeSpeed, int steps)
        {
            var generation = new OfflineTtsGenerationConfig { Sid = job.speaker, Speed = nativeSpeed, NumSteps = steps };
            generation.Extra["lang"] = "ru";
            generation.Extra["max_len"] = "448";
            var audio = synth.GenerateWithConfig(phrase, generation,
                (ptr, count, progress, arg) => version == job.version && !quitting ? 1 : 0);
            try
            {
                if (job.version != version || quitting || audio.SampleRate <= 0) return null;
                job.sampleRate = audio.SampleRate;
                var samples = audio.Samples;
                if (samples == null) return null;
                foreach (float sample in samples)
                    if (Math.Abs(sample) >= .001f) return samples;
                return null;
            }
            finally { audio.Dispose(); }
        }

        private void Play(Line line, AudioClip clip)
        {
            playingEnvelope = line.envelope;
            source.clip = clip;
            source.pitch = line.pitch;
            playbackStartSample = line.startSample;
            source.timeSamples = playbackStartSample;
            source.Play();
        }

        private void Update()
        {
            Line result;
            lock (gate) { result = ready; ready = null; }
            if (result == null || result.version != version) return;
            waiting = false;
            if (result.error != null)
            {
                Debug.LogWarning("Озвучка гильдии: " + result.error);
                return;
            }
            var clip = AudioClip.Create(result.slimeVoice ? "Боб · перевод" : "Реплика NPC", result.samples.Length, 1, result.sampleRate, false);
            clip.SetData(result.samples, 0);
            result.samples = null;
            if (recent.Count == 12)
            {
                Destroy(recent[0].clip);
                recent.RemoveAt(0);
            }
            recent.Add((result, clip));
            Play(result, clip);
        }

        private void LateUpdate()
        {
            if (speakerFace == null || playingEnvelope == null) return;
            bool audible = source.isPlaying && !source.mute && source.volume > 0 && !AudioListener.pause && AudioListener.volume > 0;
            speakerFace.SetMouthOpening(audible ? playingEnvelope.At(source.timeSamples) : 0);
            if (!source.isPlaying && !AudioListener.pause) playingEnvelope = null;
        }

        private void OnDestroy()
        {
            lock (gate) { quitting = true; version++; Monitor.Pulse(gate); }
            worker?.Join();
            foreach (var item in recent) Destroy(item.clip);
        }
    }
}
