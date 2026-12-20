using System.Collections.Generic;
using NUnit.Framework;

namespace Yedan.EagleTexturePicker.Tests
{
    public sealed class PickerDensityScaleTests
    {
        private const float ReferenceWallWidth = 801f; // 1313 wide workbench, two 239px rails + 1px dividers, 16px wall padding each side
        private const int ReferenceGap = 8;
        private const float ReferenceMetaBand = 64f;

        private static int FirstRowCount(float targetRowHeight)
        {
            var widths = new List<int>();
            var heights = new List<int>();
            for (int i = 0; i < 80; i++)
            {
                widths.Add(256);
                heights.Add(256);
            }
            JustifiedGridMetrics metrics = JustifiedGridLayout.Compute(
                widths, heights, ReferenceWallWidth, targetRowHeight, 1f, ReferenceMetaBand, ReferenceGap);
            return metrics.Rows[0].Count;
        }

        private static int LegacyFirstRowCount(float targetRowHeight)
        {
            return FirstRowCount(targetRowHeight);
        }

        [Test]
        public void Scale_HasSevenIncreasingStopsWithExpectedDefaultAndEndpoints()
        {
            Assert.AreEqual(7, PickerDensityScale.Count);
            Assert.AreEqual(3, PickerDensityScale.DefaultIndex);
            Assert.AreEqual(0, PickerDensityScale.MinIndex);
            Assert.AreEqual(6, PickerDensityScale.MaxIndex);
            float previous = 0f;
            var labels = new HashSet<string>();
            for (int i = 0; i < PickerDensityScale.Count; i++)
            {
                float target = PickerDensityScale.TargetRowHeight(i);
                Assert.Greater(target, previous, "Every stop must be strictly larger than the previous one.");
                previous = target;
                Assert.IsTrue(labels.Add(PickerDensityScale.Label(i)), "Density labels must be unique.");
                Assert.IsFalse(string.IsNullOrEmpty(PickerDensityScale.Tooltip(i)));
                Assert.AreEqual(i + 1 + "/7", PickerDensityScale.MenuLabel(i).Substring(0, 3));
            }
            Assert.AreEqual(PickerDensityScale.TargetRowHeight(0), PickerDensityScale.TargetRowHeight(-5));
            Assert.AreEqual(PickerDensityScale.TargetRowHeight(6), PickerDensityScale.TargetRowHeight(99));
            Assert.AreEqual(PickerDensityScale.MinIndex, PickerDensityScale.Clamp(-1));
            Assert.AreEqual(PickerDensityScale.MaxIndex, PickerDensityScale.Clamp(99));
            Assert.AreEqual(4, PickerDensityScale.Clamp(4));
        }

        [Test]
        public void Scale_AtReferenceWallWidth_EachStopProducesADifferentMultiThumbnailRow()
        {
            // 1313x763 workbench: 801px of wall content. Seven stops span 10 to
            // 4 square thumbnails in a complete row, with no duplicate look.
            int[] expectedColumns = { 10, 9, 8, 7, 6, 5, 4 };
            Assert.AreEqual(PickerDensityScale.Count, expectedColumns.Length);
            for (int i = 0; i < PickerDensityScale.Count; i++)
            {
                int actual = FirstRowCount(PickerDensityScale.TargetRowHeight(i));
                Assert.AreEqual(expectedColumns[i], actual,
                    "Density " + i + " (" + PickerDensityScale.Label(i) + ") should show " +
                    expectedColumns[i] + " square thumbnails per full row at the reference wall width.");
                Assert.GreaterOrEqual(actual, 4, "Every stop must remain multi-thumbnail.");
            }
        }

        [Test]
        public void Scale_LegacyThreeStopsMapToSameColumnRhythm()
        {
            float[] legacyTargets = { 96f, 126f, 168f };
            int[] legacyValues = { 0, 1, 2 };
            int[] expectedNewIndex = { 2, 3, 5 };
            for (int i = 0; i < legacyValues.Length; i++)
            {
                int mapped = PickerDensityScale.FromLegacy(legacyValues[i]);
                Assert.AreEqual(expectedNewIndex[i], mapped);
                Assert.AreEqual(LegacyFirstRowCount(legacyTargets[i]), FirstRowCount(PickerDensityScale.TargetRowHeight(mapped)),
                    "Legacy density " + legacyValues[i] + " must keep its column rhythm after migration.");
            }
        }
    }
}
