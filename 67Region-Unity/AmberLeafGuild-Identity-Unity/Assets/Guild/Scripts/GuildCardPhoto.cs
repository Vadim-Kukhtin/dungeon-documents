using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf
{
    internal sealed class GuildCardPhoto : IDisposable
    {
        // Inner edges of the mounted print, measured on the 1024 x 632 card face.
        private const float Left = 65, Bottom = 532, Width = 307, Height = 353;
        private readonly Transform parent;
        private readonly Material ink;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly List<MeshFilter> layers = new List<MeshFilter>();
        private GuildDesk.Visitor holder;

        internal GuildCardPhoto(Transform parent)
        {
            this.parent = parent;
            ink = new Material(Resources.Load<Shader>("Guild/Cards/CardPhoto")) { name = "Фотография участника" };
        }

        internal void SetHolder(GuildDesk.Visitor visitor)
        {
            if (holder == visitor) return;
            holder = visitor;
            GuildActor[] companions = visitor.companions ?? Array.Empty<GuildActor>();
            int standing = 1;
            foreach (GuildActor companion in companions)
                if (!companion.Hovers) standing++;

            // Single close-up, or a group print with the leader in the foreground.
            int used = 0;
            int adult = 1;
            foreach (GuildActor companion in companions)
            {
                if (companion.Hovers)
                    Print(used++, companion.Portrait, .52f, .09f, .47f);
                else
                    Print(used++, companion.Portrait, (adult++ + .47f) / standing, .21f, 2.16f);
            }
            bool solo = companions.Length == 0;
            Sprite portrait = visitor.actor.Portrait;
            if (portrait.name == GuildSlime.ArtName)
            {
                float height = .88f * Width * portrait.rect.height / (Height * portrait.rect.width);
                Print(used++, portrait, .50f, (1 - height) * .5f, height);
            }
            else Print(used++, portrait, solo ? .50f : .53f / standing,
                solo ? .045f : .19f, solo ? 3.40f : 2.23f);
            for (int i = used; i < layers.Count; i++) layers[i].gameObject.SetActive(false);
        }

        private void Print(int index, Sprite sprite, float centre, float top, float fullHeight)
        {
            if (index == layers.Count)
            {
                var layer = new GameObject("Портрет в рамке");
                layer.transform.SetParent(parent, false);
                var filter = layer.AddComponent<MeshFilter>();
                filter.sharedMesh = new Mesh { name = "Отпечаток портрета" };
                var renderer = layer.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ink;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                layers.Add(filter);
            }
            MeshFilter print = layers[index];
            print.gameObject.SetActive(true);
            Vector2[] source = sprite.vertices;
            var vertices = new Vector3[source.Length];
            var aperture = new Vector2[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                // Sprite vertices and UVs retain the source crop, pivot and atlas packing.
                Vector2 px = source[i] * sprite.pixelsPerUnit + sprite.pivot;
                float scale = Height * fullHeight / sprite.rect.height;
                float x = centre * Width + (px.x - sprite.rect.width * .5f) * scale;
                float y = top * Height + (sprite.rect.height - px.y) * scale;
                aperture[i] = new Vector2(x / Width, y / Height);
                vertices[i] = new Vector3(((Left + x) / 1024f - .5f) * .998f,
                    (.5f - (Bottom - Height + y) / 632f) * .6158f, -.0145f - index * .00018f);
            }
            Mesh mesh = print.sharedMesh;
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = sprite.uv;
            mesh.uv2 = aperture;
            mesh.triangles = Array.ConvertAll(sprite.triangles, t => (int)t);
            mesh.RecalculateBounds();
            properties.SetTexture("_MainTex", sprite.texture);
            print.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }

        public void Dispose()
        {
            foreach (MeshFilter layer in layers) UnityEngine.Object.Destroy(layer.sharedMesh);
            UnityEngine.Object.Destroy(ink);
        }
    }
}
