using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum PickerIconKind { Search, Preview, More, Import, Eagle }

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

        public static Texture2D Get(PickerIconKind kind, float pixelsPerPoint)
        {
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
            Color32 primary = kind == PickerIconKind.Eagle
                ? new Color32(0xFF, 0x82, 0x00, 0xFF)
                : (kind == PickerIconKind.Import
                    ? new Color32(0x18, 0x1A, 0x1C, 0xFF)
                    : new Color32(0xE1, 0xE3, 0xE5, 0xFF));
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
                case PickerIconKind.Eagle:
                    return EagleLogo(x, y);
                default:
                    return false;
            }
        }

        // Single-color heraldic eagle: head looking right, spread layered
        // wings, tapered body and forked tail. Separate simple polygons keep
        // the silhouette legible at 14-16px instead of self-intersecting into
        // a star.
        private static bool EagleLogo(float x, float y)
        {
            if (Dot(x, y, 12.1f, 5.7f, 2.35f))
                return true;
            if (Polygon(x, y, new[]
                {
                    13.2f, 4.6f, 17.8f, 6.1f, 13.5f, 7.5f
                }))
                return true;
            if (Polygon(x, y, new[]
                {
                    10.0f, 8.2f, 14.0f, 8.2f, 15.0f, 13.3f, 13.7f, 17.0f,
                    10.3f, 17.0f, 9.0f, 13.3f
                }))
                return true;
            if (Polygon(x, y, new[]
                {
                    10.3f, 15.2f, 13.7f, 15.2f, 15.0f, 21.6f, 12.0f, 19.2f, 9.0f, 21.6f
                }))
                return true;
            // Outer left wing sweeps up and outward; inner feather points down.
            if (Polygon(x, y, new[]
                {
                    10.4f, 8.4f, 8.3f, 6.9f, 4.5f, 6.8f, 0.8f, 8.8f,
                    3.6f, 10.2f, 1.5f, 12.2f, 5.1f, 12.0f, 2.8f, 15.5f,
                    6.8f, 13.6f, 8.6f, 15.7f, 10.4f, 13.2f
                }))
                return true;
            // Right wing is mirrored, with slightly raised shoulder.
            return Polygon(x, y, new[]
            {
                13.6f, 8.4f, 15.7f, 6.9f, 19.5f, 6.8f, 23.2f, 8.8f,
                20.4f, 10.2f, 22.5f, 12.2f, 18.9f, 12.0f, 21.2f, 15.5f,
                17.2f, 13.6f, 15.4f, 15.7f, 13.6f, 13.2f
            });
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
