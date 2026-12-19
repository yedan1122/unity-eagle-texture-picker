using System;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// 预览像素的观察通道。
    /// </summary>
    public enum PreviewChannel
    {
        Rgb = 0,
        Red = 1,
        Green = 2,
        Blue = 3,
        Alpha = 4,
        Luminance = 5
    }

    /// <summary>
    /// 透明像素或半透明像素合成时使用的背景。
    /// </summary>
    public enum PreviewBackground
    {
        Checker = 0,
        Dark = 1,
        Mid = 2,
        Light = 3
    }

    /// <summary>
    /// 无状态的纯数据预览像素变换。输入为自底向上、每行紧密排列的 RGBA32
    /// 字节（每像素 R、G、B、A 各一字节），输出保持完全相同的字节行序，
    /// 且每个输出像素的 Alpha 恒为 255。除返回的新数组外不分配缓冲区，
    /// 不修改输入，也不依赖 UnityEngine。
    /// </summary>
    public static class ImagePixels
    {
        private const int CheckerCellShift = 3; // 8 x 8 像素棋盘格

        private const byte CheckerDark = 0x3A;   // #3a3a3a
        private const byte CheckerLight = 0x55;  // #555555
        private const byte DarkBackground = 0x20;  // #202020
        private const byte MidBackground = 0x80;   // #808080
        private const byte LightBackground = 0xD8; // #d8d8d8

        /// <summary>
        /// 将自底向上的 RGBA32 像素转换为可直接上传到不透明显示纹理的 RGBA32 预览。
        /// 输出与输入逐行同序，不重排、不翻转。
        /// </summary>
        /// <param name="rgbaBottomUp">源 RGBA32 字节；长度不得小于 width * height * 4，尾部多余字节会被忽略。</param>
        /// <param name="width">图像宽度，必须大于 0。</param>
        /// <param name="height">图像高度，必须大于 0。</param>
        /// <param name="channel">观察通道。</param>
        /// <param name="showTransparency">
        /// 仅影响 Rgb 与 Luminance：为 true 时按源 Alpha 合成到所选背景；为 false 时忽略源 Alpha。
        /// Red、Green、Blue、Alpha 通道视图始终直接映射源通道，不受此开关或背景影响。
        /// </param>
        /// <param name="background">
        /// 合成背景；Checker 使用 8 x 8 单元，以输入缓冲区的首个字节行、首列为原点
        /// （按自底向上显示时即左下角）：行列单元编号之和为偶数时 #3a3a3a，为奇数时 #555555。
        /// </param>
        /// <returns>新分配的 RGBA32 字节数组，长度恒为 width * height * 4，Alpha 恒为 255。</returns>
        /// <exception cref="ArgumentException">
        /// 输入为 null、宽高不为正、像素缓冲区不足、像素数量超出可表示范围或枚举值无效。
        /// </exception>
        public static byte[] Transform(
            byte[] rgbaBottomUp,
            int width,
            int height,
            PreviewChannel channel,
            bool showTransparency,
            PreviewBackground background)
        {
            if (rgbaBottomUp == null)
                throw new ArgumentException("像素缓冲区不能为空。", nameof(rgbaBottomUp));
            if (width <= 0)
                throw new ArgumentException("图像宽度必须大于 0。", nameof(width));
            if (height <= 0)
                throw new ArgumentException("图像高度必须大于 0。", nameof(height));
            if (channel < PreviewChannel.Rgb || channel > PreviewChannel.Luminance)
                throw new ArgumentException("不支持的预览通道。", nameof(channel));
            if (background < PreviewBackground.Checker || background > PreviewBackground.Light)
                throw new ArgumentException("不支持的预览背景。", nameof(background));

            // 先以 long 计算像素数：int.MaxValue * int.MaxValue 仍在 long 范围内。
            // 输出 RGBA32 长度必须可由 int 表示，因此在乘以 4 之前先做上限检查，
            // 同时保证后续 byte[] 分配不会因宽高溢出而缩小或回绕。
            long pixelCountLong = (long)width * height;
            if (pixelCountLong > int.MaxValue / 4)
                throw new ArgumentException("图像尺寸过大，RGBA32 缓冲区超出支持范围。");

            long requiredLength = pixelCountLong * 4L;
            if (rgbaBottomUp.Length < requiredLength)
                throw new ArgumentException(
                    "像素缓冲区长度不足：需要至少 " + requiredLength.ToString(System.Globalization.CultureInfo.InvariantCulture) + " 字节。",
                    nameof(rgbaBottomUp));

            int pixelCount = (int)pixelCountLong;
            int byteCount = (int)requiredLength;
            var output = new byte[byteCount];

            switch (channel)
            {
                case PreviewChannel.Rgb:
                    if (showTransparency)
                        TransformRgbOverBackground(rgbaBottomUp, output, width, height, background);
                    else
                        CopyRawRgb(rgbaBottomUp, output);
                    break;

                case PreviewChannel.Red:
                    CopyMonochromeChannel(rgbaBottomUp, output, 0);
                    break;

                case PreviewChannel.Green:
                    CopyMonochromeChannel(rgbaBottomUp, output, 1);
                    break;

                case PreviewChannel.Blue:
                    CopyMonochromeChannel(rgbaBottomUp, output, 2);
                    break;

                case PreviewChannel.Alpha:
                    CopyMonochromeChannel(rgbaBottomUp, output, 3);
                    break;

                case PreviewChannel.Luminance:
                    if (showTransparency)
                        TransformLuminanceOverBackground(rgbaBottomUp, output, width, height, background);
                    else
                        TransformLuminanceOpaque(rgbaBottomUp, output, pixelCount);
                    break;
            }

            return output;
        }

        /// <summary>
        /// v2.2 display path: return a validated straight-alpha RGBA copy for
        /// GPU upload. No checker/background is baked and RGB of transparent
        /// pixels is preserved. Legacy Transform above keeps its documented
        /// opaque-output contract for existing callers/tests.
        /// </summary>
        public static byte[] CopyStraightAlphaRgba(byte[] rgbaBottomUp, int width, int height)
        {
            if (rgbaBottomUp == null)
                throw new ArgumentException("像素缓冲区不能为空。", nameof(rgbaBottomUp));
            if (width <= 0 || height <= 0)
                throw new ArgumentException("图像宽高必须为正。");
            long pixels = (long)width * height;
            if (pixels > int.MaxValue / 4)
                throw new ArgumentException("图像尺寸过大。");
            long bytes = pixels * 4L;
            if (rgbaBottomUp.LongLength < bytes)
                throw new ArgumentException("像素缓冲区长度不足。");
            var copy = new byte[(int)bytes];
            Buffer.BlockCopy(rgbaBottomUp, 0, copy, 0, copy.Length);
            return copy;
        }

        private static void CopyRawRgb(byte[] source, byte[] output)
        {
            for (int offset = 0; offset < output.Length; offset += 4)
            {
                output[offset] = source[offset];
                output[offset + 1] = source[offset + 1];
                output[offset + 2] = source[offset + 2];
                output[offset + 3] = byte.MaxValue;
            }
        }

        /// <summary>
        /// 直接复制源通道为不透明灰度。用于 R/G/B/A 视图，故意不读取 Alpha 做遮罩。
        /// </summary>
        private static void CopyMonochromeChannel(byte[] source, byte[] output, int channelOffset)
        {
            for (int offset = 0; offset < output.Length; offset += 4)
            {
                byte value = source[offset + channelOffset];
                output[offset] = value;
                output[offset + 1] = value;
                output[offset + 2] = value;
                output[offset + 3] = byte.MaxValue;
            }
        }

        private static void TransformRgbOverBackground(
            byte[] source,
            byte[] output,
            int width,
            int height,
            PreviewBackground background)
        {
            bool checker = background == PreviewBackground.Checker;
            int behindR, behindG, behindB;
            if (checker)
                behindR = behindG = behindB = 0;
            else if (background == PreviewBackground.Dark)
            {
                // Native dark preview backing is the cool central-wall charcoal.
                behindR = 24; behindG = 25; behindB = 28;
            }
            else
                behindR = behindG = behindB = ResolveSolidBackground(background);
            int offset = 0;

            for (int y = 0; y < height; y++)
            {
                int checkerRowParity = (y >> CheckerCellShift) & 1;
                for (int x = 0; x < width; x++, offset += 4)
                {
                    int alpha = source[offset + 3];
                    int grayBehind = checker ? ResolveCheckerLevel(x, checkerRowParity) : 0;
                    int rBehind = checker ? grayBehind : behindR;
                    int gBehind = checker ? grayBehind : behindG;
                    int bBehind = checker ? grayBehind : behindB;

                    output[offset] = CompositeOver(source[offset], alpha, rBehind);
                    output[offset + 1] = CompositeOver(source[offset + 1], alpha, gBehind);
                    output[offset + 2] = CompositeOver(source[offset + 2], alpha, bBehind);
                    output[offset + 3] = byte.MaxValue;
                }
            }
        }

        private static void TransformLuminanceOpaque(byte[] source, byte[] output, int pixelCount)
        {
            int offset = 0;
            for (int pixel = 0; pixel < pixelCount; pixel++, offset += 4)
            {
                byte luminance = ToLuminance(source[offset], source[offset + 1], source[offset + 2]);
                output[offset] = luminance;
                output[offset + 1] = luminance;
                output[offset + 2] = luminance;
                output[offset + 3] = byte.MaxValue;
            }
        }

        private static void TransformLuminanceOverBackground(
            byte[] source,
            byte[] output,
            int width,
            int height,
            PreviewBackground background)
        {
            // 先按源 RGB 求旧版整数亮度，再将灰度亮度作为前景按 Alpha 合成到背景。
            bool checker = background == PreviewBackground.Checker;
            int solidBackground = checker ? 0 : ResolveSolidBackground(background);
            int offset = 0;

            for (int y = 0; y < height; y++)
            {
                int checkerRowParity = (y >> CheckerCellShift) & 1;
                for (int x = 0; x < width; x++, offset += 4)
                {
                    int alpha = source[offset + 3];
                    int luminance = ToLuminance(source[offset], source[offset + 1], source[offset + 2]);
                    int behind = checker
                        ? ResolveCheckerLevel(x, checkerRowParity)
                        : solidBackground;
                    byte value = CompositeOver(luminance, alpha, behind);

                    output[offset] = value;
                    output[offset + 1] = value;
                    output[offset + 2] = value;
                    output[offset + 3] = byte.MaxValue;
                }
            }
        }

        /// <summary>
        /// 沿用旧版整数亮度权重与截断方式：(r * 77 + g * 150 + b * 29) >> 8。
        /// 最大值为 255 * 256，不会溢出；结果落在 0..255。
        /// </summary>
        private static byte ToLuminance(byte r, byte g, byte b)
        {
            return (byte)((r * 77 + g * 150 + b * 29) >> 8);
        }

        /// <summary>
        /// Source-over 整数合成，四舍五入到最近整数：round((fg * a + bg * (255 - a)) / 255)。
        /// a = 0 时精确返回背景，a = 255 时精确返回前景。
        /// </summary>
        private static byte CompositeOver(int foreground, int alpha, int background)
        {
            return (byte)((foreground * alpha + background * (255 - alpha) + 127) / 255);
        }

        private static int ResolveCheckerLevel(int x, int checkerRowParity)
        {
            return (((x >> CheckerCellShift) + checkerRowParity) & 1) == 0
                ? CheckerDark
                : CheckerLight;
        }

        private static int ResolveSolidBackground(PreviewBackground background)
        {
            switch (background)
            {
                case PreviewBackground.Dark:
                    return DarkBackground;
                case PreviewBackground.Mid:
                    return MidBackground;
                case PreviewBackground.Light:
                    return LightBackground;
                default:
                    throw new ArgumentException("不支持的预览背景。", nameof(background));
            }
        }
    }
}
