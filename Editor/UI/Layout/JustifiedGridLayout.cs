using System;
using System.Collections.Generic;

namespace Yedan.EagleTexturePicker
{
    internal sealed class JustifiedGridRow
    {
        public int Index;
        public int StartIndex;
        public int Count;
        public float Top;
        public float Height;
        public float Width;
        public int EndIndex { get { return StartIndex + Count - 1; } }
        public float Bottom { get { return Top + Height; } }
    }

    internal sealed class JustifiedGridMetrics
    {
        public readonly List<JustifiedGridRow> Rows = new List<JustifiedGridRow>();
        public int ItemCount;
        public float AvailableWidth;
        public float TargetRowHeight;
        public float LabelBandHeight;
        public float HorizontalGap;
        public float TotalHeight;
        internal int[] ItemRows = new int[0];
        internal float[] ItemLefts = new float[0];
        internal float[] ItemWidths = new float[0];
        internal bool[] ItemExtremes = new bool[0];
        internal bool[] ItemInvalids = new bool[0];

        public int RowForItem(int itemIndex)
        {
            if (itemIndex < 0 || itemIndex >= ItemCount || itemIndex >= ItemRows.Length)
                return -1;
            return ItemRows[itemIndex];
        }

        // Binary search: first row whose bottom is below scrollY.
        public int FindFirstVisibleRow(float scrollY)
        {
            if (Rows.Count == 0)
                return -1;
            int lo = 0, hi = Rows.Count - 1;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (Rows[mid].Bottom <= scrollY)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        // Binary search: first row whose top is at/after viewportBottom, minus one.
        public int FindLastVisibleRow(float scrollY, float viewportHeight)
        {
            if (Rows.Count == 0 || viewportHeight <= 0f)
                return -1;
            float bottom = scrollY + viewportHeight;
            int lo = 0, hi = Rows.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (Rows[mid].Top < bottom)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return Math.Min(Rows.Count - 1, lo - 1);
        }

        public float ItemLeft(int itemIndex)
        {
            return itemIndex >= 0 && itemIndex < ItemLefts.Length ? ItemLefts[itemIndex] : 0f;
        }

        public float ItemWidth(int itemIndex)
        {
            return itemIndex >= 0 && itemIndex < ItemWidths.Length ? ItemWidths[itemIndex] : 0f;
        }

        public float ItemCenterX(int itemIndex)
        {
            return ItemLeft(itemIndex) + ItemWidth(itemIndex) * 0.5f;
        }

        public bool IsExtreme(int itemIndex)
        {
            return itemIndex >= 0 && itemIndex < ItemExtremes.Length && ItemExtremes[itemIndex];
        }

        public bool IsInvalid(int itemIndex)
        {
            return itemIndex >= 0 && itemIndex < ItemInvalids.Length && ItemInvalids[itemIndex];
        }

        public int NearestIndexInRow(int rowIndex, float centerX)
        {
            if (rowIndex < 0 || rowIndex >= Rows.Count)
                return -1;
            JustifiedGridRow row = Rows[rowIndex];
            int best = row.StartIndex;
            float bestDistance = float.MaxValue;
            for (int i = row.StartIndex; i <= row.EndIndex && i < ItemCount; i++)
            {
                float distance = Math.Abs(ItemCenterX(i) - centerX);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Pure, deterministic Justified Layout. No UI toolkit or engine types.
    /// Widths use each item's real aspect; conventional rows fill the complete
    /// available width at equal height. Extreme strips are clamped in layout
    /// aspect so they get a dedicated-fit slot and are letterboxed by ScaleToFit
    /// at draw time (never stretched/cropped). Invalid dimensions use a square
    /// placeholder. The short final row is intentionally not stretched.
    /// </summary>
    internal static class JustifiedGridLayout
    {
        public const float MinLayoutAspect = 0.125f; // 1:8
        public const float MaxLayoutAspect = 8f;     // 8:1

        public static JustifiedGridMetrics Compute(
            IReadOnlyList<int> widths, IReadOnlyList<int> heights,
            float availableWidth, float targetRowHeight)
        {
            return Compute(widths, heights, availableWidth, targetRowHeight, 0f);
        }

        /// <summary>
        /// pixelScale &gt; 0 snaps cumulative X/Y boundaries to physical pixels
        /// once per boundary; cell sizes are differences of adjacent snapped
        /// edges (never independently rounded per card). pixelScale == 0 keeps
        /// the original continuous v2.1 float math for pure tests/legacy use.
        /// </summary>
        public static JustifiedGridMetrics Compute(
            IReadOnlyList<int> widths, IReadOnlyList<int> heights,
            float availableWidth, float targetRowHeight, float pixelScale)
        {
            return Compute(widths, heights, availableWidth, targetRowHeight, pixelScale, 0f);
        }

        /// <summary>
        /// labelBandHeight reserves the Eagle-style filename + dimensions strip
        /// below each image row. Image row height and widths stay aspect-correct;
        /// only the following row's top and TotalHeight advance by the strip.
        /// </summary>
        public static JustifiedGridMetrics Compute(
            IReadOnlyList<int> widths, IReadOnlyList<int> heights,
            float availableWidth, float targetRowHeight, float pixelScale, float labelBandHeight)
        {
            return Compute(widths, heights, availableWidth, targetRowHeight, pixelScale, labelBandHeight, 0f);
        }

        /// <summary>
        /// horizontalGap reserves physical space between adjacent cards inside
        /// a row (Eagle uses 8 logical px) without changing card aspect ratios.
        /// Legacy callers omit it and keep the historical gap=0 math.
        /// </summary>
        public static JustifiedGridMetrics Compute(
            IReadOnlyList<int> widths, IReadOnlyList<int> heights,
            float availableWidth, float targetRowHeight, float pixelScale, float labelBandHeight,
            float horizontalGap)
        {
            if (widths == null)
                throw new ArgumentNullException(nameof(widths));
            if (heights == null)
                throw new ArgumentNullException(nameof(heights));
            if (widths.Count != heights.Count)
                throw new ArgumentException("width/height counts differ.");
            float available = finitePositive(availableWidth) ? availableWidth : 1f;
            float target = finitePositive(targetRowHeight) ? targetRowHeight : 1f;
            float scale = finitePositive(pixelScale) ? pixelScale : 0f;
            float labelBand = !float.IsNaN(labelBandHeight) && !float.IsInfinity(labelBandHeight) &&
                labelBandHeight > 0f ? labelBandHeight : 0f;
            float gap = !float.IsNaN(horizontalGap) && !float.IsInfinity(horizontalGap) && horizontalGap > 0f
                ? horizontalGap : 0f;
            if (scale > 0f)
                available = Math.Max(1f / scale, Snap(available, scale));
            if (gap > 0f)
                gap = Math.Min(gap, available * 0.25f);
            int count = widths.Count;
            var metrics = new JustifiedGridMetrics
            {
                ItemCount = count,
                AvailableWidth = available,
                TargetRowHeight = target,
                LabelBandHeight = labelBand,
                HorizontalGap = gap,
                ItemRows = new int[count],
                ItemLefts = new float[count],
                ItemWidths = new float[count],
                ItemExtremes = new bool[count],
                ItemInvalids = new bool[count]
            };
            int start = 0;
            float top = 0f;
            while (start < count)
            {
                float sumAspect = 0f;
                int end = start;
                while (end < count)
                {
                    float aspect = LayoutAspect(widths[end], heights[end],
                        out bool extreme, out bool invalid);
                    metrics.ItemExtremes[end] = extreme;
                    metrics.ItemInvalids[end] = invalid;
                    sumAspect += aspect;
                    end++;
                    if (sumAspect * target + gap * (end - start - 1) >= available)
                        break;
                }
                bool last = end == count;
                float totalGap = gap * (end - start - 1);
                float usableWidth = Math.Max(1e-6f, available - totalGap);
                float rowHeight;
                float rowWidth;
                if (last)
                {
                    // Keep the final row at target height; shrink only if its
                    // natural width would overflow. Never expand it to fill.
                    rowHeight = Math.Min(target, usableWidth / Math.Max(1e-6f, sumAspect));
                    rowWidth = Math.Min(available, sumAspect * rowHeight + totalGap);
                }
                else
                {
                    rowHeight = usableWidth / Math.Max(1e-6f, sumAspect);
                    rowWidth = available;
                }
                float snappedTop = top;
                float snappedBottom = scale > 0f ? Snap(top + rowHeight, scale) : top + rowHeight;
                if (scale > 0f && snappedBottom <= snappedTop)
                    snappedBottom = snappedTop + 1f / scale;
                if (scale > 0f)
                {
                    rowHeight = snappedBottom - snappedTop;
                    if (last)
                        rowWidth = Math.Min(available, Snap(sumAspect * rowHeight + totalGap, scale));
                }
                var row = new JustifiedGridRow
                {
                    Index = metrics.Rows.Count,
                    StartIndex = start,
                    Count = end - start,
                    Top = snappedTop,
                    Height = rowHeight,
                    Width = rowWidth
                };
                metrics.Rows.Add(row);
                float x = 0f;
                float rawX = 0f;
                for (int i = start; i < end; i++)
                {
                    float aspect = LayoutAspect(widths[i], heights[i],
                        out bool extreme, out bool invalid);
                    float left = i == start ? 0f : x + gap;
                    float right;
                    if (scale > 0f)
                    {
                        rawX += (i == start ? 0f : gap) + aspect * rowHeight;
                        right = Snap(rawX, scale);
                    }
                    else
                    {
                        rawX += (i == start ? 0f : gap) + aspect * rowHeight;
                        right = rawX;
                    }
                    if (!last && i == end - 1)
                        right = rowWidth;
                    right = Math.Min(rowWidth, right);
                    float width = Math.Max(0f, right - left);
                    metrics.ItemRows[i] = row.Index;
                    metrics.ItemLefts[i] = left;
                    metrics.ItemWidths[i] = width;
                    x = right;
                }
                top = row.Bottom + labelBand;
                start = end;
            }
            metrics.TotalHeight = top;
            return metrics;
        }

        internal static float LayoutAspect(int width, int height, out bool extreme, out bool invalid)
        {
            extreme = false;
            invalid = width <= 0 || height <= 0;
            if (invalid)
                return 1f;
            float aspect = (float)width / height;
            if (aspect < MinLayoutAspect)
            {
                extreme = true;
                return MinLayoutAspect;
            }
            if (aspect > MaxLayoutAspect)
            {
                extreme = true;
                return MaxLayoutAspect;
            }
            return aspect;
        }

        private static bool finitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        private static float Snap(float value, float scale)
        {
            return (float)Math.Floor(value * scale + 0.5f) / scale;
        }
    }
}
