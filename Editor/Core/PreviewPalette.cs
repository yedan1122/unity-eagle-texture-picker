using System;
using System.Collections.Generic;

namespace Yedan.EagleTexturePicker
{
    internal struct PreviewPaletteColor
    {
        public byte r;
        public byte g;
        public byte b;
    }

    /// <summary>
    /// Extracts a small, deterministic preview palette from straight RGBA32
    /// pixels (bottom-up row order, as supplied by the Eagle decoder). Pure
    /// data code: no texture ownership, material access or mutation.
    /// </summary>
    internal static class PreviewPalette
    {
        private const int BucketCount = 32 * 32 * 32;

        public static List<PreviewPaletteColor> Extract(byte[] rgba, int width, int height, int maxColors = 8)
        {
            var result = new List<PreviewPaletteColor>();
            if (rgba == null || width <= 0 || height <= 0 || maxColors <= 0)
                return result;
            long pixels = (long)width * height;
            if (pixels > int.MaxValue / 4 || rgba.Length < pixels * 4L)
                return result;
            int pixelCount = (int)pixels;
            int step = Math.Max(1, pixelCount / 4096);
            var counts = new int[BucketCount];
            var sumR = new long[BucketCount];
            var sumG = new long[BucketCount];
            var sumB = new long[BucketCount];
            int sampled = 0;
            for (int i = 0; i < pixelCount; i += step)
            {
                int offset = i * 4;
                int alpha = rgba[offset + 3];
                if (alpha < 24)
                    continue;
                int r = rgba[offset];
                int g = rgba[offset + 1];
                int b = rgba[offset + 2];
                int bucket = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                counts[bucket]++;
                sumR[bucket] += r;
                sumG[bucket] += g;
                sumB[bucket] += b;
                sampled++;
            }
            if (sampled == 0)
                return result;
            var candidates = new List<Candidate>();
            for (int bucket = 0; bucket < BucketCount; bucket++)
            {
                int count = counts[bucket];
                if (count == 0)
                    continue;
                candidates.Add(new Candidate
                {
                    r = (byte)Math.Round(sumR[bucket] / (double)count),
                    g = (byte)Math.Round(sumG[bucket] / (double)count),
                    b = (byte)Math.Round(sumB[bucket] / (double)count),
                    count = count,
                    bucket = bucket
                });
            }
            candidates.Sort((a, b) =>
            {
                int c = b.count.CompareTo(a.count);
                return c != 0 ? c : a.bucket.CompareTo(b.bucket);
            });
            int[] separations = { 30, 18, 10, 4, 1 };
            for (int pass = 0; pass < separations.Length && result.Count < maxColors; pass++)
            {
                int threshold = separations[pass] * separations[pass];
                for (int c = 0; c < candidates.Count && result.Count < maxColors; c++)
                {
                    Candidate candidate = candidates[c];
                    bool duplicate = false;
                    for (int k = 0; k < result.Count; k++)
                    {
                        int dr = candidate.r - result[k].r;
                        int dg = candidate.g - result[k].g;
                        int db = candidate.b - result[k].b;
                        if (dr * dr + dg * dg + db * db < threshold)
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    if (duplicate)
                        continue;
                    result.Add(new PreviewPaletteColor { r = candidate.r, g = candidate.g, b = candidate.b });
                }
            }
            return result;
        }

        private struct Candidate
        {
            public byte r;
            public byte g;
            public byte b;
            public int count;
            public int bucket;
        }
    }
}
