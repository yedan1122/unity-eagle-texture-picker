using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Single source of truth for the thumbnail density slider, toolbar +/-,
    /// layout dropdown and context menus.
    ///
    /// The old three stops jumped straight from 96 to 126 to 168 px, which was
    /// too coarse for picking a comfortable scanning density. The seven stops
    /// stay inside the useful multi-thumbnail range of the current 1313x763
    /// workbench (about 801 logical px of wall content width, 8 px gaps):
    /// square textures land in 10, 9, 8, 7, 6, 5 and 4 columns per full row.
    /// Every stop therefore produces a visibly different wall at that width,
    /// while the largest still leaves the wall multi-column.
    /// </summary>
    internal static class PickerDensityScale
    {
        public const int Count = 7;
        public const int MinIndex = 0;
        public const int MaxIndex = Count - 1;
        public const int DefaultIndex = 3;
        public const int CurrentRevision = 1;

        // Values are the target row-height input to JustifiedGridLayout, not
        // guaranteed final card heights. They are tuned to sit inside the
        // column-count bands for the wall width above.
        private static readonly float[] TargetRowHeights =
        {
            80f, 90f, 102f, 126f, 146f, 176f, 220f
        };

        private static readonly string[] Names =
        {
            "极小", "很小", "小", "标准", "大", "很大", "极大"
        };

        public static int Clamp(int index)
        {
            return index < MinIndex ? MinIndex : (index > MaxIndex ? MaxIndex : index);
        }

        public static float TargetRowHeight(int index)
        {
            return TargetRowHeights[Clamp(index)];
        }

        public static string Label(int index)
        {
            return Names[Clamp(index)];
        }

        public static string MenuLabel(int index)
        {
            int clamped = Clamp(index);
            return (clamped + 1) + "/" + Count + "  " + Names[clamped];
        }

        public static string Tooltip(int index)
        {
            int clamped = Clamp(index);
            return "缩略图尺寸 " + (clamped + 1) + "/" + Count + " · " + Names[clamped] +
                "（目标行高 " + Mathf.RoundToInt(TargetRowHeights[clamped]) + " px）";
        }

        /// <summary>
        /// Converts a saved v0.6.0 density (0/1/2 = 96/126/168 px) to the stop
        /// that keeps the same column rhythm at the reference wall width:
        /// 0 -> 2 (102, 8 columns), 1 -> 3 (126, 7 columns), 2 -> 5 (176, 5 columns).
        /// </summary>
        public static int FromLegacy(int legacyDensity)
        {
            switch (legacyDensity)
            {
                case 0: return 2;
                case 1: return DefaultIndex;
                case 2: return 5;
                default: return Clamp(legacyDensity);
            }
        }
    }
}
