using UnityEngine;

namespace AmberLeaf
{
    // A pair of moving rings outlines the traveler while the paper sprite fades in or out.
    internal sealed class GuildRavenPortal : MonoBehaviour
    {
        private readonly LineRenderer[] rings = new LineRenderer[2];
        private Material lightInk;

        internal static GuildRavenPortal Create(Vector3 position)
        {
            var effect = new GameObject("Переход из ледяной пустоши").AddComponent<GuildRavenPortal>();
            effect.transform.position = position;
            effect.lightInk = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < effect.rings.Length; i++)
            {
                var ring = new GameObject("Кольцо инея").AddComponent<LineRenderer>();
                ring.transform.SetParent(effect.transform,false);
                ring.sharedMaterial = effect.lightInk;
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.positionCount = 64;
                ring.sortingOrder = 12;
                for (int k = 0; k < ring.positionCount; k++)
                {
                    float angle = 2 * Mathf.PI * k / ring.positionCount;
                    float r = i == 0 ? .68f : .61f + .055f * Mathf.Cos(8 * angle);
                    ring.SetPosition(k,new Vector3(r*Mathf.Cos(angle),0,r*Mathf.Sin(angle)));
                }
                effect.rings[i] = ring;
            }
            return effect;
        }

        internal void Draw(float progress,bool arriving)
        {
            float pulse = Mathf.Sin(Mathf.PI*progress);
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = rings[i];
                ring.transform.localPosition = Vector3.up * (.04f + (i==0 ? 0 : 1.95f * (arriving ? progress : 1-progress)));
                ring.transform.localRotation = Quaternion.Euler(0,progress * 60,0);
                ring.transform.localScale = Vector3.one * (.65f + .35f*pulse);
                ring.startWidth = ring.endWidth = (i==0 ? .042f : .028f) * pulse;
                ring.startColor = ring.endColor = new Color(.6f,.91f,1,pulse);
            }
        }

        private void OnDestroy()
        {
            if (lightInk) Destroy(lightInk);
        }
    }
}
