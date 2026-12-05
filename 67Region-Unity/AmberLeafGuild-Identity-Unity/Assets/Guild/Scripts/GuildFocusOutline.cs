using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildFocusOutline : IDisposable
    {
        private static readonly int Mask = Shader.PropertyToID("_GuildFocusMask");
        private readonly Camera camera;
        private readonly Material material;
        private readonly CommandBuffer commands = new CommandBuffer { name = "Контур выбранного предмета" };
        private Renderer[] selection;
        private bool addedDepth;

        internal GuildFocusOutline(Camera camera)
        {
            this.camera = camera;
            material = new Material(Resources.Load<Shader>("Guild/FocusOutline"));
        }

        internal void Show(Renderer[] renderers)
        {
            if (renderers == selection) return;
            if (selection != null) Clear();
            if (renderers == null || renderers.Length == 0) return;
            selection = renderers;
            addedDepth = (camera.depthTextureMode & DepthTextureMode.Depth) == 0;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            commands.GetTemporaryRT(Mask, -1, -1, 0, FilterMode.Bilinear, RenderTextureFormat.R8,
                RenderTextureReadWrite.Linear);
            commands.SetRenderTarget(Mask);
            commands.ClearRenderTarget(false, true, Color.clear);
            foreach (Renderer renderer in selection)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is SpriteRenderer)
                    commands.DrawRenderer(renderer, material, 0, 1);
                else if (renderer.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh)
                    for (int submesh = 0; submesh < mesh.sharedMesh.subMeshCount; submesh++)
                        commands.DrawRenderer(renderer, material, submesh, 0);
            }
            commands.Blit(Mask, BuiltinRenderTextureType.CameraTarget, material, 2);
            commands.ReleaseTemporaryRT(Mask);
            camera.AddCommandBuffer(CameraEvent.BeforeImageEffects, commands);
        }

        internal void Clear()
        {
            if (selection == null) return;
            selection = null;
            if (camera)
            {
                camera.RemoveCommandBuffer(CameraEvent.BeforeImageEffects, commands);
                if (addedDepth) camera.depthTextureMode &= ~DepthTextureMode.Depth;
            }
            commands.Clear();
        }

        public void Dispose()
        {
            Clear();
            commands.Release();
            UnityEngine.Object.Destroy(material);
        }
    }
}
