using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;

namespace Yedan.EagleTexturePicker.Tests
{
    public sealed class JustifiedGridLayoutTests
    {
        private static JustifiedGridMetrics Compute(
            int[] widths, int[] heights, float available, float target)
        {
            return JustifiedGridLayout.Compute(widths, heights, available, target);
        }

        [Test]
        public void JustifiedGrid_PreservesAspectRatiosFillsRowsAndKeepsOrderAndNaturalLastRow()
        {
            // One full cycle 1:4, 1:2, 1:1, 2:1, 4:1 then repeats part of it.
            int[] widths = { 50, 100, 200, 400, 800, 50, 100, 200, 800, 800, 800 };
            int[] heights = { 200, 200, 200, 200, 200, 200, 200, 200, 200, 200, 200 };
            JustifiedGridMetrics m = Compute(widths, heights, 1200f, 126f);
            Assert.AreEqual(2, m.Rows.Count);
            JustifiedGridRow full = m.Rows[0];
            Assert.AreEqual(0, full.StartIndex);
            Assert.AreEqual(9, full.Count);
            Assert.AreEqual(1200f, full.Width, 0.01f, "Conventional row must fill available width.");
            Assert.LessOrEqual(full.Height, 126f + 0.01f, "A justified full row never exceeds target height.");
            Assert.Greater(full.Height, 60f, "Conventional rows stay readable instead of collapsing.");
            Assert.AreEqual(126f, m.Rows[1].Height, 0.01f);
            Assert.AreEqual(full.Bottom, m.Rows[1].Top, 0.001f);
            Assert.AreEqual(full.Height, m.TotalHeight - m.Rows[1].Height, 0.01f);
            float cursor = 0f;
            for (int i = 0; i <= full.EndIndex; i++)
            {
                Assert.AreEqual(cursor, m.ItemLeft(i), 0.04f, "No horizontal gap/overlap at item " + i);
                Assert.AreEqual((float)widths[i] / heights[i],
                    m.ItemWidth(i) / full.Height, 0.002f, "Aspect ratio changed for item " + i);
                cursor += m.ItemWidth(i);
            }
            Assert.AreEqual(full.Width, cursor, 0.05f);
            for (int i = 0; i < widths.Length; i++)
            {
                Assert.AreEqual(i < 9 ? 0 : 1, m.RowForItem(i), "Order mapping must follow source index.");
                Assert.IsFalse(m.IsInvalid(i));
                Assert.IsFalse(m.IsExtreme(i));
            }
            JustifiedGridRow last = m.Rows[1];
            Assert.AreEqual(9, last.StartIndex);
            Assert.AreEqual(2, last.Count);
            Assert.AreEqual((800f / 200f + 800f / 200f) * 126f, last.Width, 0.01f, "A short final row is not stretched.");
            Assert.Less(last.Width, m.AvailableWidth);
            Assert.AreEqual(0f, m.ItemLeft(9), 0.001f);
        }

        [Test]
        public void JustifiedGrid_HandlesExtremeStripsAndInvalidDimensionsWithoutOverflow()
        {
            int[] widths = { 32, 1, 1, 0, -5, 100, 1 };
            int[] heights = { 1, 32, 10000, 100, 20, 100, 1 };
            JustifiedGridMetrics m = Compute(widths, heights, 800f, 126f);
            Assert.IsTrue(m.Rows.Count > 0);
            Assert.IsTrue(m.IsExtreme(0), "32:1 panorama is special-handled.");
            Assert.IsTrue(m.IsExtreme(1), "1:32 strip is special-handled.");
            Assert.IsTrue(m.IsExtreme(2), "1:10000 extreme strip is special-handled.");
            Assert.IsTrue(m.IsInvalid(3));
            Assert.IsTrue(m.IsInvalid(4));
            Assert.IsFalse(m.IsExtreme(5));
            Assert.IsFalse(m.IsInvalid(5));
            Assert.IsFalse(m.IsExtreme(6));
            float epsilon = 0.02f;
            for (int r = 0; r < m.Rows.Count; r++)
            {
                JustifiedGridRow row = m.Rows[r];
                Assert.LessOrEqual(row.Width, m.AvailableWidth + epsilon, "Row overflows available width.");
                Assert.GreaterOrEqual(row.Height, 1f);
                float x = 0f;
                for (int i = row.StartIndex; i <= row.EndIndex; i++)
                {
                    Assert.AreEqual(x, m.ItemLeft(i), 0.04f, "No overlap/gap in extreme row.");
                    Assert.GreaterOrEqual(m.ItemWidth(i), 0f);
                    Assert.GreaterOrEqual(m.ItemLeft(i) + m.ItemWidth(i), m.ItemLeft(i));
                    x += m.ItemWidth(i);
                }
                Assert.LessOrEqual(x, row.Width + 0.05f);
                if (r > 0)
                    Assert.AreEqual(m.Rows[r - 1].Bottom, row.Top, 0.001f, "Rows never overlap vertically.");
            }
            Assert.AreEqual(m.TotalHeight, m.Rows[m.Rows.Count - 1].Bottom, 0.01f);
            // Invalid dimensions are square placeholders.
            foreach (int invalid in new[] { 3, 4 })
            {
                int row = m.RowForItem(invalid);
                Assert.AreEqual(m.Rows[row].Height, m.ItemWidth(invalid), 0.02f);
                Assert.AreEqual(1f, m.ItemWidth(invalid) / m.Rows[row].Height, 0.02f);
            }
            // A lone panorama fits entirely and is flagged extreme; draw code
            // uses ScaleToFit so its 32:1 pixels are letterboxed, not stretched.
            JustifiedGridMetrics wide = Compute(new[] { 32 }, new[] { 1 }, 800f, 126f);
            Assert.AreEqual(1, wide.Rows.Count);
            Assert.AreEqual(800f, wide.Rows[0].Width, 0.01f);
            Assert.AreEqual(100f, wide.Rows[0].Height, 0.01f);
            Assert.IsTrue(wide.IsExtreme(0));
            JustifiedGridMetrics tall = Compute(new[] { 1 }, new[] { 32 }, 800f, 126f);
            Assert.AreEqual(1, tall.Rows.Count);
            Assert.AreEqual(126f, tall.Rows[0].Height, 0.01f);
            Assert.AreEqual(15.75f, tall.Rows[0].Width, 0.02f);
            Assert.AreEqual(0f, tall.ItemLeft(0));
            Assert.IsTrue(tall.IsExtreme(0));
        }

