using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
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
        public void NativeHorizontalGaps_AreEightPixelsAndKeepAspectAtEveryScale()
        {
            int[] widths = { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 };
            int[] heights = { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 };
            foreach (float pp in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                JustifiedGridMetrics m = JustifiedGridLayout.Compute(
                    widths, heights, 800f, 126f, pp, 46f, JustifiedGridWallView.HorizontalCardGap);
                Assert.AreEqual(8f, m.HorizontalGap, 0.0001f);
                Assert.AreEqual(7, m.Rows[0].Count, "Native 8px gaps participate in row packing.");
                for (int r = 0; r < m.Rows.Count; r++)
                {
                    JustifiedGridRow row = m.Rows[r];
                    for (int i = row.StartIndex; i <= row.EndIndex; i++)
                    {
                        if (i > row.StartIndex)
                        {
                            float previousRight = m.ItemLeft(i - 1) + m.ItemWidth(i - 1);
                            Assert.AreEqual(8f, m.ItemLeft(i) - previousRight, 0.002f,
                                "Adjacent cards reserve the native 8px horizontal gap.");
                        }
                        // Sub-pixel cumulative snapping can place the final
                        // row's 1–3 rounding pixels on the edge card; it must
                        // remain small (never a real stretch from consuming gaps).
                        Assert.AreEqual(1f, m.ItemWidth(i) / row.Height, 0.04f,
                            "Gaps must not stretch or change card aspect.");
                    }
                    float occupied = row.Width - 8f * (row.Count - 1);
                    float sum = 0f;
                    for (int i = row.StartIndex; i <= row.EndIndex; i++) sum += m.ItemWidth(i);
                    Assert.AreEqual(occupied, sum, 0.002f, "Card widths + gaps fill complete rows exactly.");
                    if (r < m.Rows.Count - 1)
                        Assert.AreEqual(800f, row.Width, 0.0001f);
                }
            }
        }

        [Test]
        public void LabelBand_ReservesEagleMetadataStripWithoutChangingImageGeometry()
        {
            int[] widths = { 100, 200, 400, 50, 800 };
            int[] heights = { 100, 200, 200, 200, 200 };
            JustifiedGridMetrics noBand = JustifiedGridLayout.Compute(widths, heights, 801.3f, 126f, 1.5f, 0f);
            JustifiedGridMetrics band = JustifiedGridLayout.Compute(widths, heights, 801.3f, 126f, 1.5f, 46f);
            Assert.AreEqual(46f, band.LabelBandHeight);
            Assert.AreEqual(noBand.Rows.Count, band.Rows.Count);
            for (int i = 0; i < noBand.Rows.Count; i++)
            {
                JustifiedGridRow a = noBand.Rows[i], b = band.Rows[i];
                Assert.AreEqual(a.Height, b.Height, 0.0001f, "Image row height unchanged.");
                Assert.AreEqual(a.Width, b.Width, 0.0001f);
                Assert.AreEqual(a.Top + i * 46f, b.Top, 0.0001f, "Rows advance by metadata strip.");
            }
            for (int i = 0; i < widths.Length; i++)
            {
                Assert.AreEqual(noBand.ItemWidth(i), band.ItemWidth(i), 0.0001f);
                Assert.AreEqual(noBand.ItemLeft(i), band.ItemLeft(i), 0.0001f);
            }
            Assert.AreEqual(band.Rows[band.Rows.Count - 1].Bottom + 46f, band.TotalHeight, 0.0001f);
        }

        [Test]
        public void ThumbnailChrome_FormatsEagleBadgeFilenameAndDimensions()
        {
            var item = new EagleItem { name = "dilie_290", ext = "dds", width = 256, height = 128 };
            Assert.AreEqual("DDS", JustifiedGridWallView.FormatCardBadge(item));
            Assert.AreEqual("dilie_290.dds", JustifiedGridWallView.FormatCardFileName(item));
            Assert.AreEqual("256 × 128", JustifiedGridWallView.FormatCardDimensions(item));
            var already = new EagleItem { name = "hero.TGA", ext = "tga", width = 0, height = 64 };
            Assert.AreEqual("TGA", JustifiedGridWallView.FormatCardBadge(already));
            Assert.AreEqual("hero.TGA", JustifiedGridWallView.FormatCardFileName(already),
                "Do not duplicate an extension already present in the name.");
            Assert.AreEqual("—", JustifiedGridWallView.FormatCardDimensions(already));
            Assert.AreEqual(string.Empty, JustifiedGridWallView.FormatCardBadge(new EagleItem()));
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
            // Native Eagle Dark preview backing is cool wall charcoal RGB(24,25,28),
            // not Unity's neutral #202020 or the canvas #18191C red channel alone.
            byte[] darkBackdrop = DisplayBackdrop.BuildSolidRgba(1, 1, PreviewBackground.Dark);
            CollectionAssert.AreEqual(new byte[] { 24, 25, 28, 255 }, darkBackdrop);
            byte[] darkBaked = ImagePixels.Transform(straight, 2, 2, PreviewChannel.Rgb, true, PreviewBackground.Dark);
            CollectionAssert.AreEqual(new byte[] { 24, 25, 28 }, new[] { darkBaked[0], darkBaked[1], darkBaked[2] });
            CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 },
                new[] { darkBaked[8], darkBaked[9], darkBaked[10], darkBaked[11] });
            CollectionAssert.AreEqual(new byte[] { 128, 128, 128, 255 },
                DisplayBackdrop.BuildSolidRgba(1, 1, PreviewBackground.Mid));
            CollectionAssert.AreEqual(new byte[] { 216, 216, 216, 255 },
                DisplayBackdrop.BuildSolidRgba(1, 1, PreviewBackground.Light));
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
        public void MaterialSlotWindowPosition_MovesAndReattachesInsideConnectedDisplays()
        {
            Rect initial = new Rect(100f, 80f, 308f, 420f);
            Rect moved = MaterialSlotWindowPosition.MoveBy(initial, new Vector2(24.5f, -10f));
            Assert.AreEqual(124.5f, moved.x, 0.001f);
            Assert.AreEqual(70f, moved.y, 0.001f);
            Assert.AreEqual(308f, moved.width, 0.001f);
            Assert.AreEqual(420f, moved.height, 0.001f,
                "Dragging moves the popup only; candidate row size and state are untouched.");

            Rect[] displays =
            {
                new Rect(0f, 0f, 1000f, 700f),
                new Rect(1000f, 0f, 900f, 900f)
            };
            Vector2 size = new Vector2(308f, 420f);
            Rect placed;
            Assert.IsTrue(MaterialSlotWindowPosition.TryReattach(
                new Vector2(1100f, 80f), size, displays, out placed));
            Assert.AreEqual(1100f, placed.x, 0.001f,
                "A remembered position on a secondary display is preserved, including negative/relative origins.");
            Assert.AreEqual(80f, placed.y, 0.001f);

            Assert.IsTrue(MaterialSlotWindowPosition.TryReattach(
                new Vector2(1800f, 850f), size, displays, out placed));
            Assert.AreEqual(1592f, placed.x, 0.001f,
                "Partially off-screen remembered windows are clamped into the display they overlap most.");
            Assert.AreEqual(480f, placed.y, 0.001f);

            Assert.IsFalse(MaterialSlotWindowPosition.TryReattach(
                new Vector2(5000f, 5000f), size, displays, out placed),
                "A storage position on a removed monitor is rejected so normal anchor placement is used.");
            Assert.IsFalse(MaterialSlotWindowPosition.TryReattach(
                new Vector2(float.NaN, 80f), size, displays, out placed));
        }

        [Test]
        public void MaterialSlotWindowPosition_RemembersFiniteCoordinatesAndCanForget()
        {
            MaterialSlotWindowPosition.Forget();
            Vector2 position;
            Assert.IsFalse(MaterialSlotWindowPosition.TryLoad(out position),
                "No position is remembered until the user has actually dragged the popup.");
            MaterialSlotWindowPosition.Save(new Vector2(124.5f, -20.25f));
            Assert.IsTrue(MaterialSlotWindowPosition.TryLoad(out position));
            Assert.AreEqual(124.5f, position.x, 0.001f);
            Assert.AreEqual(-20.25f, position.y, 0.001f);
            MaterialSlotWindowPosition.Save(new Vector2(float.NaN, 10f));
            Assert.IsTrue(MaterialSlotWindowPosition.TryLoad(out position),
                "Invalid drag coordinates must not overwrite the last valid remembered position.");
            Assert.AreEqual(124.5f, position.x, 0.001f);
            MaterialSlotWindowPosition.Forget();
            Assert.IsFalse(MaterialSlotWindowPosition.TryLoad(out position));
        }

        [Test]
        public void MaterialSlotWindowPosition_FollowPointerTracksGrabOffsetWithoutFeedbackDrift()
        {
            Rect window = new Rect(100f, 100f, 308f, 420f);
            Vector2 grabLocal = new Vector2(42f, 12f);
            // Simulate successive OS pointer positions while each event reports
            // mousePosition relative to the window position we last applied.
            Vector2[] pointerScreens =
            {
                new Vector2(180f, 150f), new Vector2(215f, 168f),
                new Vector2(280f, 195f), new Vector2(360f, 240f)
            };
            for (int i = 0; i < pointerScreens.Length; i++)
            {
                Vector2 pointer = pointerScreens[i];
                Vector2 local = new Vector2(pointer.x - window.x, pointer.y - window.y);
                Rect moved = MaterialSlotWindowPosition.FollowPointer(window, local, grabLocal);
                Assert.AreEqual(pointer.x - grabLocal.x, moved.x, 0.001f,
                    "Window follows the pointer one-to-one with no accumulated overshoot/feedback drift.");
                Assert.AreEqual(pointer.y - grabLocal.y, moved.y, 0.001f);
                Assert.AreEqual(308f, moved.width, 0.001f);
                Assert.AreEqual(420f, moved.height, 0.001f);
                window = moved;
                Vector2 localAfterApply = new Vector2(pointer.x - window.x, pointer.y - window.y);
                Assert.AreEqual(grabLocal.x, localAfterApply.x, 0.001f,
                    "After applying a move, the pointer remains on the same grabbed header point.");
                Assert.AreEqual(grabLocal.y, localAfterApply.y, 0.001f);
            }
        }

        [Test]
        public void FolderList_IsAuthoritativeComparedWithStaleLibraryInfoFolders()
        {
            const string libraryJson =
                "{\"status\":\"success\",\"data\":{\"library\":{\"path\":\"F:\\\\纹理库\\\\我的图库.library\",\"name\":\"我的图库\"}," +
                "\"folders\":[{\"id\":\"tex\",\"name\":\"Texture2D\",\"children\":[]}]}}";
            EagleLibraryData library = EagleJson.ParseLibraryResponse(libraryJson).data;
            Assert.IsNotNull(library);
            Assert.AreEqual(1, library.folders.Length, "Simulate stale library/info returning only first folder.");
            const string folderListJson =
                "{\"status\":\"success\",\"data\":[" +
                "{\"id\":\"tex\",\"name\":\"Texture2D\",\"children\":[]}," +
                "{\"id\":\"storm\",\"name\":\"风暴英雄全套特效贴图\",\"children\":[]}]}";
            EagleFolderListResponse list = EagleJson.ParseFolderListResponse(folderListJson);
            Assert.AreEqual("success", list.status);
            Assert.AreEqual(2, list.data.Length);
            Assert.AreEqual("风暴英雄全套特效贴图", list.data[1].name);
            EagleGateway.ApplyAuthoritativeFolders(library, list);
            Assert.AreEqual(2, library.folders.Length, "folder/list replaces the incomplete info folders.");
            Assert.AreEqual("storm", library.folders[1].id);

            var items = new[]
            {
                new EagleItem { id = "a", name = "a", ext = "png", width = 16, height = 16,
                    folders = new[] { "tex" }, tags = new string[0] },
                new EagleItem { id = "b", name = "b", ext = "png", width = 16, height = 16,
                    folders = new[] { "storm" }, tags = new string[0] }
            };
            CatalogSnapshot snapshot = CatalogSnapshot.Create(library, items);
            Assert.AreEqual(2, snapshot.FolderCount);
            CatalogFolderNode storm;
            Assert.IsTrue(snapshot.TryGetFolder("storm", out storm));
            Assert.AreEqual("风暴英雄全套特效贴图", storm.Name);
            Assert.AreEqual("tex", snapshot.FolderRoots[0].Id);
            Assert.AreEqual("storm", snapshot.FolderRoots[1].Id);

            // Failed/malformed endpoint keeps the library/info fallback;
            // successful empty folder list is authoritative (empty tree).
            EagleLibraryData fallback = EagleJson.ParseLibraryResponse(libraryJson).data;
            EagleGateway.ApplyAuthoritativeFolders(fallback,
                EagleJson.ParseFolderListResponse("{\"status\":\"error\",\"message\":\"unsupported\"}"));
            Assert.AreEqual(1, fallback.folders.Length);
            EagleGateway.ApplyAuthoritativeFolders(fallback,
                EagleJson.ParseFolderListResponse("{\"status\":\"success\",\"data\":[]}"));
            Assert.AreEqual(0, fallback.folders.Length);
        }

        [Test]
        public void EagleCollectionScopes_FilterCrossFolderItemsWithoutChangingFolderFacets()
        {
            var library = new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { path = "F:\\lib.library", name = "lib" },
                folders = new[]
                {
                    new EagleFolder { id = "tex", name = "Texture2D", children = new EagleFolder[0] },
                    new EagleFolder { id = "storm", name = "风暴", children = new EagleFolder[0] }
                }
            };
            var items = new[]
            {
                new EagleItem { id = "inFolderTagged", name = "a", ext = "png", width = 8, height = 8,
                    folders = new[] { "tex" }, tags = new[] { "hero" } },
                new EagleItem { id = "unfiledTagged", name = "b", ext = "png", width = 8, height = 8,
                    folders = new string[0], tags = new[] { "hero" } },
                new EagleItem { id = "inFolderUntagged", name = "c", ext = "png", width = 8, height = 8,
                    folders = new[] { "storm" }, tags = new string[0] },
                new EagleItem { id = "unfiledUntagged", name = "d", ext = "png", width = 8, height = 8,
                    folders = new string[0], tags = new string[0] }
            };
            var engine = new CatalogQueryEngine(CatalogSnapshot.Create(library, items));
            CatalogQueryResult all = engine.Execute(new CatalogQuery());
            Assert.AreEqual(4, all.TotalCount);
            CatalogQueryResult uncat = engine.Execute(new CatalogQuery { Scope = CatalogCollectionScope.Uncategorized });
            Assert.AreEqual(2, uncat.TotalCount, "No-folder items across folders.");
            Assert.AreEqual(2, uncat.FacetTotal);
            Assert.IsTrue(ContainsId(uncat.Items, "unfiledTagged"));
            Assert.IsTrue(ContainsId(uncat.Items, "unfiledUntagged"));
            CatalogQueryResult untagged = engine.Execute(new CatalogQuery { Scope = CatalogCollectionScope.Untagged });
            Assert.AreEqual(2, untagged.TotalCount, "Untagged items across folders.");
            Assert.IsTrue(ContainsId(untagged.Items, "inFolderUntagged"));
            Assert.IsTrue(ContainsId(untagged.Items, "unfiledUntagged"));
            CatalogQueryResult textAndScope = engine.Execute(new CatalogQuery
            {
                Search = "b", Scope = CatalogCollectionScope.Uncategorized
            });
            Assert.AreEqual(1, textAndScope.TotalCount, "Search combines with collection scope.");
            string baseSig = PickerSessionController.ComputeQuerySignature("L", new CatalogQuery());
            string untaggedSig = PickerSessionController.ComputeQuerySignature("L",
                new CatalogQuery { Scope = CatalogCollectionScope.Untagged });
            Assert.AreNotEqual(baseSig, untaggedSig,
                "Scope must invalidate/separate the query signature even with same folder/text.");
        }

        private static bool ContainsId(IReadOnlyList<EagleItem> items, string id)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].id == id) return true;
            return false;
        }

        [Test]
        public void EagleSortDirection_ReversesRealQueryOrderAndSeparatesSignature()
        {
            var library = new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { path = "F:\\lib.library", name = "lib" },
                folders = new EagleFolder[0]
            };
            var items = new[]
            {
                new EagleItem { id = "b", name = "bravo", ext = "png", width = 8, height = 8, size = 20 },
                new EagleItem { id = "a", name = "alpha", ext = "png", width = 8, height = 8, size = 10 },
                new EagleItem { id = "c", name = "charlie", ext = "png", width = 8, height = 8, size = 30 }
            };
            var engine = new CatalogQueryEngine(CatalogSnapshot.Create(library, items));
            CatalogQueryResult asc = engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Name));
            Assert.AreEqual("a", asc.Items[0].id);
            Assert.AreEqual("c", asc.Items[2].id);
            CatalogQueryResult desc = engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Name) { Descending = true });
            Assert.AreEqual("c", desc.Items[0].id, "Descending reverses the real sorted result, including paging order.");
            Assert.AreEqual("a", desc.Items[2].id);
            CatalogQueryResult sizeDesc = engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Size) { Descending = true });
            CatalogQueryResult sizeDefault = engine.Execute(new CatalogQuery(null, null, null, CatalogSortMode.Size));
            Assert.AreEqual(sizeDefault.Items[2].id, sizeDesc.Items[0].id,
                "Descending is the exact reverse of the mode's default ordering.");
            Assert.AreEqual(sizeDefault.Items[0].id, sizeDesc.Items[2].id);
            string ascSig = PickerSessionController.ComputeQuerySignature("L", new CatalogQuery { SortMode = CatalogSortMode.Name });
            string descSig = PickerSessionController.ComputeQuerySignature("L", new CatalogQuery { SortMode = CatalogSortMode.Name, Descending = true });
            Assert.AreNotEqual(ascSig, descSig, "Direction must invalidate cached query results/anchors.");
        }

        [Test]
        public void GridDisplaySignature_ChangesForEveryVisibleOptionIncludingQualityMode()
        {
            var p = new PickerPreferencesData();
            string baseline = JustifiedGridWallView.DisplaySignatureFor(p);
            Assert.AreEqual(6, baseline.Length);
            p.showNames = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p), "showNames"); p.showNames = true;
            p.showDimensions = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p), "showDimensions"); p.showDimensions = true;
            p.showExtensions = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p), "showExtensions"); p.showExtensions = true;
            p.showExtensionBadge = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p), "showExtensionBadge"); p.showExtensionBadge = true;
            p.showAnnotationCount = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p), "showAnnotationCount"); p.showAnnotationCount = true;
            p.thumbnailQuality = false; Assert.AreNotEqual(baseline, JustifiedGridWallView.DisplaySignatureFor(p),
                "Changing decode quality must rebuild rows/cards so their cache keys match the new queue.");
        }

        [Test]
        public void CanvasMenu_MayDismissOnlyUntouchedSafeTagSessions()
        {
            Assert.IsTrue(PickerSessionController.CanDismissTagSessionForCanvasMenu(
                false, false, TagEditState.Idle));
            Assert.IsTrue(PickerSessionController.CanDismissTagSessionForCanvasMenu(
                false, false, TagEditState.Editing));
            Assert.IsFalse(PickerSessionController.CanDismissTagSessionForCanvasMenu(
                true, false, TagEditState.Editing), "Dirty tag drafts must never be discarded implicitly.");
            Assert.IsFalse(PickerSessionController.CanDismissTagSessionForCanvasMenu(
                false, true, TagEditState.Editing), "An in-flight tag write must not be dismissed.");
            var protectedStates = new[]
            {
                TagEditState.Conflict, TagEditState.PendingConfirmation,
                TagEditState.NotApplied, TagEditState.Saved
            };
            foreach (TagEditState state in protectedStates)
                Assert.IsFalse(PickerSessionController.CanDismissTagSessionForCanvasMenu(false, false, state),
                    state + " must keep its session on blank-canvas right-click.");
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
        public void PickerIcons_AreDpiAwareAntialiasedOwnMarksForBottomBar()
        {
            const int size = 48; // 24 logical @2px sampling
            int total = size * size;
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Preview,
                PickerIconKind.More, PickerIconKind.Import, PickerIconKind.Layout,
                PickerIconKind.ChevronDown, PickerIconKind.Filter })
            {
                byte[] icon = PickerIcons.BuildRgba(kind, size, 2);
                int painted = 0;
                for (int i = 3; i < icon.Length; i += 4) if (icon[i] > 0) painted++;
                Assert.Greater(painted, 50, kind + " must contain a visible mark");
                Assert.Less(painted, total / 2, kind + " must stay a lightweight line/dot icon");
                Assert.AreEqual((byte)0, icon[3], kind + " transparent background");
            }
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Layout,
                         PickerIconKind.Filter, PickerIconKind.ChevronDown, PickerIconKind.Prev,
                         PickerIconKind.Next, PickerIconKind.Import,
                         PickerIconKind.SidebarAll, PickerIconKind.SidebarUnfiled,
                         PickerIconKind.SidebarUntagged, PickerIconKind.LibraryLogo,
                         PickerIconKind.ToggleSidebar, PickerIconKind.FolderClose,
                         PickerIconKind.FolderOpen, PickerIconKind.Add,
                         PickerIconKind.Refresh, PickerIconKind.Tag,
                         PickerIconKind.MoreDots, PickerIconKind.OpenExternal,
                         PickerIconKind.ZoomIn, PickerIconKind.ZoomOut,
                         PickerIconKind.BrandE })
            {
                Texture2D redrawn = PickerIcons.Get(kind, 1f);
                Assert.IsNotNull(redrawn);
                int logicalW, logicalH;
                LogicalIconSize(kind, out logicalW, out logicalH);
                Assert.AreEqual("EagleIcon_" + kind + "_d100", redrawn.name,
                    "At 1x the icon loads the exact crisp native-size PNG, not the old 4x downscale.");
                Assert.AreEqual(logicalW, redrawn.width, kind + " exact 1x width (no NPOT rescale)");
                Assert.AreEqual(logicalH, redrawn.height, kind + " exact 1x height (no NPOT rescale)");
                foreach (float density in new[] { 1.25f, 1.5f, 2f })
                {
                    int percent = PickerIcons.DensityPercentFor(density);
                    Texture2D dense = PickerIcons.Get(kind, density);
                    Assert.IsNotNull(dense);
                    Assert.AreEqual("EagleIcon_" + kind + "_d" + percent, dense.name);
                    Assert.AreEqual((int)Math.Floor(logicalW * percent / 100.0 + 0.5), dense.width, kind + " width@" + percent);
                    Assert.AreEqual((int)Math.Floor(logicalH * percent / 100.0 + 0.5), dense.height, kind + " height@" + percent);
                }
            }
            // Pixel-level regression for the SVG root fill="none" mistake:
            // an opaque black interior is never part of these dark-theme glyphs.
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Layout,
                         PickerIconKind.Filter, PickerIconKind.ChevronDown, PickerIconKind.Prev,
                         PickerIconKind.Next, PickerIconKind.Import,
                         PickerIconKind.SidebarAll, PickerIconKind.SidebarUnfiled,
                         PickerIconKind.SidebarUntagged, PickerIconKind.LibraryLogo,
                         PickerIconKind.ToggleSidebar, PickerIconKind.FolderClose,
                         PickerIconKind.FolderOpen, PickerIconKind.Add,
                         PickerIconKind.Refresh, PickerIconKind.Tag,
                         PickerIconKind.MoreDots, PickerIconKind.OpenExternal,
                         PickerIconKind.ZoomIn, PickerIconKind.ZoomOut,
                         PickerIconKind.BrandE })
            {
                string assetPath = IconAssetPath("EagleIcon_" + kind);
                Assert.IsFalse(string.IsNullOrEmpty(assetPath));
                string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
                Assert.IsTrue(File.Exists(fullPath), "Missing redrawn icon source PNG: " + fullPath);
                var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.IsTrue(ImageConversion.LoadImage(decoded, File.ReadAllBytes(fullPath)), kind.ToString());
                int opaquePixels = 0;
                foreach (Color32 pixel in decoded.GetPixels32())
                {
                    if (pixel.a >= 16)
                    {
                        opaquePixels++;
                        Assert.IsFalse(pixel.r < 70 && pixel.g < 70 && pixel.b < 70,
                            kind + " contains opaque near-black interior RGB " + pixel.r + "," + pixel.g + "," + pixel.b);
                    }
                    else if (pixel.a == 0)
                    {
                        Assert.GreaterOrEqual(Math.Max(pixel.r, Math.Max(pixel.g, pixel.b)), 100,
                            kind + " transparent region must not carry black RGB halo values.");
                    }
                }
                Assert.Greater(opaquePixels, 10, kind + " must contain its genuine painted glyph pixels.");
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        private static void LogicalIconSize(PickerIconKind kind, out int width, out int height)
        {
            switch (kind)
            {
                case PickerIconKind.ChevronDown: width = 14; height = 14; break;
                case PickerIconKind.Import:
                case PickerIconKind.SidebarAll:
                case PickerIconKind.SidebarUnfiled:
                case PickerIconKind.SidebarUntagged:
                case PickerIconKind.FolderClose:
                case PickerIconKind.FolderOpen:
                case PickerIconKind.Refresh:
                case PickerIconKind.Tag:
                case PickerIconKind.MoreDots:
                case PickerIconKind.OpenExternal: width = 16; height = 16; break;
                case PickerIconKind.ZoomIn:
                case PickerIconKind.ZoomOut: width = 23; height = 23; break;
                case PickerIconKind.BrandE: width = 16; height = 16; break;
                case PickerIconKind.Add: width = 15; height = 15; break;
                case PickerIconKind.LibraryLogo: width = 24; height = 26; break;
                case PickerIconKind.ToggleSidebar: width = 24; height = 24; break;
                default: width = 28; height = 28; break;
            }
        }

        private static string IconAssetPath(string assetName)
        {
            foreach (string guid in AssetDatabase.FindAssets(assetName + " t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileNameWithoutExtension(path), assetName, StringComparison.Ordinal))
                    return path;
            }
            return string.Empty;
        }

        [Test]
        public void DensityRasters_AreUncompressedTransparentAndSizedForNativeSharpness()
        {
            string basePath = IconAssetPath("EagleIcon_Search");
            Assert.IsFalse(string.IsNullOrEmpty(basePath));
            string baseFull = Path.GetFullPath(Path.Combine(Application.dataPath, "..", basePath));
            string directory = Path.GetDirectoryName(baseFull);
            string[] variants = Directory.GetFiles(directory, "EagleIcon_*_d*.png");
            Assert.GreaterOrEqual(variants.Length, 88, "22 active icons x 4 physical-density rasters.");
            foreach (string file in variants)
            {
                string meta = File.ReadAllText(file + ".meta");
                StringAssert.Contains("enableMipMap: 0", meta, Path.GetFileName(file) + " must not blur with mipmaps.");
                StringAssert.Contains("nPOTScale: 0", meta, Path.GetFileName(file) + " must keep exact display pixel dimensions.");
                StringAssert.Contains("alphaIsTransparency: 1", meta);
                StringAssert.Contains("textureCompression: 0", meta, Path.GetFileName(file) + " stays lossless RGBA.");
                var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Assert.IsTrue(ImageConversion.LoadImage(decoded, File.ReadAllBytes(file)), Path.GetFileName(file));
                foreach (Color32 pixel in decoded.GetPixels32())
                    if (pixel.a >= 16)
                        Assert.IsFalse(pixel.r < 70 && pixel.g < 70 && pixel.b < 70,
                            Path.GetFileName(file) + " downscaled icon gained a dark interior pixel.");
                UnityEngine.Object.DestroyImmediate(decoded);
            }
        }

        [Test]
        public void InspectorPalette_ExtractsEightRealColorsAndSkipsTransparentPixels()
        {
            byte[][] colors =
            {
                new byte[] { 255, 0, 0 }, new byte[] { 0, 255, 0 }, new byte[] { 0, 0, 255 },
                new byte[] { 255, 255, 0 }, new byte[] { 0, 255, 255 }, new byte[] { 255, 0, 255 },
                new byte[] { 255, 255, 255 }, new byte[] { 0, 0, 0 }
            };
            const int w = 16, h = 16;
            byte[] rgba = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                byte[] c = colors[x / 2];
                rgba[i] = c[0]; rgba[i + 1] = c[1]; rgba[i + 2] = c[2]; rgba[i + 3] = 255;
            }
            var extracted = PreviewPalette.Extract(rgba, w, h, 8);
            Assert.AreEqual(8, extracted.Count, "Native Inspector palette row samples up to eight real image colors.");
            foreach (byte[] c in colors)
            {
                bool found = false;
                foreach (PreviewPaletteColor actual in extracted)
                    if (actual.r == c[0] && actual.g == c[1] && actual.b == c[2]) found = true;
                Assert.IsTrue(found, "Missing actual source color " + c[0] + "," + c[1] + "," + c[2]);
            }
            byte[] transparent = new byte[4 * 4 * 4];
            transparent[4 * 4 * 0 + 3] = 0;      // opaque-looking RGB but alpha 0: must be skipped
            transparent[(5) * 4] = 200; transparent[5 * 4 + 1] = 50; transparent[5 * 4 + 2] = 90;
            transparent[5 * 4 + 3] = 255;
            transparent[6 * 4 + 3] = 8;           // below visible threshold
            var single = PreviewPalette.Extract(transparent, 4, 4, 8);
            Assert.AreEqual(1, single.Count, "Transparent pixels must not contribute fake dark swatches.");
            Assert.AreEqual(200, single[0].r);
            Assert.AreEqual(50, single[0].g);
            Assert.AreEqual(90, single[0].b);
            Assert.AreEqual(0, PreviewPalette.Extract(null, 4, 4).Count);
            Assert.AreEqual(0, PreviewPalette.Extract(new byte[3], 4, 4).Count);
        }

        [Test]
        public void NativeSidebarCounts_UseInvariantThousandsGrouping()
        {
            Assert.AreEqual("2,707", PickerMinimalView.FormatSidebarCount(2707));
            Assert.AreEqual("1,218", PickerMinimalView.FormatSidebarCount(1218));
            Assert.AreEqual("27", PickerMinimalView.FormatSidebarCount(27));
            Assert.AreEqual("0", PickerMinimalView.FormatSidebarCount(0));
            Assert.AreEqual("1,234,567", PickerMinimalView.FormatSidebarCount(1234567));
        }
    }
}
