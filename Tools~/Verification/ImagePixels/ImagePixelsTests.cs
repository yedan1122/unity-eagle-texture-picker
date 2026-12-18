using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;
using Yedan.EagleTexturePicker;

namespace Yedan.EagleTexturePicker.Verification
{
    public sealed class ImagePixelsTests
    {
        private static byte[] CreatePattern(int width, int height)
        {
            byte[] pixels = new byte[checked(width * height * 4)];
            int offset = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, offset += 4)
                {
                    pixels[offset] = (byte)((x * 7 + y * 31 + 3) & 255);
                    pixels[offset + 1] = (byte)((x * 3 + y * 67 + 17) & 255);
                    pixels[offset + 2] = (byte)((x * 11 + y * 5 + 29) & 255);
                    pixels[offset + 3] = (byte)((x * 5 + y * 41 + 7) & 255);
                }
            }
            return pixels;
        }

        private static int ExpectedComposite(int foreground, int alpha, int background)
        {
            return (foreground * alpha + background * (255 - alpha) + 127) / 255;
        }

        private static void AssertPixel(
            byte[] rgba,
            int pixelIndex,
            int red,
            int green,
            int blue,
            int alpha = 255)
        {
            int offset = pixelIndex * 4;
            Assert.True(offset >= 0 && offset + 4 <= rgba.Length, "像素索引超出输出缓冲区。");
            Assert.Equal(red, (int)rgba[offset]);
            Assert.Equal(green, (int)rgba[offset + 1]);
            Assert.Equal(blue, (int)rgba[offset + 2]);
            Assert.Equal(alpha, (int)rgba[offset + 3]);
        }

        private static void AssertAllOpaque(byte[] rgba)
        {
            Assert.Equal(0, rgba.Length % 4);
            for (int offset = 3; offset < rgba.Length; offset += 4)
                Assert.Equal(255, (int)rgba[offset]);
        }

        [Fact]
        public void Rgb_WithoutTransparency_PreservesRawRgbAndIgnoresAlpha()
        {
            byte[] source =
            {
                255, 0, 0, 0,
                0, 255, 0, 64,
                18, 52, 86, 255,
                18, 52, 86, 0
            };
            byte[] expected =
            {
                255, 0, 0, 255,
                0, 255, 0, 255,
                18, 52, 86, 255,
                18, 52, 86, 255
            };

            foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
            {
                byte[] result = ImagePixels.Transform(source, 4, 1, PreviewChannel.Rgb, false, background);
                Assert.Equal(expected, result);
                AssertAllOpaque(result);
            }
        }

        [Theory]
        [InlineData(PreviewChannel.Red, 10)]
        [InlineData(PreviewChannel.Green, 100)]
        [InlineData(PreviewChannel.Blue, 200)]
        public void RedGreenBlueChannels_ShowSelectedValueAsOpaqueGrayEvenWhenAlphaIsZero(
            PreviewChannel channel,
            int expectedGray)
        {
            byte[] source =
            {
                10, 100, 200, 0,
                10, 100, 200, 255
            };
            byte[] expected =
            {
                (byte)expectedGray, (byte)expectedGray, (byte)expectedGray, 255,
                (byte)expectedGray, (byte)expectedGray, (byte)expectedGray, 255
            };

            byte[] result = ImagePixels.Transform(source, 2, 1, channel, true, PreviewBackground.Light);

            Assert.Equal(expected, result);
            AssertAllOpaque(result);
        }

        [Fact]
        public void ChannelViews_IgnoreShowTransparencyAndBackground()
        {
            const int width = 5;
            const int height = 3;
            byte[] source = CreatePattern(width, height);
            PreviewChannel[] channels =
            {
                PreviewChannel.Red,
                PreviewChannel.Green,
                PreviewChannel.Blue,
                PreviewChannel.Alpha
            };

            foreach (PreviewChannel channel in channels)
            {
                byte[] baseline = ImagePixels.Transform(source, width, height, channel, false, PreviewBackground.Dark);
                foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
                {
                    foreach (bool showTransparency in new[] { false, true })
                    {
                        byte[] actual = ImagePixels.Transform(
                            source, width, height, channel, showTransparency, background);
                        Assert.Equal(baseline, actual);
                    }
                }
            }

            // First three source pixels are (3,17,29,7), (10,20,40,12), (17,23,51,17).
            Assert.Equal(
                new byte[] { 3, 3, 3, 255, 10, 10, 10, 255, 17, 17, 17, 255 },
                TakeFirstThreePixels(ImagePixels.Transform(source, width, height, PreviewChannel.Red, true, PreviewBackground.Light)));
            Assert.Equal(
                new byte[] { 17, 17, 17, 255, 20, 20, 20, 255, 23, 23, 23, 255 },
                TakeFirstThreePixels(ImagePixels.Transform(source, width, height, PreviewChannel.Green, false, PreviewBackground.Checker)));
            Assert.Equal(
                new byte[] { 29, 29, 29, 255, 40, 40, 40, 255, 51, 51, 51, 255 },
                TakeFirstThreePixels(ImagePixels.Transform(source, width, height, PreviewChannel.Blue, true, PreviewBackground.Mid)));
            Assert.Equal(
                new byte[] { 7, 7, 7, 255, 12, 12, 12, 255, 17, 17, 17, 255 },
                TakeFirstThreePixels(ImagePixels.Transform(source, width, height, PreviewChannel.Alpha, false, PreviewBackground.Light)));
        }

        private static byte[] TakeFirstThreePixels(byte[] pixels)
        {
            Assert.True(pixels.Length >= 12);
            byte[] firstThree = new byte[12];
            Array.Copy(pixels, firstThree, 12);
            return firstThree;
        }

        [Fact]
        public void AlphaChannel_MapsSourceAlphaAsOpaqueGrayscale()
        {
            byte[] source =
            {
                255, 255, 255, 0,
                0, 0, 0, 64,
                12, 34, 56, 128,
                255, 0, 0, 255
            };
            byte[] expected =
            {
                0, 0, 0, 255,
                64, 64, 64, 255,
                128, 128, 128, 255,
                255, 255, 255, 255
            };

            Assert.Equal(
                expected,
                ImagePixels.Transform(source, 4, 1, PreviewChannel.Alpha, false, PreviewBackground.Dark));
            Assert.Equal(
                expected,
                ImagePixels.Transform(source, 4, 1, PreviewChannel.Alpha, true, PreviewBackground.Checker));
        }

        [Fact]
        public void AlphaChannel_ForFullyOpaqueSource_IsAllWhite()
        {
            byte[] source =
            {
                255, 0, 0, 255,
                0, 255, 0, 255,
                12, 34, 56, 255
            };

            foreach (bool showTransparency in new[] { false, true })
            {
                byte[] result = ImagePixels.Transform(
                    source, 3, 1, PreviewChannel.Alpha, showTransparency, PreviewBackground.Checker);
                Assert.Equal(source.Length, result.Length);
                for (int i = 0; i < result.Length; i++)
                    Assert.Equal(255, (int)result[i]);
            }
        }

        [Theory]
        [InlineData(PreviewBackground.Checker, 129, 79, 54)]
        [InlineData(PreviewBackground.Dark, 116, 66, 41)]
        [InlineData(PreviewBackground.Mid, 164, 114, 89)]
        [InlineData(PreviewBackground.Light, 208, 158, 133)]
        public void RgbTransparency_CompositesKnownColorOverEachBackground(
            PreviewBackground background,
            int expectedRed,
            int expectedGreen,
            int expectedBlue)
        {
            byte[] source = { 200, 100, 50, 128 };
            byte[] result = ImagePixels.Transform(source, 1, 1, PreviewChannel.Rgb, true, background);

            Assert.Equal(4, result.Length);
            AssertPixel(result, 0, expectedRed, expectedGreen, expectedBlue);
        }

        [Fact]
        public void RgbTransparency_OnChecker_BlendsWithDarkAndLightCells()
        {
            const int width = 16;
            byte[] source = new byte[width * 4];
            for (int x = 0; x < width; x++)
            {
                int offset = x * 4;
                source[offset] = 255;
                source[offset + 3] = 128;
            }

            byte[] result = ImagePixels.Transform(source, width, 1, PreviewChannel.Rgb, true, PreviewBackground.Checker);

            Assert.Equal(source.Length, result.Length);
            for (int x = 0; x < 8; x++)
                AssertPixel(result, x, 157, 29, 29); // over #3a3a3a
            for (int x = 8; x < width; x++)
                AssertPixel(result, x, 170, 42, 42); // over #555555
        }

        [Fact]
        public void RgbTransparency_AlphaGradientChangesWithEachBackground()
        {
            int[] alphas = { 0, 51, 102, 153, 204, 255 };
            byte[] source = new byte[alphas.Length * 4];
            for (int i = 0; i < alphas.Length; i++)
            {
                int offset = i * 4;
                source[offset] = 240;
                source[offset + 1] = 120;
                source[offset + 2] = 60;
                source[offset + 3] = (byte)alphas[i];
            }

            byte[] expectedDark =
            {
                32, 32, 32, 255, 74, 50, 38, 255, 115, 67, 43, 255,
                157, 85, 49, 255, 198, 102, 54, 255, 240, 120, 60, 255
            };
            byte[] expectedMid =
            {
                128, 128, 128, 255, 150, 126, 114, 255, 173, 125, 101, 255,
                195, 123, 87, 255, 218, 122, 74, 255, 240, 120, 60, 255
            };
            byte[] expectedLight =
            {
                216, 216, 216, 255, 221, 197, 185, 255, 226, 178, 154, 255,
                230, 158, 122, 255, 235, 139, 91, 255, 240, 120, 60, 255
            };
            byte[] expectedChecker =
            {
                58, 58, 58, 255, 94, 70, 58, 255, 131, 83, 59, 255,
                167, 95, 59, 255, 204, 108, 60, 255, 240, 120, 60, 255
            };

            byte[] dark = ImagePixels.Transform(source, 6, 1, PreviewChannel.Rgb, true, PreviewBackground.Dark);
            byte[] mid = ImagePixels.Transform(source, 6, 1, PreviewChannel.Rgb, true, PreviewBackground.Mid);
            byte[] light = ImagePixels.Transform(source, 6, 1, PreviewChannel.Rgb, true, PreviewBackground.Light);
            byte[] checker = ImagePixels.Transform(source, 6, 1, PreviewChannel.Rgb, true, PreviewBackground.Checker);

            Assert.Equal(expectedDark, dark);
            Assert.Equal(expectedMid, mid);
            Assert.Equal(expectedLight, light);
            Assert.Equal(expectedChecker, checker);
            AssertAllOpaque(dark);
            AssertAllOpaque(mid);
            AssertAllOpaque(light);
            AssertAllOpaque(checker);

            // Same alpha gradient: intermediate pixels must differ between backgrounds.
            for (int pixel = 1; pixel <= 4; pixel++)
            {
                int offset = pixel * 4;
                Assert.NotEqual((int)dark[offset], (int)mid[offset]);
                Assert.NotEqual((int)mid[offset], (int)light[offset]);
                Assert.NotEqual((int)dark[offset], (int)light[offset]);
                Assert.NotEqual((int)dark[offset], (int)checker[offset]);
            }
        }

        [Fact]
        public void RgbTransparency_ZeroAlphaPixelsDoNotLeakHiddenRgb()
        {
            byte[] source =
            {
                255, 0, 0, 0,
                0, 255, 0, 0,
                0, 0, 255, 0,
                255, 255, 255, 0
            };

            int[] expectedLevels = { 32, 128, 216, 58 };
            PreviewBackground[] backgrounds =
            {
                PreviewBackground.Dark,
                PreviewBackground.Mid,
                PreviewBackground.Light,
                PreviewBackground.Checker
            };

            for (int b = 0; b < backgrounds.Length; b++)
            {
                byte[] result = ImagePixels.Transform(
                    source, 4, 1, PreviewChannel.Rgb, true, backgrounds[b]);
                for (int pixel = 0; pixel < 4; pixel++)
                    AssertPixel(result, pixel, expectedLevels[b], expectedLevels[b], expectedLevels[b]);
            }
        }

        [Fact]
        public void AllBackgrounds_AreVisibleAndDistinctOnTransparentPixels()
        {
            const int width = 9;
            byte[] source = new byte[width * 4];
            for (int x = 0; x < width; x++)
            {
                int offset = x * 4;
                source[offset] = 200;
                source[offset + 1] = 40;
                source[offset + 2] = 90;
                source[offset + 3] = 0;
            }

            byte[] dark = ImagePixels.Transform(source, width, 1, PreviewChannel.Rgb, true, PreviewBackground.Dark);
            byte[] mid = ImagePixels.Transform(source, width, 1, PreviewChannel.Rgb, true, PreviewBackground.Mid);
            byte[] light = ImagePixels.Transform(source, width, 1, PreviewChannel.Rgb, true, PreviewBackground.Light);
            byte[] checker = ImagePixels.Transform(source, width, 1, PreviewChannel.Rgb, true, PreviewBackground.Checker);

            for (int x = 0; x < width; x++)
            {
                AssertPixel(dark, x, 32, 32, 32);
                AssertPixel(mid, x, 128, 128, 128);
                AssertPixel(light, x, 216, 216, 216);
                if (x < 8)
                    AssertPixel(checker, x, 58, 58, 58);
                else
                    AssertPixel(checker, x, 85, 85, 85);
            }

            // Dark, Mid, Light and the first Checker cell are all different backgrounds.
            Assert.NotEqual((int)dark[0], (int)mid[0]);
            Assert.NotEqual((int)dark[0], (int)light[0]);
            Assert.NotEqual((int)dark[0], (int)checker[0]);
            Assert.NotEqual((int)mid[0], (int)light[0]);
            Assert.NotEqual((int)mid[0], (int)checker[0]);
            Assert.NotEqual((int)light[0], (int)checker[0]);
            Assert.NotEqual((int)checker[0], (int)checker[8 * 4]);
        }

        [Fact]
        public void Checker_OnAllTransparentOddSizedImage_UsesEightPixelCellsAndExactColors()
        {
            const int width = 25;
            const int height = 17;
            byte[] source = new byte[width * height * 4];
            for (int offset = 0; offset < source.Length; offset += 4)
            {
                source[offset] = 210;
                source[offset + 1] = 120;
                source[offset + 2] = 30;
                source[offset + 3] = 0;
            }

            byte[] result = ImagePixels.Transform(source, width, height, PreviewChannel.Rgb, true, PreviewBackground.Checker);

            Assert.Equal(width * height * 4, result.Length);
            bool sawDarkCell = false;
            bool sawLightCell = false;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool darkCell = (((x / 8) + (y / 8)) & 1) == 0;
                    int level = darkCell ? 58 : 85;
                    sawDarkCell |= darkCell;
                    sawLightCell |= !darkCell;
                    AssertPixel(result, y * width + x, level, level, level);
                }
            }
            Assert.True(sawDarkCell);
            Assert.True(sawLightCell);

            // Explicit boundary pixels, including odd row stride (25 pixels per row).
            AssertPixel(result, 0, 58, 58, 58);
            AssertPixel(result, 7, 58, 58, 58);
            AssertPixel(result, 8, 85, 85, 85);
            AssertPixel(result, 24, 85, 85, 85);
            AssertPixel(result, 8 * width, 85, 85, 85);
            AssertPixel(result, 8 * width + 8, 58, 58, 58);
        }

        [Fact]
        public void Luminance_WithoutTransparency_UsesLegacyIntegerWeightsAndIgnoresAlpha()
        {
            byte[] source =
            {
                255, 0, 0, 0,
                0, 255, 0, 255,
                0, 0, 255, 128,
                0, 0, 0, 0,
                255, 255, 255, 0,
                10, 20, 30, 255,
                200, 100, 50, 0
            };
            byte[] expected =
            {
                76, 76, 76, 255,       // 19635 >> 8 = 76, not rounded to 77
                149, 149, 149, 255,    // 38250 >> 8 = 149
                28, 28, 28, 255,       // 7395 >> 8 = 28
                0, 0, 0, 255,
                255, 255, 255, 255,
                18, 18, 18, 255,       // 4640 >> 8 = 18
                124, 124, 124, 255     // 31850 >> 8 = 124
            };

            foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
            {
                byte[] result = ImagePixels.Transform(
                    source, 7, 1, PreviewChannel.Luminance, false, background);
                Assert.Equal(expected, result);
                AssertAllOpaque(result);
            }
        }

        [Theory]
        [InlineData(PreviewBackground.Checker, 67)]
        [InlineData(PreviewBackground.Dark, 54)]
        [InlineData(PreviewBackground.Mid, 102)]
        [InlineData(PreviewBackground.Light, 146)]
        public void Luminance_WithTransparency_CompositesLegacyGrayOverEachBackground(
            PreviewBackground background,
            int expectedGray)
        {
            byte[] source = { 255, 0, 0, 128 }; // legacy luminance 76, alpha 128
            byte[] result = ImagePixels.Transform(source, 1, 1, PreviewChannel.Luminance, true, background);

            Assert.Equal(4, result.Length);
            AssertPixel(result, 0, expectedGray, expectedGray, expectedGray);
        }

        [Fact]
        public void Luminance_WithTransparency_OverChecker_BlendsWithEachCell()
        {
            const int width = 16;
            byte[] source = new byte[width * 4];
            for (int x = 0; x < width; x++)
            {
                int offset = x * 4;
                source[offset] = 255;
                source[offset + 3] = 128;
            }

            byte[] result = ImagePixels.Transform(
                source, width, 1, PreviewChannel.Luminance, true, PreviewBackground.Checker);

            Assert.Equal(source.Length, result.Length);
            for (int x = 0; x < 8; x++)
                AssertPixel(result, x, 67, 67, 67); // luminance 76 over #3a3a3a
            for (int x = 8; x < width; x++)
                AssertPixel(result, x, 80, 80, 80); // luminance 76 over #555555
        }

        [Fact]
        public void Luminance_WithTransparency_ZeroAlphaDoesNotLeakHiddenRgb()
        {
            const int width = 16;
            byte[] source = new byte[width * 4];
            for (int x = 0; x < 8; x++)
            {
                int offset = x * 4;
                source[offset] = 255;
                source[offset + 1] = 255;
                source[offset + 2] = 255;
                source[offset + 3] = 0; // hidden white, luminance 255
            }
            for (int x = 8; x < width; x++)
            {
                int offset = x * 4;
                source[offset] = 255; // opaque red, luminance 76
                source[offset + 3] = 255;
            }

            byte[] result = ImagePixels.Transform(
                source, width, 1, PreviewChannel.Luminance, true, PreviewBackground.Checker);

            for (int x = 0; x < 8; x++)
                AssertPixel(result, x, 58, 58, 58); // only the checker is visible
            for (int x = 8; x < width; x++)
                AssertPixel(result, x, 76, 76, 76); // opaque source gray wins over background
        }

        [Fact]
        public void LuminanceAndAlpha_AreDistinctViews()
        {
            byte[] source =
            {
                255, 255, 255, 0,
                0, 0, 0, 255
            };

            byte[] luminance = ImagePixels.Transform(
                source, 2, 1, PreviewChannel.Luminance, false, PreviewBackground.Checker);
            byte[] alpha = ImagePixels.Transform(
                source, 2, 1, PreviewChannel.Alpha, false, PreviewBackground.Checker);

            Assert.Equal(
                new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 },
                luminance);
            Assert.Equal(
                new byte[] { 0, 0, 0, 255, 255, 255, 255, 255 },
                alpha);
            Assert.NotEqual((int)luminance[0], (int)alpha[0]);
            Assert.NotEqual((int)luminance[4], (int)alpha[4]);

            byte[] luminanceOverDark = ImagePixels.Transform(
                source, 2, 1, PreviewChannel.Luminance, true, PreviewBackground.Dark);
            byte[] luminanceOverLight = ImagePixels.Transform(
                source, 2, 1, PreviewChannel.Luminance, true, PreviewBackground.Light);
            AssertPixel(luminanceOverDark, 0, 32, 32, 32);
            AssertPixel(luminanceOverDark, 1, 0, 0, 0);
            AssertPixel(luminanceOverLight, 0, 216, 216, 216);
            AssertPixel(luminanceOverLight, 1, 0, 0, 0);

            // Alpha view remains the source mask even when showTransparency is enabled.
            Assert.Equal(
                alpha,
                ImagePixels.Transform(source, 2, 1, PreviewChannel.Alpha, true, PreviewBackground.Light));
        }

        [Fact]
        public void TwoByOne_ReturnsExpectedBytesForLayoutAndCompositeModes()
        {
            byte[] source =
            {
                1, 2, 3, 4,
                250, 200, 150, 128
            };

            Assert.Equal(
                new byte[] { 1, 2, 3, 255, 250, 200, 150, 255 },
                ImagePixels.Transform(source, 2, 1, PreviewChannel.Rgb, false, PreviewBackground.Dark));
            Assert.Equal(
                new byte[] { 126, 126, 126, 255, 189, 164, 139, 255 },
                ImagePixels.Transform(source, 2, 1, PreviewChannel.Rgb, true, PreviewBackground.Mid));
            Assert.Equal(
                new byte[] { 1, 1, 1, 255, 250, 250, 250, 255 },
                ImagePixels.Transform(source, 2, 1, PreviewChannel.Red, false, PreviewBackground.Dark));
            Assert.Equal(
                new byte[] { 4, 4, 4, 255, 128, 128, 128, 255 },
                ImagePixels.Transform(source, 2, 1, PreviewChannel.Alpha, true, PreviewBackground.Dark));
        }

        [Fact]
        public void BottomUpRows_AreProcessedInBufferOrderWithoutReordering()
        {
            // Four pixels in raw bottom-up buffer order: two rows of two pixels.
            byte[] source =
            {
                255, 0, 0, 255,     // buffer row 0, x = 0
                0, 255, 0, 0,       // buffer row 0, x = 1
                0, 0, 255, 128,     // buffer row 1, x = 0
                255, 255, 255, 255  // buffer row 1, x = 1
            };

            // Raw RGB keeps the exact source order and makes every pixel opaque.
            Assert.Equal(
                new byte[]
                {
                    255, 0, 0, 255,
                    0, 255, 0, 255,
                    0, 0, 255, 255,
                    255, 255, 255, 255
                },
                ImagePixels.Transform(source, 2, 2, PreviewChannel.Rgb, false, PreviewBackground.Checker));

            // Luminance keeps row order [red, green, blue, white] rather than reversing rows.
            Assert.Equal(
                new byte[]
                {
                    76, 76, 76, 255,
                    149, 149, 149, 255,
                    28, 28, 28, 255,
                    255, 255, 255, 255
                },
                ImagePixels.Transform(source, 2, 2, PreviewChannel.Luminance, false, PreviewBackground.Checker));

            // Alpha likewise stays in buffer order [255, 0, 128, 255].
            Assert.Equal(
                new byte[]
                {
                    255, 255, 255, 255,
                    0, 0, 0, 255,
                    128, 128, 128, 255,
                    255, 255, 255, 255
                },
                ImagePixels.Transform(source, 2, 2, PreviewChannel.Alpha, false, PreviewBackground.Checker));
        }

        [Fact]
        public void WideImage512x3_ProcessesEveryPixelWithExactRowStride()
        {
            const int width = 512;
            const int height = 3;
            byte[] source = new byte[width * height * 4];
            int offset = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, offset += 4)
                {
                    source[offset] = (byte)((x * 13 + y * 47 + 5) & 255);
                    source[offset + 1] = (byte)((x * 5 + y * 73 + 11) & 255);
                    source[offset + 2] = (byte)((x * 17 + y * 29 + 23) & 255);
                    source[offset + 3] = (byte)((x * 9 + y * 37 + 31) & 255);
                }
            }

            byte[] result = ImagePixels.Transform(
                source, width, height, PreviewChannel.Rgb, true, PreviewBackground.Checker);

            Assert.Equal(width * height * 4, result.Length);
            int pixel = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, pixel++)
                {
                    int sourceOffset = (y * width + x) * 4;
                    int alpha = source[sourceOffset + 3];
                    int background = (((x / 8) + (y / 8)) & 1) == 0 ? 58 : 85;
                    AssertPixel(
                        result,
                        pixel,
                        ExpectedComposite(source[sourceOffset], alpha, background),
                        ExpectedComposite(source[sourceOffset + 1], alpha, background),
                        ExpectedComposite(source[sourceOffset + 2], alpha, background));
                }
            }

            // Spot-check row boundaries so a wrong stride cannot pass by symmetry.
            // First pixel: r=5, g=11, b=23, a=31 over checker gray 58; red channel = 52.
            Assert.Equal(52, (int)result[0]);
            Assert.NotEqual((int)source[0], (int)source[width * 4]);
            Assert.NotEqual((int)source[width * 4], (int)source[width * 2 * 4]);
            Assert.NotEqual((int)result[0], (int)result[width * 4]);
            Assert.NotEqual((int)result[width * 4], (int)result[width * 2 * 4]);
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(1, 17)]
        [InlineData(17, 1)]
        [InlineData(2, 1)]
        [InlineData(3, 5)]
        [InlineData(17, 9)]
        [InlineData(25, 17)]
        public void OddAndSmallDimensions_AllModesReturnOpaqueRgbaWithExpectedLength(int width, int height)
        {
            byte[] source = CreatePattern(width, height);
            int expectedLength = width * height * 4;

            foreach (PreviewChannel channel in Enum.GetValues(typeof(PreviewChannel)))
            {
                foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
                {
                    foreach (bool showTransparency in new[] { false, true })
                    {
                        byte[] result = ImagePixels.Transform(
                            source, width, height, channel, showTransparency, background);
                        Assert.Equal(expectedLength, result.Length);
                        AssertAllOpaque(result);
                    }
                }
            }
        }

        [Fact]
        public void Transform_NeverMutatesInputAndAlwaysReturnsANewIndependentArray()
        {
            byte[] source = CreatePattern(7, 5);
            byte[] original = (byte[])source.Clone();

            foreach (PreviewChannel channel in Enum.GetValues(typeof(PreviewChannel)))
            {
                foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
                {
                    foreach (bool showTransparency in new[] { false, true })
                    {
                        byte[] first = ImagePixels.Transform(
                            source, 7, 5, channel, showTransparency, background);
                        Assert.NotSame(source, first);
                        Assert.NotSame(original, first);
                        Assert.Equal(original, source);

                        byte[] second = ImagePixels.Transform(
                            source, 7, 5, channel, showTransparency, background);
                        Assert.NotSame(first, second);
                        Assert.Equal(first, second);

                        first[0] ^= 0xFF;
                        first[first.Length - 1] ^= 0x7F;
                        Assert.Equal(original, source);

                        byte[] third = ImagePixels.Transform(
                            source, 7, 5, channel, showTransparency, background);
                        Assert.NotSame(third, second);
                        Assert.Equal(second, third);
                        Assert.Equal(original, source);
                    }
                }
            }
        }

        [Fact]
        public void TrailingBytes_BeyondRequiredRgba_AreIgnored()
        {
            byte[] exact = { 10, 20, 30, 128 };
            byte[] longer =
            {
                10, 20, 30, 128,
                99, 98, 97, 96, 1, 2, 3, 4, 5
            };

            (PreviewChannel Channel, bool ShowTransparency, PreviewBackground Background)[] cases =
            {
                (PreviewChannel.Rgb, true, PreviewBackground.Checker),
                (PreviewChannel.Rgb, false, PreviewBackground.Light),
                (PreviewChannel.Luminance, true, PreviewBackground.Mid),
                (PreviewChannel.Luminance, false, PreviewBackground.Dark),
                (PreviewChannel.Red, false, PreviewBackground.Dark),
                (PreviewChannel.Green, true, PreviewBackground.Checker),
                (PreviewChannel.Blue, false, PreviewBackground.Mid),
                (PreviewChannel.Alpha, true, PreviewBackground.Light)
            };

            foreach (var item in cases)
            {
                Assert.Equal(
                    ImagePixels.Transform(exact, 1, 1, item.Channel, item.ShowTransparency, item.Background),
                    ImagePixels.Transform(longer, 1, 1, item.Channel, item.ShowTransparency, item.Background));
            }
        }

        [Fact]
        public void NullPixels_ThrowArgumentExceptionWithParameterName()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => ImagePixels.Transform(
                    null, 1, 1, PreviewChannel.Rgb, true, PreviewBackground.Checker));
            Assert.Equal("rgbaBottomUp", exception.ParamName);
        }

        [Theory]
        [InlineData(0, 1, "width")]
        [InlineData(-1, 1, "width")]
        [InlineData(1, 0, "height")]
        [InlineData(1, -7, "height")]
        [InlineData(0, 0, "width")]
        [InlineData(2, -1, "height")]
        public void NonPositiveDimensions_ThrowArgumentExceptionWithParameterName(
            int width,
            int height,
            string expectedParamName)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => ImagePixels.Transform(
                    new byte[4], width, height, PreviewChannel.Rgb, false, PreviewBackground.Dark));
            Assert.Equal(expectedParamName, exception.ParamName);
        }

        [Theory]
        [InlineData(1, 1, 0)]
        [InlineData(1, 1, 3)]
        [InlineData(2, 1, 7)]
        [InlineData(2, 2, 15)]
        [InlineData(512, 3, 512 * 3 * 4 - 1)]
        public void InsufficientBuffer_ThrowsArgumentExceptionWithParameterName(int width, int height, int length)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => ImagePixels.Transform(
                    new byte[length], width, height, PreviewChannel.Rgb, true, PreviewBackground.Checker));
            Assert.Equal("rgbaBottomUp", exception.ParamName);
        }

        [Theory]
        [InlineData(int.MaxValue, int.MaxValue)]
        [InlineData(int.MaxValue, 2)]
        [InlineData(int.MaxValue, 1)]
        [InlineData(65536, 8192)]
        [InlineData(65536, 8193)]
        [InlineData(536870912, 1)]
        [InlineData(536870911, 1)]
        [InlineData(65536, 8191)]
        [InlineData(23170, 23170)]
        public void OverflowingOrOversizedDimensions_ThrowArgumentExceptionBeforeAllocation(int width, int height)
        {
            // Every case must be rejected from arithmetic and length checks; none may allocate a huge output.
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => ImagePixels.Transform(
                    new byte[4], width, height, PreviewChannel.Rgb, true, PreviewBackground.Checker));
            Assert.NotNull(exception.Message);
        }

        [Theory]
        [InlineData(-1, 0, "channel")]
        [InlineData(6, 0, "channel")]
        [InlineData(0, -1, "background")]
        [InlineData(0, 4, "background")]
        [InlineData(5, 4, "background")] // channel 5 is valid Luminance; background 4 is invalid
        public void UndefinedEnumValues_ThrowArgumentExceptionWithParameterName(
            int channelValue,
            int backgroundValue,
            string expectedParamName)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => ImagePixels.Transform(
                    new byte[4],
                    1,
                    1,
                    (PreviewChannel)channelValue,
                    true,
                    (PreviewBackground)backgroundValue));
            Assert.Equal(expectedParamName, exception.ParamName);
        }

        [Fact]
        public void ParallelCallsOnSharedInput_AreDeterministicAndDoNotMutateSource()
        {
            const int width = 31;
            const int height = 19;
            byte[] source = CreatePattern(width, height);
            byte[] original = (byte[])source.Clone();
            var cases = new List<(PreviewChannel Channel, bool ShowTransparency, PreviewBackground Background, byte[] Expected)>();

            foreach (PreviewChannel channel in Enum.GetValues(typeof(PreviewChannel)))
            {
                foreach (PreviewBackground background in Enum.GetValues(typeof(PreviewBackground)))
                {
                    foreach (bool showTransparency in new[] { false, true })
                    {
                        byte[] expected = ImagePixels.Transform(
                            source, width, height, channel, showTransparency, background);
                        cases.Add((channel, showTransparency, background, expected));
                    }
                }
            }

            var sharedCases = cases.ToArray();
            Assert.Equal(48, sharedCases.Length);

            Parallel.For(0, 192, iteration =>
            {
                var item = sharedCases[iteration % sharedCases.Length];
                byte[] actual = ImagePixels.Transform(
                    source, width, height, item.Channel, item.ShowTransparency, item.Background);
                Assert.Equal(item.Expected, actual);
                Assert.NotSame(source, actual);
            });

            Assert.Equal(original, source);
        }
    }
}
