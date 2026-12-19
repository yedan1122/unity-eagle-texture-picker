using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Yedan.EagleTexturePicker.Tests
{
    public sealed class V22DisplayAndMenuTests
    {
        [Test]
        public void PixelBoundaries_AreCumulativePhysicalSnaps_NoGapsOrOverlaps()
        {
            int[] widths = { 50, 100, 200, 400, 800, 50, 100, 200, 800, 800, 800 };
            int[] heights = { 200, 200, 200, 200, 200, 200, 200, 200, 200, 200, 200 };
            foreach (float pp in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                JustifiedGridMetrics m = JustifiedGridLayout.Compute(widths, heights, 1201.37f, 126f, pp);
                foreach (JustifiedGridRow row in m.Rows)
                {
                    float cursor = 0f;
                    for (int i = row.StartIndex; i <= row.EndIndex; i++)
                    {
                        Assert.AreEqual(cursor, m.ItemLeft(i), 0.0005f, "Cumulative left boundary must be previous right.");
                        float leftPx = m.ItemLeft(i) * pp;
                        float rightPx = (m.ItemLeft(i) + m.ItemWidth(i)) * pp;
                        Assert.AreEqual(Math.Round(leftPx), leftPx, 0.002f, "left must be physical pixel aligned");
                        Assert.AreEqual(Math.Round(rightPx), rightPx, 0.002f, "right must be physical pixel aligned");
                        Assert.GreaterOrEqual(m.ItemWidth(i), 1f / pp - 0.0005f);
                        cursor += m.ItemWidth(i);
                    }
                    Assert.AreEqual(row.Width, cursor, 0.001f, "Cell widths are differences of snapped cumulative edges.");
                    Assert.AreEqual(Math.Round(row.Top * pp), row.Top * pp, 0.002f);
                    Assert.AreEqual(Math.Round(row.Bottom * pp), row.Bottom * pp, 0.002f);
                    if (row.Index < m.Rows.Count - 1)
                        Assert.AreEqual(m.AvailableWidth, row.Width, 0.0005f, "Complete rows close exactly at available width.");
                }
                Assert.AreEqual(m.TotalHeight, m.Rows[m.Rows.Count - 1].Bottom, 0.0005f);
            }
        }

        [Test]
        public void DisplayBackdrop_CheckerUsesScreenCellsAndStraightRgbaPreservesTrueAlphaAndOpaqueBlack()
        {
            Assert.AreEqual(6, DisplayBackdrop.CheckerCellLogical);
            byte[] pp1 = DisplayBackdrop.BuildCheckerRgba(48, 30, 6);
            byte[] pp2 = DisplayBackdrop.BuildCheckerRgba(96, 60, 12);
            // Same logical pattern at 100% and 200%: second texture is 2x device pixels/cell.
            foreach (int y in new[] { 0, 5, 6, 11, 12, 17, 18, 29 })
                foreach (int x in new[] { 0, 5, 6, 11, 12, 17, 18, 47 })
                {
                    int a = (y * 48 + x) * 4;
                    int b = ((y * 2) * 96 + x * 2) * 4;
                    Assert.AreEqual(pp1[a], pp2[b], "x=" + x + ",y=" + y);
                    Assert.AreEqual(pp1[a + 1], pp2[b + 1]);
                    Assert.AreEqual(pp1[a + 2], pp2[b + 2]);
                }
            Assert.AreEqual((byte)0x35, pp1[0]);
            Assert.AreEqual((byte)0x44, pp1[6 * 4]);
            Assert.AreEqual((byte)0x35, pp1[12 * 4]);
            var straight = new byte[]
            {
                10, 20, 30, 0,          // transparent retains source RGB
                100, 150, 200, 128,     // semi-transparent straight alpha
                0, 0, 0, 255,           // opaque black is NOT transparency
                250, 240, 230, 64
            };
            byte[] copy = ImagePixels.CopyStraightAlphaRgba(straight, 2, 2);
            CollectionAssert.AreEqual(straight, copy);
            Assert.AreEqual(straight[3], copy[3], "alpha 0 must stay 0, not baked checker");
            Assert.AreEqual((byte)255, copy[11], "opaque black stays alpha 255");
            copy[0] = 99;
            Assert.AreEqual((byte)10, straight[0], "source buffer is not mutated");
            // Legacy opaque compositor semantics remain as documented.
            byte[] baked = ImagePixels.Transform(straight, 2, 2, PreviewChannel.Rgb, true, PreviewBackground.Checker);
            Assert.AreEqual((byte)255, baked[3]);
            Assert.AreNotEqual((byte)10, baked[0]);
        }

        [Test]
        public void MaterialSlotPlacement_RightAlignsFlipsAndClampsInsideScreen()
        {
            Rect screen = new Rect(0f, 0f, 1000f, 700f);
            Vector2 size = new Vector2(260f, 150f);
            Rect mid = MaterialSlotPlacement.Place(new Rect(900f, 200f, 16f, 16f), size, screen);
            Assert.AreEqual(656f, mid.x, 0.01f, "Right aligned to icon right edge (916-260).");
            Assert.AreEqual(219f, mid.y, 0.01f, "Below icon.");
            Rect bottom = MaterialSlotPlacement.Place(new Rect(900f, 620f, 16f, 16f), size, screen);
            Assert.AreEqual(467f, bottom.y, 0.01f, "Flips above icon when below would overflow.");
            Rect left = MaterialSlotPlacement.Place(new Rect(5f, 120f, 16f, 16f), size, screen);
            Assert.AreEqual(5f, left.x, 0.01f, "Falls back to left alignment at left edge.");
            Rect corner = MaterialSlotPlacement.Place(new Rect(995f, 695f, 8f, 8f), size, screen);
            Assert.LessOrEqual(corner.xMax, screen.xMax + 0.01f);
            Assert.LessOrEqual(corner.yMax, screen.yMax + 0.01f);
        }

        [Test]
        public void MaterialFlow_RemovesOldMainWindowChooserAndKeepsVersionedAnchoredPath()
        {
            Assert.IsNull(typeof(PickerMinimalView).GetMethod("ShowMaterialHeaderChooser",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
            Assert.IsNull(typeof(EagleTexturePickerWindow).GetMethod("OpenForMaterialHeaderChooser",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));
            Assert.IsNotNull(typeof(MaterialSlotPopup));
            Assert.IsNotNull(typeof(MaterialSlotPopupContent).GetMethod("OnGUI"));
            Assert.IsNotNull(typeof(PickerIcons).GetMethod("Get"));
        }

        [Test]
        public void PickerIcons_AreDpiAwareAntialiasedOwnMarksAndEagleHasReadableSilhouette()
        {
            const int size = 48; // 24 logical @2px sampling
            byte[] eagle = PickerIcons.BuildRgba(PickerIconKind.Eagle, size, 2);
            int opaque = 0, transparent = 0, partial = 0;
            for (int i = 3; i < eagle.Length; i += 4)
            {
                byte a = eagle[i];
                if (a == 255) opaque++;
                else if (a == 0) transparent++;
                else partial++;
            }
            int total = size * size;
            Assert.Greater(opaque + partial, total / 5, "Logo has a substantial readable silhouette.");
            Assert.Less(opaque + partial, total * 3 / 4, "Logo is not a filled block.");
            Assert.Greater(partial, 0, "Edges are antialiased.");
            Assert.Greater(transparent, total / 4, "Transparent canvas corners/negative space preserved.");
            Assert.AreEqual((byte)0, eagle[3], "top-left is transparent");
            Assert.AreEqual((byte)0, eagle[(size * (size - 1) + size - 1) * 4 + 3], "bottom-right transparent");
            // Design coordinates -> 2x pixels. Head faces right, wings spread,
            // body and forked tail are present, while the eye-area corner stays clear.
            Func<int, int, byte> alpha = (dx, dy) => eagle[(dy * size + dx) * 4 + 3];
            Assert.Greater(alpha(24, 11), 180, "head silhouette");
            Assert.Greater(alpha(31, 12), 120, "right-facing beak");
            Assert.Greater(alpha(8, 20), 100, "left wing tip");
            Assert.Greater(alpha(40, 20), 100, "right wing tip");
            Assert.Greater(alpha(24, 26), 200, "body");
            Assert.Greater(alpha(21, 38), 100, "forked tail lobe");
            Assert.Less(alpha(6, 6), 20, "upper-left background clear (not a starburst)");
            Assert.Less(alpha(42, 6), 20, "upper-right background clear");
            int headOffset = (11 * size + 24) * 4;
            Assert.AreEqual((byte)0xFF, eagle[headOffset], "Eagle mark uses plugin accent orange R");
            Assert.AreEqual((byte)0x82, eagle[headOffset + 1]);
            Assert.AreEqual((byte)0x00, eagle[headOffset + 2]);
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Preview,
                         PickerIconKind.More, PickerIconKind.Import })
            {
                byte[] icon = PickerIcons.BuildRgba(kind, size, 2);
                int painted = 0;
                for (int i = 3; i < icon.Length; i += 4) if (icon[i] > 0) painted++;
                Assert.Greater(painted, 50, kind + " must contain a visible mark");
                Assert.Less(painted, total / 2, kind + " must stay a lightweight line/dot icon");
                Assert.AreEqual((byte)0, icon[3], kind + " transparent background");
            }
            Texture2D one = PickerIcons.Get(PickerIconKind.Eagle, 1f);
            Texture2D two = PickerIcons.Get(PickerIconKind.Eagle, 2f);
            Assert.IsNotNull(one); Assert.IsNotNull(two);
            Assert.AreEqual(48, one.width);
            Assert.AreEqual(96, two.width, "DPI 2x uses twice the physical icon texture pixels.");
            Assert.AreEqual(one.width, one.height);
            Assert.AreEqual(two.width, two.height);
        }
    }
}
