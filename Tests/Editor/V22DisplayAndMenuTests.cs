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
        public void MaterialFlow_OpensWorkbenchDirectlyAndRemovesSlotPopup()
        {
            Assert.IsNull(typeof(PickerMinimalView).GetMethod("ShowMaterialHeaderChooser",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
            Assert.IsNull(typeof(EagleTexturePickerWindow).GetMethod("OpenForMaterialHeaderChooser",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));
            Assert.IsNull(Type.GetType("Yedan.EagleTexturePicker.MaterialSlotPopup"));
            Assert.IsNull(Type.GetType("Yedan.EagleTexturePicker.MaterialSlotPopupContent"));
            Assert.IsNotNull(typeof(EagleTexturePickerInspectorEntry).GetMethod(
                "OpenMaterialHeaderChooser", BindingFlags.Static | BindingFlags.NonPublic));
            Assert.IsNotNull(typeof(EagleTexturePickerWindow).GetMethod(
                "OpenForMaterialChannels", BindingFlags.Static | BindingFlags.NonPublic));
            Assert.IsNotNull(typeof(MaterialChannelInventory).GetMethod(
                "CollectSceneMaterials", BindingFlags.Static | BindingFlags.Public));
            Assert.IsNotNull(typeof(PickerIcons).GetMethod("Get"));
        }

        [Test]
        public void MaterialChannelInventory_BuildsRealGroupsAndPrefersMainTexture()
        {
            Shader shader = Shader.Find("Standard");
            Assert.IsNotNull(shader);
            var material = new Material(shader) { name = "通道测试材质" };
            try
            {
                string failure;
                List<MaterialChannelGroup> groups = MaterialChannelInventory.BuildGroups(
                    new[] { material, material }, out failure);
                Assert.AreEqual(1, groups.Count, "The same Material must not be duplicated in the rail.");
                Assert.AreEqual("通道测试材质", groups[0].materialName);
                MaterialChannelEntry main = MaterialChannelInventory.FindEntry(groups, material, "_MainTex");
                Assert.IsNotNull(main, "Standard must expose its real main texture slot.");
                Assert.AreEqual("Albedo", main.displayName);
                Assert.IsFalse(main.HasCurrentTexture);
                Assert.AreEqual("_MainTex", MaterialChannelInventory.PickPreferred(groups).propertyName,
                    "A material with _MainTex opens on its primary texture channel by default.");
                UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                    new UnityEngine.Object[] { material }, main.candidate, out failure);
                Assert.IsNotNull(binding, failure);
                Assert.AreSame(main, MaterialChannelInventory.FindCurrentTarget(groups, binding));
                Assert.IsTrue(groups[0].entries.Count >= 3,
                    "Standard exposes Albedo, Metallic, Normal and the other real texture slots.");

                var testTexture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "槽位测试贴图" };
                try
                {
                    string emptyFingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                    material.SetTexture("_MainTex", testTexture);
                    string assignedFingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                    Assert.AreNotEqual(emptyFingerprint, assignedFingerprint,
                        "Assigning a real slot texture changes the polling fingerprint.");
                    groups = MaterialChannelInventory.BuildGroups(new[] { material }, out failure);
                    Assert.IsTrue(MaterialChannelInventory.FindEntry(groups, material, "_MainTex").HasCurrentTexture);
                    Assert.IsTrue(MaterialChannelInventory.ClearSlotTexture(
                        material, "_MainTex", out failure), failure);
                    Assert.IsNull(material.GetTexture("_MainTex"));
                    string clearedFingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                    Assert.AreNotEqual(assignedFingerprint, clearedFingerprint,
                        "Removing a slot texture changes the polling fingerprint.");
                    groups = MaterialChannelInventory.BuildGroups(new[] { material }, out failure);
                    Assert.IsFalse(MaterialChannelInventory.FindEntry(groups, material, "_MainTex").HasCurrentTexture);
                    Undo.PerformUndo();
                    Assert.AreSame(testTexture, material.GetTexture("_MainTex"),
                        "Ctrl+Z/Undo restores the removed slot texture reference.");
                    Assert.AreEqual(assignedFingerprint,
                        MaterialChannelInventory.ComputeFingerprint(new[] { material }),
                        "The next poll sees the undone texture and refreshes the row/remove button.");

                    Shader unlit = Shader.Find("Unlit/Texture");
                    Assert.IsNotNull(unlit);
                    material.shader = unlit;
                    string switchedFingerprint = MaterialChannelInventory.ComputeFingerprint(new[] { material });
                    Assert.AreNotEqual(assignedFingerprint, switchedFingerprint,
                        "Switching Shader must change the fingerprint so slots auto-refresh.");
                    groups = MaterialChannelInventory.BuildGroups(new[] { material }, out failure);
                    Assert.AreEqual(1, groups[0].entries.Count,
                        "Unlit/Texture exposes only its real texture slot after the Shader switch.");
                    Assert.AreEqual("_MainTex", groups[0].entries[0].propertyName);
                    material.shader = shader;
                    Assert.AreEqual(assignedFingerprint,
                        MaterialChannelInventory.ComputeFingerprint(new[] { material }),
                        "Switching back reuses the Standard descriptor cache without leaking Unlit slots.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(testTexture);
                }

                var orb = new GameObject("演示物体");
                try
                {
                    orb.AddComponent<MeshRenderer>().sharedMaterials = new[] { material, null, material };
                    Material[] found = MaterialChannelInventory.CollectSceneMaterials(new[] { orb });
                    Assert.AreEqual(1, found.Length,
                        "Scene selection collects each real Material once and tolerates empty slots.");
                    Assert.AreSame(material, found[0]);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(orb);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void NativeWindowChrome_UsesSingle2022StyleRowWithoutLosingResizableWindowBorder()
        {
            const long observed2023FloatingStyle = 0x16CF0000L;
            long frameless = PickerNativeWindowChrome.FramelessWindowStyle(observed2023FloatingStyle);
            Assert.AreEqual(0L, frameless & PickerNativeWindowChrome.WsCaption,
                "The redundant Windows 2023.1 caption bit must be removed.");
            Assert.IsTrue(PickerNativeWindowChrome.IsFramelessStyle(frameless));
            Assert.AreEqual(observed2023FloatingStyle & ~PickerNativeWindowChrome.WsCaption, frameless,
                "Only WS_CAPTION is removed; no other window style bit is changed.");
            Assert.AreNotEqual(0L, frameless & PickerNativeWindowChrome.WsThickFrame,
                "The floating workbench remains resizable by its native border.");
            Assert.AreEqual(frameless,
                PickerNativeWindowChrome.FramelessWindowStyle(frameless),
                "Polling/reapplying on an already frameless window is a no-op.");
            Assert.IsFalse(PickerNativeWindowChrome.IsFramelessStyle(observed2023FloatingStyle),
                "The raw Windows 2023.1 window still starts with its native caption.");
        }

        [Test]
        public void Branding_UsesEagleTextureBridgeAndTextureBridgeWindowTitle()
        {
            Assert.AreEqual("Eagle Texture Bridge", EagleTexturePickerWindow.ProductName,
                "The full product name is Eagle Texture Bridge.");
            Assert.AreEqual("Texture Bridge", EagleTexturePickerWindow.WindowTitle,
                "The EditorWindow title/tab name is Texture Bridge.");
        }

        [Test]
        public void PickerRailResize_HoverHitAndDragClampsKeepBothRailsAndCenterUsable()
        {
            Assert.AreEqual(PickerRailDivider.Left,
                PickerRailResize.Hit(243.9f, 239f, true, 889f, true));
            Assert.AreEqual(PickerRailDivider.Right,
                PickerRailResize.Hit(884.1f, 239f, true, 889f, true));
            Assert.AreEqual(PickerRailDivider.None,
                PickerRailResize.Hit(500f, 239f, true, 889f, true),
                "Only the narrow divider band is a drag target, not the gallery.");
            Assert.AreEqual(PickerRailDivider.None,
                PickerRailResize.Hit(239f, 239f, false, 889f, true),
                "A hidden left rail exposes no divider hit target.");
            Assert.AreEqual(PickerRailDivider.None,
                PickerRailResize.Hit(889f, 239f, true, 889f, false));

            Assert.AreEqual(279f,
                PickerRailResize.ResizeLeft(239f, 40f, 1100f, 239f), 0.001f,
                "Dragging the left divider right widens the sidebar one-to-one.");
            Assert.AreEqual(460f,
                PickerRailResize.ResizeLeft(239f, 1000f, 1100f, 239f), 0.001f,
                "The sidebar stops at its maximum width.");
            Assert.AreEqual(150f,
                PickerRailResize.ResizeLeft(239f, -1000f, 1100f, 239f), 0.001f);
            Assert.AreEqual(401f,
                PickerRailResize.ResizeLeft(239f, 500f, 800f, 239f), 0.001f,
                "The center gallery keeps its 160px minimum before the configured max wins.");

            Assert.AreEqual(279f,
                PickerRailResize.ResizeRight(239f, -40f, 1100f, 239f), 0.001f,
                "Dragging the right divider left widens the Inspector one-to-one.");
            Assert.AreEqual(401f,
                PickerRailResize.ResizeRight(239f, -1000f, 800f, 239f), 0.001f);
            Assert.AreEqual(200f,
                PickerRailResize.ResizeRight(239f, 1000f, 1100f, 239f), 0.001f);
            Assert.AreEqual(440f,
                PickerRailResize.ResizeRight(239f, -1000f, 600f, 0f), 0.001f,
                "A hidden opposite rail releases its width to the available center/drag budget.");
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
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Preview,
                         PickerIconKind.Info, PickerIconKind.Sort, PickerIconKind.Density,
                         PickerIconKind.Layout,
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
            // Pixel-level sanity for the current Line-Rebuild-01 artwork: every
            // painted (alpha >= 16) pixel must be a light/colored glyph, never
            // an opaque near-black interior. The supplied line PNGs keep
            // RGB=0 on fully transparent pixels, so only painted pixels are
            // checked here (Unity imports these with alphaIsTransparency=1).
            foreach (PickerIconKind kind in new[] { PickerIconKind.Search, PickerIconKind.Preview,
                         PickerIconKind.Info, PickerIconKind.Sort, PickerIconKind.Density,
                         PickerIconKind.Layout,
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
                case PickerIconKind.Preview:
                case PickerIconKind.Info:
                case PickerIconKind.Sort:
                case PickerIconKind.Density:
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
            string[] candidates = Directory.GetFiles(directory, "EagleIcon_*.png");
            var variants = new List<string>();
            foreach (string candidate in candidates)
            {
                string name = Path.GetFileName(candidate);
                if (name.EndsWith("_d100.png", StringComparison.Ordinal) ||
                    name.EndsWith("_d125.png", StringComparison.Ordinal) ||
                    name.EndsWith("_d150.png", StringComparison.Ordinal) ||
                    name.EndsWith("_d200.png", StringComparison.Ordinal))
                    variants.Add(candidate);
            }
            // Exact suffixes matter: the active "Density" family base is
            // EagleIcon_Density.png and must not be mistaken for a d-density raster.
            Assert.AreEqual(104, variants.Count, "26 active icons x 4 physical-density rasters.");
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
