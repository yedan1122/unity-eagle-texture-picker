using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker.Tests
{
    /// <summary>
    /// Read-only checks against a locally running EAGLE 4.x library. They are
    /// opt-in (EAGLE_LIVE_TESTS=1) so normal EditMode runs never require EAGLE.
    /// These tests never call UpdateItemTags or write any EAGLE data.
    /// </summary>
    public sealed class LiveEagleIntegrationTests
    {
        private static bool LiveEnabled
        {
            get { return Environment.GetEnvironmentVariable("EAGLE_LIVE_TESTS") == "1"; }
        }

        [Test]
        [Category("LiveEagle")]
        public async Task LiveEagle_ReadOnlyCatalogWorkbenchAndPreview()
        {
            if (!LiveEnabled)
                Assert.Ignore("Set EAGLE_LIVE_TESTS=1 and start EAGLE to run live read-only checks.");

            var gateway = new EagleGateway(EagleGateway.DefaultEndpoint);
            EagleLibraryData library = await gateway.GetLibraryAsync(CancellationToken.None);
            Assert.IsNotNull(library);
            Assert.IsNotNull(library.library);
            string libraryPath = library.library.path;
            Assert.IsFalse(string.IsNullOrEmpty(libraryPath));
            Assert.IsTrue(Directory.Exists(libraryPath), "EAGLE library directory must exist: " + libraryPath);

            var catalogService = new CatalogService(gateway);
            CatalogLoadResult loaded = await catalogService.LoadAsync(CancellationToken.None);
            Assert.IsNotNull(loaded);
            Assert.IsNotNull(loaded.snapshot);
            Assert.Greater(loaded.snapshot.SourceItemCount, 0, "The live library should not be empty.");
            Assert.GreaterOrEqual(loaded.fetchedRowCount, loaded.snapshot.TotalCount);
            Assert.Greater(loaded.pageCount, 0);

            CatalogQueryResult all = new CatalogQueryEngine(loaded.snapshot).Execute(new CatalogQuery());
            Assert.AreEqual(loaded.snapshot.ImportableCount, all.FacetTotal);
            Assert.AreEqual(loaded.snapshot.ImportableCount, all.TotalCount);
            int pngCount;
            loaded.snapshot.ExtensionCounts.TryGetValue("png", out pngCount);
            Assert.AreEqual(pngCount,
                new CatalogQueryEngine(loaded.snapshot).Execute(
                    new CatalogQuery(null, null, "png", CatalogSortMode.Name)).FacetTotal);

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var controller = new PickerSessionController(
                gateway,
                new ProjectSettingsStore(projectRoot),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(projectRoot));
            VisualTreeAsset layout = PickerUiAssets.LoadWorkbenchLayout();
            var document = new VisualElement();
            layout.CloneTree(document);
            var view = new WorkbenchView(controller, document);
            PreviewService preview = null;
            try
            {
                await controller.InitializeAsync();
                Assert.IsTrue(controller.IsConnected);
                Assert.AreEqual(loaded.snapshot.LibraryKey, controller.LibraryKey);
                Assert.Greater(controller.Result.TotalCount, 0);
                view.RefreshAll();
                Label connection = document.Q<Label>("connection-label");
                Assert.AreEqual("EAGLE 已连接", connection.text);
                Assert.IsTrue(document.Q<Label>("grid-summary-label").text.Contains("当前匹配 "));
                Assert.AreEqual(controller.ImportFolder, new ProjectSettingsStore(projectRoot).ImportFolder);

                EagleItem candidate = null;
                foreach (EagleItem item in loaded.snapshot.Items)
                {
                    if (item.width <= 0 || item.height <= 0 || (long)item.width * item.height > 16L * 1024 * 1024)
                        continue;
                    if (!string.IsNullOrEmpty(EagleTextureFiles.FindOriginalPath(libraryPath, item)))
                    {
                        candidate = item;
                        break;
                    }
                }
                Assert.IsNotNull(candidate, "The live library should contain at least one locally available original.");

                preview = new PreviewService(new FreeImageDecoder());
                preview.ConfigureLibrary(loaded.snapshot.LibraryKey, loaded.snapshot.LibraryPath);
                preview.SetItems(candidate, null);
                PreviewSlotView fit = await WaitForPreviewAsync(preview, false, 20000);
                Assert.IsNull(fit.error);
                Assert.IsNotNull(fit.resource);
                Assert.IsNotNull(fit.resource.texture);
                Assert.Greater(fit.resource.texture.width, 0);
                Assert.AreNotEqual(PreviewSourceKind.Original, fit.resource.sourceKind);
                StringAssert.Contains("不表示原图 100%", fit.caption);

                preview.RequestOriginal(PreviewSlot.Candidate);
                PreviewSlotView original = await WaitForPreviewAsync(preview, true, 20000);
                Assert.IsNull(original.error);
                Assert.IsNotNull(original.resource);
                Assert.IsNotNull(original.resource.texture);
                Assert.AreEqual(PreviewSourceKind.Original, original.resource.sourceKind);
                Assert.IsTrue(original.resource.isOriginal);
                StringAssert.Contains("原图 100%", original.caption);
                Assert.AreEqual(candidate.width, original.resource.width);
                Assert.AreEqual(candidate.height, original.resource.height);
            }
            finally
            {
                if (preview != null)
                    preview.Dispose();
                view.Dispose();
                controller.Dispose();
            }
        }

        [Test]
        [Category("LiveEagle")]
        public async Task LiveEagle_IsolatedTestItem_TagSaveAndUndoRoundTrip()
        {
            if (!LiveEnabled)
                Assert.Ignore("Set EAGLE_LIVE_TESTS=1 and start EAGLE to run live checks.");
            string itemId = Environment.GetEnvironmentVariable("EAGLE_LIVE_TEST_ITEM_ID");
            string expectedLibraryPath = Environment.GetEnvironmentVariable("EAGLE_LIVE_EXPECTED_LIBRARY");
            if (string.IsNullOrEmpty(itemId) || string.IsNullOrEmpty(expectedLibraryPath))
                Assert.Ignore("Set EAGLE_LIVE_TEST_ITEM_ID and EAGLE_LIVE_EXPECTED_LIBRARY for the isolated test item.");

            var gateway = new EagleGateway(EagleGateway.DefaultEndpoint);
            EagleLibraryData libraryBefore = await gateway.GetLibraryAsync(CancellationToken.None);
            Assert.IsNotNull(libraryBefore.library);
            Assert.AreEqual(
                Path.GetFullPath(expectedLibraryPath).TrimEnd('\\', '/'),
                Path.GetFullPath(libraryBefore.library.path).TrimEnd('\\', '/'),
                "The live tag test must only run against the explicitly named isolated EAGLE library.");

            EagleItem original = await gateway.GetItemAsync(itemId, CancellationToken.None);
            Assert.IsNotNull(original);
            Assert.AreEqual(itemId, original.id);
            string[] originalTags = TagRules.Clone(original.tags);
            bool savedMutationObserved = false;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                await controller.InitializeAsync();
                Assert.IsTrue(controller.IsConnected);
                await controller.RequestSelectItemAsync(itemId);
                Assert.IsNotNull(controller.SelectedItem);
                await controller.BeginTagEditingAsync();
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(TagEditState.Editing, controller.TagState);

                const string draftTag = "PickerDraftTag";
                controller.AddTagToDraft(draftTag);
                Assert.IsTrue(controller.IsTagDraftDirty);
                savedMutationObserved = true;
                Assert.IsTrue(await controller.SaveTagsAsync());
                EagleItem afterSave = await gateway.GetItemAsync(itemId, CancellationToken.None);
                Assert.IsTrue(TagRules.Contains(afterSave.tags, draftTag),
                    "The saved draft tag must be present in EAGLE after readback.");
                Assert.IsFalse(TagRules.AreEquivalent(originalTags, afterSave.tags));
                Assert.NotNull(controller.LastTagUndo);
                Assert.False(controller.IsEditingTags);

                await controller.UndoLastTagSaveAsync();
                EagleItem afterUndo = await gateway.GetItemAsync(itemId, CancellationToken.None);
                Assert.IsTrue(TagRules.AreEquivalent(originalTags, afterUndo.tags),
                    "Undo must restore the complete original tag set of the isolated test item.");
                Assert.Null(controller.LastTagUndo);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
                if (savedMutationObserved)
                {
                    EagleItem current = await gateway.GetItemAsync(itemId, CancellationToken.None);
                    if (!TagRules.AreEquivalent(originalTags, current.tags))
                        await gateway.UpdateItemTagsAsync(itemId, originalTags, CancellationToken.None);
                }
            }
        }

        private static async Task<PreviewSlotView> WaitForPreviewAsync(
            PreviewService service, bool original, int timeoutMs)
        {
            var watch = Stopwatch.StartNew();
            PreviewSlotView view = service.GetSlot(PreviewSlot.Candidate);
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                service.Tick();
                view = service.GetSlot(PreviewSlot.Candidate);
                if (!string.IsNullOrEmpty(view.error))
                    Assert.Fail("Preview error: " + view.error);
                if (view.resource != null && view.resource.texture != null &&
                    service.IsUsingOriginal(PreviewSlot.Candidate) == original)
                    return view;
                await Task.Delay(25);
            }
            Assert.Fail("Timed out waiting for real EAGLE preview/decoding.");
            return view;
        }
    }
}
