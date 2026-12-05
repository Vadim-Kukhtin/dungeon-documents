using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    internal static class GuildDisplaySettings
    {
        private const string Width = "GuildDisplayWidth", Height = "GuildDisplayHeight", Fullscreen = "GuildFullscreen";
        internal static Vector2Int Current => new Vector2Int(Screen.width, Screen.height);
        internal static Vector2Int Native
        {
            get
            {
                var display = Screen.mainWindowDisplayInfo;
                return display.width > 0 && display.height > 0
                    ? new Vector2Int(display.width, display.height) : Current;
            }
        }

        internal static Vector2Int FitFullscreen(Vector2Int size, Vector2Int native)
        {
            // Borderless fullscreen letterboxes render sizes with a different aspect ratio.
            float scale = Mathf.Min((float)size.x / native.x, (float)size.y / native.y, 1f);
            return new Vector2Int(Mathf.RoundToInt(native.x * scale), Mathf.RoundToInt(native.y * scale));
        }

        internal static List<Vector2Int> Sizes(bool fullscreen)
        {
            var native = Native;
            var options = new HashSet<Vector2Int> { native };
            void Add(int width, int height)
            {
                if (width > 0 && height > 0 && width <= native.x && height <= native.y)
                {
                    var size = new Vector2Int(width, height);
                    options.Add(fullscreen ? FitFullscreen(size, native) : size);
                }
            }
            Add(Current.x, Current.y);
            foreach (var mode in Screen.resolutions) Add(mode.width,mode.height);
            // Borderless rendering also supports these sizes on monitors exposing only one timing.
            Add(1024,768);
            Add(1280,720);
            Add(1600,900);
            Add(1920,1080);
            var result = new List<Vector2Int>(options);
            result.Sort((a,b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return result;
        }

        internal static bool SavedFullscreen => PlayerPrefs.GetInt(Fullscreen,1) != 0;

        internal static Vector2Int SavedSize()
        {
            var native = Native;
            var size = new Vector2Int(PlayerPrefs.GetInt(Width,native.x),PlayerPrefs.GetInt(Height,native.y));
            // Keep custom window sizes too, provided they still fit the active monitor.
            if (size.x <= 0 || size.y <= 0 || size.x > native.x || size.y > native.y) return native;
            return SavedFullscreen ? FitFullscreen(size, native) : size;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Restore()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            foreach (var arg in Environment.GetCommandLineArgs())
                if (arg.Equals("-screen-width",StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-screen-height",StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-screen-fullscreen",StringComparison.OrdinalIgnoreCase)) return;
            Apply(SavedSize(),SavedFullscreen);
#endif
        }

        internal static void Store(Vector2Int size, bool fullscreen)
        {
            PlayerPrefs.SetInt(Width,size.x);
            PlayerPrefs.SetInt(Height,size.y);
            PlayerPrefs.SetInt(Fullscreen,fullscreen ? 1 : 0);
            Apply(size,fullscreen);
        }

        private static void Apply(Vector2Int size, bool fullscreen)
        {
#if !UNITY_EDITOR
            var mode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (size != Current || Screen.fullScreenMode != mode)
                Screen.SetResolution(size.x,size.y,mode);
#endif
        }
    }
}
