using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum PickerIconKind
    {
        Search, Preview, More, Import, Layout, ChevronDown, Filter, Prev, Next,
        SidebarAll, SidebarUnfiled, SidebarUntagged, LibraryLogo, ToggleSidebar,
        FolderClose, FolderOpen, Add,
        Refresh, Tag, MoreDots, OpenExternal, ZoomIn, ZoomOut, BrandE
    }

    /// <summary>
    /// Plugin-owned 24 logical unit icon canvases. Icons are generated at the
    /// requested physical density with antialiased coverage, transparent
    /// background and no dependency on Editor built-in bitmaps. Original
    /// artwork authored for this project (no third-party asset license).
    /// </summary>
    internal static class PickerIcons
    {
        private static readonly Dictionary<string, Texture2D> Cache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Texture2D> PathRedrawnCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        public static Texture2D Get(PickerIconKind kind, float pixelsPerPoint)
        {
            // Active workbench icons are rasterized from the original Eagle
            // dark-theme SVG path geometry into self-contained transparent PNG
            // textures (canvas/padding preserved). No installer file is read at
            // runtime. Legacy kinds without a path redraw fall back to the
            // original procedural marks below.
            Texture2D redrawn = LoadPathRedrawn(kind, pixelsPerPoint);
            if (redrawn != null)
                return redrawn;
            int scale = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(1f, pixelsPerPoint) * 2f), 2, 8);
            // Two pixels per logical unit minimum gives 48px edge for 24px icons;
            // higher DPI requests proportionally more physical pixels.
            int size = 24 * scale;
            string key = kind + "|" + size;
            Texture2D texture;
            if (Cache.TryGetValue(key, out texture) && texture != null)
                return texture;
            texture = Build(kind, size, scale);
            Cache[key] = texture;
            return texture;
        }

        internal static int DensityPercentFor(float pixelsPerPoint)
        {
            float requested = Mathf.Max(1f, pixelsPerPoint) * 100f;
            if (requested <= 112f)
                return 100;
            if (requested <= 137f)
                return 125;
            if (requested <= 175f)
                return 150;
            return 200;
        }

        private static Texture2D LoadPathRedrawn(PickerIconKind kind, float pixelsPerPoint)
        {
            // Pick the raster authored for the actual physical density. The old
            // 4x source scaled down 4:1 by bilinear sampling lost the crisp
            // native line edges (and some glyphs were even enlarged).
            string assetName = "EagleIcon_" + kind + "_d" + DensityPercentFor(pixelsPerPoint);
            Texture2D cached;
            if (PathRedrawnCache.TryGetValue(assetName, out cached) && cached != null)
                return cached;
            string[] paths = AssetDatabase.FindAssets(assetName + " t:Texture2D");
            for (int i = 0; i < paths.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(paths[i]);
                if (string.IsNullOrEmpty(path) ||
                    !string.Equals(Path.GetFileNameWithoutExtension(path), assetName, StringComparison.Ordinal))
                    continue;
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture == null)
                    continue;
                PathRedrawnCache[assetName] = texture;
                return texture;
            }
            return null;
        }

        private static Texture2D Build(PickerIconKind kind, int size, int sampling)
        {
            byte[] bytes = BuildRgba(kind, size, sampling);
            string error;
            Texture2D texture = UnityTextureFactory.Create(size, size, bytes, "EagleIcon_" + kind, out error);
            if (texture != null)
                texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        internal static byte[] BuildRgba(PickerIconKind kind, int size, int sampling)
        {
            var bytes = new byte[size * size * 4];
            Color32 primary = kind == PickerIconKind.Import
                ? new Color32(0x18, 0x1A, 0x1C, 0xFF)
                : new Color32(0xE1, 0xE3, 0xE5, 0xFF);
            int samples = sampling >= 4 ? 4 : 3;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < samples; sy++)
                    {
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float px = (x + (sx + 0.5f) / samples) * 24f / size;
                            float py = (y + (sy + 0.5f) / samples) * 24f / size;
                            if (Inside(kind, px, py))
                                hits++;
                        }
                    }
                    int offset = (y * size + x) * 4;
                    if (hits == 0)
                        continue;
                    bytes[offset] = primary.r;
                    bytes[offset + 1] = primary.g;
                    bytes[offset + 2] = primary.b;
                    bytes[offset + 3] = (byte)Mathf.RoundToInt(hits * 255f / (samples * samples));
                }
            }
            return bytes;
        }

        private static bool Inside(PickerIconKind kind, float x, float y)
        {
            switch (kind)
            {
                case PickerIconKind.Search:
                    return Ring(x, y, 10.0f, 10.0f, 6.3f, 2.0f) ||
                           Segment(x, y, 14.8f, 14.8f, 21f, 21f, 2.3f);
                case PickerIconKind.Preview:
                {
                    float t = (x - 2.5f) / 19f;
                    if (t < 0f || t > 1f)
                        return false;
                    float half = 6.6f * (float)Math.Sin(Math.PI * t);
                    float dy = Math.Abs(y - 12f);
                    if (dy > half) return false;
                    float innerHalf = Math.Max(0f, half - 1.8f * (float)Math.Sin(Math.PI * t));
                    return dy >= innerHalf || Dot(x, y, 12f, 12f, 2.8f);
                }
                case PickerIconKind.More:
                    return Dot(x, y, 5.2f, 12f, 2.1f) || Dot(x, y, 12f, 12f, 2.1f) || Dot(x, y, 18.8f, 12f, 2.1f);
                case PickerIconKind.Import:
                    return Segment(x, y, 12f, 2.5f, 12f, 14.8f, 2.2f) ||
                           Segment(x, y, 6.8f, 10.4f, 12f, 15.7f, 2.2f) ||
                           Segment(x, y, 17.2f, 10.4f, 12f, 15.7f, 2.2f) ||
                           Segment(x, y, 4f, 16f, 4f, 20.5f, 2.1f) ||
                           Segment(x, y, 4f, 20.5f, 20f, 20.5f, 2.1f) ||
                           Segment(x, y, 20f, 20.5f, 20f, 16f, 2.1f);
                case PickerIconKind.Layout:
                    return RoundedRectangle(x, y, 12f, 12f, 8f, 8f, 1.8f, 1.6f) ||
                           Segment(x, y, 4.8f, 8.2f, 19.2f, 8.2f, 1.5f) ||
                           Segment(x, y, 12f, 8.2f, 12f, 19.2f, 1.5f);
                case PickerIconKind.ChevronDown:
                    return Segment(x, y, 6f, 15f, 12f, 9f, 1.9f) ||
                           Segment(x, y, 18f, 15f, 12f, 9f, 1.9f);
                case PickerIconKind.Filter:
                    return Segment(x, y, 4.5f, 5.2f, 19.5f, 5.2f, 1.7f) ||
                           Segment(x, y, 4.5f, 5.2f, 10.2f, 12.6f, 1.6f) ||
                           Segment(x, y, 19.5f, 5.2f, 13.8f, 12.6f, 1.6f) ||
                           Segment(x, y, 10.2f, 12.6f, 13.8f, 12.6f, 1.5f) ||
                           Segment(x, y, 12f, 12.6f, 12f, 19.3f, 1.7f);
                default:
                    return false;
            }
        }

        private static bool Ring(float x, float y, float cx, float cy, float radius, float thickness)
        {
            float d = (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            return Math.Abs(d - radius) <= thickness * 0.5f;
        }

        private static bool Dot(float x, float y, float cx, float cy, float radius)
        {
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        private static bool RoundedRectangle(
            float x, float y, float cx, float cy, float halfWidth, float halfHeight,
            float radius, float thickness)
        {
            float qx = Math.Abs(x - cx) - halfWidth + radius;
            float qy = Math.Abs(y - cy) - halfHeight + radius;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            float distance = (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - radius;
            return Math.Abs(distance) <= thickness * 0.5f;
        }

        private static bool Segment(float x, float y, float ax, float ay, float bx, float by, float thickness)
        {
            float dx = bx - ax, dy = by - ay;
            float length2 = dx * dx + dy * dy;
            float t = length2 > 0f ? ((x - ax) * dx + (y - ay) * dy) / length2 : 0f;
            t = Math.Max(0f, Math.Min(1f, t));
            float px = ax + t * dx, py = ay + t * dy;
            float ddx = x - px, ddy = y - py;
            return ddx * ddx + ddy * ddy <= thickness * thickness * 0.25f;
        }

        private static bool Polygon(float x, float y, float[] points)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 2; i < points.Length; j = i, i += 2)
            {
                float xi = points[i], yi = points[i + 1];
                float xj = points[j], yj = points[j + 1];
                bool intersects = ((yi > y) != (yj > y)) &&
                    (x < (xj - xi) * (y - yi) / (yj - yi) + xi);
                if (intersects) inside = !inside;
            }
            return inside;
        }
    }
}
