using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildFire : MonoBehaviour
    {
        [SerializeField] private Light glow;
        [SerializeField] private Transform[] flames;
        [SerializeField] private Transform[] embers;
        private Vector3[] scales;
        private Vector3[] bases;

        public void SetFlames(Light lightSource, Transform[] fire, Transform[] sparks)
        {
            glow = lightSource;
            flames = fire;
            embers = sparks;
        }

        private void Awake()
        {
            scales = new Vector3[flames.Length];
            bases = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                scales[i] = flames[i].localScale;
                bases[i] = flames[i].localPosition;
            }
        }

        private void Update()
        {
            float time = Time.time;
            glow.intensity = 3.1f + 0.50f * Mathf.PerlinNoise(time * 4f, 0.28f);
            for (int i = 0; i < flames.Length; i++)
            {
                float wave = Mathf.PerlinNoise(time * (3.4f + i * 0.5f), i * 1.43f);
                Vector3 scale = scales[i];
                scale.y *= 0.72f + wave * 0.53f;
                flames[i].localScale = scale;
                flames[i].localPosition = bases[i] + Vector3.up * (scale.y - scales[i].y) * 0.28f;
                flames[i].localRotation = Quaternion.Euler(0, i * 24, (wave - 0.5f) * 19);
            }
            for (int i = 0; i < embers.Length; i++)
            {
                float rise = Mathf.Repeat(time * (0.30f + i * .021f) + i * 0.281f, 1f);
                embers[i].localPosition = new Vector3(Mathf.Sin(time * 2f + i * 1.31f) * 0.44f, 0.28f + rise * 1.37f, Mathf.Cos(i * 3.4f) * 0.24f);
                embers[i].localScale = Vector3.one * Mathf.Sin(rise * Mathf.PI) * (0.026f + i % 3 * 0.01f);
            }
        }
    }
}