        [Test]
        public void JustifiedGrid_BinaryVisibleLookupMapsIndexesAndNearestHorizontalAdjacentItem()
        {
            var widths = new List<int>();
            var heights = new List<int>();
            int[] ws = { 100, 50, 200, 400, 125, 75, 300, 640 };
            int[] hs = { 100, 200, 100, 100, 125, 50, 100, 80 };
            for (int i = 0; i < 137; i++)
            {
                widths.Add(ws[i % ws.Length]);
                heights.Add(hs[i % hs.Length]);
            }
            JustifiedGridMetrics m = Compute(widths.ToArray(), heights.ToArray(), 613f, 126f);
            Assert.Greater(m.Rows.Count, 8);
            for (int i = 0; i < m.ItemCount; i++)
            {
                int r = m.RowForItem(i);
                Assert.GreaterOrEqual(i, m.Rows[r].StartIndex);
                Assert.LessOrEqual(i, m.Rows[r].EndIndex);
            }
            for (float scroll = -20f; scroll <= m.TotalHeight + 30f; scroll += 11.5f)
            {
                int expectedFirst = m.Rows.Count - 1;
                for (int r = 0; r < m.Rows.Count; r++)
                    if (m.Rows[r].Bottom > scroll) { expectedFirst = r; break; }
                Assert.AreEqual(expectedFirst, m.FindFirstVisibleRow(scroll),
                    "Binary first-row lookup mismatch at " + scroll);
                foreach (float viewport in new[] { 1f, 40f, 180f, 500f })
                {
                    float bottom = scroll + viewport;
                    int expectedLast = -1;
                    for (int r = 0; r < m.Rows.Count; r++)
                        if (m.Rows[r].Top < bottom) expectedLast = r; else break;
                    expectedLast = Math.Min(m.Rows.Count - 1, expectedLast);
                    Assert.AreEqual(expectedLast, m.FindLastVisibleRow(scroll, viewport),
                        "Binary last-row lookup mismatch at " + scroll + "/" + viewport);
                }
            }
            for (int r = 1; r < m.Rows.Count; r++)
            {
                JustifiedGridRow previous = m.Rows[r - 1];
                for (int i = previous.StartIndex; i <= previous.EndIndex; i++)
                {
                    float center = m.ItemCenterX(i);
                    int best = m.Rows[r].StartIndex;
                    float distance = float.MaxValue;
                    for (int j = m.Rows[r].StartIndex; j <= m.Rows[r].EndIndex; j++)
                    {
                        float d = Math.Abs(m.ItemCenterX(j) - center);
                        if (d < distance) { distance = d; best = j; }
                    }
                    Assert.AreEqual(best, m.NearestIndexInRow(r, center),
                        "Up/down selection must choose nearest center in adjacent row.");
                }
            }
        }

