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
                Assert.IsNull(doc.Q("v2-left-divider"), "v2.1 removes the old left footer divider.");
                Assert.IsNull(doc.Q("v2-left-footer"), "v2.1 removes the old left footer node entirely.");
                Assert.IsTrue(ReferenceEquals(doc.Q("v2-left-rail").parent, doc.Q("v2-main")));
                Assert.IsNotNull(doc.Q("v2-wall-region"));
                Assert.IsNull(doc.Q("v2-bottom-bar"), "Native Eagle has no bottom info/action bar; it must not be recreated.");
                Assert.IsNull(doc.Q("v2-selected-name"), "Selection metadata is no longer duplicated beneath the wall.");
                Assert.IsNull(doc.Q("v2-meta-label"));
                Assert.IsNull(doc.Q("v2-target-hint"));
                VisualElement inspectorContent = doc.Q("v2-inspector-content");
                Button apply = doc.Q<Button>("apply-button");
                Assert.IsNotNull(apply);
                VisualElement applyRow = doc.Q("v2-inspector-apply-row");
                Assert.IsTrue(ReferenceEquals(apply.parent, applyRow));
                Assert.IsTrue(ReferenceEquals(applyRow.parent, inspectorContent),
                    "Import/apply primary action moves directly under the large Inspector preview.");
                Assert.IsTrue(apply.ClassListContains("v2-inspector-apply-hit"));
                StringAssert.Contains("导入图片", doc.Q<Label>("v2-inspector-apply-caption").text);
                Assert.IsNotNull(doc.Q("v2-inspector-apply-icon"));
                Assert.IsNotNull(doc.Q("v2-inspector-palette"));
                Assert.AreEqual(inspectorContent.IndexOf(doc.Q("v2-inspector-preview-frame")) + 1,
                    inspectorContent.IndexOf(doc.Q("v2-inspector-palette")),
                    "The native palette capsule belongs to the preview module directly below its frame.");
                Assert.AreEqual(inspectorContent.IndexOf(doc.Q("v2-inspector-palette")) + 1,
                    inspectorContent.IndexOf(applyRow), "Apply sits immediately below the preview module.");
                Assert.IsFalse(string.IsNullOrEmpty(apply.tooltip));
                Label notice = doc.Q<Label>("v2-notice-label");
                Assert.IsTrue(ReferenceEquals(notice.parent, inspectorContent),
                    "Transient status must not become a floating toast or a new bottom bar.");
                Assert.IsTrue(notice.ClassListContains("v2-inspector-notice"));
                Assert.IsFalse(notice.ClassListContains("v2-notice-label"));
                Assert.IsNotNull(doc.Q("grid-list-host"));
                Assert.IsTrue(doc.Q("v2-category-host").childCount > 0, "Category tree populates from the fake library.");
                Assert.IsTrue(ContainsLabel(doc.Q("v2-category-host"), "流体"));
                Assert.IsTrue(ContainsLabel(doc.Q("v2-category-host"), "全部"),
                    "Native sidebar first row is '全部', not the old duplicated '全部素材' label.");

                float hairline = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                Assert.AreEqual(hairline, doc.Q("v2-vdivider").style.width.value.value);
                Assert.AreEqual(hairline, doc.Q("v2-inspector-divider").style.width.value.value);
                VisualElement vDivider = doc.Q("v2-vdivider");
                VisualElement iDivider = doc.Q("v2-inspector-divider");
                VisualElement vGlow = doc.Q("v2-vdivider-glow");
                VisualElement iGlow = doc.Q("v2-inspector-divider-glow");
                Assert.IsNotNull(vGlow);
                Assert.IsNotNull(iGlow);
                Assert.AreEqual(DisplayStyle.None, vGlow.style.display.value);
                Assert.AreEqual(DisplayStyle.None, iGlow.style.display.value);
                f.View.SetRailDividerHighlightForTests(true, false);
                Assert.AreEqual(hairline, vDivider.style.width.value.value, 0.0001f,
                    "Hover highlight never changes divider layout width.");
                Assert.AreEqual(0f, vDivider.style.marginLeft.value.value, 0.0001f,
                    "Hover highlight never adds negative margins or reflows the gallery/names.");
                Assert.AreEqual(0f, vDivider.style.marginRight.value.value, 0.0001f);
                Assert.AreEqual(DisplayStyle.Flex, vGlow.style.display.value);
                Assert.AreEqual(DisplayStyle.None, iGlow.style.display.value);
                Assert.AreEqual((2f - hairline) * -0.5f, vGlow.style.left.value.value, 0.0001f,
                    "The blue 2px overlay expands visually outside the fixed hairline footprint.");
                f.View.SetRailDividerHighlightForTests(false, true);
                Assert.AreEqual(hairline, iDivider.style.width.value.value, 0.0001f);
                Assert.AreEqual(0f, iDivider.style.marginLeft.value.value, 0.0001f);
                Assert.AreEqual(DisplayStyle.Flex, iGlow.style.display.value);
                Assert.AreEqual(DisplayStyle.None, vGlow.style.display.value);
                f.View.SetRailDividerHighlightForTests(false, false);
                Assert.AreEqual(DisplayStyle.None, vGlow.style.display.value);
                Assert.AreEqual(DisplayStyle.None, iGlow.style.display.value);
                foreach (string dividerName in new[] { "v2-vdivider", "v2-inspector-divider" })
                {
                    VisualElement divider = doc.Q(dividerName);
                    Assert.AreEqual(0f, divider.style.marginTop.value.value, 0.0001f,
                        dividerName + " must have no old top inset gap.");
                    Assert.AreEqual(0f, divider.style.marginBottom.value.value, 0.0001f,
                        dividerName + " must have no old bottom inset gap.");
                }
                VisualElement frame = doc.Q("v2-frame");
                Assert.AreEqual(hairline, frame.style.borderTopWidth.value, 0.0001f);
                Assert.AreEqual(hairline, frame.style.borderBottomWidth.value, 0.0001f);
                Assert.IsNull(doc.Q("v2-hdivider"), "Removing the bottom bar also removes its horizontal divider.");
                Assert.IsNull(doc.Q("v2-left-rail").Q("v2-vdivider"));
                Assert.IsNull(doc.Q("v2-search-button"));
                Assert.IsNull(doc.Q("v2-preview-button"));
                Assert.IsNull(doc.Q("v2-more-button"));
                StringAssert.Contains("Ctrl+F", doc.Q<Button>("v2-toolbar-search").tooltip);
                Button arrangement = doc.Q<Button>("v2-toolbar-sort");
                Assert.IsNotNull(arrangement);
                StringAssert.Contains("排列方式", arrangement.tooltip,
                    "Native top toolbar third icon is Arrangement, not an old text Sort button.");
                Button filterTool = doc.Q<Button>("v2-toolbar-filter");
                Assert.IsNotNull(filterTool);
                Assert.IsNotNull(doc.Q("v2-rail-filter-icon"));
                Assert.IsTrue(ReferenceEquals(doc.Q("v2-rail-filter-icon").parent, doc.Q<Button>("v2-rail-filter-button").parent),
                    "The bottom rail filter uses the redrawn native funnel path icon plus its text caption.");
                Assert.AreEqual("筛选", doc.Q<Label>("v2-rail-filter-caption").text);
                Assert.IsNotNull(doc.Q("v2-inspector-add-tag-icon"));
                Assert.AreEqual("添加标签", doc.Q<Label>("v2-inspector-add-tag-caption").text);
                Assert.IsTrue(ReferenceEquals(doc.Q("v2-inspector-add-tag-icon").parent,
                    doc.Q<Button>("v2-inspector-add-tag").parent),
                    "Add-tag button uses the original Eagle plus path as an icon plus real caption, not fullwidth punctuation.");
                StringAssert.Contains("Ctrl+Shift+F", filterTool.tooltip,
                    "Native funnel icon is the filter tool with its native shortcut.");
                Assert.IsNotNull(doc.Q("v2-toolbar-search-caret"),
                    "Native search field shows a disclosure caret beside the magnifier.");
                Assert.IsTrue(doc.Q("v2-toolbar-search-box").ClassListContains("v2-toolbar-search-box"));
                float knobLeft = doc.Q("v2-density-knob").style.left.value.value;
                float fillWidth = doc.Q("v2-density-fill").style.width.value.value;
                Assert.GreaterOrEqual(knobLeft, 0f);
                Assert.LessOrEqual(knobLeft, 77f,
                    "Density knob must stay inside the native 88px track, never overlap the plus button.");
                Assert.LessOrEqual(fillWidth, 88f,
                    "Density fill must stay inside its track at every density.");
                Assert.AreEqual(239f, doc.Q("v2-left-rail").style.width.value.value,
                    "Rebuilt UI uses native Eagle 239px left rail instead of old adjustable preference.");
                Assert.IsNotNull(doc.Q("v2-inspector-rail"), "Eagle-style persistent right Inspector exists.");
                Assert.IsNotNull(doc.Q("v2-inspector-preview"));
                Assert.IsNull(doc.Q("v2-inspector-name"),
                    "Candidate name box is removed from the compact rail.");
                Assert.IsNull(doc.Q("v2-inspector-details-toggle"),
                    "Details toggle is removed so channels can fill the rail.");
                Assert.IsNotNull(doc.Q("v2-inspector-basics"));
                VisualElement root = doc.Q("workbench-root");
                Assert.IsTrue(root.ClassListContains("theme-dark"));
                Assert.IsFalse(root.ClassListContains("theme-light"));

                Label library = doc.Q<Label>("v2-library-label");
                f.View.RefreshAll();
                Assert.IsTrue(doc.Q("v2-inspector-details").ClassListContains("is-hidden"));
                Assert.AreEqual(DisplayStyle.None, doc.Q("v2-inspector-details").style.display.value,
                    "Removed name/details rows leave the rail to preview, actions and real texture channels.");
                StringAssert.Contains("类型　文件夹", doc.Q<Label>("v2-inspector-basics").text);
                StringAssert.Contains("文件数", doc.Q<Label>("v2-inspector-basics").text);
                Assert.AreEqual("V2 Test Library", library.text);

                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                f.View.RefreshAll();
                Assert.AreEqual("Alpha Texture", f.Controller.SelectedItem.name);
                StringAssert.Contains("128 × 64", doc.Q<Label>("v2-inspector-basics").text);
                Assert.AreEqual(DisplayStyle.Flex, doc.Q("v2-inspector-apply-row").style.display.value,
                    "Import/apply CTA appears directly below the selected material preview.");
                StringAssert.Contains("导入图片", doc.Q<Label>("v2-inspector-apply-caption").text,
                    "Neutral native-style secondary action shows its semantic label with the redrawn export-style icon.");
                Assert.AreEqual("PNG", doc.Q<Label>("v2-inspector-preview-badge").text,
                    "Large Inspector preview carries the format badge at its top-left like native Eagle.");

                yield return WaitFor(f.Controller.RequestSelectItemAsync("b"));
                f.View.RefreshAll();
                Assert.AreEqual("Beta Texture", f.Controller.SelectedItem.name);
                StringAssert.Contains("256 × 256", doc.Q<Label>("v2-inspector-basics").text);
                Assert.IsNotNull(f.Controller.SelectedItem);

                // Remove the selected item from the library result and refresh:
                // the selected info must be cleared rather than left stale.
                f.Gateway.Items = new[] { Item("a", "Alpha Texture", 128, 64) };
                yield return WaitFor(f.Controller.RefreshCatalogAsync());
                f.View.RefreshAll();
                Assert.IsNull(f.Controller.SelectedItem);
                StringAssert.Contains("类型　文件夹", doc.Q<Label>("v2-inspector-basics").text,
                    "After selection disappears the single Inspector returns to folder scope.");
                Assert.AreEqual("导入图片", f.View.ApplyActionLabelForTests);
                StringAssert.Contains("导入图片", doc.Q<Label>("v2-inspector-apply-caption").text,
                    "Inspector action keeps its descriptive import label at native secondary button size.");
                Assert.AreEqual(DisplayStyle.None, doc.Q("v2-inspector-apply-row").style.display.value,
                    "Without a material preview the import CTA hides with the preview.");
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
                for (int i = 0; i < PickerDensityScale.Count; i++)
                    Assert.IsNotNull(Find(image, PickerCommandKind.SetDensity, i.ToString()),
                        "Image context menu must expose density stop " + i + ".");
                Assert.IsNull(Find(image, PickerCommandKind.SetDensity, PickerDensityScale.Count.ToString()),
                    "No density item may exist past the shared seven-stop scale.");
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
                PickerMenuItem densitySix = Find(fresh, PickerCommandKind.SetDensity, "6");
                Assert.AreEqual(PickerCommandResult.Executed, menu.ExecuteAsync(densitySix).GetAwaiter().GetResult().result);
                Assert.AreEqual(6, controller.Density, "The right-click menu reaches the new largest density stop.");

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
                Assert.IsTrue(ContainsLabel(primary, "导入图片"),
                    "Primary menu row keeps label in an independent label column.");
                Assert.AreEqual("Alpha Texture", f.Document.Q<Label>("v2-popup-title").text);
                Assert.IsFalse(f.Document.Q("v2-search-row").ClassListContains("is-hidden"));
                Assert.IsFalse(f.Document.Q("v2-menu-filter-row").ClassListContains("is-hidden"));
                Assert.IsTrue(f.Document.Q("v2-global-search-row").ClassListContains("is-hidden"));
                bool hasNativeSeparator = false;
                foreach (VisualElement child in popupItems.Children())
                    if (child.ClassListContains("v2-menu-separator")) hasNativeSeparator = true;
                Assert.IsTrue(hasNativeSeparator, "Native-style menu groups are separated by inset rules.");
                MethodInfo filter = typeof(PickerMinimalView).GetMethod("FilterRenderedMenu",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(filter);
                filter.Invoke(f.View, new object[] { "在 Eagle 中定位" });
                int visibleMenuRows = 0;
                foreach (VisualElement child in popupItems.Children())
                    if (child.style.display.value == DisplayStyle.Flex) visibleMenuRows++;
                Assert.AreEqual(1, visibleMenuRows, "The native-looking search row is a real local menu filter.");
                filter.Invoke(f.View, new object[] { string.Empty });
                f.View.ClosePopup();
                Assert.IsFalse(f.View.IsPopupOpen);
                MethodInfo arrangement = typeof(PickerMinimalView).GetMethod("ShowToolbarArrangementPanel",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(arrangement);
                arrangement.Invoke(f.View, null);
                Assert.IsTrue(f.Document.Q("v2-popup-panel").ClassListContains("is-layout"));
                Assert.IsTrue(f.Document.Q("v2-search-row").ClassListContains("is-hidden"),
                    "The canvas layout panel has no tree-menu search row, matching native form.");
                bool hasSwitch = false;
                foreach (VisualElement child in f.Document.Q("v2-popup-items").Children())
                    if (child.ClassListContains("v2-layout-toggle-row")) hasSwitch = true;
                Assert.IsTrue(hasSwitch, "Display preferences render as native-style labeled switch rows.");
                f.View.ClosePopup();

                // Execute a previously rendered primary item after the user
                // changed selection: stale context must stop it and show why.
                PickerMenuModel oldModel = f.View.CommandMenu.Build(PickerMenuSurface.Image, "a");
                PickerMenuItem oldPrimary = oldModel.items[0];
                yield return WaitFor(f.Controller.RequestSelectItemAsync("b"));
                yield return WaitFor(f.View.InvokeMenuItemAsync(oldPrimary));
                Assert.AreEqual("b", f.Controller.SelectedItemId);
                Assert.IsTrue(f.Document.Q<Label>("v2-notice-label").text.Contains("上下文已变化"),
                    "When a transient notice is shown it belongs inside the Inspector, never a bottom overlay bar.");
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
                service.Configure("temp-alpha-lib", root, false, false, true, false);
                string keyFast = service.GetKey(item);
                StringAssert.Contains("quality-fast", keyFast);
                Assert.AreNotEqual(keyOpaque, keyFast,
                    "Performance and quality modes must not share thumbnails or pending work.");
                // The Alpha channel transform ignores showTransparency, but its
                // key still distinguishes cache epochs by all display options.
                service.Configure("temp-alpha-lib", root, false, true, true, true);

                var demands = new List<ThumbnailDemand>
                {
                    new ThumbnailDemand { item = item, priority = ThumbnailPriority.Current }
                };
                service.SetDemands(demands);
                var completedField = typeof(ThumbnailService).GetField(
                    "_workerCompleted", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(completedField);
                var completed = (System.Collections.ICollection)completedField.GetValue(service);
                DateTime readyDeadline = DateTime.UtcNow.AddSeconds(15);
                while (completed.Count == 0 && DateTime.UtcNow < readyDeadline)
                {
                    service.Tick();
                    System.Threading.Thread.Sleep(5);
                    yield return null;
                }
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

        [UnityTest]
        public IEnumerator ThumbnailService_PerformanceModeDecodesBoundedTextureAndUploads()
        {
            string root = Path.Combine(Path.GetTempPath(), "EagleFastThumb_" + Guid.NewGuid().ToString("N"));
            string infoDir = Path.Combine(root, "images", "fast-item.info");
            Directory.CreateDirectory(infoDir);
            string pngPath = Path.Combine(infoDir, "FastProbe.png");
            Texture2D source = new Texture2D(512, 256, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[512 * 256];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32((byte)(i & 255), 130, 60, 255);
                source.SetPixels32(pixels);
                source.Apply(false, false);
                byte[] png = ImageConversion.EncodeToPNG(source);
                Assert.IsNotNull(png); Assert.Greater(png.Length, 16);
                File.WriteAllBytes(pngPath, png);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
            var item = new EagleItem
            {
                id = "fast-item", name = "FastProbe", ext = "png",
                size = new FileInfo(pngPath).Length, width = 512, height = 256,
                tags = new string[0], folders = new string[0], modificationTime = 10, lastModified = 10
            };
            var service = new ThumbnailService(new FreeImageDecoder());
            try
            {
                service.Configure("temp-fast-lib", root, false, true, false, false);
                string key = service.GetKey(item);
                StringAssert.Contains("quality-fast", key);
                service.SetDemands(new List<ThumbnailDemand>
                {
                    new ThumbnailDemand { item = item, priority = ThumbnailPriority.Current }
                });
                var completedField = typeof(ThumbnailService).GetField(
                    "_workerCompleted", BindingFlags.Instance | BindingFlags.NonPublic);
                var completed = (System.Collections.ICollection)completedField.GetValue(service);
                DateTime readyDeadline = DateTime.UtcNow.AddSeconds(15);
                while (completed.Count == 0 && DateTime.UtcNow < readyDeadline)
                {
                    service.Tick(); System.Threading.Thread.Sleep(5); yield return null;
                }
                Assert.IsTrue(completed.Count > 0, "Performance worker should finish decoding.");
                object outcome = null;
                foreach (object itemOutcome in (System.Collections.IEnumerable)completed) { outcome = itemOutcome; break; }
                Type outcomeType = outcome.GetType();
                Assert.IsTrue(string.IsNullOrEmpty((string)outcomeType.GetField("error").GetValue(outcome)),
                    "Performance mode must decode a real image, not return an error/blank texture.");
                int decodedWidth = (int)outcomeType.GetField("width").GetValue(outcome);
                int decodedHeight = (int)outcomeType.GetField("height").GetValue(outcome);
                Assert.LessOrEqual(decodedWidth, 256, "Performance mode bounds max decode dimension to 256.");
                Assert.AreEqual(256, decodedWidth);
                Assert.AreEqual(128, decodedHeight);
                byte[] rgba = (byte[])outcomeType.GetField("displayRgba").GetValue(outcome);
                Assert.AreEqual(decodedWidth * decodedHeight * 4, rgba.Length);
                service.Tick();
                Texture2D cached = service.GetCachedTexture(item);
                Assert.IsNotNull(cached, "Performance outcome must upload into the normal cache.");
                Assert.AreEqual(256, cached.width);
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

        private sealed class HeaderProbeScriptable : ScriptableObject
        {
            public HeaderProbeScriptable() { }
        }

        private sealed class HeaderProbeComponent : MonoBehaviour
        {
            public HeaderProbeComponent() { }
        }

        private sealed class MinimalPanelHostWindow : EditorWindow
        {
            public Fixture fixture;

            public MinimalPanelHostWindow() { }

            private void CreateGUI()
            {
                if (fixture == null)
                    return;
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                fixture.Document = new VisualElement();
                layout.CloneTree(fixture.Document);
                rootVisualElement.Add(fixture.Document);
                fixture.View = new PickerMinimalView(fixture.Controller, fixture.Document);
            }

            private void OnDisable()
            {
                if (fixture != null && fixture.View != null)
                {
                    fixture.View.Dispose();
                    fixture.View = null;
                }
            }
        }

        private static KeyDownEvent Key(KeyCode code)
        {
            var evt = new KeyDownEvent();
            PropertyInfo property = typeof(KeyDownEvent).GetProperty(
                "keyCode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null && property.CanWrite)
                property.SetValue(evt, code);
            else
            {
                FieldInfo field = typeof(KeyDownEvent).GetField(
                    "<keyCode>k__BackingField",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                    field.SetValue(evt, code);
            }
            return evt;
        }

        [UnityTest]
        public IEnumerator MinimalView_ModalKeyboardIsolationAndFocusReturn()
        {
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                f.Document = new VisualElement();
                layout.CloneTree(f.Document);
                f.View = new PickerMinimalView(f.Controller, f.Document);
                VisualElement root = f.Document.Q("workbench-root");
                VisualElement popupItems = f.Document.Q("v2-popup-items");
                TextField searchField = f.Document.Q<TextField>("v2-toolbar-search-input");
                Assert.IsNotNull(root);
                Assert.IsNotNull(popupItems);
                Assert.IsNotNull(searchField);

                EagleItem itemB = f.Controller.Result.Items[1];
                Task<bool> opening = f.View.OpenCardMenuForItemAsync(itemB, new Vector2(30f, 30f));
                yield return WaitFor(opening);
                Assert.IsTrue(opening.GetAwaiter().GetResult());
                Assert.IsTrue(f.View.IsPopupOpen);
                Assert.AreEqual("b", f.Controller.SelectedItemId);
                Assert.IsNotNull(f.View.FocusReturnTarget,
                    "Opening a menu remembers a background element for focus restoration.");

                // A stale/recycled background card target must not receive
                // Enter, Space or direction keys while the menu is open.
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.Return), root));
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.RightArrow), root));
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.Space), root));
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.DownArrow), root));
                Assert.AreEqual("b", f.Controller.SelectedItemId);
                Assert.IsFalse(f.Controller.IsApplying,
                    "Background keys must not start apply while the menu consumes input.");
                Assert.IsTrue(f.View.IsPopupOpen);

                // The same keys targeted inside the menu are left for the
                // Button/ScrollView controls to handle normally.
                Assert.IsFalse(f.View.HandleRootKeyDown(
                    Key(KeyCode.Return), popupItems));
                Assert.IsFalse(f.View.HandleRootKeyDown(
                    Key(KeyCode.DownArrow), popupItems));
                Assert.IsTrue(f.View.IsPopupOpen);

                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.Escape), popupItems));
                Assert.IsFalse(f.View.IsPopupOpen);
                Assert.IsNull(f.View.FocusReturnTarget,
                    "Closing consumes the saved restore target after attempting focus.");

                // Preview and search overlays use the same modal ownership.
                f.View.OpenPreview(false);
                Assert.IsTrue(f.View.IsPreviewOpen);
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.Return), root));
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.LeftArrow), root));
                Assert.IsFalse(f.View.HandleRootKeyDown(
                    Key(KeyCode.RightArrow),
                    f.Document.Q("v2-preview-overlay")));
                Assert.IsTrue(f.View.HandleRootKeyDown(
                    Key(KeyCode.Escape), root));
                Assert.IsFalse(f.View.IsPreviewOpen);
                Assert.IsFalse(f.Controller.IsApplying);
                Assert.AreEqual("b", f.Controller.SelectedItemId);

                f.View.ShowSearch();
                Assert.IsFalse(f.View.IsPopupOpen,
                    "Search focuses the inline top-bar field; it must not open a modal popup.");
                Assert.AreEqual("搜索", searchField.textEdition.placeholder,
                    "Inline search stays in the toolbar with EAGLE's 搜索 placeholder.");
                searchField.SendEvent(Key(KeyCode.Escape));
                Assert.IsFalse(f.View.IsPopupOpen);
                Assert.IsFalse(f.Controller.IsApplying);
                Assert.AreEqual("b", f.Controller.SelectedItemId);
            }
        }

        [Test]
        public void LegacyInspectorEntry_SuppressedOnlyForAllMaterialTargets()
        {
            Material material = new Material(Shader.Find("Sprites/Default"));
            var scope = new GameObject("eagle-header-scope-probe");
            Component component = scope.AddComponent<HeaderProbeComponent>();
            ScriptableObject scriptable = ScriptableObject.CreateInstance<HeaderProbeScriptable>();
            try
            {
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(false,
                    new UnityEngine.Object[] { material }), "Inactive adapter keeps old Material entry.");
                Assert.IsFalse(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { material }), "Active adapter replaces old row only for all Materials.");
                Assert.IsFalse(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { material, material }));
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { component }), "Component Inspector entry must not be suppressed.");
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { scriptable }), "ScriptableObject Inspector entry must not be suppressed.");
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { material, component }), "Mixed Material+Component row keeps entry.");
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { material, scriptable }), "Mixed Material+ScriptableObject row keeps entry.");
                Assert.IsTrue(EagleTexturePickerInspectorEntry.ShouldShowLegacyHeaderRow(true,
                    new UnityEngine.Object[] { material, null }), "Unknown/missing targets are outside candidate coverage.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(scriptable);
                UnityEngine.Object.DestroyImmediate(scope);
            }
        }

        private static MaterialHeaderCandidate FindCandidate(
            List<MaterialHeaderCandidate> candidates, string propertyName)
        {
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].propertyName == propertyName)
                    return candidates[i];
            return null;
        }

        [Test]
        public void MaterialHeaderCandidates_RevalidateMaterialSubsetAndShaderDrift()
        {
            Shader standardShader = Shader.Find("Standard");
            Shader spriteShader = Shader.Find("Sprites/Default");
            Assert.IsNotNull(standardShader, "Built-in Standard shader should be available in EditMode.");
            Assert.IsNotNull(spriteShader, "Built-in Sprites/Default shader should be available in EditMode.");
            Material standard = new Material(standardShader);
            Material sprite = new Material(spriteShader);
            try
            {
                string failure;
                UnityEngine.Object[] both = { standard, sprite };
                List<MaterialHeaderCandidate> candidates =
                    MaterialHeaderEntryAdapter.CollectMaterialCandidates(both, out failure);
                StringAssert.Contains(string.Empty, failure);
                MaterialHeaderCandidate main = FindCandidate(candidates, "_MainTex");
                MaterialHeaderCandidate bump = FindCandidate(candidates, "_BumpMap");
                Assert.IsNotNull(main, "Both shaders expose MainTex.");
                Assert.IsNotNull(bump, "Standard exposes BumpMap but Sprites/Default does not.");
                Assert.AreEqual(2, main.totalCount);
                Assert.AreEqual(2, main.applicableCount);
                Assert.IsFalse(main.label.Contains("适用"), "Fully applicable slot has no partial warning.");
                Assert.AreEqual(1, bump.applicableCount);
                Assert.AreEqual(2, bump.totalCount);
                StringAssert.Contains("适用 1/2 个材质", bump.label);

                // Exact optional target subset + binding object consistency.
                List<UnityEngine.Object> valid = MaterialHeaderEntryAdapter.SelectApplicableTargets(
                    both, "_BumpMap", out failure);
                Assert.AreEqual(string.Empty, failure);
                Assert.AreEqual(1, valid.Count);
                Assert.AreSame(standard, valid[0]);
                UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                    both, bump, out failure);
                Assert.IsNotNull(binding, failure);
                Assert.AreEqual(1, binding.objects.Length);
                Assert.AreSame(standard, binding.objects[0]);
                Assert.AreEqual("_BumpMap", binding.snapshot.materialPropertyName);
                StringAssert.Contains("1/2 个适用材质", binding.snapshot.label);
                Assert.AreEqual(1, binding.snapshot.objectNames.Length);

                // Live target destroyed: stale candidate list is not trusted;
                // the surviving Material alone is bound with explicit 1/2.
                Material extraStandard = new Material(standardShader);
                UnityEngine.Object[] three = { standard, extraStandard };
                List<MaterialHeaderCandidate> beforeDestroy =
                    MaterialHeaderEntryAdapter.CollectMaterialCandidates(three, out failure);
                MaterialHeaderCandidate originalBump = FindCandidate(beforeDestroy, "_BumpMap");
                Assert.IsNotNull(originalBump);
                Assert.AreEqual(2, originalBump.applicableCount);
                UnityEngine.Object.DestroyImmediate(extraStandard);
                UnityTargetBinding surviving = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                    three, originalBump, out failure);
                Assert.IsNotNull(surviving, failure);
                Assert.AreEqual(1, surviving.objects.Length);
                Assert.AreSame(standard, surviving.objects[0]);
                StringAssert.Contains("1/2 个适用材质", surviving.snapshot.label);

                // Shader replacement removes the property: rebinding fails
                // explicitly instead of constructing a stale Material target.
                standard.shader = spriteShader;
                List<UnityEngine.Object> none = MaterialHeaderEntryAdapter.SelectApplicableTargets(
                    new UnityEngine.Object[] { standard }, "_BumpMap", out failure);
                Assert.AreEqual(0, none.Count);
                StringAssert.Contains("已失效", failure);
                Assert.IsNull(MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                    new UnityEngine.Object[] { standard }, bump, out failure));
                StringAssert.Contains("未绑定", failure);

                // Restoring the shader makes the live slot applicable again.
                standard.shader = standardShader;
                List<UnityEngine.Object> restored = MaterialHeaderEntryAdapter.SelectApplicableTargets(
                    new UnityEngine.Object[] { standard }, "_BumpMap", out failure);
                Assert.AreEqual(1, restored.Count);
                Assert.AreEqual(string.Empty, failure);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(standard);
                UnityEngine.Object.DestroyImmediate(sprite);
            }
        }

        [UnityTest]
        public IEnumerator Controller_MaterialTargetDrift_DisablesAndReenablesApplyWithoutWriting()
        {
            using (Fixture f = CreateFixture(false, true))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                Button applyButton = f.Document.Q<Button>("apply-button");
                Assert.IsNotNull(applyButton);
                f.View.RefreshActionBarForTests();
                Shader standardShader = Shader.Find("Standard");
                Shader spriteShader = Shader.Find("Sprites/Default");
                Assert.IsNotNull(standardShader);
                Assert.IsNotNull(spriteShader);
                Material standard = new Material(standardShader);
                try
                {
                    string failure;
                    var candidate = new MaterialHeaderCandidate
                    {
                        propertyName = "_BumpMap", baseLabel = "Bump Map (_BumpMap)", label = "Bump Map (_BumpMap)"
                    };
                    UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                        new UnityEngine.Object[] { standard }, candidate, out failure);
                    Assert.IsNotNull(binding, failure);
                    f.Controller.SetTarget(binding);
                    Assert.AreEqual(string.Empty, f.Controller.GetApplyBlockedReason());
                    Assert.IsTrue(f.Controller.CanApply);
                    f.View.RefreshActionBarForTests();
                    Assert.IsTrue(applyButton.enabledSelf);
                    Assert.AreEqual("导入并应用", f.View.ApplyActionLabelForTests);
                    StringAssert.Contains("导入并应用", f.Document.Q<Label>("v2-inspector-apply-caption").text,
                        "Native secondary action shows the bound target label alongside its arrow.");
                    Assert.IsFalse(f.View.RefreshActionBarForTests(),
                        "Unchanged target state must not rewrite the action bar.");

                    standard.shader = spriteShader;
                    string blocked = f.Controller.GetApplyBlockedReason();
                    StringAssert.Contains("当前目标已失效", blocked);
                    StringAssert.Contains("_BumpMap", blocked);
                    Assert.IsFalse(f.Controller.CanApply);
                    Assert.IsTrue(f.View.RefreshActionBarForTests());
                    Assert.IsFalse(applyButton.enabledSelf,
                        "Actual action button must disable when the bound target drifts.");
                    StringAssert.Contains("当前目标已失效", applyButton.tooltip);
                    Assert.IsFalse(f.View.RefreshActionBarForTests(),
                        "Repeated polling with the same blocked reason is a no-op.");
                    yield return WaitFor(f.Controller.ApplySelectedAsync());
                    Assert.IsFalse(f.Controller.IsApplying);
                    Assert.IsNull(f.Controller.LastReceipt, "Invalid drifted target must not submit a write.");

                    standard.shader = standardShader;
                    Assert.AreEqual(string.Empty, f.Controller.GetApplyBlockedReason());
                    Assert.IsTrue(f.Controller.CanApply);
                    Assert.IsTrue(f.View.RefreshActionBarForTests());
                    Assert.IsTrue(applyButton.enabledSelf,
                        "Actual action button must re-enable after target recovery.");
                    Assert.AreEqual("导入并应用", f.View.ApplyActionLabelForTests);
                    Assert.AreEqual("导入并应用（Enter）", applyButton.tooltip);
                    Assert.IsFalse(f.View.RefreshActionBarForTests());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(standard);
                }
            }
        }

        [Test]
        public void MaterialHeaderAdapter_WaitsOnlyForNullListAndStopsOnPermanentFailure()
        {
            Type utility = typeof(EditorGUIUtility);
            Type delegateType = utility.GetNestedType("HeaderItemDelegate", BindingFlags.NonPublic);
            FieldInfo field = utility.GetField("s_EditorHeaderItemsMethods",
                BindingFlags.Static | BindingFlags.NonPublic);
            object original = field.GetValue(null);
            Func<string> originalProbe = MaterialHeaderEntryAdapter.VersionProbe;
            Type listType = typeof(List<>).MakeGenericType(delegateType);
            var synthetic = (IList)Activator.CreateInstance(listType);
            MethodInfo nativeMethod = typeof(MinimalV2UiTests).GetMethod(
                nameof(NativeHeaderItemStub), BindingFlags.Static | BindingFlags.NonPublic);
            Delegate native = Delegate.CreateDelegate(delegateType, nativeMethod);
            synthetic.Add(native);
            try
            {
                MaterialHeaderEntryAdapter.ResetForTests();
                // Permanent version mismatch: stop and do not retry automatically.
                MaterialHeaderEntryAdapter.VersionProbe = () => "2022.3.62f2c1";
                field.SetValue(null, synthetic);
                string reason;
                Assert.IsFalse(MaterialHeaderEntryAdapter.TryEnable(out reason));
                Assert.IsTrue(MaterialHeaderEntryAdapter.HasPermanentFailure);
                Assert.IsFalse(MaterialHeaderEntryAdapter.IsWaitingForNativeList);
                Assert.AreEqual(1, synthetic.Count, "Version mismatch never appends.");
                StringAssert.Contains("停用", MaterialHeaderEntryAdapter.Status);
                MaterialHeaderEntryAdapter.VersionProbe = () => "2023.1.20f1c1";
                Assert.IsFalse(MaterialHeaderEntryAdapter.TryEnable(out reason),
                    "Permanent failure must not retry just because environment later matches.");
                Assert.AreEqual(1, synthetic.Count, "Stopped adapter must not append on retry.");
                Assert.IsTrue(MaterialHeaderEntryAdapter.HasPermanentFailure);

                // Manual disable clears permanent latch for an explicit new attempt.
                MaterialHeaderEntryAdapter.Disable();
                Assert.IsFalse(MaterialHeaderEntryAdapter.HasPermanentFailure);
                field.SetValue(null, null);
                Assert.IsFalse(MaterialHeaderEntryAdapter.TryEnable(out reason));
                Assert.IsTrue(MaterialHeaderEntryAdapter.IsWaitingForNativeList);
                Assert.IsFalse(MaterialHeaderEntryAdapter.HasPermanentFailure);
                StringAssert.Contains("等待", reason);
                Assert.IsFalse(MaterialHeaderEntryAdapter.IsEnabled);

                // Only a ready native list resolves the wait; existing native
                // callbacks remain intact and only our delegate is appended.
                field.SetValue(null, synthetic);
                Assert.IsTrue(MaterialHeaderEntryAdapter.TryEnable(out reason), reason);
                Assert.AreEqual(2, synthetic.Count);
                Assert.IsTrue(ReferenceEquals(native, synthetic[0]));
                Assert.IsFalse(MaterialHeaderEntryAdapter.IsWaitingForNativeList);
                Assert.IsFalse(MaterialHeaderEntryAdapter.HasPermanentFailure);
            }
            finally
            {
                MaterialHeaderEntryAdapter.VersionProbe = originalProbe;
                MaterialHeaderEntryAdapter.ResetForTests();
                MaterialHeaderEntryAdapter.Disable();
                field.SetValue(null, original);
            }
        }

        [UnityTest]
        public IEnumerator RealPanel_KeyboardEventsDoNotReachBackgroundCardAndFocusRecovers()
        {
            if (string.Equals(SystemInfo.graphicsDeviceType.ToString(), "Null", StringComparison.Ordinal))
            {
                Assert.Ignore("Requires a graphics-enabled Editor panel; real panel tests run without -nographics.");
                yield break;
            }
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                MinimalPanelHostWindow window =
                    ScriptableObject.CreateInstance<MinimalPanelHostWindow>();
                window.fixture = f;
                window.titleContent = new GUIContent("EAGLE Panel Focus Probe");
                window.minSize = new Vector2(720f, 480f);
                window.position = new Rect(80f, 80f, 920f, 620f);
                window.Show();
                window.Focus();
                try
                {
                    for (int i = 0; i < 80 &&
                         (f.View == null || f.Document == null ||
                          f.Document.Q("workbench-root") == null ||
                          f.Document.Q("workbench-root").panel == null ||
                          f.View.GridForTests.GetCardElement("a") == null); i++)
                        yield return null;
                    Assert.IsNotNull(f.View);
                    VisualElement root = f.Document.Q("workbench-root");
                    Assert.IsNotNull(root);
                    Assert.IsNotNull(root.panel, "EditorWindow.Show in graphics batch mode must attach a real UI Toolkit panel.");
                    JustifiedGridWallView grid = f.View.GridForTests;
                    VisualElement cardA = grid.GetCardElement("a");
                    Assert.IsNotNull(cardA, "Visible grid card should exist in the real panel.");
                    Assert.IsNotNull(cardA.panel);
                    cardA.Focus();
                    Assert.AreSame(cardA, root.focusController.focusedElement,
                        "Card focus in the real panel should become the focus controller target.");

                    EagleItem itemB = f.Controller.Result.Items[1];
                    Task<bool> opening = f.View.OpenCardMenuForItemAsync(itemB, new Vector2(24f, 24f));
                    yield return WaitFor(opening);
                    Assert.IsTrue(opening.GetAwaiter().GetResult());
                    Assert.IsTrue(f.View.IsPopupOpen);
                    VisualElement popupItems = f.Document.Q("v2-popup-items");
                    Assert.IsNotNull(popupItems);
                    Assert.IsTrue(popupItems.childCount > 0);
                    Assert.AreSame(popupItems[0], root.focusController.focusedElement,
                        "Opening the shared menu should move focus to its first usable item.");

                    VisualElement cardB = grid.GetCardElement("b");
                    Assert.IsNotNull(cardB);
                    Assert.IsNotNull(cardB.panel);
                    bool cardReceived = false;
                    EventCallback<KeyDownEvent> cardProbe = evt => cardReceived = true;
                    cardB.RegisterCallback(cardProbe);
                    cardB.SendEvent(Key(KeyCode.Return));
                    cardB.SendEvent(Key(KeyCode.RightArrow));
                    yield return null;
                    Assert.IsFalse(cardReceived,
                        "Root TrickleDown isolation must stop background card key events before the card callback.");
                    Assert.IsTrue(f.View.IsPopupOpen);
                    Assert.AreEqual("b", f.Controller.SelectedItemId);
                    Assert.IsFalse(f.Controller.IsApplying,
                        "A real-background Enter event must not trigger apply while the menu is open.");
                    cardB.UnregisterCallback(cardProbe);

                    Button firstMenuButton = popupItems[0] as Button;
                    Assert.IsNotNull(firstMenuButton);
                    firstMenuButton.SendEvent(Key(KeyCode.DownArrow));
                    yield return null;
                    Assert.IsTrue(f.View.IsPopupOpen);
                    Assert.IsTrue(popupItems.childCount > 1);
                    Button expectedNextMenuButton = null;
                    for (int i = 1; i < popupItems.childCount; i++)
                        if (popupItems[i] is Button nextButton && nextButton.enabledSelf)
                        {
                            expectedNextMenuButton = nextButton;
                            break;
                        }
                    Assert.IsNotNull(expectedNextMenuButton);
                    Assert.AreSame(expectedNextMenuButton, root.focusController.focusedElement,
                        "Menu-internal DownArrow navigates independently of the background.");

                    popupItems.SendEvent(Key(KeyCode.Escape));
                    for (int i = 0; i < 30 && f.View.LastRestoredFocusTarget == null; i++)
                        yield return null;
                    Assert.IsFalse(f.View.IsPopupOpen);
                    Assert.AreSame(cardB, f.View.LastRestoredFocusTarget,
                        "Closing the menu should restore the attached current card. " +
                        f.View.LastRestoreDiagnostic + ";returnedItem=" + f.View.FocusReturnItemId);
                    Assert.IsFalse(f.View.LastRestoreFellBack);
                    Assert.AreSame(cardB, root.focusController.focusedElement);

                    // Search/layout rebuild replaces the row pool's card DOM.
                    // Closing search must reacquire the current attached card.
                    cardB.Focus();
                    f.View.ShowSearch();
                    Assert.IsFalse(f.View.IsPopupOpen);
                    TextField searchField = f.Document.Q<TextField>("v2-toolbar-search-input");
                    Assert.IsNotNull(searchField);
                    Assert.AreEqual("搜索", searchField.textEdition.placeholder);
                    f.Controller.SetSearchText("Beta");
                    f.Controller.CommitSearchNow();
                    VisualElement newCard = null;
                    for (int i = 0; i < 100; i++)
                    {
                        yield return null;
                        VisualElement current = grid.GetCardElement("b");
                        if (f.Controller.Result != null && f.Controller.Result.TotalCount == 1 &&
                            current != null && !ReferenceEquals(current, cardB) && current.panel != null)
                        {
                            newCard = current;
                            break;
                        }
                    }
                    Assert.IsNotNull(newCard, "Search rebuild should create a fresh current card for the selected item.");
                    Assert.IsNotNull(newCard.panel);
                    Assert.AreNotSame(cardB, newCard);
                    searchField.SendEvent(Key(KeyCode.Escape));
                    for (int i = 0; i < 30 && f.View.LastRestoredFocusTarget == null; i++)
                        yield return null;
                    Assert.IsFalse(f.View.IsPopupOpen);
                    Assert.AreSame(newCard, f.View.LastRestoredFocusTarget,
                        "Detached remembered card must be replaced by the current attached card. " +
                        f.View.LastRestoreDiagnostic + ";pending=" + f.View.HasPendingFocusRestore);
                    Assert.IsFalse(f.View.LastRestoreFellBack);
                    Assert.AreSame(newCard, root.focusController.focusedElement);

                    // When search removes the selected item entirely there is
                    // no valid card to restore; fall back explicitly to root.
                    newCard.Focus();
                    f.View.ShowSearch();
                    f.Controller.SetSearchText("Alpha");
                    f.Controller.CommitSearchNow();
                    bool cleared = false;
                    for (int i = 0; i < 100; i++)
                    {
                        yield return null;
                        if (f.Controller.SelectedItem == null && grid.GetCardElement("b") == null &&
                            grid.GetCardElement("a") != null)
                        {
                            cleared = true;
                            break;
                        }
                    }
                    Assert.IsTrue(cleared, "Search Alpha should drop selected b and rebuild the wall with a.");
                    searchField.SendEvent(Key(KeyCode.Escape));
                    for (int i = 0; i < 30 && f.View.LastRestoredFocusTarget == null; i++)
                        yield return null;
                    Assert.IsFalse(f.View.IsPopupOpen);
                    Assert.AreSame(root, f.View.LastRestoredFocusTarget,
                        "With no current card the restore must explicitly fall back to root.");
                    Assert.IsTrue(f.View.LastRestoreFellBack);
                    Assert.AreSame(root, root.focusController.focusedElement);
                    Assert.IsTrue(root.focusable);
                }
                finally
                {
                    window.Close();
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator RealPanel_TargetDriftRefreshesActualButtonWithoutRebuildingWall()
        {
            if (string.Equals(SystemInfo.graphicsDeviceType.ToString(), "Null", StringComparison.Ordinal))
            {
                Assert.Ignore("Requires a graphics-enabled Editor panel; real panel tests run without -nographics.");
                yield break;
            }
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("b"));
                MinimalPanelHostWindow window =
                    ScriptableObject.CreateInstance<MinimalPanelHostWindow>();
                window.fixture = f;
                window.position = new Rect(100f, 100f, 920f, 620f);
                window.Show();
                window.Focus();
                Shader standardShader = Shader.Find("Standard");
                Shader spriteShader = Shader.Find("Sprites/Default");
                Material standard = new Material(standardShader);
                try
                {
                    for (int i = 0; i < 80 &&
                         (f.View == null || f.View.GridForTests.GetCardElement("b") == null ||
                          f.View.GridForTests.GetCardElement("b").panel == null); i++)
                        yield return null;
                    Assert.IsNotNull(f.View);
                    Assert.IsNotNull(standardShader);
                    Assert.IsNotNull(spriteShader);
                    JustifiedGridWallView grid = f.View.GridForTests;
                    VisualElement cardBefore = grid.GetCardElement("b");
                    Assert.IsNotNull(cardBefore);
                    Assert.IsNotNull(cardBefore.panel);
                    int rowsBefore = grid.ActiveRowCount;
                    Button applyButton = f.Document.Q<Button>("apply-button");
                    Assert.IsNotNull(applyButton);

                    string failure;
                    var candidate = new MaterialHeaderCandidate
                    {
                        propertyName = "_BumpMap", baseLabel = "Bump Map (_BumpMap)", label = "Bump Map (_BumpMap)"
                    };
                    UnityTargetBinding binding = MaterialHeaderEntryAdapter.CreateMaterialHeaderBinding(
                        new UnityEngine.Object[] { standard }, candidate, out failure);
                    Assert.IsNotNull(binding, failure);
                    f.Controller.SetTarget(binding);
                    yield return null;
                    f.View.RefreshActionBarForTests();
                    Assert.IsTrue(applyButton.enabledSelf);
                    Assert.AreEqual("导入并应用", f.View.ApplyActionLabelForTests);
                    Assert.IsFalse(f.View.RefreshActionBarForTests(),
                        "Repeated poll with unchanged apply state must not rewrite the button.");

                    standard.shader = spriteShader;
                    Assert.IsTrue(f.View.RefreshActionBarForTests());
                    Assert.IsFalse(applyButton.enabledSelf,
                        "Actual button must disable immediately after target validation drift.");
                    StringAssert.Contains("当前目标已失效", applyButton.tooltip);
                    Assert.IsFalse(f.View.RefreshActionBarForTests());
                    yield return null;
                    Assert.AreSame(cardBefore, grid.GetCardElement("b"),
                        "Action-bar validation refresh must not rebuild the wall.");
                    Assert.AreEqual(rowsBefore, grid.ActiveRowCount);

                    standard.shader = standardShader;
                    Assert.IsTrue(f.View.RefreshActionBarForTests());
                    Assert.IsTrue(applyButton.enabledSelf);
                    Assert.AreEqual("导入并应用（Enter）", applyButton.tooltip);
                    Assert.IsFalse(f.View.RefreshActionBarForTests());

                    // External drift without controller Changed must also be
                    // picked up by the editor update hook.
                    standard.shader = spriteShader;
                    yield return null;
                    yield return null;
                    Assert.IsFalse(applyButton.enabledSelf,
                        "Per-editor update should refresh the action bar when external target state changes.");
                    Assert.AreSame(cardBefore, grid.GetCardElement("b"));
                    standard.shader = standardShader;
                    yield return null;
                    yield return null;
                    Assert.IsTrue(applyButton.enabledSelf,
                        "Restoring the external target should re-enable the actual button.");
                    Assert.AreSame(cardBefore, grid.GetCardElement("b"));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(standard);
                    window.Close();
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator RealPanel_JustifiedWallUsesRatiosVirtualizesNearestRowSelectionAndKeepsAnchorOnResize()
        {
            if (string.Equals(SystemInfo.graphicsDeviceType.ToString(), "Null", StringComparison.Ordinal))
            {
                Assert.Ignore("Requires a graphics-enabled EditorWindow panel.");
                yield break;
            }
            using (Fixture f = CreateFixture(false, false))
            {
                int[,] ratios =
                {
                    { 50, 200 }, { 100, 200 }, { 200, 200 }, { 400, 200 }, { 800, 200 },
                    { 1, 32 }, { 32, 1 }, { 0, 100 }
                };
                var ratioItems = new List<EagleItem>();
                for (int i = 0; i < 88; i++)
                {
                    int r = i % 8;
                    ratioItems.Add(Item("j" + i.ToString("00"), "Justified " + i, ratios[r, 0], ratios[r, 1]));
                }
                f.Gateway.Items = ratioItems.ToArray();
                yield return WaitFor(f.Controller.InitializeAsync());
                MinimalPanelHostWindow window = ScriptableObject.CreateInstance<MinimalPanelHostWindow>();
                window.fixture = f;
                window.position = new Rect(90f, 70f, 940f, 650f);
                window.Show();
                window.Focus();
                window.position = new Rect(90f, 70f, 940f, 650f);
                window.Repaint();
                try
                {
                    for (int i = 0; i < 100 && (f.View == null || f.View.GridForTests.LayoutMetrics.Rows.Count == 0 ||
                         f.View.GridForTests.GetCardElement("j00") == null ||
                         f.View.GridForTests.GetCardElement("j00").panel == null); i++)
                        yield return null;
                    Assert.IsNotNull(f.View);
                    JustifiedGridWallView grid = f.View.GridForTests;
                    IReadOnlyList<EagleItem> ordered = f.Controller.Result.Items;
                    Assert.AreEqual(ratioItems.Count, ordered.Count);
                    float lastRowWidth = -1f;
                    int stableFrames = 0;
                    for (int i = 0; i < 80 && stableFrames < 4; i++)
                    {
                        yield return null;
                        float currentWidth = grid.RowWidth;
                        if (currentWidth > 0f && Mathf.Abs(currentWidth - lastRowWidth) < 0.01f &&
                            grid.GetCardElement("j00") != null)
                            stableFrames++;
                        else
                            stableFrames = 0;
                        lastRowWidth = currentWidth;
                    }
                    JustifiedGridMetrics metrics = grid.LayoutMetrics;
                    Assert.Greater(metrics.Rows.Count, 5);
                    Assert.Greater(grid.ActiveRowCount, 0);
                    Assert.Less(grid.ActiveRowCount, metrics.Rows.Count, "Only visible + prefetch rows are instantiated.");
                    Assert.Less(grid.ActiveCardCount, ratioItems.Count, "Wall must be virtualized, not 88 cards.");
                    Assert.IsTrue(ratioItems.Count > grid.ActiveCardCount);

                    // Native bottom-left filter: 220x28 frame at x10, with a
                    // 28px icon slot painting its 14x12 funnel at 1:1, then
                    // the caption beginning at x41 (one pixel optical overlap after slot).
                    VisualElement filterTree = grid.GetCardElement("j00").panel.visualTree;
                    VisualElement filterRow = filterTree.Q("v2-rail-filter-row");
                    VisualElement filterIcon = filterTree.Q("v2-rail-filter-icon");
                    Label filterCaption = filterTree.Q<Label>("v2-rail-filter-caption");
                    Assert.IsNotNull(filterRow);
                    Assert.IsNotNull(filterIcon);
                    Assert.IsNotNull(filterCaption);
                    Assert.AreEqual(220f, filterRow.worldBound.width, 0.75f,
                        "Native filter frame is 220px wide inside the 239px rail (actual " + filterRow.worldBound.width + ").");
                    Assert.AreEqual(28f, filterRow.worldBound.height, 0.75f);
                    Assert.AreEqual(9f, filterRow.worldBound.xMin - filterRow.parent.worldBound.xMin, 0.75f,
                        "The rail's one-pixel outer frame is added to 9px margin, placing the native filter at x10.");
                    Assert.AreEqual(28f, filterIcon.worldBound.width, 0.5f,
                        "The 28px density texture must occupy a 28px slot, not be shrunk to 16px.");
                    Assert.AreEqual(28f, filterIcon.worldBound.height, 0.5f);
                    Assert.AreEqual(-1f, filterCaption.worldBound.xMin - filterIcon.worldBound.xMax, 0.75f,
                        "One pixel optical overlap places the caption glyph left edge at the native x41.");

                    // Real UI elements use exact layout geometry from the pure module.
                    JustifiedGridRow firstVisible = metrics.Rows[grid.LayoutMetrics.FindFirstVisibleRow(grid.ScrollView.scrollOffset.y)];
                    for (int i = firstVisible.StartIndex; i <= firstVisible.EndIndex; i++)
                    {
                        VisualElement card = grid.GetCardElement(ordered[i].id);
                        Assert.IsNotNull(card, "Visible item " + i + " must be bound.");
                        Assert.AreEqual(metrics.ItemWidth(i), card.style.width.value.value, 0.05f,
                            "i=" + i + " row=" + firstVisible.Index + " rowHeight=" + firstVisible.Height +
                            " available=" + metrics.AvailableWidth + " density=" + f.Controller.Density +
                            " resolved=" + card.resolvedStyle.width);
                        Assert.AreEqual(Position.Absolute, card.style.position.value);
                        Assert.AreEqual(metrics.ItemLeft(i), card.style.left.value.value, 0.05f,
                            "The bound card must use the justified item's gap-inclusive left edge.");
                        Assert.AreEqual(firstVisible.Height + metrics.LabelBandHeight, card.style.height.value.value, 0.05f,
                            "Card height = justified image row + Eagle filename/dimensions strip.");
                        Image image = card.Q<Image>();
                        Assert.IsNotNull(image);
                        Assert.AreEqual(ScaleMode.ScaleToFit, image.scaleMode, "No stretch/crop; ScaleToFit preserves pixels.");
                        Assert.AreEqual(2, card.childCount, "Card contains image frame plus metadata strip.");
                        VisualElement frame = card[0];
                        Assert.IsTrue(frame.ClassListContains("texture-card-frame"));
                        Assert.AreEqual(3, frame.childCount,
                            "Image frame contains thumbnail host, 1px boundary overlay and independent selection overlay.");
                        Assert.IsTrue(frame[0].ClassListContains("texture-card-thumb"));
                        Assert.IsTrue(frame[1].ClassListContains("texture-card-boundary"));
                        Assert.IsTrue(frame[2].ClassListContains("texture-card-selection"));
                        Assert.IsTrue(card[1].ClassListContains("texture-card-meta"));
                        Label badge = frame.Q<Label>("texture-card-format");
                        Label fileName = card.Q<Label>("texture-card-filename");
                        Label dimensions = card.Q<Label>("texture-card-dimensions");
                        Assert.IsNotNull(badge); Assert.IsNotNull(fileName); Assert.IsNotNull(dimensions);
                        Assert.AreEqual(JustifiedGridWallView.FormatCardBadge(ordered[i]), badge.text);
                        Assert.AreEqual(JustifiedGridWallView.FormatCardFileName(ordered[i]), fileName.text);
                        Assert.AreEqual(JustifiedGridWallView.FormatCardDimensions(ordered[i]), dimensions.text);
                        float physicalPixel = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                        Assert.AreEqual(physicalPixel, frame[1].style.borderLeftWidth.value, 0.0001f);
                        Assert.AreEqual(physicalPixel, frame[1].style.borderTopWidth.value, 0.0001f);
                        Assert.AreEqual(physicalPixel * 2f, frame[2].style.borderLeftWidth.value, 0.0001f,
                            "Native selected ring is 2 physical pixels wide, not the old 1px inner line.");
                        Assert.AreEqual(-physicalPixel * 3f, frame[2].style.left.value.value, 0.0001f);
                        Assert.AreEqual(-physicalPixel * 3f, frame[2].style.top.value.value, 0.0001f);
                        Rect cardWorld = card.worldBound;
                        Rect frameWorld = frame.worldBound;
                        Rect boundaryWorld = frame[1].worldBound;
                        Rect selectionWorld = frame[2].worldBound;
                        Assert.AreEqual(frameWorld.xMin - physicalPixel * 3f, selectionWorld.xMin, 0.05f,
                            "Selected ring starts outside the normal frame with a 1px dark separation.");
                        Assert.AreEqual(frameWorld.yMin - physicalPixel * 3f, selectionWorld.yMin, 0.05f);
                        Assert.AreEqual(frameWorld.xMax + physicalPixel * 3f, selectionWorld.xMax, 0.05f);
                        Assert.AreEqual(frameWorld.yMax + physicalPixel * 3f, selectionWorld.yMax, 0.05f,
                            "Native 2px blue ring is outside the frame, not over the existing hairline.");
                        Assert.AreEqual(frameWorld.xMax, boundaryWorld.xMax, 0.05f,
                            "Independent preview border stays inside the frame and never consumes the 8px gap.");
                        Assert.AreEqual(frameWorld.yMax, boundaryWorld.yMax, 0.05f,
                            "Independent preview border stays inside the frame bottom.");
                        Assert.Greater(cardWorld.yMax, frameWorld.yMax, "Metadata strip lies below the image frame.");
                        if (i < firstVisible.EndIndex)
                        {
                            VisualElement nextCard = grid.GetCardElement(ordered[i + 1].id);
                            Assert.IsNotNull(nextCard);
                            Assert.AreEqual(8f, nextCard.worldBound.xMin - cardWorld.xMax, 0.75f,
                                "Real bound card elements must leave the native 8px horizontal preview gap.");
                        }
                    }
                    Assert.AreEqual(64f, metrics.LabelBandHeight,
                        "Native Eagle uses a 64px filename/dimensions band between preview row frames.");
                    if (firstVisible.Index + 1 < metrics.Rows.Count)
                    {
                        JustifiedGridRow nextVisible = metrics.Rows[firstVisible.Index + 1];
                        VisualElement rowA = grid.GetCardElement(ordered[firstVisible.StartIndex].id);
                        VisualElement rowB = grid.GetCardElement(ordered[nextVisible.StartIndex].id);
                        Assert.IsNotNull(rowA); Assert.IsNotNull(rowB);
                        Assert.AreEqual(64f, rowB[0].worldBound.yMin - rowA[0].worldBound.yMax, 0.75f,
                            "Real frame-to-frame vertical gap matches the native metadata band.");
                    }
                    // Ratios from real item dimensions: 1:4, 1:2, 1:1, 2:1, 4:1 in the first sequence.
                    for (int i = 0; i < 5; i++)
                    {
                        int row = metrics.RowForItem(i);
                        float expectedAspect = (float)ordered[i].width / ordered[i].height;
                        float aspectTolerance = (1f + expectedAspect) /
                            Mathf.Max(1f, metrics.Rows[row].Height) + 0.002f;
                        Assert.AreEqual((float)ordered[i].width / ordered[i].height,
                            metrics.ItemWidth(i) / metrics.Rows[row].Height, aspectTolerance,
                            "Pixel-snapped cell aspect must stay within one physical pixel of source ratio for item " + i);
                    }
                    Assert.IsTrue(metrics.IsExtreme(5), "item " + ordered[5].id);
                    Assert.IsTrue(metrics.IsExtreme(6), "item " + ordered[6].id);
                    Assert.IsTrue(metrics.IsInvalid(7), "item " + ordered[7].id);

                    // RGB/A switch does not rebuild layout geometry or cards.
                    JustifiedGridMetrics beforeChannel = grid.LayoutMetrics;
                    VisualElement cardBeforeChannel = grid.GetCardElement("j00");
                    f.Controller.SetPreviewChannel(PreviewChannel.Alpha);
                    yield return null;
                    yield return null;
                    Assert.AreSame(beforeChannel, grid.LayoutMetrics, "RGB/A channel switch must not recompute justified layout.");
                    Assert.AreSame(cardBeforeChannel, grid.GetCardElement("j00"));
                    f.Controller.SetPreviewChannel(PreviewChannel.Rgb);
                    yield return null;
                    Assert.AreSame(beforeChannel, grid.LayoutMetrics);

                    // Quality/performance mode changes the thumbnail cache key.
                    // Bound cards must be rebuilt so they subscribe to the new key
                    // instead of holding destroyed textures from the old cache epoch.
                    VisualElement cardBeforeQuality = grid.GetCardElement("j00");
                    bool originalQuality = f.Controller.Preferences.thumbnailQuality;
                    f.Controller.SetThumbnailQuality(!originalQuality);
                    for (int i = 0; i < 12 && ReferenceEquals(cardBeforeQuality, grid.GetCardElement("j00")); i++)
                        yield return null;
                    Assert.IsNotNull(grid.GetCardElement("j00"));
                    Assert.AreNotSame(cardBeforeQuality, grid.GetCardElement("j00"),
                        "Thumbnail quality mode must rebuild cards on the new cache key before thumbnails arrive.");
                    f.Controller.SetThumbnailQuality(originalQuality);
                    for (int i = 0; i < 12; i++) yield return null;
                    Assert.IsNotNull(grid.GetCardElement("j00"));

                    // Scroll far down. Binary visible lookup keeps bound cards small
                    // and scrolls the anchor to a row deep in the result.
                    metrics = grid.LayoutMetrics;
                    float scrollTarget = metrics.TotalHeight * 0.62f;
                    grid.ScrollView.scrollOffset = new Vector2(0f, scrollTarget);
                    for (int i = 0; i < 8; i++) yield return null;
                    int firstRowBeforeResize = metrics.FindFirstVisibleRow(grid.ScrollView.scrollOffset.y);
                    Assert.Greater(firstRowBeforeResize, 2);
                    string anchorId = ordered[metrics.Rows[firstRowBeforeResize].StartIndex].id;
                    float oldScrollY = grid.ScrollView.scrollOffset.y;
                    float oldAnchorTop = metrics.Rows[firstRowBeforeResize].Top;
                    float oldAnchorHeight = metrics.Rows[firstRowBeforeResize].Height;
                    Assert.IsTrue(grid.ActiveCardCount < ratioItems.Count);
                    Assert.IsNull(grid.GetCardElement("j00"), "Top rows should be released after deep scroll.");
                    int cardsBefore = grid.ActiveCardCount;

                    // Resize: coalesced Tick rebuild uses real width; the item ID
                    // anchor remains the first visible item's row after reflow.
                    window.position = new Rect(90f, 70f, 760f, 650f);
                    window.Repaint();
                    float oldAvailable = metrics.AvailableWidth;
                    for (int i = 0; i < 120 && Mathf.Abs(grid.RowWidth - oldAvailable) < 1f; i++)
                        yield return null;
                    Assert.Less(grid.RowWidth, oldAvailable,
                        "Window resize must recompute available width. old=" + oldAvailable +
                        " new=" + grid.RowWidth + " windowWidth=" + window.position.width);
                    float settledWidth = -1f;
                    float settledScroll = -1f;
                    int settledFrames = 0;
                    for (int i = 0; i < 100 && settledFrames < 5; i++)
                    {
                        yield return null;
                        float w = grid.RowWidth;
                        float scrollNow = grid.ScrollView.scrollOffset.y;
                        if (Mathf.Abs(w - settledWidth) < 0.01f && Mathf.Abs(scrollNow - settledScroll) < 0.01f)
                            settledFrames++;
                        else
                            settledFrames = 0;
                        settledWidth = w;
                        settledScroll = scrollNow;
                    }
                    metrics = grid.LayoutMetrics;
                    int firstAfter = metrics.FindFirstVisibleRow(grid.ScrollView.scrollOffset.y);
                    int anchorIndex = grid.FindItemIndex(anchorId);
                    int anchorRow = metrics.RowForItem(anchorIndex);
                    Assert.GreaterOrEqual(anchorRow, 0);
                    JustifiedGridRow anchorGeometry = metrics.Rows[anchorRow];
                    float oldOffset = Mathf.Clamp(oldScrollY - oldAnchorTop, 0f, Mathf.Max(0f, oldAnchorHeight));
                    float newViewport = grid.ScrollView.resolvedStyle.height;
                    float maxScroll = Mathf.Max(0f, metrics.TotalHeight - newViewport);
                    float desiredScroll = Mathf.Min(maxScroll,
                        anchorGeometry.Top + Mathf.Clamp(oldOffset, 0f, Mathf.Max(0f, anchorGeometry.Height - 0.5f)));
                    Assert.AreEqual(desiredScroll, grid.ScrollView.scrollOffset.y, 0.75f,
                        "Resize must anchor the item's row in the reflowed layout (clamped at max scroll).");
                    Assert.IsTrue(anchorGeometry.Bottom > grid.ScrollView.scrollOffset.y &&
                                  anchorGeometry.Top < grid.ScrollView.scrollOffset.y + newViewport,
                        "Anchored item row must remain visible after resize.");
                    Assert.IsNotNull(grid.GetCardElement(anchorId),
                        "Anchored item stays in the active/prefetch card window.");
                    Assert.LessOrEqual(firstAfter, anchorRow);
                    Assert.Less(grid.ActiveCardCount, ratioItems.Count);
                    Assert.Less(grid.ActiveCardCount, ratioItems.Count - 8,
                        "Virtualization must keep a bounded working set after resize.");
                    VisualElement resizedRoot = f.Document.Q("workbench-root");
                    Assert.AreEqual(239f, resizedRoot.Q("v2-left-rail").resolvedStyle.width, 0.75f,
                        "Resizing the workbench keeps native rail dimensions instead of crushing semantic navigation.");
                    Assert.AreEqual(239f, resizedRoot.Q("v2-inspector-rail").resolvedStyle.width, 0.75f,
                        "The persistent Inspector keeps its native semantic width through resize.");
                    Assert.IsNull(resizedRoot.Q("v2-bottom-bar"),
                        "No bottom bar may appear at a smaller interactive window size.");
                    VisualElement resizedInspector = resizedRoot.Q("v2-inspector-content");
                    Button resizedApply = resizedRoot.Q<Button>("apply-button");
                    VisualElement resizedApplyRow = resizedRoot.Q("v2-inspector-apply-row");
                    Assert.IsTrue(ReferenceEquals(resizedApply.parent, resizedApplyRow));
                    Assert.IsTrue(ReferenceEquals(resizedApplyRow.parent, resizedInspector),
                        "Import CTA stays under the right preview through interactive resize.");
                    Assert.AreEqual(DisplayStyle.None, resizedApplyRow.style.display.value,
                        "Without a selected preview the import CTA stays hidden with that preview.");
                    Assert.IsTrue(ReferenceEquals(resizedRoot.Q("v2-notice-label").parent, resizedInspector));

                    // Real Up/Down row navigation chooses nearest horizontal center.
                    grid.ScrollView.scrollOffset = Vector2.zero;
                    EagleItem selectedStart = ordered[2];
                    yield return WaitFor(f.Controller.RequestSelectItemAsync(selectedStart.id));
                    for (int i = 0; i < 5; i++) yield return null;
                    Assert.AreEqual(selectedStart.id, f.Controller.SelectedItemId);
                    Assert.AreEqual(DisplayStyle.Flex, resizedApplyRow.style.display.value,
                        "Selecting a material after resize reveals the import CTA under the Inspector preview.");
                    Assert.Greater(resizedApplyRow.resolvedStyle.width, 150f,
                        "Inspector import CTA spans the persistent Inspector width after resize.");
                    int currentIndex = grid.FindItemIndex(selectedStart.id);
                    int currentRow = metrics.RowForItem(currentIndex);
                    int targetRow = Mathf.Min(metrics.Rows.Count - 1, currentRow + 1);
                    int expectedIndex = metrics.NearestIndexInRow(targetRow, metrics.ItemCenterX(currentIndex));
                    VisualElement currentCard = grid.GetCardElement(selectedStart.id);
                    Assert.IsNotNull(currentCard);
                    Assert.IsNotNull(currentCard.panel);
                    currentCard.Focus();
                    VisualElement root = f.Document.Q("workbench-root");
                    Assert.AreSame(currentCard, root.focusController.focusedElement);
                    currentCard.SendEvent(Key(KeyCode.DownArrow));
                    for (int i = 0; i < 40 && f.Controller.SelectedItemId != ordered[expectedIndex].id; i++)
                        yield return null;
                    Assert.AreEqual(ordered[expectedIndex].id, f.Controller.SelectedItemId,
                        "DownArrow selects the nearest horizontal center in the adjacent row.");
                    yield return null;
                    Assert.AreSame(grid.GetCardElement(ordered[expectedIndex].id),
                        root.focusController.focusedElement,
                        "Keyboard row move keeps the new current card focused after async selection.");
                }
                finally
                {
                    window.Close();
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MinimalView_ToolbarFolderHistoryBackAndForwardAreFunctional()
        {
            using (Fixture f = CreateFixture(false, true))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                f.Controller.SelectFolder("water");
                yield return null;
                yield return null;
                f.Controller.SelectFolder("fluid");
                yield return null;
                yield return null;
                Button back = f.Document.Q<Button>("v2-toolbar-back");
                Button forward = f.Document.Q<Button>("v2-toolbar-forward");
                Assert.IsNotNull(back); Assert.IsNotNull(forward);
                Assert.IsTrue(back.enabledSelf, "Visited folders enable the back arrow.");
                Assert.IsFalse(forward.enabledSelf, "At the newest history entry forward is disabled.");
                System.Reflection.MethodInfo navigate = typeof(PickerMinimalView).GetMethod(
                    "NavigateFolderHistory", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(navigate);
                navigate.Invoke(f.View, new object[] { -1 });
                yield return null;
                Assert.AreEqual("water", f.Controller.FolderId, "Back restores the previous real folder.");
                Assert.IsTrue(forward.enabledSelf, "Back makes forward available.");
                navigate.Invoke(f.View, new object[] { 1 });
                yield return null;
                Assert.AreEqual("fluid", f.Controller.FolderId, "Forward restores the next folder.");
                Assert.IsFalse(forward.enabledSelf);
            }
        }

        [UnityTest]
        public IEnumerator SharedCommandMenu_ImageTreeIsCollapsedAndFormatFilterUsesRealValues()
        {
            using (Fixture f = CreateFixture(false, true))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                yield return WaitFor(f.Controller.RequestSelectItemAsync("a"));
                PickerMenuModel image = f.View.CommandMenu.Build(PickerMenuSurface.Image, "a");
                Assert.GreaterOrEqual(image.roots.Count, 7);
                Assert.LessOrEqual(image.roots.Count, 9, "Image first level stays collapsed around eight entries.");
                foreach (PickerMenuNode root in image.roots)
                {
                    Assert.IsFalse(root.HasChildren && root.children.Count > 12,
                        "Children are grouped under a parent instead of a flat root list.");
                }
                PickerMenuNode format = image.roots.Find(n => n.label == "格式筛选");
                Assert.IsNotNull(format);
                Assert.IsTrue(format.HasChildren);
                var values = new List<string>();
                foreach (PickerMenuNode child in format.children)
                {
                    Assert.IsNotNull(child.item);
                    Assert.AreEqual(PickerCommandKind.SetExtension, child.item.command);
                    Assert.IsFalse(child.item.argument.Contains("（") || child.item.argument.Contains("）"),
                        "SetExtension argument must be normalized extension, not display label.");
                    values.Add(child.item.argument);
                }
                Assert.IsTrue(values.Contains(""));
                Assert.IsTrue(values.Contains("png"), "PNG option passes normalized png, not 'PNG（1）'.");
                Assert.IsTrue(values.Contains("tga"));
                PickerMenuNode png = format.children.Find(n => n.item != null && n.item.argument == "png");
                PickerCommandExecution run = null;
                Task<PickerCommandExecution> execute = f.View.CommandMenu.ExecuteAsync(png.item);
                yield return WaitFor(execute);
                run = execute.GetAwaiter().GetResult();
                Assert.AreEqual(PickerCommandResult.Executed, run.result);
                Assert.AreEqual("png", f.Controller.ExtensionFilter,
                    "Format leaf must filter by normalized extension value.");

                // More shares the same tree renderer; background children are direct options.
                PickerMenuModel more = f.View.CommandMenu.Build(PickerMenuSurface.More);
                Assert.IsTrue(more.roots.Exists(n => n.HasChildren && n.label == "排序"));
                Assert.IsTrue(more.roots.Exists(n => n.HasChildren && n.label == "显示通道与背景"));
                PickerMenuModel blank = f.View.CommandMenu.Build(PickerMenuSurface.Blank);
                Assert.IsTrue(blank.roots.Count >= 2);
            }
        }

        [UnityTest]
        public IEnumerator FolderTree_UsesNativeIndentGuideAndInsetCurrentBackground()
        {
            using (Fixture f = CreateFixture(false, false))
            {
                yield return WaitFor(f.Controller.InitializeAsync());
                if (!f.Controller.IsFolderExpanded("fluid"))
                    f.Controller.ToggleFolderExpanded("fluid");
                f.Controller.SelectFolder("water");
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                Assert.IsNotNull(layout);
                var doc = new VisualElement();
                layout.CloneTree(doc);
                var view = new PickerMinimalView(f.Controller, doc, null);
                try
                {
                    yield return null;
                    var rows = new List<VisualElement>();
                    foreach (VisualElement child in doc.Q("v2-category-host").Children())
                        if (child.ClassListContains("is-folder-row"))
                            rows.Add(child);
                    Assert.AreEqual(2, rows.Count, "Expanded fake tree has root 流体 and child 水流.");
                    Assert.AreEqual(1f, rows[0].style.paddingLeft.value.value, 0.01f,
                        "Native root icon center is x29, so root folder padding starts at 1px.");
                    Assert.AreEqual(20f, rows[1].style.paddingLeft.value.value, 0.01f,
                        "Native child icon center is x48.5; depth adds 19px after the root alignment.");
                    VisualElement guide = rows[1].Q("folder-tree-guide-0");
                    Assert.IsNotNull(guide, "Expanded parent draws a hierarchy guide on its child row.");
                    Assert.IsTrue(guide.ClassListContains("is-elbow"),
                        "Only child 水流 receives the rounded closing elbow.");
                    float pixel = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                    Assert.AreEqual(24f, guide.style.left.value.value, 0.01f,
                        "Guide column x29 = row origin 5 + local left 24.");
                    Assert.AreEqual(pixel, guide.style.borderLeftWidth.value, 0.0001f);
                    Assert.AreEqual(6f, guide.style.width.value.value, 0.01f);
                    Assert.AreEqual(14f, guide.style.height.value.value, 0.01f);
                    Assert.AreEqual(6f, guide.style.borderBottomLeftRadius.value.value, 0.01f);
                    VisualElement background = rows[1].Q("folder-current-bg");
                    Assert.IsNotNull(background, "Current folder uses an inset native rounded selection bar.");
                    Assert.AreEqual(30f, background.style.left.value.value, 0.01f,
                        "Child selection begins at global x35 = row origin 5 + local left 30.");
                }
                finally
                {
                    view.Dispose();
                }
            }
        }
    }
}
