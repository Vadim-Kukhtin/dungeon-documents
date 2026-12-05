using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildAutographs : IDisposable
    {
        private const string ArtPath = "Guild/Autographs/";
        private const float PrintAspect = 218f / 58f;

        [Serializable]
        private sealed class Catalog
        {
            public Sheet[] sheets;
        }

        [Serializable]
        private sealed class Sheet
        {
            public string resource;
            public bool imitation;
            public Entry[] entries;
            [NonSerialized] internal Texture2D texture;
        }

        [Serializable]
        private sealed class Entry
        {
            public string signer;
            public int x, y, width, height;
            [NonSerialized] internal Sheet sheet;
            [NonSerialized] internal Sprite sprite;
        }

        private sealed class ArtIndex
        {
            internal readonly Dictionary<string, Entry> named = new(StringComparer.OrdinalIgnoreCase);
            internal readonly List<Entry> reserve = new();
        }

        private readonly ArtIndex genuine = new();
        private readonly ArtIndex forged = new();
        private Catalog catalog;

        internal Sprite Print(string signer, bool imitation = false)
        {
            if (string.IsNullOrWhiteSpace(signer)) return null;
            if (catalog == null) ReadCatalog();

            ArtIndex index = imitation ? forged : genuine;
            string name = signer.Trim();
            if (!index.named.TryGetValue(name, out Entry entry))
            {
                if (index.reserve.Count == 0) return null;
                entry = index.reserve[FallbackIndex(name, index.reserve.Count)];
            }
            if (entry.sprite) return entry.sprite;

            Sheet sheet = entry.sheet;
            if (!sheet.texture) sheet.texture = Resources.Load<Texture2D>(ArtPath + sheet.resource);
            if (!sheet.texture) return null;
            Rect bounds = new(entry.x, entry.y, entry.width, entry.height);
            float pixelsPerUnit = Mathf.Max(bounds.width, bounds.height * PrintAspect);
            entry.sprite = Sprite.Create(sheet.texture, bounds, Vector2.one * .5f, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            entry.sprite.name = string.IsNullOrEmpty(entry.signer) ? "Подпись · инициалы" : "Подпись · " + entry.signer;
            return entry.sprite;
        }

        private void ReadCatalog()
        {
            TextAsset source = Resources.Load<TextAsset>(ArtPath + "Catalog");
            catalog = source ? JsonUtility.FromJson<Catalog>(source.text) : new Catalog { sheets = Array.Empty<Sheet>() };
            foreach (Sheet sheet in catalog.sheets)
            {
                ArtIndex index = sheet.imitation ? forged : genuine;
                foreach (Entry entry in sheet.entries)
                {
                    entry.sheet = sheet;
                    if (string.IsNullOrEmpty(entry.signer)) index.reserve.Add(entry);
                    else index.named.Add(entry.signer, entry);
                }
            }
        }

        // Older shifts can contain a signer from a retired request. Pick a stable mark from the reserve art.
        private static int FallbackIndex(string name, int count)
        {
            uint hash = 2166136261u;
            foreach (char letter in name) hash = unchecked((hash ^ char.ToUpperInvariant(letter)) * 16777619u);
            return (int)(hash % (uint)count);
        }

        public void Dispose()
        {
            if (catalog == null) return;
            foreach (Sheet sheet in catalog.sheets)
                foreach (Entry entry in sheet.entries)
                    if (entry.sprite) UnityEngine.Object.Destroy(entry.sprite);
        }
    }
}
