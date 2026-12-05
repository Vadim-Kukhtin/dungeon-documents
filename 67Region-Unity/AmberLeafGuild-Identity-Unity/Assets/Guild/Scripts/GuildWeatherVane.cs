using UnityEngine;

namespace AmberLeaf
{
    public sealed class GuildWeatherVane : MonoBehaviour
    {
        private Transform head, tail;
        private Material copper;
        private bool? split;
        private float headSide;
        private void Awake()
        {
            copper = new Material(Resources.Load<Shader>("Guild/VaneMetal")) { name = "Чеканная медь" };
            head = Casting("VaneHead");
            tail = Casting("VaneTail");
            var bounds = head.GetComponentInChildren<Renderer>().bounds;
            headSide = Mathf.Sign(bounds.center.x - tail.GetComponentInChildren<Renderer>().bounds.center.x);
            foreach (var part in GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
            transform.localScale = Vector3.one * (.56f / Mathf.Max(.001f, bounds.size.x));
            transform.localRotation = Quaternion.Euler(-10, 14, 0);
        }

        private Transform Casting(string asset)
        {
            var piece = Instantiate(Resources.Load<GameObject>("Guild/" + asset), transform, false);
            foreach (var r in piece.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = copper;
            return piece.transform;
        }

        public void SetBroken(bool broken)
        {
            if (split == broken) return;
            split = broken;
            float scale = transform.localScale.x;
            head.localPosition = broken ? new Vector3(headSide * .098f,.036f,.025f) / scale : Vector3.zero;
            tail.localPosition = broken ? new Vector3(-headSide * .098f,.020f,-.014f) / scale : Vector3.zero;
            head.localRotation = broken ? Quaternion.Euler(21,-10,10) : Quaternion.identity;
            tail.localRotation = broken ? Quaternion.Euler(30,12,-8) : Quaternion.identity;
        }

        private void OnDestroy() { if (copper) Destroy(copper); }
    }
}