        [Test]
        public void JustifiedGrid_Performance_10k40k100k_ComparedWithFixedColumnBaseline()
        {
            // 同条件：同一有序混合宽高列表、同一可用宽度/目标行高。旧固定列布局仅做
            // O(n) 的列数/行数/高度算术；新 Justified 为 O(n) 真实宽高比求解+索引映射。
            // 测量仅 layout；随后测二分定位可见行。结果写日志供证据归档。
            int[] ws = { 100, 50, 200, 400, 125, 75, 300, 640, 1, 32 };
            int[] hs = { 100, 200, 100, 100, 125, 50, 100, 80, 32, 1 };
            const float available = 1200f;
            const float target = 126f;
            foreach (int count in new[] { 10000, 40000, 100000 })
            {
                int[] widths = new int[count];
                int[] heights = new int[count];
                for (int i = 0; i < count; i++)
                {
                    widths[i] = ws[i % ws.Length];
                    heights[i] = hs[i % hs.Length];
                }
                int rounds = count >= 100000 ? 3 : 5;
                JustifiedGridMetrics last = null;
                var newTimes = new List<double>();
                var oldTimes = new List<double>();
                var newScrollTimes = new List<double>();
                var oldScrollTimes = new List<double>();
                for (int round = 0; round < rounds; round++)
                {
                    var oldWatch = Stopwatch.StartNew();
                    LegacyLayout legacy = LegacyFixedLayout(available, target, count);
                    oldWatch.Stop();
                    oldTimes.Add(oldWatch.Elapsed.TotalMilliseconds);
                    var watch = Stopwatch.StartNew();
                    last = JustifiedGridLayout.Compute(widths, heights, available, target);
                    watch.Stop();
                    newTimes.Add(watch.Elapsed.TotalMilliseconds);
                    const int samples = 4000;
                    var oldScrollWatch = Stopwatch.StartNew();
                    int oldSum = 0;
                    for (int s = 0; s < samples; s++)
                    {
                        float scroll = last.TotalHeight * (s / (float)samples);
                        oldSum += legacy.VisibleRangeSum(scroll, 620f);
                    }
                    oldScrollWatch.Stop();
                    oldScrollTimes.Add(oldScrollWatch.Elapsed.TotalMilliseconds);
                    var newScrollWatch = Stopwatch.StartNew();
                    int newSum = 0;
                    for (int s = 0; s < samples; s++)
                    {
                        float scroll = last.TotalHeight * (s / (float)samples);
                        int first = last.FindFirstVisibleRow(scroll);
                        int lastVisible = last.FindLastVisibleRow(scroll, 620f);
                        newSum += first + lastVisible;
                    }
                    newScrollWatch.Stop();
                    newScrollTimes.Add(newScrollWatch.Elapsed.TotalMilliseconds);
                    Assert.AreEqual(count, last.ItemCount);
                    Assert.Greater(newSum, 0);
                    Assert.Greater(oldSum, 0);
                    Assert.AreEqual(legacy.Columns, Math.Max(1, (int)(available / target)));
                }
                newTimes.Sort(); oldTimes.Sort(); newScrollTimes.Sort(); oldScrollTimes.Sort();
                double newMedian = newTimes[newTimes.Count / 2];
                double oldMedian = oldTimes[oldTimes.Count / 2];
                double newScrollMedian = newScrollTimes[newScrollTimes.Count / 2];
                double oldScrollMedian = oldScrollTimes[oldScrollTimes.Count / 2];
                UnityEngine.Debug.Log(
                    "EAGLE_JUSTIFIED_PERF n=" + count +
                    " oldFixedLayoutMs=" + oldMedian.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    " newJustifiedLayoutMs=" + newMedian.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    " oldScroll4000Ms=" + oldScrollMedian.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    " newBinaryScroll4000Ms=" + newScrollMedian.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                    " rows=" + last.Rows.Count + " totalHeight=" + last.TotalHeight.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                    " medianOf=" + rounds);
                Assert.AreEqual(count, last.ItemCount);
                Assert.Greater(last.Rows.Count, 0);
                Assert.Greater(last.TotalHeight, 0f);
                Assert.Less(newMedian, 50.0, "100k justified layout must stay within an interactive one-off budget.");
                Assert.Less(newScrollMedian / 4000.0, 0.05,
                    "Binary visible-row lookup must stay tens of microseconds or less per scroll query.");
            }
        }

        private sealed class LegacyLayout
        {
            public int Columns;
            public int Rows;
            public float Stride;
            public float TotalHeight;
            public int VisibleRangeSum(float scroll, float viewport)
            {
                int first = Math.Min(Rows - 1, Math.Max(0, (int)(scroll / Stride)));
                int last = Math.Min(Rows - 1, Math.Max(first, (int)((scroll + viewport + Stride - 0.001f) / Stride) - 1));
                return first + last;
            }
        }

        private static LegacyLayout LegacyFixedLayout(float available, float target, int count)
        {
            int columns = Math.Max(1, (int)Math.Floor(available / target));
            int rows = count == 0 ? 0 : (count + columns - 1) / columns;
            float rowHeight = target;
            float total = Math.Max(0f, rows * rowHeight);
            // The pre-v2.1 GridWallView rebuilt row arithmetic on each refresh;
            // loop over rows so the baseline is a layout measurement, not an
            // optimized-away constant expression.
            float check = 0f;
            for (int r = 0; r < rows; r++) check += r * rowHeight;
            return new LegacyLayout
            {
                Columns = columns,
                Rows = rows,
                Stride = rowHeight,
                TotalHeight = total + check * 0f
            };
        }
    }
}
