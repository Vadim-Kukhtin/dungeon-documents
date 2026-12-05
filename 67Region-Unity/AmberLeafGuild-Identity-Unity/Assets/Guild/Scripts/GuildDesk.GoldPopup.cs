using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    public sealed partial class GuildDesk
    {
        private const float GoldPopupDuration = 2f;
        private const float GoldPopupRise = 62f;
        private const float GoldCoinSize = 42f;

        private sealed class GoldGain
        {
            public readonly int frame = Time.frameCount;
            public readonly float started = Time.unscaledTime;
            public int amount;
            public string label;
        }

        private readonly List<GoldGain> goldGains = new();
        private readonly GUIContent goldCaption = new();
        private GUIStyle goldGainStyle;

        private void ShowGoldGain(int amount)
        {
            if (amount <= 0) return;
            GoldGain gain;
            if (goldGains.Count > 0 && goldGains[goldGains.Count - 1].frame == Time.frameCount)
                gain = goldGains[goldGains.Count - 1];
            else
            {
                gain = new GoldGain();
                goldGains.Add(gain);
            }
            gain.amount += amount;
            gain.label = "+" + gain.amount;
        }

        private void DrawGoldGains(float width, float height)
        {
            float now = Time.unscaledTime;
            while (goldGains.Count > 0 && now - goldGains[0].started >= GoldPopupDuration)
                goldGains.RemoveAt(0);
            if (goldGains.Count == 0) return;

            goldGainStyle ??= new GUIStyle
            {
                font = regularFont, fontSize = 42, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter, wordWrap = false
            };
            Color savedColor = GUI.color;
            float ceiling = height * .5f;
            for (int i = goldGains.Count - 1; i >= 0; i--)
            {
                GoldGain gain = goldGains[i];
                float age = now - gain.started;
                float t = Mathf.Clamp01(age / GoldPopupDuration);
                float rise = GoldPopupRise * t * (2f - t);
                float y = Mathf.Min(height * .5f - rise, ceiling);
                ceiling = y - GoldCoinSize - 6f;
                GUI.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.25f, GoldPopupDuration, age)));

                goldCaption.text = gain.label;
                float numberWidth = Mathf.Ceil(goldGainStyle.CalcSize(goldCaption).x) + 4f;
                float x = (width - numberWidth - 6f - GoldCoinSize) * .5f;
                var number = new Rect(x, y - 30f, numberWidth, 60f);
                goldGainStyle.normal.textColor = new Color32(65, 34, 19, 255);
                goldGainStyle.Draw(new Rect(number.x - 2f, number.y, number.width, number.height), goldCaption, false, false, false, false);
                goldGainStyle.Draw(new Rect(number.x + 2f, number.y, number.width, number.height), goldCaption, false, false, false, false);
                goldGainStyle.Draw(new Rect(number.x, number.y - 2f, number.width, number.height), goldCaption, false, false, false, false);
                goldGainStyle.Draw(new Rect(number.x, number.y + 3f, number.width, number.height), goldCaption, false, false, false, false);
                goldGainStyle.normal.textColor = new Color32(255, 229, 151, 255);
                goldGainStyle.Draw(number, goldCaption, false, false, false, false);
                GUI.DrawTexture(new Rect(number.xMax + 6f, y - GoldCoinSize * .5f, GoldCoinSize, GoldCoinSize),
                    shopCoin, ScaleMode.ScaleToFit);
            }
            GUI.color = savedColor;
        }
    }
}
