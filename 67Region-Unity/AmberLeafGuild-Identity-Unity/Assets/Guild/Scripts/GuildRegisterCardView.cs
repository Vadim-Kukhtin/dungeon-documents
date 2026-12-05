using System;
using UnityEngine;

namespace AmberLeaf
{
    // Composite the actual card and its two-sided grip over the IMGUI book.
    internal sealed class GuildRegisterCardView : IDisposable
    {
        private const int CardMask = 1 << GuildIdentityModel.HitLayer;
        private readonly Camera hall;
        internal readonly Camera camera;
        private RenderTexture image;
        private bool wasVisibleInHall;

        internal GuildRegisterCardView(Camera hall)
        {
            this.hall = hall;
            var eye = new GameObject("Удостоверение поверх книги");
            eye.transform.SetParent(hall.transform,false);
            camera = eye.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = CardMask;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
        }

        internal void Show()
        {
            float scale = Mathf.Min(1,1080f/Screen.height);
            int w = Mathf.Max(1,Mathf.RoundToInt(Screen.width*scale));
            int h = Mathf.Max(1,Mathf.RoundToInt(Screen.height*scale));
            if (!image || image.width!=w || image.height!=h)
            {
                ReleaseImage();
                image = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32) { name="Удостоверение в руке" };
                image.Create();
                camera.targetTexture = image;
            }
            camera.fieldOfView = hall.fieldOfView;
            camera.nearClipPlane = hall.nearClipPlane;
            camera.farClipPlane = hall.farClipPlane;
            camera.aspect = hall.aspect;
            if (camera.enabled) return;
            wasVisibleInHall = (hall.cullingMask & CardMask)!=0;
            hall.cullingMask &= ~CardMask;
            camera.enabled = true;
        }

        internal void Draw(Rect screen)
        {
            if (camera.enabled && image && Event.current.type==EventType.Repaint)
                GUI.DrawTexture(screen,image,ScaleMode.StretchToFill,true);
        }

        internal void Hide()
        {
            if (!camera || !camera.enabled) return;
            camera.enabled = false;
            if (wasVisibleInHall && hall) hall.cullingMask |= CardMask;
        }

        private void ReleaseImage()
        {
            if (!image) return;
            if (camera) camera.targetTexture = null;
            image.Release();
            UnityEngine.Object.Destroy(image);
        }

        public void Dispose()
        {
            Hide();
            ReleaseImage();
            if (camera) UnityEngine.Object.Destroy(camera.gameObject);
        }
    }
}
