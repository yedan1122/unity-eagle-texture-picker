using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.TestTools;

namespace Yedan.EagleTexturePicker.Tests
{
    /// <summary>
    /// Real EditMode tests for the v2 minimal presentation shell and shared
    /// command catalog. These tests use only API-level construction, UI state
    /// and in-memory gateways; they are not desktop GUI acceptance evidence.
    /// </summary>
    public sealed class MinimalV2UiTests
    {
        private sealed class V2FakeGateway : IEagleGateway
        {
            public string LibraryPath = "Z:/EagleV2TestLibrary";
            public string LibraryName = "V2 Test Library";
            public EagleFolder[] Folders = new EagleFolder[0];
            public EagleItem[] Items = new EagleItem[0];
            public int LibraryCalls;
            public int ItemFileCalls;
            public bool Offline;
            public TaskCompletionSource<bool> LibraryGate;
            public TaskCompletionSource<bool> LibraryEntered;

            public async Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken)
            {
                LibraryCalls++;
                if (Offline)
                    throw new EagleApiException("simulated offline", EagleApiErrorKind.Unreachable);
                if (LibraryGate != null)
                {
                    if (LibraryEntered != null)
                        LibraryEntered.TrySetResult(true);
                    await LibraryGate.Task.ConfigureAwait(false);
                }
                return new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = LibraryPath, name = LibraryName },
                    folders = Folders ?? new EagleFolder[0]
                };
            }

            public Task<EagleItemPage> GetItemsPageAsync(int limit, int offset, CancellationToken cancellationToken)
            {
                if (offset > 0)
                    return Task.FromResult(new EagleItemPage
                    {
                        items = new EagleItem[0],
                        offset = offset,
                        limit = limit
                    });
                return Task.FromResult(new EagleItemPage
                {
                    items = Items ?? new EagleItem[0],
                    offset = offset,
                    limit = limit
                });
            }

            public Task<string> GetItemFilePathAsync(string itemId, CancellationToken cancellationToken)
            {
                ItemFileCalls++;
                return Task.FromResult<string>(null);
            }

            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
            {
                EagleItem[] items = Items ?? new EagleItem[0];
                for (int i = 0; i < items.Length; i++)
                    if (items[i] != null && string.Equals(items[i].id, itemId, StringComparison.Ordinal))
                        return Task.FromResult(items[i]);
                return Task.FromResult<EagleItem>(null);
            }

            public Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags, CancellationToken cancellationToken)
            {
                EagleItem[] items = Items ?? new EagleItem[0];
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] != null && string.Equals(items[i].id, itemId, StringComparison.Ordinal))
                    {
                        items[i].tags = (string[])tags.Clone();
                        items[i].lastModified++;
                        return Task.FromResult(items[i]);
                    }
                }
                return Task.FromResult<EagleItem>(null);
            }
        }

        private sealed class Fixture : IDisposable
        {
            public string Root;
            public V2FakeGateway Gateway;
            public PickerSessionController Controller;
            public VisualElement Document;
            public PickerMinimalView View;

            public void Dispose()
            {
                if (View != null)
                    View.Dispose();
                if (Controller != null)
                    Controller.Dispose();
                if (!string.IsNullOrEmpty(Root))
                {
                    try { Directory.Delete(Root, true); } catch { }
                }
            }
        }

        private static IEnumerator WaitFor(Task task)
        {
            while (task != null && !task.IsCompleted)
                yield return null;
            if (task != null)
                task.GetAwaiter().GetResult();
        }

        private static EagleItem Item(string id, string name, int width, int height, string ext = "png")
        {
            return new EagleItem
            {
                id = id, name = name, ext = ext, width = width, height = height, size = 2048,
                tags = new[] { "初始" }, folders = new[] { "fluid" }, annotation = "测试备注",
                modificationTime = 100, lastModified = 100
            };
        }

        private static Fixture CreateFixture(bool initialize, bool createView, EagleLocator locator = null)
        {
            var fixture = new Fixture
            {
                Root = Path.Combine(Path.GetTempPath(), "EagleV2Tests_" + Guid.NewGuid().ToString("N")),
                Gateway = new V2FakeGateway()
            };
            Directory.CreateDirectory(fixture.Root);
            fixture.Gateway.Folders = new[]
            {
                new EagleFolder
                {
                    id = "fluid", name = "流体",
                    children = new[] { new EagleFolder { id = "water", name = "水流", children = new EagleFolder[0] } }
                }
            };
            fixture.Gateway.Items = new[]
            {
                Item("a", "Alpha Texture", 128, 64),
                Item("b", "Beta Texture", 256, 256, "tga")
            };
            fixture.Controller = new PickerSessionController(
                fixture.Gateway,
                new ProjectSettingsStore(fixture.Root),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(fixture.Root));
            if (initialize)
                fixture.Controller.InitializeAsync().GetAwaiter().GetResult();
            if (createView)
            {
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                Assert.IsNotNull(layout);
                fixture.Document = new VisualElement();
                layout.CloneTree(fixture.Document);
                fixture.View = new PickerMinimalView(fixture.Controller, fixture.Document, locator);
            }
            return fixture;
        }

        private static bool ContainsLabel(VisualElement root, string text)
        {
            if (root is Label label && label.text == text)
                return true;
            foreach (VisualElement child in root.Children())
                if (ContainsLabel(child, text))
                    return true;
            return false;
        }

        private static PickerMenuItem Find(PickerMenuModel model, PickerCommandKind command, string argument = null)
        {
            for (int i = 0; i < model.items.Count; i++)
            {
                PickerMenuItem item = model.items[i];
                if (item.command == command &&
                    (argument == null || string.Equals(item.argument, argument, StringComparison.Ordinal)))
                    return item;
            }
            return null;
        }

        private static Button FirstEnabledButton(VisualElement root, string className)
        {
            foreach (VisualElement child in root.Children())
            {
                if (child is Button button && button.ClassListContains(className))
                    return button;
                Button nested = FirstEnabledButton(child, className);
                if (nested != null)
                    return nested;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator MinimalView_BuildsV2LayoutAndSynchronizesSelectionInfo()
        {
            using (Fixture f = CreateFixture(false, true))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                f.View.RefreshAll();
                VisualElement doc = f.Document;
                Assert.IsNull(doc.Q("inspection-rail"), "New shell must not depend on the old right inspection rail.");
                Assert.IsNull(doc.Q("top-bar"), "New shell must not depend on the old top toolbar.");
                Assert.IsNull(doc.Q("category-rail"), "New shell uses its own left category rail.");
                Assert.IsNotNull(doc.Q("v2-left-rail"));
                Assert.IsNotNull(doc.Q("v2-category-host"));
                Assert.IsNotNull(doc.Q("v2-selected-name"));
                Assert.IsNotNull(doc.Q("v2-wall-region"));
                Assert.IsNotNull(doc.Q("v2-bottom-bar"));
                Assert.IsNotNull(doc.Q("v2-meta-label"));
                Assert.IsNotNull(doc.Q("grid-list-host"));
                Assert.IsTrue(doc.Q("v2-category-host").childCount > 0, "Category tree populates from the fake library.");
                Assert.IsTrue(ContainsLabel(doc.Q("v2-category-host"), "流体"));
                Assert.IsTrue(ContainsLabel(doc.Q("v2-category-host"), "全部素材"));

                float hairline = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                Assert.AreEqual(hairline, doc.Q("v2-vdivider").style.width.value.value);
                Assert.AreEqual(hairline, doc.Q("v2-hdivider").style.height.value.value);
                Assert.AreEqual(hairline, doc.Q("v2-left-divider").style.height.value.value);
                Assert.IsTrue(doc.Q("v2-left-footer").ClassListContains("v2-left-footer"));
                float expectedRail = Mathf.Clamp(f.Controller.LeftRailWidth, 120f, 260f);
                Assert.AreEqual(expectedRail, doc.Q("v2-left-rail").style.width.value.value);
                VisualElement root = doc.Q("workbench-root");
                Assert.IsTrue(root.ClassListContains("theme-dark"));
                Assert.IsFalse(root.ClassListContains("theme-light"));

                Label name = doc.Q<Label>("v2-selected-name");
                Label meta = doc.Q<Label>("v2-meta-label");
                Label library = doc.Q<Label>("v2-library-label");
                f.View.RefreshAll();
                Assert.AreEqual("未选择图片", name.text);
                Assert.AreEqual("未选择", meta.text);
                Assert.AreEqual("V2 Test Library", library.text);

                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                f.View.RefreshAll();
                Assert.AreEqual("Alpha Texture", name.text);
                Assert.AreEqual("128×64 · PNG", meta.text, "Selecting a new texture must replace stale info.");

                yield return WaitFor(f.Controller.RequestSelectItemAsync("b"));
                f.View.RefreshAll();
                Assert.AreEqual("Beta Texture", name.text);
                Assert.AreEqual("256×256 · TGA", meta.text);
                Assert.IsNotNull(f.Controller.SelectedItem);

                // Remove the selected item from the library result and refresh:
                // the selected info must be cleared rather than left stale.
                f.Gateway.Items = new[] { Item("a", "Alpha Texture", 128, 64) };
                yield return WaitFor(f.Controller.RefreshCatalogAsync());
                f.View.RefreshAll();
                Assert.IsNull(f.Controller.SelectedItem);
                Assert.AreEqual("未选择图片", name.text);
                Assert.AreEqual("未选择", meta.text);
                Assert.AreEqual("导入图片", doc.Q<Button>("apply-button").text);
                Assert.IsFalse(doc.Q<Button>("apply-button").enabledSelf);
            }
        }

        [UnityTest]
        public IEnumerator SharedCommandMenu_BuildsAllSurfacesAndRejectsStaleOrStoppedContext()
        {
            var opened = new List<string>();
            var ui = new List<PickerCommandKind>();
            var notices = new List<string>();
            V2FakeGateway gateway = new V2FakeGateway
            {
                Folders = new[]
                {
                    new EagleFolder
                    {
                        id = "fluid", name = "流体",
                        children = new[] { new EagleFolder { id = "water", name = "水流" } }
                    }
                },
                Items = new[] { Item("a", "Alpha Texture", 128, 64), Item("b", "Beta Texture", 128, 64) }
            };
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "EagleV2MenuTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var controller = new PickerSessionController(
                gateway, new ProjectSettingsStore(root), new PickerPreferencesStore(), new WorkspaceStateStore(root));
            try
            {
                yield return WaitFor(controller.InitializeAsync());
                var locator = new EagleLocator(gateway, url => opened.Add(url));
                var menu = new PickerCommandMenu(controller, locator, (cmd, arg) => ui.Add(cmd), notices.Add);

                yield return WaitFor(controller.RequestSelectItemAsync("a"));
                PickerMenuModel image = menu.Build(PickerMenuSurface.Image, "a");
                Assert.AreEqual("Alpha Texture", image.title);
                Assert.IsNotNull(image.items[0].primary, "Image context starts with the primary import/apply action.");
                Assert.AreEqual("导入图片", image.items[0].label, "Without a material target the main action is import only.");
                Assert.IsTrue(image.items[0].IsEnabledNow);
                Assert.IsNotNull(Find(image, PickerCommandKind.SetChannel, "0"));
                Assert.IsNotNull(Find(image, PickerCommandKind.SetChannel, "4"));
                Assert.IsNotNull(Find(image, PickerCommandKind.SetSort, "0"));
                Assert.IsNotNull(Find(image, PickerCommandKind.SetSort, "4"));
                Assert.IsNotNull(Find(image, PickerCommandKind.SetDensity, "0"));
                Assert.IsNotNull(Find(image, PickerCommandKind.SetDensity, "2"));
                Assert.IsNotNull(Find(image, PickerCommandKind.LocateInEagle));
                Assert.IsNotNull(Find(image, PickerCommandKind.OpenTagEditor));
                Assert.IsNotNull(Find(image, PickerCommandKind.OpenInfo));

                PickerMenuModel blank = menu.Build(PickerMenuSurface.Blank);
                Assert.IsNull(Find(blank, PickerCommandKind.Apply), "Blank wall has no image apply command.");
                Assert.IsNotNull(Find(blank, PickerCommandKind.OpenPreview));
                Assert.IsNotNull(Find(blank, PickerCommandKind.RefreshCatalog));

                PickerMenuModel folder = menu.Build(PickerMenuSurface.Folder, "", "fluid", "流体");
                Assert.AreEqual("流体", folder.title);
                Assert.IsNotNull(Find(folder, PickerCommandKind.SelectFolder, "fluid"));
                PickerMenuItem expand = Find(folder, PickerCommandKind.ToggleFolder, "fluid");
                Assert.IsNotNull(expand);
                Assert.AreEqual(controller.IsFolderExpanded("fluid") ? "收起子目录" : "展开子目录", expand.label);

                PickerMenuModel more = menu.Build(PickerMenuSurface.More);
                Assert.AreEqual("更多", more.title);
                Assert.IsNotNull(Find(more, PickerCommandKind.OpenInfo));
                Assert.IsNotNull(Find(more, PickerCommandKind.RefreshCatalog));
                Assert.IsNotNull(Find(more, PickerCommandKind.SetSort, "1"));
                Assert.IsNull(Find(more, PickerCommandKind.Apply));

                // Changing selection after opening makes every item from the
                // previous context stale, including an async locate command.
                PickerMenuItem oldPrimary = image.items[0];
                PickerMenuItem oldLocate = Find(image, PickerCommandKind.LocateInEagle);
                yield return WaitFor(controller.RequestSelectItemAsync("b"));
                PickerCommandExecution stalePrimary = menu.ExecuteAsync(oldPrimary).GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.StaleContext, stalePrimary.result);
                PickerCommandExecution staleLocate = menu.ExecuteAsync(oldLocate).GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.StaleContext, staleLocate.result);
                Assert.AreEqual(0, opened.Count, "Stale menu context must never request an Eagle URL.");

                PickerMenuModel fresh = menu.Build(PickerMenuSurface.Image, "b");
                PickerMenuItem alpha = Find(fresh, PickerCommandKind.SetChannel, "4");
                PickerCommandExecution alphaResult = menu.ExecuteAsync(alpha).GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.Executed, alphaResult.result);
                Assert.AreEqual(PreviewChannel.Alpha, controller.PreviewChannel);
                PickerMenuModel afterAlpha = menu.Build(PickerMenuSurface.Image, "b");
                Assert.AreEqual("●", Find(afterAlpha, PickerCommandKind.SetChannel, "4").checkedMark);
                Assert.AreEqual(string.Empty, Find(afterAlpha, PickerCommandKind.SetChannel, "0").checkedMark);

                PickerMenuItem sortSize = Find(fresh, PickerCommandKind.SetSort, "4");
                Assert.AreEqual(PickerCommandResult.Executed, menu.ExecuteAsync(sortSize).GetAwaiter().GetResult().result);
                Assert.AreEqual(CatalogSortMode.Size, controller.SortMode);
                PickerMenuItem densityCompact = Find(fresh, PickerCommandKind.SetDensity, "0");
                Assert.AreEqual(PickerCommandResult.Executed, menu.ExecuteAsync(densityCompact).GetAwaiter().GetResult().result);
                Assert.AreEqual(0, controller.Density);

                // Folder mutation commands use the same context check.
                bool expandedBefore = controller.IsFolderExpanded("fluid");
                PickerMenuItem toggle = Find(menu.Build(PickerMenuSurface.Folder, "", "fluid", "流体"), PickerCommandKind.ToggleFolder, "fluid");
                Assert.AreEqual(PickerCommandResult.Executed, menu.ExecuteAsync(toggle).GetAwaiter().GetResult().result);
                Assert.AreEqual(!expandedBefore, controller.IsFolderExpanded("fluid"));
                PickerMenuModel afterExpand = menu.Build(PickerMenuSurface.Folder, "", "fluid", "流体");
                Assert.AreEqual(!expandedBefore ? "收起子目录" : "展开子目录",
                    Find(afterExpand, PickerCommandKind.ToggleFolder, "fluid").label);
                Assert.IsTrue(ui.Count == 0, "Local controller commands must not invoke unrelated UI actions.");
            }
            finally
            {
                controller.Dispose();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [UnityTest]
        public IEnumerator SharedCommandMenu_SerializesDuplicateAsyncRefreshAndKeepsOtherStateConsistent()
        {
            V2FakeGateway gateway = new V2FakeGateway { Items = new[] { Item("a", "Alpha Texture", 128, 64) } };
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "EagleV2AsyncMenu_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var controller = new PickerSessionController(
                gateway, new ProjectSettingsStore(root), new PickerPreferencesStore(), new WorkspaceStateStore(root));
            try
            {
                yield return WaitFor(controller.InitializeAsync());
                yield return WaitFor(controller.RequestSelectItemAsync("a"));
                var menu = new PickerCommandMenu(controller, new EagleLocator(gateway, url => { }), null, null);
                PickerMenuModel model = menu.Build(PickerMenuSurface.More);
                PickerMenuItem first = Find(model, PickerCommandKind.RefreshCatalog);
                PickerMenuItem second = Find(model, PickerCommandKind.RefreshCatalog);
                Assert.IsNotNull(first);
                Assert.IsNotNull(second);
                gateway.LibraryGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                gateway.LibraryEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                int before = gateway.LibraryCalls;
                Task<PickerCommandExecution> running = menu.ExecuteAsync(first);
                Assert.IsTrue(gateway.LibraryEntered.Task.Wait(5000), "First refresh should reach the gateway.");
                Assert.IsFalse(running.IsCompleted);
                int duringFirstRefresh = gateway.LibraryCalls;
                PickerCommandExecution duplicate = menu.ExecuteAsync(second).GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.AlreadyRunning, duplicate.result,
                    "Double activation of the same command must not submit a second request.");
                Assert.AreEqual(duringFirstRefresh, gateway.LibraryCalls,
                    "Duplicate activation must not issue another gateway request.");
                gateway.LibraryGate.SetResult(true);
                yield return WaitFor(running);
                PickerCommandExecution finished = running.GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.Executed, finished.result);
                Assert.IsTrue(gateway.LibraryCalls > before, "The first refresh completed through the gateway.");
                gateway.LibraryGate = null;
                gateway.LibraryEntered = null;
            }
            finally
            {
                controller.Dispose();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [UnityTest]
        public IEnumerator MinimalView_CloseReopenPreviewAndTagOverlayPreservesControllerState()
        {
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                f.Document = new VisualElement();
                layout.CloneTree(f.Document);
                f.View = new PickerMinimalView(f.Controller, f.Document);

                VisualElement preview = f.Document.Q("v2-preview-overlay");
                f.View.OpenPreview(false);
                Assert.IsTrue(f.View.IsPreviewOpen);
                Assert.IsFalse(preview.ClassListContains("is-hidden"));
                Assert.IsNotNull(f.Document.Q("v2-preview-panel"));
                f.View.ClosePreview();
                Assert.IsFalse(f.View.IsPreviewOpen);
                Assert.IsTrue(preview.ClassListContains("is-hidden"));
                Assert.AreEqual("a", f.Controller.SelectedItemId, "Closing preview must not clear selection.");
                f.View.OpenPreview(false);
                Assert.IsTrue(f.View.IsPreviewOpen);
                f.View.ClosePreview();
                Assert.AreEqual("a", f.Controller.SelectedItemId);

                yield return WaitFor(f.View.OpenTagEditorAsync());
                Assert.IsTrue(f.View.IsTagPanelOpen);
                Assert.AreEqual(TagEditState.Editing, f.Controller.TagState);
                f.Controller.AddTagToDraft("DraftV2");
                f.View.RefreshAll();
                VisualElement tagPanel = f.Document.Q("v2-tag-panel");
                Assert.IsFalse(tagPanel.ClassListContains("is-hidden"));
                Assert.IsTrue(ContainsLabel(f.Document.Q("v2-tag-items"), "DraftV2"));
                string[] beforeClose = (string[])f.Controller.TagSession.DraftTags.Clone();
                f.View.CloseTagPanel();
                Assert.IsFalse(f.View.IsTagPanelOpen);
                Assert.IsTrue(tagPanel.ClassListContains("is-hidden"));
                Assert.AreEqual(TagEditState.Editing, f.Controller.TagState,
                    "Closing the tag overlay must not cancel or save the draft.");
                Assert.AreEqual(beforeClose, f.Controller.TagSession.DraftTags);
                Assert.IsTrue(f.Controller.IsEditingTags);

                yield return WaitFor(f.View.OpenTagEditorAsync());
                Assert.IsTrue(f.View.IsTagPanelOpen);
                Assert.AreEqual(beforeClose, f.Controller.TagSession.DraftTags,
                    "Reopening the tag overlay must restore the unchanged draft without resetting it.");
                Assert.AreEqual(1, System.Array.FindAll(f.Controller.TagSession.DraftTags, x => x == "DraftV2").Length);
                f.Controller.AddTagToDraft("SecondDraft");
                Assert.IsTrue(f.Controller.IsTagDraftDirty);
                f.View.CloseTagPanel();
                Assert.IsTrue(f.Controller.IsEditingTags);
                Assert.IsTrue(f.Controller.IsTagDraftDirty);
                f.Controller.DiscardTagsForClose();
                Assert.IsFalse(f.Controller.IsEditingTags);

                f.View.OpenInfoPanel();
                Assert.IsTrue(f.View.IsInfoOpen);
                Assert.AreEqual("Alpha Texture", f.Document.Q<Label>("v2-info-name").text);
                Assert.AreEqual("ID: a", f.Document.Q<Label>("v2-info-id").text);
                StringAssert.Contains("尚无导入/应用回执", f.Document.Q<Label>("v2-info-receipt").text);
                f.View.CloseInfoPanel();
                Assert.IsFalse(f.View.IsInfoOpen);
            }
        }

        [UnityTest]
        public IEnumerator MinimalView_RightClickWaitsForActualSelectionAndRendersPrimaryAction()
        {
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                f.Document = new VisualElement();
                layout.CloneTree(f.Document);
                f.View = new PickerMinimalView(f.Controller, f.Document);

                EagleItem notInResult = Item("ghost", "Ghost", 32, 32);
                Task<bool> ghostTask = f.View.OpenCardMenuForItemAsync(notInResult, new Vector2(20f, 20f));
                yield return WaitFor(ghostTask);
                bool shown = ghostTask.GetAwaiter().GetResult();
                Assert.IsFalse(shown, "A cancelled/unselectable item must not open a menu.");
                Assert.IsFalse(f.View.IsPopupOpen);
                Assert.IsNull(f.Controller.SelectedItem);

                EagleItem itemA = f.Controller.Result.Items[0];
                Task<bool> itemTask = f.View.OpenCardMenuForItemAsync(itemA, new Vector2(20f, 20f));
                yield return WaitFor(itemTask);
                shown = itemTask.GetAwaiter().GetResult();
                Assert.IsTrue(shown);
                Assert.AreEqual("a", f.Controller.SelectedItemId);
                Assert.IsTrue(f.View.IsPopupOpen);
                Assert.IsFalse(f.Document.Q("v2-popup-layer").ClassListContains("is-hidden"));
                VisualElement popupItems = f.Document.Q("v2-popup-items");
                Assert.IsTrue(popupItems.childCount > 0);
                var primary = popupItems[0] as Button;
                Assert.IsNotNull(primary);
                Assert.IsTrue(primary.ClassListContains("v2-primary-menu-item"));
                StringAssert.Contains("导入图片", primary.text);
                Assert.AreEqual("Alpha Texture", f.Document.Q<Label>("v2-popup-title").text);
                f.View.ClosePopup();
                Assert.IsFalse(f.View.IsPopupOpen);

                // Execute a previously rendered primary item after the user
                // changed selection: stale context must stop it and show why.
                PickerMenuModel oldModel = f.View.CommandMenu.Build(PickerMenuSurface.Image, "a");
                PickerMenuItem oldPrimary = oldModel.items[0];
                yield return WaitFor(f.Controller.RequestSelectItemAsync("b"));
                yield return WaitFor(f.View.InvokeMenuItemAsync(oldPrimary));
                Assert.AreEqual("b", f.Controller.SelectedItemId);
                Assert.IsTrue(f.Document.Q<Label>("v2-notice-label").text.Contains("上下文已变化"));
                Assert.IsTrue(f.Controller.SelectedItem != null && f.Controller.SelectedItem.id == "b");
            }
        }

        [UnityTest]
        public IEnumerator ThumbnailService_AlphaChannelDemandRendersSourceAlphaAsGrayscale()
        {
            string root = Path.Combine(Path.GetTempPath(), "EagleAlphaThumb_" + Guid.NewGuid().ToString("N"));
            string infoDir = Path.Combine(root, "images", "alpha-item.info");
            Directory.CreateDirectory(infoDir);
            string pngPath = Path.Combine(infoDir, "AlphaProbe_thumbnail.png");
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Color32[] sourcePixels =
                {
                    new Color32(255, 0, 0, 0),
                    new Color32(0, 255, 0, 128),
                    new Color32(0, 0, 255, 255),
                    new Color32(200, 100, 50, 64)
                };
                source.SetPixels32(sourcePixels);
                source.Apply(false, false);
                byte[] png = ImageConversion.EncodeToPNG(source);
                Assert.IsNotNull(png);
                File.WriteAllBytes(pngPath, png);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }

            var item = new EagleItem
            {
                id = "alpha-item", name = "AlphaProbe", ext = "png",
                size = new FileInfo(pngPath).Length, width = 2, height = 2,
                tags = new string[0], folders = new string[0],
                modificationTime = 10, lastModified = 10
            };
            var service = new ThumbnailService(new FreeImageDecoder());
            try
            {
                service.Configure("temp-alpha-lib", root, false, true, true);
                string keyAlpha = service.GetKey(item);
                StringAssert.Contains("|channel-alpha|", keyAlpha);
                service.Configure("temp-alpha-lib", root, false, false, true);
                string keyOpaque = service.GetKey(item);
                StringAssert.Contains("|channel-alpha|opaque", keyOpaque);
                Assert.AreNotEqual(keyAlpha, keyOpaque,
                    "Alpha channel mode must have a distinct thumbnail cache/queue key.");
                // The Alpha channel transform ignores showTransparency, but its
                // key still distinguishes cache epochs by all display options.
                service.Configure("temp-alpha-lib", root, false, true, true);

                var demands = new List<ThumbnailDemand>
                {
                    new ThumbnailDemand { item = item, priority = ThumbnailPriority.Current }
                };
                service.SetDemands(demands);
                var completedField = typeof(ThumbnailService).GetField(
                    "_workerCompleted", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(completedField);
                var completed = (System.Collections.ICollection)completedField.GetValue(service);
                for (int frame = 0; frame < 1200 && completed.Count == 0; frame++)
                    yield return null;
                Assert.IsTrue(completed.Count > 0, "FreeImage worker should finish the Alpha thumbnail.");
                object outcome = null;
                foreach (object itemOutcome in (System.Collections.IEnumerable)completed)
                {
                    outcome = itemOutcome;
                    break;
                }
                Assert.IsNotNull(outcome);
                Type outcomeType = outcome.GetType();
                string workerError = (string)outcomeType.GetField("error").GetValue(outcome);
                Assert.IsTrue(string.IsNullOrEmpty(workerError), workerError ?? string.Empty);
                byte[] rgba = (byte[])outcomeType.GetField("displayRgba").GetValue(outcome);
                Assert.IsNotNull(rgba);
                Assert.AreEqual(16, rgba.Length);
                var seen = new System.Collections.Generic.HashSet<byte>();
                for (int i = 0; i < rgba.Length; i += 4)
                {
                    Assert.AreEqual(rgba[i], rgba[i + 1], "Alpha output must be grayscale R=G=B.");
                    Assert.AreEqual(rgba[i], rgba[i + 2], "Alpha output must be grayscale R=G=B.");
                    Assert.AreEqual((byte)255, rgba[i + 3], "Alpha output must be opaque for display.");
                    seen.Add(rgba[i]);
                }
                Assert.IsTrue(seen.Contains((byte)0));
                Assert.IsTrue(seen.Contains((byte)64));
                Assert.IsTrue(seen.Contains((byte)128));
                Assert.IsTrue(seen.Contains((byte)255));
                service.Tick();
                Assert.IsNotNull(service.GetCachedTexture(item),
                    "The decoded alpha outcome should upload as a displayable thumbnail.");
            }
            finally
            {
                service.Dispose();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static bool NativeHeaderItemStub(Rect rect, UnityEngine.Object[] targets)
        {
            return false;
        }

        [Test]
        public void MaterialHeaderAdapter_ReflectsVerifiedContractAppendsOnlyOwnDelegateAndRemovesIt()
        {
            string reason;
            Assert.IsTrue(MaterialHeaderEntryAdapter.ValidateContract(out reason), reason);
            StringAssert.Contains("EditorHeaderItemsMethods", MaterialHeaderEntryAdapter.SourceSignature);
            Assert.IsFalse(MaterialHeaderEntryAdapter.IsMaterialTargetArray(null));
            Assert.IsFalse(MaterialHeaderEntryAdapter.IsMaterialTargetArray(new UnityEngine.Object[0]));
            var nonMaterial = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            Material material = new Material(Shader.Find("Sprites/Default"));
            try
            {
                Assert.IsFalse(MaterialHeaderEntryAdapter.IsMaterialTargetArray(new UnityEngine.Object[]
                {
                    nonMaterial, material
                }), "Mixed/non-material targets must be ignored.");
                Assert.IsTrue(MaterialHeaderEntryAdapter.IsMaterialTargetArray(
                    new UnityEngine.Object[] { material, material }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(nonMaterial);
                UnityEngine.Object.DestroyImmediate(material);
            }

            Type utility = typeof(EditorGUIUtility);
            Type delegateType = utility.GetNestedType("HeaderItemDelegate", BindingFlags.NonPublic);
            Assert.IsNotNull(delegateType);
            FieldInfo field = utility.GetField("s_EditorHeaderItemsMethods",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            Type listType = typeof(List<>).MakeGenericType(delegateType);
            object original = field.GetValue(null);
            var synthetic = (IList)Activator.CreateInstance(listType);
            MethodInfo nativeMethod = typeof(MinimalV2UiTests).GetMethod(
                nameof(NativeHeaderItemStub), BindingFlags.Static | BindingFlags.NonPublic);
            Delegate native = Delegate.CreateDelegate(delegateType, nativeMethod);
            synthetic.Add(native);
            synthetic.Add(native);
            field.SetValue(null, synthetic);
            try
            {
                MaterialHeaderEntryAdapter.ResetForTests();
                bool enabled = MaterialHeaderEntryAdapter.TryEnable(out reason);
                Assert.IsTrue(enabled, reason);
                Assert.AreEqual(3, synthetic.Count,
                    "Adapter must append exactly one delegate after Unity's own list is ready.");
                Assert.IsTrue(ReferenceEquals(native, synthetic[0]));
                Assert.IsTrue(ReferenceEquals(native, synthetic[1]));
                Assert.IsFalse(ReferenceEquals(native, synthetic[2]));
                Assert.AreNotEqual(native.Method, ((Delegate)synthetic[2]).Method);
                Assert.IsTrue(MaterialHeaderEntryAdapter.IsEnabled);
                StringAssert.Contains("追加 1 个", MaterialHeaderEntryAdapter.Status);

                Assert.IsTrue(MaterialHeaderEntryAdapter.TryEnable(out reason));
                Assert.AreEqual(3, synthetic.Count, "Repeated enable must not append duplicates.");
                Assert.AreSame(synthetic, field.GetValue(null),
                    "Original List instance must never be replaced.");

                MaterialHeaderEntryAdapter.Disable();
                Assert.IsFalse(MaterialHeaderEntryAdapter.IsEnabled);
                Assert.AreEqual(2, synthetic.Count, "Disable removes only the adapter's delegate.");
                Assert.IsTrue(ReferenceEquals(native, synthetic[0]));
                Assert.IsTrue(ReferenceEquals(native, synthetic[1]));
                MaterialHeaderEntryAdapter.Disable();
                Assert.AreEqual(2, synthetic.Count);
                bool reenabled = MaterialHeaderEntryAdapter.TryEnable(out reason);
                Assert.IsTrue(reenabled, reason);
                Assert.AreEqual(3, synthetic.Count, "A disabled candidate can be re-enabled once.");
                MaterialHeaderEntryAdapter.Disable();
                Assert.AreEqual(2, synthetic.Count);
            }
            finally
            {
                MaterialHeaderEntryAdapter.ResetForTests();
                MaterialHeaderEntryAdapter.Disable();
                field.SetValue(null, original);
            }
        }
    }
}
