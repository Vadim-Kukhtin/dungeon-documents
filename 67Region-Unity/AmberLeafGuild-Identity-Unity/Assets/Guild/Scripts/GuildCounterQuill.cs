using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildCounterQuill : MonoBehaviour
    {
        [SerializeField] private Renderer[] feather;

        public void Configure(Renderer[] parts) => feather = parts;
        internal bool Visible => feather[0].enabled;
        internal void ShowInWell(bool visible)
        {
            foreach (var part in feather) part.enabled = visible;
        }
    }
}
