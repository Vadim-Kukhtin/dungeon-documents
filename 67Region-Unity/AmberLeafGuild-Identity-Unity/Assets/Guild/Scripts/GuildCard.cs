using UnityEngine;

namespace AmberLeaf
{
    public enum GuildRank { F, E, D, C, B, A, S }

    public sealed class GuildCard : MonoBehaviour
    {
        [SerializeField] private TextMesh inscription;
        public void Configure(TextMesh label) => inscription = label;

        public void Show(string name)
        {
            inscription.text = name;
            inscription.characterSize = .007f * Mathf.Min(1f, 10f / Mathf.Max(1, name.Length));
            gameObject.SetActive(true);
        }

        public static Color32 RankColor(GuildRank rank) => rank switch
        {
            GuildRank.F => new Color32(137, 91, 66, 255),
            GuildRank.E => new Color32(91, 117, 81, 255),
            GuildRank.D => new Color32(69, 113, 119, 255),
            GuildRank.C => new Color32(81, 87, 143, 255),
            GuildRank.B => new Color32(114, 69, 109, 255),
            GuildRank.A => new Color32(157, 75, 54, 255),
            _ => new Color32(166, 125, 51, 255)
        };
    }
}
