using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AmberLeaf
{
    internal sealed class GuildEvidenceTable : IDisposable
    {
        internal const int Layer = 29;
        private const float ClothCenter = -.77f;
        private const float CloseupX = 12;
        private readonly Transform root;
        private readonly GuildEvidenceModels models;
        private readonly Transform[] contents;
        private readonly Camera overhead;
        private readonly Camera closeup;
        private readonly RenderTexture overviewTexture;
        private readonly RenderTexture detailTexture;
        private Transform focused, comparison;
        private readonly Transform[] samples;
        private bool closeupDirty;
        private float lastOpening = -1;

        internal RenderTexture Overview => overviewTexture;
        internal RenderTexture Detail => detailTexture;
        internal Vector2 PackagePosition => Project(0);
        internal Vector2 ItemPosition(int slot) => Project(SlotX(slot));

        internal GuildEvidenceTable(GuildProof proof, GuildProof.Variant[] variants)
        {
            root = new GameObject("Стол осмотра").transform;
            root.position = new Vector3(90, -40, 70);
            models = new GuildEvidenceModels(Layer);
            models.AddTabletop(root, new Vector3(0, -.045f, 0), new Vector2(8.5f, 5.8f));
            models.AddCloth(root, new Vector3(0, .027f, 1.35f), new Vector2(7.25f, 1.62f), true);
            models.AddCloth(root, new Vector3(0, .027f, ClothCenter), new Vector2(7.25f, 2.49f), false);
            models.AddTabletop(root, new Vector3(CloseupX, -.045f, 0), new Vector2(4, 4));
            models.AddCloth(root, new Vector3(CloseupX, .027f, 0), new Vector2(3.8f, 3.8f), true);

            bool documents = proof.kind == GuildProof.Kind.Document;
            int referenceCount = documents ? proof.ItemCount : 1;
            samples = new Transform[referenceCount];
            for (int i = 0; i < referenceCount; i++)
            {
                Transform sample = models.Build(root, proof, i, GuildProof.Variant.Genuine);
                samples[i] = sample;
                sample.localPosition = new Vector3(documents ? (i - .5f) * 2.9f : 0, .055f, 1.34f);
                sample.localScale = Vector3.one * .81f;
            }

            contents = new Transform[proof.ItemCount];
            for (int i = 0; i < contents.Length; i++)
            {
                contents[i] = models.Build(root, proof, i, variants[i]);
                contents[i].gameObject.SetActive(false);
            }

            overhead = CreateCamera("Вид сверху", new Vector3(0, 7.4f, 0),
                Quaternion.Euler(90, 0, 0), 2.34f, 1152, 688);
            closeup = CreateCamera("Крупный план", new Vector3(CloseupX, 5.3f, -1.42f),
                Quaternion.Euler(75, 0, 0), 1.03f, 640, 512);
            overviewTexture = overhead.targetTexture;
            detailTexture = closeup.targetTexture;
            AddLight(new Vector3(56, -29, 0), new Color(1, .91f, .78f), 1.06f, LightShadows.Soft);
            AddLight(new Vector3(57, 149, 0), new Color(.74f, .85f, 1), .49f, LightShadows.None);
        }

        internal void Refresh(float opening)
        {
            if (opening != lastOpening)
            {
                for (int i = 0; i < contents.Length; i++)
                {
                    Transform item = contents[i];
                    item.gameObject.SetActive(opening > 0);
                    float slide = Mathf.SmoothStep(0, 1, opening);
                    item.localPosition = new Vector3(SlotX(i) * slide, .055f + .17f * Mathf.Sin(slide * Mathf.PI),
                        ClothCenter - (i + 1) * .17f * (1 - slide));
                    item.localScale = Vector3.one * Mathf.Lerp(.22f, 1, slide);
                }
                overhead.Render();
                lastOpening = opening;
            }
            if (closeupDirty)
            {
                closeup.Render();
                closeupDirty = false;
            }
        }

        internal void Focus(int slot)
        {
            ClearCloseup(focused);
            ClearCloseup(comparison);
            focused = DetailCopy(contents[slot]);
            comparison = DetailCopy(samples[samples.Length == 1 ? 0 : slot]);
            ShowingReference = false;
            comparison.gameObject.SetActive(false);
            closeup.orthographicSize = 1.03f;
            closeupDirty = true;
        }

        private Transform DetailCopy(Transform source)
        {
            Transform copy = Object.Instantiate(source, root);
            copy.localPosition = new Vector3(CloseupX, .057f, 0);
            copy.localRotation = Quaternion.identity;
            copy.localScale = Vector3.one;
            return copy;
        }

        private static void ClearCloseup(Transform copy)
        {
            if (copy == null) return;
            copy.gameObject.SetActive(false);
            Object.Destroy(copy.gameObject);
        }

        internal bool ShowingReference { get; private set; }
        internal void Reference(bool show)
        {
            if (focused == null || ShowingReference == show) return;
            ShowingReference = show;
            focused.gameObject.SetActive(!show);
            comparison.gameObject.SetActive(show);
            closeupDirty = true;
        }

        internal void Zoom(float delta)
        {
            closeup.orthographicSize = Mathf.Clamp(closeup.orthographicSize + delta * .055f, .52f, 1.18f);
            closeupDirty = true;
        }

        internal void Rotate(float degrees)
        {
            if (focused == null) return;
            focused.Rotate(Vector3.up, degrees, Space.Self);
            comparison.localRotation = focused.localRotation;
            closeupDirty = true;
        }

        private float SlotX(int slot) => (slot - (contents.Length - 1) * .5f) * (contents.Length == 3 ? 2.27f : 2.9f);

        private Vector2 Project(float x)
        {
            Vector3 point = overhead.WorldToViewportPoint(root.TransformPoint(new Vector3(x, .055f, ClothCenter)));
            return new Vector2(point.x, 1 - point.y);
        }

        private Camera CreateCamera(string title, Vector3 position, Quaternion rotation, float size, int width, int height)
        {
            var cameraObject = new GameObject(title);
            cameraObject.transform.SetParent(root, false);
            cameraObject.transform.SetLocalPositionAndRotation(position, rotation);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(59, 38, 27, 255);
            camera.orthographic = true;
            camera.orthographicSize = size;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 12;
            camera.allowHDR = false;
            camera.cullingMask = 1 << Layer;
            camera.targetTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                { name = title, filterMode = FilterMode.Bilinear };
            return camera;
        }

        private void AddLight(Vector3 angle, Color color, float intensity, LightShadows shadows)
        {
            var source = new GameObject("Свет стола");
            source.transform.SetParent(root, false);
            source.transform.localRotation = Quaternion.Euler(angle);
            var light = source.AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << Layer;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            light.shadowStrength = .55f;
        }

        public void Dispose()
        {
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            ReleaseTexture(overhead, overviewTexture);
            ReleaseTexture(closeup, detailTexture);
            models.Dispose();
        }

        private static void ReleaseTexture(Camera camera, RenderTexture texture)
        {
            if (camera != null) camera.targetTexture = null;
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
        }
    }
}
