using UnityEngine;

namespace AmberLeaf
{
    public static class GuildPaperSurfaces
    {
        public const int Layer = 30;
        private const string ColliderName = "Коллайдер бумажного комка";

        public static void AddMeshColliders(Transform root, Transform visualOnly = null)
        {
            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (visualOnly && part.transform.IsChildOf(visualOnly)) continue;
                Transform existing = part.transform.Find(ColliderName);
                if (part.name is "Язык пламени" or "Искра" or "Tapered quill shaft" or "Hand-cut feather vane" ||
                    part.name.StartsWith("Feather barb", System.StringComparison.Ordinal))
                {
                    if (existing && !Application.isPlaying) Object.DestroyImmediate(existing.gameObject);
                    continue;
                }
                Mesh mesh = part.sharedMesh;
                if (existing || !mesh || !part.TryGetComponent(out MeshRenderer renderer) ||
                    renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                    continue;
                Vector3 size = Vector3.Scale(mesh.bounds.size, part.transform.lossyScale);
                float x = Mathf.Abs(size.x), y = Mathf.Abs(size.y), z = Mathf.Abs(size.z);
                // Thin marks and isolated ornaments do not form solid surfaces.
                if (Mathf.Min(x, Mathf.Min(y, z)) < .008f || Mathf.Max(x, Mathf.Max(y, z)) < .07f)
                    continue;
                CreateColliderObject(part.transform).AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        public static void AddFloorCollider(BoxCollider floor)
        {
            if (floor.transform.Find(ColliderName)) return;
            var collider = CreateColliderObject(floor.transform).AddComponent<BoxCollider>();
            collider.center = floor.center;
            collider.size = floor.size;
        }

        private static GameObject CreateColliderObject(Transform parent)
        {
            var surface = new GameObject(ColliderName) { layer = Layer };
            surface.transform.SetParent(parent, false);
            return surface;
        }
    }
}
