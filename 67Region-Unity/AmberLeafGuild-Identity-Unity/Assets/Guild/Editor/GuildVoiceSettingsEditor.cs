using System;
using UnityEditor;
using UnityEngine;

namespace AmberLeaf.Editor
{
    [CustomEditor(typeof(GuildVoiceSettings))]
    public sealed class GuildVoiceSettingsEditor : UnityEditor.Editor
    {
        private int selected;
        private string phrase = "Добро пожаловать в гильдию «Красный Дракон».";

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Прослушивание голоса", EditorStyles.boldLabel);
            var settings = (GuildVoiceSettings)target;
            var names = Array.ConvertAll(settings.characters, entry => entry.character ?? "");
            if (names.Length == 0) names = new[] { "Голос по умолчанию" };
            selected = EditorGUILayout.Popup("Персонаж", Mathf.Clamp(selected, 0, names.Length - 1), names);
            phrase = EditorGUILayout.TextField("Реплика", phrase);
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Нажмите Play в сцене GuildHall, чтобы послушать выбранный голос.", MessageType.Info);
                return;
            }
            var speech = FindFirstObjectByType<GuildNpcSpeech>();
            using (new EditorGUI.DisabledScope(speech == null || string.IsNullOrWhiteSpace(phrase)))
                if (GUILayout.Button("Прослушать")) speech.Say(names[selected], phrase);
            using (new EditorGUI.DisabledScope(speech == null))
                if (GUILayout.Button("Остановить")) speech.Stop();
        }
    }
}
