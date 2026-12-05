using System;
using UnityEngine;

namespace AmberLeaf
{
    [CreateAssetMenu(menuName = "Гильдия/Настройки голосов")]
    public sealed class GuildVoiceSettings : ScriptableObject
    {
        // Order of the voice styles in the bundled Supertonic voice.bin.
        public enum Timbre { F1, F2, F3, F4, F5, M1, M2, M3, M4, M5 }

        [Serializable]
        public struct CharacterVoice
        {
            [InspectorName("Имя в игре")] public string character;
            [InspectorName("Тембр")] public Timbre timbre;
            [Range(.7f, 1.3f), InspectorName("Множитель темпа")] public float pace;
            [Range(-6f, 4f), InspectorName("Высота · полутона")] public float semitones;
            [Range(0, .35f), InspectorName("Шероховатость")] public float roughness;
        }

        [Range(.65f, 1.65f), InspectorName("Скорость речи")] public float speed = 1.56f;
        [Range(0, 1), InspectorName("Громкость речи")] public float volume = .9f;
        [InspectorName("Тембр по умолчанию")] public Timbre defaultVoice = Timbre.M1;
        [Tooltip("F1–F5 — женские голоса, M1–M5 — мужские. Имя должно совпадать с именем говорящего.")]
        [InspectorName("Голоса персонажей")] public CharacterVoice[] characters = Array.Empty<CharacterVoice>();

        public Timbre VoiceFor(string character) => ProfileFor(character).timbre;

        internal CharacterVoice ProfileFor(string character)
        {
            foreach (var entry in characters)
                if (string.Equals(entry.character, character, StringComparison.OrdinalIgnoreCase)) return entry;
            return new CharacterVoice { timbre = defaultVoice, pace = 1 };
        }
    }
}
