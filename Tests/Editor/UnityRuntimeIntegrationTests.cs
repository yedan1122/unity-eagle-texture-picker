using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker.Tests
{
    /// <summary>
    /// Real EditMode tests for assets/decoding and for constructing the complete
    /// UI Toolkit workbench against a fake in-memory EAGLE catalog. They do not
    /// require EAGLE to be running.
    /// </summary>
    public sealed class UnityRuntimeIntegrationTests
    {
        private sealed class UiFakeGateway : IEagleGateway
        {
            public string LibraryRoot { get; set; } = "Z:/EagleRuntimeIntegrationTestLibrary";
            public string LibraryDisplayName { get; set; } = "Runtime Test Library";
            public string SecondLibraryRoot { get; set; }
            public string SecondLibraryDisplayName { get; set; } = "Second Test Library";
            public EagleItem[] SecondCatalogItems { get; set; }
            private bool _secondLibraryActive;
            public void ActivateSecondLibrary(bool value) { _secondLibraryActive = value; }
            private string ActiveLibraryRoot
            {
                get { return _secondLibraryActive && !string.IsNullOrEmpty(SecondLibraryRoot) ? SecondLibraryRoot : LibraryRoot; }
            }
            private string ActiveLibraryName
            {
                get { return _secondLibraryActive && !string.IsNullOrEmpty(SecondLibraryRoot) ? SecondLibraryDisplayName : LibraryDisplayName; }
            }
            private EagleItem[] ActiveCatalogItems
            {
                get { return _secondLibraryActive && SecondCatalogItems != null ? SecondCatalogItems : CatalogItems; }
            }
            public EagleItem[] CatalogItems { get; set; }
            public string SourceFilePath { get; set; }
            public TaskCompletionSource<string> DelayedSourcePath { get; set; }
            public bool Offline { get; set; }
            public bool FailReadAfterUpdate { get; set; }
            public bool IgnoreNextUpdateTags { get; set; }
            public int UpdateTagsCalls { get; private set; }
            private bool _failNextRead;
            public TaskCompletionSource<bool> FilePathRequested { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public UiFakeGateway()
            {
                CatalogItems = new[]
                {
                    new EagleItem
                    {
                        id = "runtime-1", name = "Water Flow", ext = "png",
                        size = 128, width = 64, height = 64,
                        tags = new[] { "水", "flow" }, folders = new[] { "fluid" },
                        modificationTime = 100, lastModified = 100
                    }
                };
            }

            public Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken)
            {
                if (Offline)
                {
                    return Task.FromException<EagleLibraryData>(
                        new EagleApiException("simulated EAGLE offline", EagleApiErrorKind.Unreachable));
                }
                return Task.FromResult(new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor
                    {
                        path = ActiveLibraryRoot,
                        name = ActiveLibraryName
                    },
                    folders = new[]
                    {
                        new EagleFolder
                        {
                            id = "root", name = "特效纹理素材", children = new[]
                            {
                                new EagleFolder { id = "fluid", name = "水与流体" }
                            }
                        }
                    }
                });
            }

            public Task<EagleItemPage> GetItemsPageAsync(
                int limit, int offset, CancellationToken cancellationToken)
            {
                if (offset > 0)
                    return Task.FromResult(new EagleItemPage { items = new EagleItem[0], limit = limit, offset = offset });
                return Task.FromResult(new EagleItemPage
                {
                    limit = limit,
                    offset = offset,
                    items = ActiveCatalogItems ?? new EagleItem[0]
                });
            }

            public Task<string> GetItemFilePathAsync(string itemId, CancellationToken cancellationToken)
            {
                if (DelayedSourcePath != null)
                {
                    FilePathRequested.TrySetResult(true);
                    return DelayedSourcePath.Task;
                }
                return Task.FromResult(SourceFilePath);
            }

            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
            {
                if (Offline)
                {
                    return Task.FromException<EagleItem>(
                        new EagleApiException("simulated EAGLE offline", EagleApiErrorKind.Unreachable));
                }
                if (_failNextRead)
                {
                    _failNextRead = false;
                    return Task.FromException<EagleItem>(
                        new EagleApiException("simulated readback failure", EagleApiErrorKind.Unexpected));
                }
                EagleItem[] activeItems = ActiveCatalogItems;
                if (activeItems == null)
                    return Task.FromResult<EagleItem>(null);
                for (int i = 0; i < activeItems.Length; i++)
                {
                    if (activeItems[i] != null &&
                        string.Equals(activeItems[i].id, itemId, StringComparison.Ordinal))
                        return Task.FromResult(TagRules.CloneItem(activeItems[i]));
                }
                return Task.FromResult<EagleItem>(null);
            }

            public Task<EagleItem> UpdateItemTagsAsync(
                string itemId, string[] tags, CancellationToken cancellationToken)
            {
                if (Offline)
                {
                    return Task.FromException<EagleItem>(
                        new EagleApiException("simulated EAGLE offline", EagleApiErrorKind.Unreachable));
                }
                EagleItem[] activeItems = ActiveCatalogItems;
                if (activeItems != null)
                {
                    for (int i = 0; i < activeItems.Length; i++)
                    {
                        EagleItem item = activeItems[i];
                        if (item == null || !string.Equals(item.id, itemId, StringComparison.Ordinal))
                            continue;
                        if (IgnoreNextUpdateTags)
                        {
                            IgnoreNextUpdateTags = false;
                        }
                        else
                        {
                            item.tags = TagRules.Normalize(tags);
                            item.lastModified += 1;
                        }
                        UpdateTagsCalls++;
                        if (FailReadAfterUpdate)
                        {
                            FailReadAfterUpdate = false;
                            _failNextRead = true;
                        }
                        return Task.FromResult(TagRules.CloneItem(item));
                    }
                }
                return Task.FromResult<EagleItem>(null);
            }
        }

        private sealed class EditorPrefSnapshot
        {
            public string key;
            public bool exists;
            public string kind;
            public string stringValue;
            public bool boolValue;
            public int intValue;
            public float floatValue;

            public static EditorPrefSnapshot String(string key)
            {
                return new EditorPrefSnapshot
                {
                    key = key, kind = "string", exists = EditorPrefs.HasKey(key),
                    stringValue = EditorPrefs.GetString(key, string.Empty)
                };
            }

            public static EditorPrefSnapshot Bool(string key)
            {
                return new EditorPrefSnapshot
                {
                    key = key, kind = "bool", exists = EditorPrefs.HasKey(key),
                    boolValue = EditorPrefs.GetBool(key, false)
                };
            }

            public static EditorPrefSnapshot Int(string key)
            {
                return new EditorPrefSnapshot
                {
                    key = key, kind = "int", exists = EditorPrefs.HasKey(key),
                    intValue = EditorPrefs.GetInt(key, 0)
                };
            }

            public static EditorPrefSnapshot Float(string key)
            {
                return new EditorPrefSnapshot
                {
                    key = key, kind = "float", exists = EditorPrefs.HasKey(key),
                    floatValue = EditorPrefs.GetFloat(key, 0f)
                };
            }

            public void Restore()
            {
                if (!exists)
                {
                    EditorPrefs.DeleteKey(key);
                    return;
                }
                if (kind == "string")
                    EditorPrefs.SetString(key, stringValue);
                else if (kind == "bool")
                    EditorPrefs.SetBool(key, boolValue);
                else if (kind == "int")
                    EditorPrefs.SetInt(key, intValue);
                else
                    EditorPrefs.SetFloat(key, floatValue);
            }
        }

        private static EditorPrefSnapshot[] CaptureLegacyPreferenceAndImportKeys()
        {
            return new[]
            {
                EditorPrefSnapshot.String(PickerPreferencesStore.PreferencesKey),
                EditorPrefSnapshot.String(PickerPreferencesStore.LegacyV2PreferencesKey),
                EditorPrefSnapshot.String(EagleGateway.LegacyEndpointPrefKey),
                EditorPrefSnapshot.String(ProjectSettingsStore.LegacyImportFolderKey),
                EditorPrefSnapshot.Bool("EagleTexturePicker.View.ShowColor"),
                EditorPrefSnapshot.Bool("EagleTexturePicker.View.ShowTransparency"),
                EditorPrefSnapshot.Int("EagleTexturePicker.View.ThumbnailSize"),
                EditorPrefSnapshot.Float("EagleTexturePicker.View.CategoryWidth"),
                EditorPrefSnapshot.Float("EagleTexturePicker.View.DetailWidth")
            };
        }

        private static void DeletePreferenceSnapshots(EditorPrefSnapshot[] snapshots)
        {
            for (int i = 0; i < snapshots.Length; i++)
                EditorPrefs.DeleteKey(snapshots[i].key);
        }

        [Test]
        public void WorkbenchUxml_UsesStableGuid_AndLoadsRelativeStyleSheet()
        {
            VisualTreeAsset layout = PickerUiAssets.LoadWorkbenchLayout();
            Assert.IsNotNull(layout, "PickerUiAssets must load the workbench UXML from its stable GUID.");
            var document = new VisualElement();
            layout.CloneTree(document);
            Assert.IsNotNull(document.Q<VisualElement>("workbench-root"));
            string[] requiredNames =
            {
                "top-bar", "search-field", "category-tree-host", "grid-list-host",
                "preview-stage", "tag-section-host", "apply-button", "apply-zone",
                "narrow-apply-bar", "status-bar", "focus-overlay", "notice-bar-host"
            };
            for (int i = 0; i < requiredNames.Length; i++)
            {
                Assert.IsNotNull(document.Q<VisualElement>(requiredNames[i]),
                    "Missing workbench element: " + requiredNames[i]);
            }
            string ussPath = PickerUiAssets.WorkbenchUssPath;
            Assert.IsFalse(string.IsNullOrEmpty(ussPath), "Stable USS GUID must resolve to a path.");
            StyleSheet sheet = UnityEditor.AssetDatabase.LoadAssetAtPath<StyleSheet>(ussPath);
            Assert.IsNotNull(sheet, "Workbench USS must import as a Unity StyleSheet.");
        }

        [Test]
        public void CatalogSizeSort_PreparedNameKeys_MatchCultureIgnoreCaseAndOrdinalIdTieBreak()
        {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                var data = new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = "Z:/SortTieLibrary", name = "Sort Tie Library" },
                    folders = new EagleFolder[0]
                };
                string[] names =
                {
                    "Éclair", "eclair", "alpha", "Alpha", "a-b", "ab",
                    "中文", "Zeta", "å", "A", "Istanbul", "item"
                };
                var items = new List<EagleItem>();
                for (int i = 0; i < names.Length; i++)
                {
                    items.Add(new EagleItem
                    {
                        id = "tie-" + i.ToString("D2", CultureInfo.InvariantCulture),
                        name = names[i],
                        ext = "png",
                        size = 500,
                        width = 16,
                        height = 16,
                        tags = new string[0],
                        folders = new string[0],
                        lastModified = 100 + i
                    });
                }
                items.Add(new EagleItem
                {
                    id = "larger", name = "zzz", ext = "png", size = 900,
                    width = 16, height = 16, tags = new string[0], folders = new string[0],
                    lastModified = 200
                });
                var oracle = new List<EagleItem>(items);
                oracle.Sort((left, right) =>
                {
                    int bySize = right.size.CompareTo(left.size);
                    if (bySize != 0)
                        return bySize;
                    int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.name, right.name);
                    return byName != 0 ? byName : string.CompareOrdinal(left.id, right.id);
                });
                var snapshot = new CatalogSnapshot(data, items.ToArray());
                CatalogQueryResult result = new CatalogQueryEngine(snapshot).Execute(
                    new CatalogQuery(null, null, null, CatalogSortMode.Size));
                Assert.AreEqual(oracle.Count, result.TotalCount);
                for (int i = 0; i < oracle.Count; i++)
                {
                    Assert.AreEqual(oracle[i].id, result.Items[i].id,
                        "Size sort tie order must match CurrentCultureIgnoreCase name then ordinal id at index " + i + ".");
                }

                // Reuse the same snapshot/entries under another culture: cached
                // sort keys must be invalidated when CompareInfo changes.
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                var oracleTr = new List<EagleItem>(items);
                oracleTr.Sort((left, right) =>
                {
                    int bySize = right.size.CompareTo(left.size);
                    if (bySize != 0)
                        return bySize;
                    int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.name, right.name);
                    return byName != 0 ? byName : string.CompareOrdinal(left.id, right.id);
                });
                CatalogQueryResult trResult = new CatalogQueryEngine(snapshot).Execute(
                    new CatalogQuery(null, null, null, CatalogSortMode.Size));
                Assert.AreEqual(oracleTr.Count, trResult.TotalCount);
                for (int i = 0; i < oracleTr.Count; i++)
                {
                    Assert.AreEqual(oracleTr[i].id, trResult.Items[i].id,
                        "Cached size-sort keys must be recalculated for tr-TR at index " + i + ".");
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [Test]
        public void CatalogSizeSort_LargeTieRun_PreparedKeysMatchCultureAndOrdinalOracle()
        {
            CultureInfo previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                string[] names =
                {
                    "Éclair", "eclair", "alpha", "Alpha", "a-b", "ab",
                    "中文", "Zeta", "å", "A", "Istanbul", "item"
                };
                var data = new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = "Z:/LargeTieLibrary", name = "Large Tie" },
                    folders = new EagleFolder[0]
                };
                var items = new List<EagleItem>();
                for (int i = 0; i < 70; i++)
                {
                    items.Add(new EagleItem
                    {
                        id = "large-tie-" + (69 - i).ToString("D2", CultureInfo.InvariantCulture),
                        name = names[i % names.Length],
                        ext = "png",
                        size = 500,
                        width = 32,
                        height = 32,
                        tags = new string[0],
                        folders = new string[0],
                        lastModified = 100 + i
                    });
                }
                items.Add(new EagleItem
                {
                    id = "large", name = "首项", ext = "png", size = 900,
                    width = 32, height = 32, tags = new string[0], folders = new string[0],
                    lastModified = 200
                });
                var snapshot = new CatalogSnapshot(data, items.ToArray());
                var engine = new CatalogQueryEngine(snapshot);
                CultureInfo[] cultures =
                {
                    new CultureInfo("en-US"),
                    new CultureInfo("tr-TR")
                };
                for (int c = 0; c < cultures.Length; c++)
                {
                    CultureInfo.CurrentCulture = cultures[c];
                    var oracle = new List<EagleItem>(items);
                    oracle.Sort((left, right) =>
                    {
                        int bySize = right.size.CompareTo(left.size);
                        if (bySize != 0)
                            return bySize;
                        int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.name, right.name);
                        return byName != 0 ? byName : string.CompareOrdinal(left.id, right.id);
                    });
                    CatalogQueryResult result = engine.Execute(
                        new CatalogQuery(null, null, null, CatalogSortMode.Size));
                    Assert.AreEqual(oracle.Count, result.TotalCount);
                    for (int i = 0; i < oracle.Count; i++)
                        Assert.AreEqual(oracle[i].id, result.Items[i].id,
                            "Large equal-size run must keep exact culture/ordinal order at " +
                            cultures[c].Name + "[" + i + "].");
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [Test]
        public async Task WorkbenchView_InitializesFromUxml_WithFakeCatalog_AndDisposesCleanly()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var controller = new PickerSessionController(
                new UiFakeGateway(),
                new ProjectSettingsStore(projectRoot),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(projectRoot));
            VisualTreeAsset layout = PickerUiAssets.LoadWorkbenchLayout();
            Assert.IsNotNull(layout);
            var document = new VisualElement();
            layout.CloneTree(document);
            var view = new WorkbenchView(controller, document);
            try
            {
                await controller.InitializeAsync();
                Assert.IsTrue(controller.IsConnected);
                Assert.IsNotNull(controller.Snapshot);
                Assert.AreEqual(1, controller.Result.TotalCount);
                view.RefreshAll();
                Label summary = document.Q<Label>("grid-summary-label");
                Assert.IsNotNull(summary);
                StringAssert.Contains("当前匹配 1", summary.text);
                Label connection = document.Q<Label>("connection-label");
                Assert.IsNotNull(connection);
                Assert.AreEqual("EAGLE 已连接", connection.text);
                Button applyButton = document.Q<Button>("apply-button");
                Assert.IsNotNull(applyButton);
                Assert.AreEqual("导入并选中", applyButton.text);
            }
            finally
            {
                view.Dispose();
                controller.Dispose();
            }
        }

        [Test]
        public void GridWallView_SeamlessConstantsAndCardContainsOnlyThumbnail()
        {
            Type gridType = typeof(GridWallView);
            BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            Assert.AreEqual(0f, (float)gridType.GetField("GridGap", flags).GetRawConstantValue());
            Assert.AreEqual(0f, (float)gridType.GetField("RowHeightExtra", flags).GetRawConstantValue());
            Assert.AreEqual(0f, (float)gridType.GetField("MinCellWidthExtra", flags).GetRawConstantValue());

            var document = new VisualElement();
            PickerUiAssets.LoadWorkbenchLayout().CloneTree(document);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var controller = new PickerSessionController(
                new UiFakeGateway(),
                new ProjectSettingsStore(projectRoot),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(projectRoot));
            WorkbenchView view = null;
            try
            {
                view = new WorkbenchView(controller, document);
                FieldInfo gridField = typeof(WorkbenchView).GetField(
                    "_grid", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(gridField);
                object grid = gridField.GetValue(view);
                Assert.IsNotNull(grid);
                Assert.AreEqual(126f, (float)gridType.GetProperty("RowHeight").GetValue(grid));
                EagleItem item = new EagleItem
                {
                    id = "seamless-1", name = "a_very_long_texture_name_that_must_not_create_a_caption_row",
                    ext = "png", width = 512, height = 256, size = 1024,
                    tags = new string[0], folders = new string[0]
                };
                MethodInfo createCard = gridType.GetMethod(
                    "CreateCard", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(createCard);
                object card = createCard.Invoke(grid, new object[] { item, 100f, false });
                Assert.IsNotNull(card);
                Type cardType = card.GetType();
                var element = (VisualElement)cardType.GetField("element").GetValue(card);
                Assert.AreEqual(100f, element.style.width.value.value);
                Assert.AreEqual(126f, element.style.height.value.value);
                Assert.AreEqual(1, element.childCount, "Seamless card contains only its thumbnail host.");
                Assert.IsTrue(element[0].ClassListContains("texture-card-thumb"));
                Assert.IsFalse(ContainsClassRecursive(element, "texture-card-name"));
                Assert.IsFalse(ContainsClassRecursive(element, "texture-card-meta"));
                Assert.IsFalse(ContainsClassRecursive(element, "texture-card-check"));
                Assert.IsTrue(element[0].ClassListContains("texture-card-thumb"));
                Assert.IsNotNull(element[0].Q<Image>());
                Assert.IsTrue(element[0].Q<Label>().ClassListContains("texture-card-placeholder"));
            }
            finally
            {
                if (view != null)
                    view.Dispose();
                controller.Dispose();
            }
        }

        private static bool ContainsClassRecursive(VisualElement element, string className)
        {
            if (element == null)
                return false;
            if (element.ClassListContains(className))
                return true;
            foreach (VisualElement child in element.Children())
            {
                if (ContainsClassRecursive(child, className))
                    return true;
            }
            return false;
        }

        [Test]
        public void EagleLocator_VerifiesSourceLibraryAndItemBeforeRequestingLocalOpen()
        {
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Q:/EagleLocateTestLibrary",
                LibraryDisplayName = "Locate Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "locate-1", name = "定位 素材", ext = "png", width = 64, height = 64,
                    tags = new[] { "a" }, folders = new[] { "fluid" }
                }
            };
            string key = CatalogService.ComputeLibraryKey(
                gateway.GetLibraryAsync(CancellationToken.None).GetAwaiter().GetResult());
            var opened = new List<string>();
            var locator = new EagleLocator(gateway, url => opened.Add(url));
            const string endpoint = "http://127.0.0.1:41595/";

            EagleLocateResult wrong = locator.LocateAsync(
                "wrong-library-key", "locate-1", endpoint, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.WrongLibrary, wrong.outcome);
            Assert.AreEqual(0, opened.Count);
            StringAssert.Contains("不是该素材的来源库", wrong.message);

            EagleLocateResult missing = locator.LocateAsync(
                key, "locate-missing", endpoint, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.ItemUnavailable, missing.outcome);
            Assert.AreEqual(0, opened.Count);

            EagleLocateResult external = locator.LocateAsync(
                key, "locate-1", "http://example.com:41595", CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.InvalidRequest, external.outcome);
            Assert.AreEqual(0, opened.Count);

            EagleLocateResult ok = locator.LocateAsync(
                key, "locate-1", endpoint, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.OpenRequested, ok.outcome);
            Assert.AreEqual("http://127.0.0.1:41595/item?id=locate-1", ok.url);
            Assert.AreEqual(1, opened.Count);
            Assert.AreEqual(ok.url, opened[0]);
            Assert.IsNotNull(ok.item);
            Assert.AreEqual("locate-1", ok.item.id);
            StringAssert.Contains("已请求在 Eagle 中打开", ok.message);
            StringAssert.Contains("未确认", ok.message);

            gateway.Offline = true;
            EagleLocateResult offline = locator.LocateAsync(
                key, "locate-1", endpoint, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.Unavailable, offline.outcome);
            Assert.AreEqual(1, opened.Count);
            gateway.Offline = false;

            var throwing = new EagleLocator(gateway, url =>
            {
                throw new InvalidOperationException("simulated shell failure");
            });
            EagleLocateResult failed = throwing.LocateAsync(
                key, "locate-1", endpoint, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(EagleLocateOutcome.OpenFailed, failed.outcome);
            StringAssert.Contains("无法请求在 Eagle 中打开", failed.message);
            Assert.AreEqual("http://127.0.0.1:41595/item?id=locate-1", failed.url);
        }

        [Test]
        public void EagleMenuItems_ExposeTopLevelEaglePathsWithoutLegacyToolsPaths()
        {
            MethodInfo open = typeof(EagleTexturePickerWindow).GetMethod(
                nameof(EagleTexturePickerWindow.OpenWindow), BindingFlags.Public | BindingFlags.Static);
            MethodInfo folder = typeof(EagleTexturePickerWindow).GetMethod(
                nameof(EagleTexturePickerWindow.ChooseImportFolder), BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(open);
            Assert.IsNotNull(folder);
            var openMenu = (MenuItem)Attribute.GetCustomAttribute(open, typeof(MenuItem));
            var folderMenu = (MenuItem)Attribute.GetCustomAttribute(folder, typeof(MenuItem));
            Assert.IsNotNull(openMenu);
            Assert.IsNotNull(folderMenu);
            Assert.AreEqual("Eagle/纹理选择器", openMenu.menuItem);
            Assert.AreEqual("Eagle/设置导入目录…", folderMenu.menuItem);
            Assert.IsFalse(openMenu.menuItem.StartsWith("Tools/", StringComparison.Ordinal));
            Assert.IsFalse(folderMenu.menuItem.StartsWith("Tools/", StringComparison.Ordinal));

            MethodInfo[] methods = typeof(EagleTexturePickerWindow).GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            for (int i = 0; i < methods.Length; i++)
            {
                object[] attributes = methods[i].GetCustomAttributes(typeof(MenuItem), false);
                for (int a = 0; a < attributes.Length; a++)
                {
                    string menuPath = ((MenuItem)attributes[a]).menuItem ?? string.Empty;
                    Assert.IsFalse(menuPath.StartsWith("Tools/EAGLE/", StringComparison.Ordinal),
                        "Legacy duplicate Tools/EAGLE menu path remains: " + methods[i].Name + " -> " + menuPath);
                }
            }
        }

        [Test]
        public void EagleWindow_CreateGUI_BuildsWorkbenchInRealEditorWindow()
        {
            EagleTexturePickerWindow window = ScriptableObject.CreateInstance<EagleTexturePickerWindow>();
            try
            {
                Texture2D brandIcon = window.titleContent.image as Texture2D;
                Assert.IsNotNull(brandIcon, "EditorWindow uses the plugin-owned blue frame white E title icon.");
                int expectedDensity = PickerIcons.DensityPercentFor(EditorGUIUtility.pixelsPerPoint);
                Assert.AreEqual("EagleIcon_BrandE_d" + expectedDensity, brandIcon.name);
                int expectedIconPixels = (int)Math.Floor(16 * expectedDensity / 100.0 + 0.5);
                Assert.AreEqual(expectedIconPixels, brandIcon.width);
                Assert.AreEqual(expectedIconPixels, brandIcon.height);
                window.CreateGUI();
                VisualElement workbench = window.rootVisualElement.Q("workbench-root");
                Assert.IsNotNull(workbench, "The real EditorWindow must create the workbench tree.");
                Assert.IsNull(window.rootVisualElement.Q("eagle-ui-install-error"),
                    "Installed UXML must load without showing the installation-error label.");
                Assert.IsNotNull(window.rootVisualElement.Q<Button>("apply-button"));
                Assert.IsNotNull(window.rootVisualElement.Q<TextField>("search-field"));
                Assert.AreEqual("EditorWindow", window.GetType().BaseType.Name);
            }
            finally
            {
                // This instance was never shown (no native host window), so
                // EditorWindow.Close cannot be used. Invoke the window's own
                // presentation cleanup before destroying the ScriptableObject.
                MethodInfo cleanup = typeof(EagleTexturePickerWindow).GetMethod(
                    "CleanupPresentation", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(cleanup);
                cleanup.Invoke(window, null);
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void FreeImageDecoder_DecodesUnityGeneratedPng_WithExpectedRgbaBytes()
        {
            const int size = 8;
            var source = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(20, 90, 200, 128);
                pixels[0] = new Color32(220, 30, 40, 255);
                source.SetPixels32(pixels);
                source.Apply(false, false);
                byte[] png = ImageConversion.EncodeToPNG(source);
                Assert.IsNotNull(png);
                Assert.IsTrue(png.Length > 32);

                var decoder = new FreeImageDecoder();
                DecodedImage decoded;
                string error;
                bool ok = decoder.TryDecode(png, 512, out decoded, out error);

                Assert.IsTrue(ok, error);
                Assert.IsNotNull(decoded);
                Assert.AreEqual(size, decoded.width);
                Assert.AreEqual(size, decoded.height);
                Assert.AreEqual(size * size * 4, decoded.rgbaBottomUp.Length);
                // FreeImage returns bottom-up pixels. Compare the top-left source
                // pixel with the last decoded row and verify full RGBA ordering.
                int lastRowFirst = (size - 1) * size * 4;
                // pixels[0] set above is the bottom-left pixel in Unity's
                // bottom-up Color32 order; the rest of the image uses one color.
                Assert.AreEqual(220, decoded.rgbaBottomUp[0], "R channel at bottom-left.");
                Assert.AreEqual(30, decoded.rgbaBottomUp[1], "G channel at bottom-left.");
                Assert.AreEqual(40, decoded.rgbaBottomUp[2], "B channel at bottom-left.");
                Assert.AreEqual(255, decoded.rgbaBottomUp[3], "A channel at bottom-left.");
                Assert.AreEqual(20, decoded.rgbaBottomUp[lastRowFirst], "R channel at top-left.");
                Assert.AreEqual(90, decoded.rgbaBottomUp[lastRowFirst + 1], "G channel at top-left.");
                Assert.AreEqual(200, decoded.rgbaBottomUp[lastRowFirst + 2], "B channel at top-left.");
                Assert.AreEqual(128, decoded.rgbaBottomUp[lastRowFirst + 3], "A channel at top-left.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void WorkspaceStore_CleanOptionalRecords_DoNotReturnPhantomDrafts()
        {
            string tempRoot = Path.Combine(
                Path.GetTempPath(), "EaglePickerWorkspaceTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new WorkspaceStateStore(tempRoot);
                var state = new WorkspaceStateData
                {
                    libraryKey = "workspace-roundtrip-key",
                    viewInitialized = true,
                    selectedItemId = "a1"
                };
                Assert.IsTrue(store.Save(state));

                WorkspaceStateData clean = store.Load("workspace-roundtrip-key");
                Assert.IsTrue(clean.viewInitialized);
                Assert.AreEqual("a1", clean.selectedItemId);
                Assert.IsNull(clean.pendingTagEdit,
                    "A clean workspace must not reload a phantom default Editing snapshot.");
                Assert.IsNull(clean.lastTagUndo,
                    "A clean workspace must not reload an empty undo placeholder.");

                clean.pendingTagEdit = new TagEditSnapshot
                {
                    libraryKey = clean.libraryKey,
                    itemId = "a1",
                    itemName = "Alpha",
                    state = TagEditState.Editing,
                    draftTags = new[] { "Draft" },
                    baselineTags = new[] { "Original" },
                    baselineLastModified = 123
                };
                clean.lastTagUndo = new TagUndoRecord(
                    clean.libraryKey, "a1", "Alpha",
                    new[] { "Original" }, new[] { "Draft" }, 123);
                Assert.IsTrue(store.Save(clean));
                WorkspaceStateData loaded = store.Load("workspace-roundtrip-key");
                Assert.IsNotNull(loaded.pendingTagEdit);
                Assert.AreEqual("a1", loaded.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Draft" }, loaded.pendingTagEdit.draftTags);
                Assert.IsNotNull(loaded.lastTagUndo);
                Assert.AreEqual("a1", loaded.lastTagUndo.itemId);
                Assert.AreEqual(new[] { "Original" }, loaded.lastTagUndo.beforeTags);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
        }

        [Test]
        public void EagleTextureImporter_RealAssetDatabase_ImportsAndReusesAssetById()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_ASSET_IMPORT_TESTS") != "1")
                Assert.Ignore("Set EAGLE_ASSET_IMPORT_TESTS=1 to run the AssetDatabase mutation test in its own Unity process.");
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string tempLibrary = Path.Combine(Path.GetTempPath(), "EaglePickerImportLib_" + token + ".library");
            string assetFolder = "Assets/EaglePickerRuntimeImportTest_" + token;
            const string itemId = "runtime-import-probe";
            const string itemName = "import_probe";
            try
            {
                string infoDir = Path.Combine(tempLibrary, "images", itemId + ".info");
                Directory.CreateDirectory(infoDir);
                var source = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color32[64];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color32(40, 120, 210, 255);
                    source.SetPixels32(pixels);
                    source.Apply(false, false);
                    File.WriteAllBytes(Path.Combine(infoDir, itemName + ".png"), ImageConversion.EncodeToPNG(source));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }

                var item = new EagleItem
                {
                    id = itemId,
                    name = itemName,
                    ext = "png",
                    size = 200,
                    width = 8,
                    height = 8,
                    tags = new string[0],
                    folders = new[] { "root" },
                    lastModified = 100
                };
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var importer = new EagleTextureImporter(new UiFakeGateway(), projectRoot);
                EagleImportResult first = importer.ImportAsync(
                    item, tempLibrary, assetFolder, CancellationToken.None).GetAwaiter().GetResult();
                Assert.IsNotNull(first);
                Assert.IsNotNull(first.texture);
                Assert.IsFalse(first.wasAlreadyImported);
                Assert.AreEqual(8, first.texture.width);
                Assert.AreEqual(8, first.texture.height);
                StringAssert.StartsWith(assetFolder + "/", first.assetPath);
                string firstGuid = UnityEditor.AssetDatabase.AssetPathToGUID(first.assetPath);
                Assert.IsFalse(string.IsNullOrEmpty(firstGuid));
                Texture2D loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(first.assetPath);
                Assert.AreSame(first.texture, loaded);

                EagleImportResult second = importer.ImportAsync(
                    item, tempLibrary, assetFolder, CancellationToken.None).GetAwaiter().GetResult();
                Assert.IsTrue(second.wasAlreadyImported,
                    "A second import of the same EAGLE item ID must reuse the existing Unity asset.");
                Assert.AreEqual(first.assetPath, second.assetPath);
                Assert.AreEqual(firstGuid, UnityEditor.AssetDatabase.AssetPathToGUID(second.assetPath));
                Assert.AreSame(loaded, second.texture);
            }
            finally
            {
                if (UnityEditor.AssetDatabase.IsValidFolder(assetFolder))
                    UnityEditor.AssetDatabase.DeleteAsset(assetFolder);
                if (Directory.Exists(tempLibrary))
                    Directory.Delete(tempLibrary, true);
            }
        }

        [UnityTest]
        public IEnumerator PickerController_RealImportApplyUndo_CompletesAndPersistsReceipt()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_ASSET_IMPORT_TESTS") != "1")
                Assert.Ignore("Set EAGLE_ASSET_IMPORT_TESTS=1 to run the AssetDatabase controller flow test in its own Unity process.");

            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string tempLibrary = Path.Combine(Path.GetTempPath(), "EaglePickerControllerLib_" + token + ".library");
            string assetFolder = "Assets/EaglePickerControllerTest_" + token;
            const string itemId = "controller-apply-1";
            const string itemName = "apply_probe";
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            PickerSessionController controller = null;
            Material material = null;
            Texture2D oldTexture = null;
            ProjectSettingsStore settings = null;
            string previousImportFolder = null;
            try
            {
                string infoDir = Path.Combine(tempLibrary, "images", itemId + ".info");
                Directory.CreateDirectory(infoDir);
                var source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color32[16 * 16];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color32(30, 160, 90, 255);
                    source.SetPixels32(pixels);
                    source.Apply(false, false);
                    File.WriteAllBytes(
                        Path.Combine(infoDir, itemName + ".png"),
                        ImageConversion.EncodeToPNG(source));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }

                var gateway = new UiFakeGateway
                {
                    LibraryRoot = tempLibrary,
                    LibraryDisplayName = "Controller Apply Test Library"
                };
                gateway.CatalogItems = new[]
                {
                    new EagleItem
                    {
                        id = itemId, name = itemName, ext = "png",
                        size = 200, width = 16, height = 16,
                        tags = new string[0], folders = new[] { "fluid" },
                        modificationTime = 100, lastModified = 100
                    }
                };
                settings = new ProjectSettingsStore(projectRoot);
                previousImportFolder = settings.ImportFolder;
                settings.SetImportFolder(assetFolder);

                controller = new PickerSessionController(
                    gateway,
                    settings,
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task initialize = controller.InitializeAsync();
                yield return WaitForTask(initialize);
                Assert.IsTrue(controller.IsConnected);
                Assert.IsNotNull(controller.Snapshot);
                Assert.AreEqual(1, controller.Result.TotalCount);
                Task select = controller.RequestSelectItemAsync(itemId);
                yield return WaitForTask(select);
                Assert.AreEqual(itemId, controller.SelectedItemId);
                Assert.IsNotNull(controller.SelectedItem);

                Shader shader = Shader.Find("Standard");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                if (shader == null)
                    shader = Shader.Find("UI/Default");
                Assert.IsNotNull(shader, "No usable built-in shader in this project.");
                material = new Material(shader) { name = "EAGLE Controller Integration Material" };
                Assert.IsTrue(material.HasProperty("_MainTex"));
                oldTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Old Controller Texture" };
                oldTexture.Apply(false, false);
                material.SetTexture("_MainTex", oldTexture);
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, "_MainTex", "Controller Integration · _MainTex");
                controller.SetTarget(binding);
                Assert.IsTrue(controller.HasTarget);
                Assert.IsTrue(string.IsNullOrEmpty(controller.GetTargetValidationError()));
                Assert.IsTrue(controller.CanApply, controller.GetApplyBlockedReason());

                Task firstApply = controller.ApplySelectedAsync();
                yield return WaitForTask(firstApply);
                ApplyReceipt first = controller.LastReceipt;
                Assert.IsNotNull(first);
                Assert.AreEqual(ApplyStatus.Completed, first.status, first.message);
                Assert.IsTrue(first.applied);
                Assert.AreEqual(1, first.appliedTargetCount);
                Assert.IsFalse(first.wasAlreadyImported);
                Assert.IsFalse(string.IsNullOrEmpty(first.requestId));
                StringAssert.StartsWith(assetFolder + "/", first.assetPath);
                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(first.assetPath);
                Assert.IsNotNull(imported);
                Assert.AreEqual(16, imported.width);
                Assert.AreEqual(16, imported.height);
                Assert.AreSame(imported, material.GetTexture("_MainTex"));
                Assert.IsTrue(File.Exists(Path.Combine(projectRoot, first.assetPath)));
                WorkspaceStateData persisted = new WorkspaceStateStore(projectRoot).Load(controller.LibraryKey);
                Assert.IsTrue(persisted.receipts.Exists(
                    r => r != null && r.requestId == first.requestId && r.status == ApplyStatus.Completed));

                Undo.PerformUndo();
                Assert.AreSame(oldTexture, material.GetTexture("_MainTex"),
                    "Unity Undo must restore the old material texture after the controller flow.");

                Task secondApply = controller.ApplySelectedAsync();
                yield return WaitForTask(secondApply);
                ApplyReceipt second = controller.LastReceipt;
                Assert.IsNotNull(second);
                Assert.AreEqual(ApplyStatus.Completed, second.status, second.message);
                Assert.IsTrue(second.applied);
                Assert.IsTrue(second.wasAlreadyImported);
                Assert.AreNotEqual(first.requestId, second.requestId);
                Assert.AreEqual(first.assetPath, second.assetPath);
                Assert.AreSame(imported, material.GetTexture("_MainTex"));
                Undo.PerformUndo();
                Assert.AreSame(oldTexture, material.GetTexture("_MainTex"));
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
                if (material != null)
                    UnityEngine.Object.DestroyImmediate(material);
                if (oldTexture != null)
                    UnityEngine.Object.DestroyImmediate(oldTexture);
                if (AssetDatabase.IsValidFolder(assetFolder))
                    AssetDatabase.DeleteAsset(assetFolder);
                if (settings != null && previousImportFolder != null)
                    settings.SetImportFolder(previousImportFolder);
                if (Directory.Exists(tempLibrary))
                    Directory.Delete(tempLibrary, true);
            }
        }

        [UnityTest]
        public IEnumerator PickerController_RebindDuringRealImport_ImportsOnlyAndWritesNeitherMaterial()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_ASSET_IMPORT_TESTS") != "1")
                Assert.Ignore("Set EAGLE_ASSET_IMPORT_TESTS=1 to run the AssetDatabase controller flow test in its own Unity process.");

            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string tempLibrary = Path.Combine(Path.GetTempPath(), "EaglePickerRebindLib_" + token + ".library");
            string assetFolder = "Assets/EaglePickerRebindTest_" + token;
            const string itemId = "controller-rebind-1";
            const string itemName = "rebind_probe";
            string infoDir = Path.Combine(tempLibrary, "images", itemId + ".info");
            string sourcePath = Path.Combine(infoDir, itemName + ".png");
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            PickerSessionController controller = null;
            Material materialA = null;
            Texture2D oldA = null;
            Material materialB = null;
            Texture2D oldB = null;
            ProjectSettingsStore settings = null;
            string previousImportFolder = null;
            UiFakeGateway gateway = null;
            byte[] pngBytes = null;
            try
            {
                var source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color32[16 * 16];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color32(180, 70, 30, 255);
                    source.SetPixels32(pixels);
                    source.Apply(false, false);
                    pngBytes = ImageConversion.EncodeToPNG(source);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }
                Assert.IsNotNull(pngBytes);
                Assert.IsFalse(File.Exists(sourcePath), "Original must be unavailable locally until the delayed path resolves.");

                gateway = new UiFakeGateway
                {
                    LibraryRoot = tempLibrary,
                    LibraryDisplayName = "Controller Rebind Test Library",
                    DelayedSourcePath = new TaskCompletionSource<string>(
                        TaskCreationOptions.RunContinuationsAsynchronously)
                };
                gateway.CatalogItems = new[]
                {
                    new EagleItem
                    {
                        id = itemId, name = itemName, ext = "png",
                        size = 300, width = 16, height = 16,
                        tags = new string[0], folders = new[] { "fluid" },
                        modificationTime = 100, lastModified = 100
                    }
                };
                settings = new ProjectSettingsStore(projectRoot);
                previousImportFolder = settings.ImportFolder;
                settings.SetImportFolder(assetFolder);
                controller = new PickerSessionController(
                    gateway, settings, new PickerPreferencesStore(), new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                Assert.IsTrue(controller.IsConnected);
                yield return WaitForTask(controller.RequestSelectItemAsync(itemId));
                Assert.AreEqual(gateway.CatalogItems[0].id, controller.SelectedItemId);

                materialA = CreateTestMaterialForController("EAGLE Rebind Material A", out oldA);
                materialB = CreateTestMaterialForController("EAGLE Rebind Material B", out oldB);
                UnityTargetBinding bindingA = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { materialA }, "_MainTex", "Rebind A · _MainTex");
                UnityTargetBinding bindingB = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { materialB }, "_MainTex", "Rebind B · _MainTex");
                controller.SetTarget(bindingA);
                Assert.IsTrue(controller.CanApply, controller.GetApplyBlockedReason());

                Task applying = controller.ApplySelectedAsync();
                yield return WaitForTask(gateway.FilePathRequested.Task);
                Assert.IsFalse(applying.IsCompleted, "The apply must pause on the unresolved EAGLE path request.");
                controller.SetTarget(bindingB);
                Assert.AreEqual(
                    bindingB.snapshot.sessionId, controller.TargetSnapshot.sessionId);
                Assert.AreEqual(bindingB.snapshot.revision, controller.TargetSnapshot.revision);

                Directory.CreateDirectory(infoDir);
                File.WriteAllBytes(sourcePath, pngBytes);
                gateway.DelayedSourcePath.TrySetResult(sourcePath);
                yield return WaitForTask(applying);

                ApplyReceipt receipt = controller.LastReceipt;
                Assert.IsNotNull(receipt);
                Assert.AreEqual(ApplyStatus.ImportedOnly, receipt.status, receipt.message);
                Assert.IsFalse(receipt.applied);
                Assert.AreEqual(0, receipt.appliedTargetCount);
                Assert.IsFalse(receipt.wasAlreadyImported);
                StringAssert.Contains("目标切换", receipt.message);
                StringAssert.StartsWith(assetFolder + "/", receipt.assetPath);
                Assert.IsTrue(File.Exists(Path.Combine(projectRoot, receipt.assetPath)));
                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(receipt.assetPath);
                Assert.IsNotNull(imported);
                Assert.AreEqual(16, imported.width);
                Assert.AreEqual(16, imported.height);
                Assert.AreSame(oldA, materialA.GetTexture("_MainTex"),
                    "The old A target must not be written after the request is rebound to B.");
                Assert.AreSame(oldB, materialB.GetTexture("_MainTex"),
                    "The new B target must not be written by the old in-flight request.");
                WorkspaceStateData persisted = new WorkspaceStateStore(projectRoot).Load(controller.LibraryKey);
                Assert.IsTrue(persisted.receipts.Exists(
                    r => r != null && r.requestId == receipt.requestId && r.status == ApplyStatus.ImportedOnly));
            }
            finally
            {
                if (gateway != null && gateway.DelayedSourcePath != null &&
                    !gateway.DelayedSourcePath.Task.IsCompleted)
                    gateway.DelayedSourcePath.TrySetCanceled();
                if (controller != null)
                    controller.Dispose();
                if (materialA != null)
                    UnityEngine.Object.DestroyImmediate(materialA);
                if (oldA != null)
                    UnityEngine.Object.DestroyImmediate(oldA);
                if (materialB != null)
                    UnityEngine.Object.DestroyImmediate(materialB);
                if (oldB != null)
                    UnityEngine.Object.DestroyImmediate(oldB);
                if (AssetDatabase.IsValidFolder(assetFolder))
                    AssetDatabase.DeleteAsset(assetFolder);
                if (settings != null && previousImportFolder != null)
                    settings.SetImportFolder(previousImportFolder);
                if (Directory.Exists(tempLibrary))
                    Directory.Delete(tempLibrary, true);
            }
        }

        [Test]
        public void PreferenceStore_LegacyEditorPrefs_MigratesAndClampsAndPreservesLegacyKeys()
        {
            EditorPrefSnapshot[] snapshots = CaptureLegacyPreferenceAndImportKeys();
            try
            {
                DeletePreferenceSnapshots(snapshots);
                EditorPrefs.SetString(EagleGateway.LegacyEndpointPrefKey, "http://localhost:42000/");
                EditorPrefs.SetBool("EagleTexturePicker.View.ShowColor", false);
                EditorPrefs.SetBool("EagleTexturePicker.View.ShowTransparency", false);
                EditorPrefs.SetInt("EagleTexturePicker.View.ThumbnailSize", 2);
                EditorPrefs.SetFloat("EagleTexturePicker.View.CategoryWidth", 100f);
                EditorPrefs.SetFloat("EagleTexturePicker.View.DetailWidth", 999f);

                var store = new PickerPreferencesStore();
                PickerPreferencesData data = store.Data;
                Assert.IsTrue(data.migratedFromLegacy);
                Assert.AreEqual(5, data.previewChannel, "ShowColor=false must map to Luminance channel.");
                Assert.IsFalse(data.showTransparency);
                Assert.AreEqual(5, data.density,
                    "Legacy density 2 (168 px) maps to the seven-stop level with the same ~5-column rhythm.");
                Assert.AreEqual(PickerDensityScale.CurrentRevision, data.densityRevision);
                Assert.AreEqual(PickerPreferencesStore.MinLeftWidth, data.leftRailWidth);
                Assert.AreEqual(PickerPreferencesStore.MaxRightWidth, data.rightRailWidth);
                Assert.AreEqual(EagleGateway.NormalizeEndpoint("http://localhost:42000/"), data.endpoint);

                Assert.IsTrue(EditorPrefs.HasKey(PickerPreferencesStore.PreferencesKey));
                var persisted = JsonUtility.FromJson<PickerPreferencesData>(
                    EditorPrefs.GetString(PickerPreferencesStore.PreferencesKey, string.Empty));
                Assert.IsNotNull(persisted);
                Assert.AreEqual(PickerPreferencesStore.CurrentSchemaVersion, persisted.schemaVersion);
                Assert.AreEqual(5, persisted.previewChannel);
                Assert.AreEqual(5, persisted.density);
                Assert.AreEqual(PickerDensityScale.CurrentRevision, persisted.densityRevision);
                Assert.AreEqual(EagleGateway.NormalizeEndpoint("http://localhost:42000/"), persisted.endpoint);

                Assert.IsTrue(EditorPrefs.HasKey(EagleGateway.LegacyEndpointPrefKey));
                Assert.AreEqual("http://localhost:42000/", EditorPrefs.GetString(EagleGateway.LegacyEndpointPrefKey, string.Empty));
                Assert.IsTrue(EditorPrefs.HasKey("EagleTexturePicker.View.ShowColor"));
                Assert.IsFalse(EditorPrefs.GetBool("EagleTexturePicker.View.ShowColor", true));
                Assert.AreEqual(2, EditorPrefs.GetInt("EagleTexturePicker.View.ThumbnailSize", 0));
                Assert.AreEqual(100f, EditorPrefs.GetFloat("EagleTexturePicker.View.CategoryWidth", 0f));
                Assert.AreEqual(999f, EditorPrefs.GetFloat("EagleTexturePicker.View.DetailWidth", 0f));

                EditorPrefs.SetBool("EagleTexturePicker.View.ShowColor", true);
                EditorPrefs.SetString(EagleGateway.LegacyEndpointPrefKey, "http://localhost:9999/");
                var second = new PickerPreferencesStore();
                Assert.AreEqual(5, second.Data.previewChannel,
                    "Once v2 preferences exist, later legacy changes must not overwrite them.");
                Assert.AreEqual(EagleGateway.NormalizeEndpoint("http://localhost:42000/"), second.Data.endpoint);
                Assert.IsTrue(second.Data.migratedFromLegacy);
            }
            finally
            {
                for (int i = 0; i < snapshots.Length; i++)
                    snapshots[i].Restore();
            }
        }

        [Test]
        public void PreferenceStore_LegacyV2ThreeColumnJson_MigratesToMinimalDefaultsOnce()
        {
            EditorPrefSnapshot[] snapshots = CaptureLegacyPreferenceAndImportKeys();
            try
            {
                DeletePreferenceSnapshots(snapshots);
                string legacyJson =
                    "{\"schemaVersion\":2,\"migratedFromLegacy\":false," +
                    "\"leftRailWidth\":200.0,\"rightRailWidth\":360.0," +
                    "\"density\":2,\"previewChannel\":4,\"previewBackground\":2," +
                    "\"showTransparency\":false,\"syncCompareZoom\":false,\"compareMode\":true," +
                    "\"endpoint\":\"http://127.0.0.1:41599\"}";
                EditorPrefs.SetString(PickerPreferencesStore.LegacyV2PreferencesKey, legacyJson);
                Assert.IsFalse(EditorPrefs.HasKey(PickerPreferencesStore.PreferencesKey));

                var store = new PickerPreferencesStore();
                PickerPreferencesData migrated = store.Data;
                Assert.AreEqual(PickerPreferencesStore.CurrentSchemaVersion, migrated.schemaVersion);
                Assert.IsTrue(migrated.migratedFromLegacy);
                Assert.AreEqual(PickerPreferencesStore.DefaultLeftWidth, migrated.leftRailWidth,
                    "Old default three-column left width 200 maps to the minimal shell default 160.");
                Assert.AreEqual(160f, migrated.leftRailWidth);
                Assert.AreEqual(120f, PickerPreferencesStore.MinLeftWidth);
                Assert.AreEqual(260f, PickerPreferencesStore.MaxLeftWidth);
                Assert.AreEqual(360f, migrated.rightRailWidth,
                    "Dormant right-rail width stays in old data but new UI ignores it.");
                Assert.AreEqual(5, migrated.density);
                Assert.AreEqual(PickerDensityScale.CurrentRevision, migrated.densityRevision);
                Assert.AreEqual(4, migrated.previewChannel);
                Assert.AreEqual(2, migrated.previewBackground);
                Assert.IsFalse(migrated.showTransparency);
                Assert.IsFalse(migrated.syncCompareZoom);
                Assert.IsTrue(migrated.compareMode);
                Assert.AreEqual("http://127.0.0.1:41599", migrated.endpoint);

                Assert.IsTrue(EditorPrefs.HasKey(PickerPreferencesStore.PreferencesKey));
                Assert.AreEqual(legacyJson,
                    EditorPrefs.GetString(PickerPreferencesStore.LegacyV2PreferencesKey, string.Empty),
                    "Legacy v2 preferences remain untouched for rollback.");
                string v3Json = EditorPrefs.GetString(PickerPreferencesStore.PreferencesKey, string.Empty);
                var persisted = JsonUtility.FromJson<PickerPreferencesData>(v3Json);
                Assert.AreEqual(3, persisted.schemaVersion);
                Assert.AreEqual(160f, persisted.leftRailWidth);
                Assert.AreEqual(5, persisted.density);
                Assert.AreEqual(PickerDensityScale.CurrentRevision, persisted.densityRevision);

                // A later change to the dormant v2 key must not overwrite the
                // already-saved v3 preferences.
                EditorPrefs.SetString(PickerPreferencesStore.LegacyV2PreferencesKey,
                    legacyJson.Replace("\"leftRailWidth\":200.0", "\"leftRailWidth\":250.0")
                              .Replace("41599", "41600"));
                var second = new PickerPreferencesStore();
                Assert.AreEqual(160f, second.Data.leftRailWidth);
                Assert.AreEqual("http://127.0.0.1:41599", second.Data.endpoint);
                Assert.IsFalse(second.Data.showTransparency);
                Assert.AreEqual(v3Json, EditorPrefs.GetString(PickerPreferencesStore.PreferencesKey, string.Empty));
            }
            finally
            {
                for (int i = 0; i < snapshots.Length; i++)
                    snapshots[i].Restore();
            }
        }

        [Test]
        public void PreferenceStore_ExistingV3JsonWithoutDensityRevision_MapsLegacyDensityOnce()
        {
            EditorPrefSnapshot[] snapshots = CaptureLegacyPreferenceAndImportKeys();
            try
            {
                DeletePreferenceSnapshots(snapshots);
                // The shape already on disk before this change: schema v3,
                // density 0/1/2, and no densityRevision field yet.
                EditorPrefs.SetString(PickerPreferencesStore.PreferencesKey,
                    "{\"schemaVersion\":3,\"leftRailWidth\":160.0,\"rightRailWidth\":320.0," +
                    "\"density\":2,\"densityRevision\":0,\"previewChannel\":4," +
                    "\"displayDefaultsInitialized\":true,\"qualityDefaultsInitialized\":true}");
                var store = new PickerPreferencesStore();
                Assert.AreEqual(5, store.Data.density,
                    "An existing v3 preference with density 2 must migrate to the large seven-stop index.");
                Assert.AreEqual(PickerDensityScale.CurrentRevision, store.Data.densityRevision);
                Assert.AreEqual(4, store.Data.previewChannel, "Other existing preferences must be preserved.");

                store.Save();
                var persisted = JsonUtility.FromJson<PickerPreferencesData>(
                    EditorPrefs.GetString(PickerPreferencesStore.PreferencesKey, string.Empty));
                Assert.AreEqual(5, persisted.density);
                Assert.AreEqual(PickerDensityScale.CurrentRevision, persisted.densityRevision);

                var reloaded = new PickerPreferencesStore();
                Assert.AreEqual(5, reloaded.Data.density,
                    "After the revision is saved, loading the new index must not remap it as a legacy value.");
            }
            finally
            {
                for (int i = 0; i < snapshots.Length; i++)
                    snapshots[i].Restore();
            }
        }

        [Test]
        public void ProjectSettingsStore_LegacyImportFolder_MigratesOnceAndKeepsLegacyPref()
        {
            EditorPrefSnapshot[] snapshots = CaptureLegacyPreferenceAndImportKeys();
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string settingsPath = Path.Combine(projectRoot, "ProjectSettings", ProjectSettingsStore.FileName);
            byte[] previousSettings = File.Exists(settingsPath) ? File.ReadAllBytes(settingsPath) : null;
            string tempRoot = Path.Combine(
                Path.GetTempPath(), "EaglePickerLegacyImportTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                DeletePreferenceSnapshots(snapshots);
                if (File.Exists(settingsPath))
                    File.Delete(settingsPath);
                EditorPrefs.SetString(ProjectSettingsStore.LegacyImportFolderKey, "Assets/CustomImportsV5");

                var migrated = new ProjectSettingsStore(projectRoot);
                Assert.AreEqual("Assets/CustomImportsV5", migrated.ImportFolder);
                Assert.IsTrue(migrated.Data.migratedFromLegacy);
                Assert.IsTrue(EditorPrefs.HasKey(ProjectSettingsStore.LegacyImportFolderKey));
                Assert.AreEqual("Assets/CustomImportsV5",
                    EditorPrefs.GetString(ProjectSettingsStore.LegacyImportFolderKey, string.Empty));
                Assert.IsTrue(File.Exists(settingsPath));
                ProjectSettingsData saved = JsonUtility.FromJson<ProjectSettingsData>(
                    File.ReadAllText(settingsPath));
                Assert.IsNotNull(saved);
                Assert.AreEqual(ProjectSettingsStore.CurrentSchemaVersion, saved.schemaVersion);
                Assert.AreEqual("Assets/CustomImportsV5", saved.importFolder);
                Assert.IsTrue(saved.migratedFromLegacy);

                EditorPrefs.SetString(ProjectSettingsStore.LegacyImportFolderKey, "Assets/ChangedAfterMigration");
                var second = new ProjectSettingsStore(projectRoot);
                Assert.AreEqual("Assets/CustomImportsV5", second.ImportFolder,
                    "An existing project-settings file must win over later legacy preference changes.");

                Directory.CreateDirectory(Path.Combine(tempRoot, "ProjectSettings"));
                EditorPrefs.SetString(ProjectSettingsStore.LegacyImportFolderKey, "NotUnderAssets/Invalid");
                var invalid = new ProjectSettingsStore(tempRoot);
                Assert.AreEqual(PickerPathRules.DefaultImportFolder, invalid.ImportFolder);
                Assert.IsTrue(invalid.Data.migratedFromLegacy);
                Assert.IsNotNull(invalid.LastNotice);
                StringAssert.Contains("旧值保留", invalid.LastNotice);
                Assert.AreEqual("NotUnderAssets/Invalid",
                    EditorPrefs.GetString(ProjectSettingsStore.LegacyImportFolderKey, string.Empty));
                Assert.IsTrue(File.Exists(Path.Combine(
                    tempRoot, "ProjectSettings", ProjectSettingsStore.FileName)));
            }
            finally
            {
                if (previousSettings == null)
                {
                    if (File.Exists(settingsPath))
                        File.Delete(settingsPath);
                }
                else
                {
                    File.WriteAllBytes(settingsPath, previousSettings);
                }
                for (int i = 0; i < snapshots.Length; i++)
                    snapshots[i].Restore();
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
        }

        private static Material CreateTestMaterialForController(string name, out Texture2D oldTexture)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("UI/Default");
            Assert.IsNotNull(shader, "No usable built-in shader in this project.");
            var material = new Material(shader) { name = name };
            Assert.IsTrue(material.HasProperty("_MainTex"));
            oldTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name + " Old" };
            oldTexture.Apply(false, false);
            material.SetTexture("_MainTex", oldTexture);
            return material;
        }

        [UnityTest]
        public IEnumerator PreviewService_CorruptSourceErrors_ThenValidSourceRecoversAndReleases()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string tempLibrary = Path.Combine(Path.GetTempPath(), "EaglePickerPreviewCorrupt_" + token + ".library");
            string corruptInfo = Path.Combine(tempLibrary, "images", "corrupt-1.info");
            string validInfo = Path.Combine(tempLibrary, "images", "valid-1.info");
            PreviewService preview = null;
            try
            {
                Directory.CreateDirectory(corruptInfo);
                Directory.CreateDirectory(validInfo);
                File.WriteAllBytes(Path.Combine(corruptInfo, "broken.png"),
                    new byte[] { 0x13, 0x37, 0x00, 0xFF, 0x42, 0x06, 0x19, 0x88, 0x01, 0x02, 0x03, 0x04 });
                var source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color32[16 * 16];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color32(40, 200, 120, 255);
                    source.SetPixels32(pixels);
                    source.Apply(false, false);
                    File.WriteAllBytes(Path.Combine(validInfo, "valid.png"), ImageConversion.EncodeToPNG(source));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }

                var corrupt = new EagleItem
                {
                    id = "corrupt-1", name = "broken", ext = "png", width = 16, height = 16,
                    tags = new string[0], folders = new string[0]
                };
                var valid = new EagleItem
                {
                    id = "valid-1", name = "valid", ext = "png", width = 16, height = 16,
                    tags = new string[0], folders = new string[0]
                };
                preview = new PreviewService(new FreeImageDecoder());
                preview.ConfigureLibrary("preview-corrupt-test-key", tempLibrary);
                preview.SetItems(corrupt, null);

                PreviewSlotView view = null;
                DateTime deadline = DateTime.UtcNow.AddSeconds(15);
                while (DateTime.UtcNow < deadline)
                {
                    preview.Tick();
                    view = preview.GetSlot(PreviewSlot.Candidate);
                    if (!string.IsNullOrEmpty(view.error))
                        break;
                    yield return null;
                }
                Assert.IsNotNull(view);
                Assert.IsFalse(string.IsNullOrEmpty(view.error), "A corrupt source must end in an explicit preview error.");
                Assert.IsNull(view.resource, "A corrupt source must never publish a stale or bogus preview resource.");
                Assert.IsFalse(view.loading);

                preview.SetItems(valid, null);
                deadline = DateTime.UtcNow.AddSeconds(15);
                while (DateTime.UtcNow < deadline)
                {
                    preview.Tick();
                    view = preview.GetSlot(PreviewSlot.Candidate);
                    if (!string.IsNullOrEmpty(view.error))
                        Assert.Fail("Valid source after corrupt one failed: " + view.error);
                    if (view.resource != null && view.resource.texture != null)
                        break;
                    yield return null;
                }
                Assert.IsNotNull(view.resource);
                Assert.IsNotNull(view.resource.texture);
                Assert.AreEqual(16, view.resource.texture.width);
                Assert.AreEqual(16, view.resource.texture.height);
                Assert.IsNull(view.error);
                Assert.IsFalse(view.loading);
                Assert.Greater(view.resource.version, 0);

                preview.SetItems(null, null);
                Assert.IsNull(preview.GetSlot(PreviewSlot.Candidate).resource);
                Assert.AreEqual(0L, preview.EstimatedBytes,
                    "Clearing preview items must release fit/original resources.");
            }
            finally
            {
                if (preview != null)
                    preview.Dispose();
                if (Directory.Exists(tempLibrary))
                    Directory.Delete(tempLibrary, true);
            }
        }

        [UnityTest]
        public IEnumerator PickerController_RefreshOffline_RetainsSnapshotBlocksApply_AndRecovers()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleOfflineGuardTestLibrary_" + Guid.NewGuid().ToString("N"),
                LibraryDisplayName = "Offline Guard Test Library"
            };
            var controller = new PickerSessionController(
                gateway,
                new ProjectSettingsStore(projectRoot),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(projectRoot));
            try
            {
                yield return WaitForTask(controller.InitializeAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.IsNotNull(controller.Snapshot);
                Assert.AreEqual(1, controller.Result.TotalCount);
                yield return WaitForTask(controller.RequestSelectItemAsync("runtime-1"));
                Assert.AreEqual("runtime-1", controller.SelectedItemId);
                Assert.IsTrue(controller.CanApply, controller.GetApplyBlockedReason());

                gateway.Offline = true;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsFalse(controller.IsConnected);
                Assert.IsTrue(controller.IsUsingStaleSnapshot);
                Assert.AreEqual(PickerConnectionState.Offline, controller.ConnectionState);
                Assert.IsNotNull(controller.Snapshot);
                Assert.AreEqual(1, controller.Snapshot.TotalCount);
                Assert.AreEqual(1, controller.Result.TotalCount);
                Assert.IsNotNull(controller.SelectedItem);
                Assert.IsFalse(controller.CanApply);
                StringAssert.Contains("离线", controller.GetApplyBlockedReason());
                StringAssert.Contains("上次快照", controller.Notice ?? string.Empty);

                gateway.Offline = false;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.IsFalse(controller.IsUsingStaleSnapshot);
                Assert.AreEqual(PickerConnectionState.Connected, controller.ConnectionState);
                Assert.AreEqual(1, controller.Result.TotalCount);
                Assert.AreEqual("runtime-1", controller.SelectedItemId);
                Assert.IsTrue(controller.CanApply, controller.GetApplyBlockedReason());
            }
            finally
            {
                controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_DisposedDuringPendingApply_CannotOverwriteNewSelectionOrMaterial()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string tempLibrary = Path.Combine(Path.GetTempPath(), "EaglePickerCloseGuard_" + token + ".library");
            var gateway = new UiFakeGateway
            {
                LibraryRoot = tempLibrary,
                LibraryDisplayName = "Close Guard Test Library",
                DelayedSourcePath = new TaskCompletionSource<string>(
                    TaskCreationOptions.RunContinuationsAsynchronously)
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "close-1", name = "close_probe_one", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new string[0], folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                },
                new EagleItem
                {
                    id = "close-2", name = "close_probe_two", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new string[0], folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            Material material = null;
            Texture2D oldTexture = null;
            Task applying = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                Assert.IsTrue(first.IsConnected);
                yield return WaitForTask(first.RequestSelectItemAsync("close-1"));
                Assert.AreEqual("close-1", first.SelectedItemId);
                Assert.IsNotNull(first.SelectedItem);

                material = CreateTestMaterialForController("EAGLE Close Guard Material", out oldTexture);
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, "_MainTex", "Close Guard · _MainTex");
                first.SetTarget(binding);
                Assert.IsTrue(first.CanApply, first.GetApplyBlockedReason());

                applying = first.ApplySelectedAsync();
                yield return WaitForTask(gateway.FilePathRequested.Task);
                Assert.IsFalse(applying.IsCompleted, "Apply must be suspended on the delayed path.");
                ApplyReceipt pendingReceipt = first.LastReceipt;
                Assert.IsNotNull(pendingReceipt);
                string oldRequestId = pendingReceipt.requestId;
                string libraryKey = first.LibraryKey;

                first.Dispose();
                first = null;
                WorkspaceStateData afterClose = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.AreEqual("close-1", afterClose.selectedItemId);
                Assert.IsTrue(afterClose.receipts.Exists(
                    r => r != null && r.requestId == oldRequestId && r.status == ApplyStatus.NeedsReconcile),
                    "Disposing with an active apply must mark its receipt NeedsReconcile.");

                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual("close-1", second.SelectedItemId);
                Assert.IsNotNull(second.LastReceipt);
                Assert.AreEqual(ApplyStatus.NeedsReconcile, second.LastReceipt.status);
                Assert.IsFalse(second.CanApply);
                StringAssert.Contains("待核对", second.GetApplyBlockedReason());
                yield return WaitForTask(second.RequestSelectItemAsync("close-2"));
                Assert.AreEqual("close-2", second.SelectedItemId);

                DateTime deadline = DateTime.UtcNow.AddSeconds(4);
                WorkspaceStateData savedSelection = null;
                while (DateTime.UtcNow < deadline)
                {
                    savedSelection = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                    if (savedSelection != null &&
                        string.Equals(savedSelection.selectedItemId, "close-2", StringComparison.Ordinal))
                        break;
                    yield return null;
                }
                Assert.AreEqual("close-2", savedSelection.selectedItemId,
                    "The new controller selection must be persisted before the old apply resumes.");

                string sourcePath = Path.Combine(tempLibrary, "images", "close-1.info", "close_probe_one.png");
                Directory.CreateDirectory(Path.GetDirectoryName(sourcePath));
                File.WriteAllBytes(sourcePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
                gateway.DelayedSourcePath.TrySetResult(sourcePath);
                yield return WaitForTask(applying);
                applying = null;

                WorkspaceStateData afterOldFinishes = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.AreEqual("close-2", afterOldFinishes.selectedItemId,
                    "A late completion from the disposed controller must not overwrite the new selection.");
                ApplyReceipt merged = afterOldFinishes.receipts.Find(r => r != null && r.requestId == oldRequestId);
                Assert.IsNotNull(merged);
                Assert.AreEqual(ApplyStatus.NeedsReconcile, merged.status);
                Assert.IsFalse(merged.applied);
                Assert.IsTrue(string.IsNullOrEmpty(merged.assetPath),
                    "Cancellation after the delayed path must stop before copying/importing the asset.");
                Assert.AreSame(oldTexture, material.GetTexture("_MainTex"));
                Assert.IsFalse(second.CanApply);
                StringAssert.Contains("待核对", second.GetApplyBlockedReason());
                Assert.IsFalse(Directory.Exists(Path.Combine(projectRoot, "Assets", "EagleImports")) &&
                               File.Exists(Path.Combine(projectRoot, "Assets", "EagleImports",
                                   "close_probe_one__close-1.png")),
                    "Cancelled import must not leave the target asset file.");
            }
            finally
            {
                if (gateway.DelayedSourcePath != null && !gateway.DelayedSourcePath.Task.IsCompleted)
                    gateway.DelayedSourcePath.TrySetCanceled();
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
                if (material != null)
                    UnityEngine.Object.DestroyImmediate(material);
                if (oldTexture != null)
                    UnityEngine.Object.DestroyImmediate(oldTexture);
                if (Directory.Exists(tempLibrary))
                    Directory.Delete(tempLibrary, true);
            }
        }

        [UnityTest]
        public IEnumerator PickerController_TagPendingPersistsAcrossReopen_ReconcileThenUndo()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleTagPendingTestLibrary_" + token,
                LibraryDisplayName = "Tag Pending Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "tag_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                Assert.IsTrue(first.IsConnected);
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                Assert.AreEqual("tag-1", first.SelectedItemId);
                yield return WaitForTask(first.BeginTagEditingAsync());
                Assert.AreEqual(TagEditState.Editing, first.TagState);
                first.AddTagToDraft("DraftTag");
                Assert.IsTrue(first.IsTagDraftDirty);
                string libraryKey = first.LibraryKey;

                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result, "A failed confirmation read must not report save success.");
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                Assert.IsTrue(first.IsEditingTags);
                Assert.IsNull(first.LastTagUndo);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "DraftTag"), 0,
                    "The gateway write happened even though the readback confirmation failed.");

                WorkspaceStateData pendingSaved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pendingSaved.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, pendingSaved.pendingTagEdit.state);
                Assert.AreEqual("tag-1", pendingSaved.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, pendingSaved.pendingTagEdit.pendingDesiredTags);
                Assert.IsTrue(pendingSaved.pendingTagEdit.hasPendingWrite);

                first.Dispose();
                first = null;
                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.PendingConfirmation, second.TagState);
                Assert.IsTrue(second.IsEditingTags);
                Assert.AreEqual("tag-1", second.TagSession.ItemId);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "DraftTag"), 0);
                Assert.IsNull(second.LastTagUndo);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reopening and resuming a pending snapshot must not send a new write.");
                WorkspaceStateData restored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(restored.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, restored.pendingTagEdit.state);

                yield return WaitForTask(second.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconciliation is read-only and must not repeat the save write.");
                Assert.IsNotNull(second.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, second.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, second.LastTagUndo.afterTags);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNotNull(reconciled.lastTagUndo);
                Assert.AreEqual("tag-1", reconciled.lastTagUndo.itemId);

                yield return WaitForTask(second.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
                Assert.IsTrue(TagRules.AreEquivalent(new[] { "Original" }, gateway.CatalogItems[0].tags),
                    "Undo must restore the original tag set after reconciled save.");
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsNull(second.LastTagUndo);
                WorkspaceStateData undone = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(undone.pendingTagEdit);
                Assert.IsNull(undone.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_TagReconcileExternalChange_ConflictsThenReloadsLatestWithoutWriting()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleTagConflictTestLibrary_" + token,
                LibraryDisplayName = "Tag Conflict Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "tag_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                string libraryKey = first.LibraryKey;
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                first.Dispose();
                first = null;

                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.PendingConfirmation, second.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                gateway.CatalogItems[0].tags = TagRules.Normalize(
                    new[] { "Original", "DraftTag", "External" });
                gateway.CatalogItems[0].lastModified += 5;
                yield return WaitForTask(second.ReconcileTagAsync());

                Assert.AreEqual(TagEditState.Conflict, second.TagState);
                Assert.IsTrue(second.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconciliation must never write even when it discovers an external change.");
                Assert.IsNull(second.LastTagUndo);
                Assert.GreaterOrEqual(
                    Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0,
                    "The simulated external change must remain in EAGLE.");
                Assert.GreaterOrEqual(
                    Array.IndexOf(second.TagSession.DraftTags, "DraftTag"), 0,
                    "Conflict must preserve the user's draft separately from remote state.");
                Assert.IsTrue(Array.IndexOf(second.TagSession.DraftTags, "External") < 0,
                    "Conflict must not silently merge the external tag into the user's pending draft.");
                Assert.IsNotNull(second.TagSession.LatestRemoteItem);
                Assert.GreaterOrEqual(
                    Array.IndexOf(second.TagSession.LatestRemoteItem.tags, "External"), 0);
                Assert.IsNotNull(second.SelectedItem);
                Assert.GreaterOrEqual(
                    Array.IndexOf(second.SelectedItem.tags, "External"), 0,
                    "The catalog snapshot should surface the latest remote tags alongside the draft.");
                WorkspaceStateData conflicted = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(conflicted.pendingTagEdit);
                Assert.AreEqual(TagEditState.Conflict, conflicted.pendingTagEdit.state);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, conflicted.pendingTagEdit.draftTags);

                second.ReloadLatestTagConflict();
                Assert.AreEqual(TagEditState.Editing, second.TagState);
                Assert.IsTrue(second.IsEditingTags);
                Assert.IsFalse(second.IsTagDraftDirty);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reloading the latest conflict state is read-only.");
                Assert.IsNotNull(second.TagSession.DraftTags);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "External"), 0);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "DraftTag"), 0);
                Assert.AreEqual(
                    TagRules.Normalize(new[] { "Original", "DraftTag", "External" }).Length,
                    second.TagSession.DraftTags.Length);
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("没有执行写入", second.Notice);
                WorkspaceStateData reloaded = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(reloaded.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, reloaded.pendingTagEdit.state);
                Assert.GreaterOrEqual(
                    Array.IndexOf(reloaded.pendingTagEdit.draftTags, "External"), 0);

                second.CancelTagEditing();
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0,
                    "Resolving the conflict by reloading must not revert the external write.");
                WorkspaceStateData cleared = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(cleared.pendingTagEdit);
                Assert.IsNull(cleared.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_UnsavedTagDraft_RestoresAcrossReopen_ExplicitDiscardWritesNothing()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleTagDraftRestoreTestLibrary_" + token,
                LibraryDisplayName = "Tag Draft Restore Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "draft_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                first.AddTagToDraft("SecondDraft");
                Assert.AreEqual(TagEditState.Editing, first.TagState);
                Assert.IsTrue(first.IsTagDraftDirty);
                Assert.IsTrue(first.IsEditingTags);
                Assert.AreEqual(0, gateway.UpdateTagsCalls);
                string libraryKey = first.LibraryKey;

                first.Dispose();
                first = null;
                WorkspaceStateData stored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(stored.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, stored.pendingTagEdit.state);
                Assert.AreEqual("tag-1", stored.pendingTagEdit.itemId);
                Assert.IsFalse(stored.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(3, stored.pendingTagEdit.draftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(stored.pendingTagEdit.draftTags, "DraftTag"), 0);
                Assert.GreaterOrEqual(Array.IndexOf(stored.pendingTagEdit.draftTags, "SecondDraft"), 0);
                Assert.IsTrue(stored.pendingTagEdit.pendingDesiredTags == null ||
                              stored.pendingTagEdit.pendingDesiredTags.Length == 0);
                Assert.IsNull(stored.lastTagUndo);

                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.Editing, second.TagState);
                Assert.IsTrue(second.IsEditingTags);
                Assert.IsTrue(second.IsTagDraftDirty);
                Assert.IsNotNull(second.TagSession.DraftTags);
                Assert.AreEqual(3, second.TagSession.DraftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "Original"), 0);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "DraftTag"), 0);
                Assert.GreaterOrEqual(Array.IndexOf(second.TagSession.DraftTags, "SecondDraft"), 0);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Restoring an unsaved draft must be read-only.");
                Assert.IsNull(second.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags,
                    "Restoring a draft must not mutate the EAGLE item before save.");
                WorkspaceStateData restored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(restored.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, restored.pendingTagEdit.state);
                Assert.IsFalse(restored.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(3, restored.pendingTagEdit.draftTags.Length);
                StringAssert.Contains("恢复", second.Notice ?? string.Empty);

                second.DiscardTagsForClose();
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Explicitly discarding a draft must not send any write.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.IsNull(second.LastTagUndo);
                WorkspaceStateData discarded = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(discarded.pendingTagEdit);
                Assert.IsNull(discarded.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_UndoReadbackFailure_PersistsPendingUndoAndReconcilesWithoutRewriting()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleUndoReadbackTestLibrary_" + token,
                LibraryDisplayName = "Undo Readback Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "undo_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, first.TagState);
                Assert.IsNotNull(first.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, first.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, first.LastTagUndo.afterTags);
                string libraryKey = first.LibraryKey;

                gateway.FailReadAfterUpdate = true;
                yield return WaitForTask(first.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Undo dispatched its write before confirmation failed.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                Assert.IsTrue(first.IsEditingTags);
                Assert.IsNotNull(first.LastTagUndo,
                    "The undo record must remain while its outcome is unconfirmed.");
                Assert.IsFalse(string.IsNullOrEmpty(first.Notice));
                Assert.IsTrue(first.Notice.Contains("待") || first.Notice.Contains("核对") ||
                            first.Notice.Contains("确认"), "Notice should explain the uncertain undo: " + first.Notice);
                WorkspaceStateData pendingUndo = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pendingUndo.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, pendingUndo.pendingTagEdit.state);
                Assert.IsTrue(pendingUndo.pendingTagEdit.hasPendingWrite);
                Assert.IsTrue(pendingUndo.pendingTagEdit.pendingWriteIsUndo);
                Assert.AreEqual(new[] { "Original" }, pendingUndo.pendingTagEdit.pendingDesiredTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, pendingUndo.pendingTagEdit.pendingBeforeTags);
                Assert.IsNotNull(pendingUndo.pendingTagEdit.undoRecord);
                Assert.IsNotNull(pendingUndo.lastTagUndo);

                first.Dispose();
                first = null;
                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.PendingConfirmation, second.TagState);
                Assert.IsTrue(second.IsEditingTags);
                Assert.IsNotNull(second.LastTagUndo);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reopening a pending undo must not send another write or re-run undo.");
                WorkspaceStateData restored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(restored.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, restored.pendingTagEdit.state);
                Assert.IsTrue(restored.pendingTagEdit.pendingWriteIsUndo);
                Assert.IsNotNull(restored.pendingTagEdit.undoRecord);
                StringAssert.Contains("恢复", second.Notice ?? string.Empty);

                yield return WaitForTask(second.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reconcile must be read-only when confirming that undo already succeeded.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.IsNull(second.LastTagUndo);
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("撤销已生效", second.Notice);
                Assert.IsFalse(second.Notice.Contains("未确认"), "Confirmed undo must not report uncertainty: " + second.Notice);
                Assert.IsFalse(second.Notice.Contains("草稿仍保留"), "Confirmed undo has no remaining draft: " + second.Notice);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNull(reconciled.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_UndoNotAppliedReconcile_RetainsUndoWithAccurateNotice_ThenRetrySucceeds()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleUndoNotAppliedTestLibrary_" + token,
                LibraryDisplayName = "Undo Not Applied Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "undo_noop_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.IsNotNull(first.LastTagUndo);
                string libraryKey = first.LibraryKey;

                gateway.IgnoreNextUpdateTags = true;
                gateway.FailReadAfterUpdate = true;
                yield return WaitForTask(first.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Undo was dispatched even though the simulated gateway ignored its mutation.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags,
                    "The simulated no-op undo must leave the saved tags in EAGLE.");
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                Assert.IsNotNull(first.LastTagUndo);
                WorkspaceStateData pending = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pending.pendingTagEdit);
                Assert.IsTrue(pending.pendingTagEdit.pendingWriteIsUndo);
                Assert.AreEqual(TagEditState.PendingConfirmation, pending.pendingTagEdit.state);
                Assert.IsNotNull(pending.lastTagUndo);

                first.Dispose();
                first = null;
                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.PendingConfirmation, second.TagState);
                Assert.IsNotNull(second.LastTagUndo);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reopening PENDING UNDO must not auto-retry the write.");

                yield return WaitForTask(second.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reconcile is read-only when it confirms the undo was not applied.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags,
                    "Reconcile must not turn a no-op undo into a new write.");
                Assert.IsNotNull(second.LastTagUndo,
                    "The undo record must be retained for an explicit manual retry.");
                Assert.AreEqual(new[] { "Original" }, second.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, second.LastTagUndo.afterTags);
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("撤销未生效", second.Notice);
                StringAssert.Contains("撤销记录已保留", second.Notice);
                Assert.IsFalse(second.Notice.Contains("草稿仍保留"),
                    "An unapplied undo has no draft; the notice must describe the retained undo record: " + second.Notice);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNotNull(reconciled.lastTagUndo);
                Assert.AreEqual("tag-1", reconciled.lastTagUndo.itemId);

                yield return WaitForTask(second.UndoLastTagSaveAsync());
                Assert.AreEqual(3, gateway.UpdateTagsCalls,
                    "Explicit manual retry after confirmed non-application performs exactly one more write.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsNull(second.LastTagUndo);
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("已撤销上次标签保存", second.Notice);
                WorkspaceStateData retried = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(retried.pendingTagEdit);
                Assert.IsNull(retried.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_ConflictAcceptLatestBaselineKeepDraft_RequiresManualSaveAndUndoRestoresExternal()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleTagAcceptLatestTestLibrary_" + token,
                LibraryDisplayName = "Tag Accept Latest Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "accept_latest_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController controller = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                string libraryKey = first.LibraryKey;
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                first.Dispose();
                first = null;

                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                gateway.CatalogItems[0].tags = TagRules.Normalize(
                    new[] { "Original", "DraftTag", "External" });
                gateway.CatalogItems[0].lastModified += 5;
                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Conflict, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                controller.AcceptLatestBaselineKeepDraft();
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty,
                    "Keeping the user's draft against the newer remote baseline must remain dirty.");
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Accepting the latest baseline must not write.");
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.AreEqual(2, controller.TagSession.DraftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "Original"), 0);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "DraftTag"), 0);
                Assert.IsTrue(Array.IndexOf(controller.TagSession.DraftTags, "External") < 0,
                    "The kept user draft must remain separate from the external tag.");
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("保留我的草稿", controller.Notice);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0,
                    "External EAGLE state must remain untouched until the user saves.");
                Assert.IsNotNull(controller.SelectedItem);
                Assert.GreaterOrEqual(Array.IndexOf(controller.SelectedItem.tags, "External"), 0);
                WorkspaceStateData accepted = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(accepted.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, accepted.pendingTagEdit.state);
                Assert.IsFalse(accepted.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, accepted.pendingTagEdit.draftTags);
                Assert.GreaterOrEqual(Array.IndexOf(accepted.pendingTagEdit.baselineTags, "External"), 0,
                    "The accepted remote tag must become the persisted baseline.");
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.IsNull(controller.LastTagUndo);

                Task<bool> manualSave = controller.SaveTagsAsync();
                yield return WaitForTask(manualSave);
                Assert.IsTrue(manualSave.Result,
                    "After explicitly accepting the latest baseline, the kept draft should save cleanly.");
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "The manual save performs the single explicit write that removes External.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.GreaterOrEqual(Array.IndexOf(controller.LastTagUndo.beforeTags, "External"), 0,
                    "Undo must know the accepted remote baseline included External.");
                Assert.IsTrue(Array.IndexOf(controller.LastTagUndo.beforeTags, "External") >= 0);
                Assert.IsTrue(Array.IndexOf(controller.LastTagUndo.afterTags, "External") < 0);
                WorkspaceStateData saved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(saved.pendingTagEdit);
                Assert.IsNotNull(saved.lastTagUndo);

                yield return WaitForTask(controller.UndoLastTagSaveAsync());
                Assert.AreEqual(3, gateway.UpdateTagsCalls);
                Assert.IsTrue(TagRules.AreEquivalent(
                    new[] { "Original", "DraftTag", "External" }, gateway.CatalogItems[0].tags),
                    "Undo of the explicit manual save must restore the external tag too.");
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNull(controller.LastTagUndo);
                WorkspaceStateData undone = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(undone.pendingTagEdit);
                Assert.IsNull(undone.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_PendingUndoExternalChange_ReconcileRefusesUndoAndPreservesExternalTags()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EaglePendingUndoConflictTestLibrary_" + token,
                LibraryDisplayName = "Pending Undo Conflict Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "pending_undo_conflict_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                string libraryKey = first.LibraryKey;

                gateway.FailReadAfterUpdate = true;
                yield return WaitForTask(first.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.PendingConfirmation, first.TagState);
                Assert.IsNotNull(first.LastTagUndo);
                WorkspaceStateData pending = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pending.pendingTagEdit);
                Assert.IsTrue(pending.pendingTagEdit.pendingWriteIsUndo);
                Assert.IsNotNull(pending.pendingTagEdit.undoRecord);
                Assert.IsNotNull(pending.lastTagUndo);

                first.Dispose();
                first = null;
                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.PendingConfirmation, second.TagState);
                Assert.IsNotNull(second.LastTagUndo);
                Assert.AreEqual(2, gateway.UpdateTagsCalls);

                gateway.CatalogItems[0].tags = TagRules.Normalize(
                    new[] { "Original", "DraftTag", "External" });
                gateway.CatalogItems[0].lastModified += 9;
                yield return WaitForTask(second.ReconcileTagAsync());

                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reconcile must not write when neither undo target nor saved tags match EAGLE.");
                Assert.IsTrue(TagRules.AreEquivalent(
                    new[] { "Original", "DraftTag", "External" }, gateway.CatalogItems[0].tags),
                    "External EAGLE tags must remain untouched.");
                Assert.IsNull(second.LastTagUndo,
                    "An undo record that no longer matches EAGLE must not remain offered as safe undo.");
                Assert.IsNotNull(second.SelectedItem);
                Assert.GreaterOrEqual(Array.IndexOf(second.SelectedItem.tags, "External"), 0,
                    "The catalog snapshot should surface the external tags discovered by reconcile.");
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("既不是撤销目标也不是保存后的内容", second.Notice);
                StringAssert.Contains("无法撤销", second.Notice);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNull(reconciled.lastTagUndo);

                yield return WaitForTask(second.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "A cleared unsafe undo record must not trigger another write.");
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("没有可撤销", second.Notice);
                Assert.IsTrue(TagRules.AreEquivalent(
                    new[] { "Original", "DraftTag", "External" }, gateway.CatalogItems[0].tags));
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LastTagUndo_RestoresFromWorkspaceAfterReopen_ThenUndoesOnce()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleLastUndoRestoreTestLibrary_" + token,
                LibraryDisplayName = "Last Undo Restore Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "last_undo_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController first = null;
            PickerSessionController second = null;
            try
            {
                first = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(first.InitializeAsync());
                yield return WaitForTask(first.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(first.BeginTagEditingAsync());
                first.AddTagToDraft("DraftTag");
                Task<bool> saving = first.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, first.TagState);
                Assert.IsFalse(first.IsEditingTags);
                Assert.IsNotNull(first.LastTagUndo);
                Assert.AreEqual("tag-1", first.LastTagUndo.itemId);
                Assert.AreEqual(new[] { "Original" }, first.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, first.LastTagUndo.afterTags);
                string libraryKey = first.LibraryKey;
                WorkspaceStateData stored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(stored.pendingTagEdit);
                Assert.IsNotNull(stored.lastTagUndo);
                Assert.AreEqual("tag-1", stored.lastTagUndo.itemId);

                first.Dispose();
                first = null;
                second = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(second.InitializeAsync());
                Assert.AreEqual(libraryKey, second.LibraryKey);
                Assert.AreEqual(TagEditState.Idle, second.TagState,
                    "Restoring an undo record must not reopen tag editing or create a draft.");
                Assert.IsFalse(second.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Restoring the undo record must be read-only.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNotNull(second.LastTagUndo,
                    "The undo record must survive a clean Dispose/reopen through workspace JSON.");
                Assert.AreEqual(new[] { "Original" }, second.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, second.LastTagUndo.afterTags);
                WorkspaceStateData restored = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(restored.pendingTagEdit);
                Assert.IsNotNull(restored.lastTagUndo);

                yield return WaitForTask(second.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "A manual undo after reopen must send exactly one write.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, second.TagState);
                Assert.IsFalse(second.IsEditingTags);
                Assert.IsNull(second.LastTagUndo);
                Assert.IsNotNull(second.Notice);
                StringAssert.Contains("已撤销上次标签保存", second.Notice);
                WorkspaceStateData undone = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(undone.pendingTagEdit);
                Assert.IsNull(undone.lastTagUndo);
            }
            finally
            {
                if (first != null)
                    first.Dispose();
                if (second != null)
                    second.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LibrarySwitchWithTagDraft_DetachesToOriginalWorkspaceAndRestoresOnReturnWithoutWrites()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleSwitchLibraryA_" + token,
                LibraryDisplayName = "Switch A Library",
                SecondLibraryRoot = "Z:/EagleSwitchLibraryB_" + token,
                SecondLibraryDisplayName = "Switch B Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-a", name = "switch_library_a_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            gateway.SecondCatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-b", name = "switch_library_b_probe", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new[] { "OtherLibrary" }, folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                Assert.IsTrue(controller.IsConnected);
                string libraryKeyA = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-a"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.AreEqual(0, gateway.UpdateTagsCalls);
                WorkspaceStateData beforeSwitch = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(beforeSwitch.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, beforeSwitch.pendingTagEdit.state);
                Assert.AreEqual("tag-a", beforeSwitch.pendingTagEdit.itemId);

                gateway.ActivateSecondLibrary(true);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                string libraryKeyB = controller.LibraryKey;
                Assert.AreNotEqual(libraryKeyA, libraryKeyB);
                Assert.AreEqual("Switch B Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(1, controller.Result.TotalCount);
                Assert.AreEqual(TagEditState.Detached, controller.TagState,
                    "Switching libraries must detach the old library draft instead of editing in the new one.");
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Switching libraries and detaching must not write to either library.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);

                yield return WaitForTask(controller.RequestSelectItemAsync("tag-b"));
                Assert.AreEqual("tag-b", controller.SelectedItemId);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                WorkspaceStateData detachedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(detachedA.pendingTagEdit);
                Assert.AreEqual(libraryKeyA, detachedA.pendingTagEdit.libraryKey);
                Assert.AreEqual("tag-a", detachedA.pendingTagEdit.itemId);
                Assert.AreEqual(TagEditState.Editing, detachedA.pendingTagEdit.state);
                Assert.AreEqual(2, detachedA.pendingTagEdit.draftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(detachedA.pendingTagEdit.draftTags, "DraftTag"), 0);
                Assert.IsNull(detachedA.lastTagUndo);
                WorkspaceStateData untouchedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(untouchedB.pendingTagEdit,
                    "The old library draft must not be attached to the new library workspace.");
                Assert.IsNull(untouchedB.lastTagUndo);
                Assert.AreEqual(0, gateway.UpdateTagsCalls);

                gateway.ActivateSecondLibrary(false);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(libraryKeyA, controller.LibraryKey);
                Assert.AreEqual("Switch A Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Editing, controller.TagState,
                    "Returning to the original library should restore its detached draft.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.AreEqual(2, controller.TagSession.DraftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "DraftTag"), 0);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Restoring the detached draft during switch-back must be read-only.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                WorkspaceStateData restoredA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(restoredA.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, restoredA.pendingTagEdit.state);
                Assert.AreEqual("tag-a", restoredA.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, restoredA.pendingTagEdit.draftTags);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("恢复", controller.Notice);

                controller.DiscardTagsForClose();
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.AreEqual(0, gateway.UpdateTagsCalls);
                Assert.IsNull(new WorkspaceStateStore(projectRoot).Load(libraryKeyA).pendingTagEdit);
                Assert.IsNull(new WorkspaceStateStore(projectRoot).Load(libraryKeyB).pendingTagEdit);
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LibrarySwitchWithPendingSave_DetachesToOriginalAndReconcilesWithoutReplay()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EaglePendingSwitchLibraryA_" + token,
                LibraryDisplayName = "Pending Switch A Library",
                SecondLibraryRoot = "Z:/EaglePendingSwitchLibraryB_" + token,
                SecondLibraryDisplayName = "Pending Switch B Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-a", name = "pending_switch_a_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            gateway.SecondCatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-b", name = "pending_switch_b_probe", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new[] { "OtherLibrary" }, folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKeyA = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-a"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                WorkspaceStateData pendingA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(pendingA.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, pendingA.pendingTagEdit.state);
                Assert.AreEqual("tag-a", pendingA.pendingTagEdit.itemId);
                Assert.IsTrue(pendingA.pendingTagEdit.hasPendingWrite);
                Assert.IsFalse(pendingA.pendingTagEdit.pendingWriteIsUndo);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, pendingA.pendingTagEdit.pendingDesiredTags);

                gateway.ActivateSecondLibrary(true);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                string libraryKeyB = controller.LibraryKey;
                Assert.AreNotEqual(libraryKeyA, libraryKeyB);
                Assert.AreEqual("Pending Switch B Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Switching libraries while a save is pending must not replay or write again.");
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                WorkspaceStateData detachedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(detachedA.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, detachedA.pendingTagEdit.state);
                Assert.AreEqual(libraryKeyA, detachedA.pendingTagEdit.libraryKey);
                Assert.AreEqual("tag-a", detachedA.pendingTagEdit.itemId);
                Assert.IsTrue(detachedA.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, detachedA.pendingTagEdit.pendingDesiredTags);
                WorkspaceStateData untouchedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(untouchedB.pendingTagEdit);
                Assert.IsNull(untouchedB.lastTagUndo);
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-b"));
                Assert.AreEqual("tag-b", controller.SelectedItemId);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                gateway.ActivateSecondLibrary(false);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(libraryKeyA, controller.LibraryKey);
                Assert.AreEqual("Pending Switch A Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState,
                    "Returning to A must restore its pending save, not silently drop or confirm it.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Restoring a pending snapshot must not replay the POST.");
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.IsNotNull(controller.Notice);
                Assert.IsTrue(controller.Notice.Contains("恢复") || controller.Notice.Contains("重新核对"),
                    "Restore should tell the user to reconcile manually: " + controller.Notice);
                WorkspaceStateData restoredA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(restoredA.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, restoredA.pendingTagEdit.state);
                Assert.IsTrue(restoredA.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconcile confirms the original pending write and never adds another POST.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual("tag-a", controller.LastTagUndo.itemId);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("标签写入已生效", controller.Notice);
                WorkspaceStateData reconciledA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNull(reconciledA.pendingTagEdit);
                Assert.IsNotNull(reconciledA.lastTagUndo);
                Assert.IsNull(new WorkspaceStateStore(projectRoot).Load(libraryKeyB).pendingTagEdit);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LibrarySwitchWithPendingUndo_DetachesToOriginalAndReconcilesWithoutReplay()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EaglePendingUndoSwitchA_" + token,
                LibraryDisplayName = "Pending Undo Switch A Library",
                SecondLibraryRoot = "Z:/EaglePendingUndoSwitchB_" + token,
                SecondLibraryDisplayName = "Pending Undo Switch B Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-a", name = "pending_undo_switch_a_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            gateway.SecondCatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-b", name = "pending_undo_switch_b_probe", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new[] { "OtherLibrary" }, folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKeyA = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-a"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);

                gateway.FailReadAfterUpdate = true;
                yield return WaitForTask(controller.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                WorkspaceStateData pendingUndoA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(pendingUndoA.pendingTagEdit);
                Assert.IsTrue(pendingUndoA.pendingTagEdit.hasPendingWrite);
                Assert.IsTrue(pendingUndoA.pendingTagEdit.pendingWriteIsUndo);
                Assert.AreEqual(new[] { "Original" }, pendingUndoA.pendingTagEdit.pendingDesiredTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, pendingUndoA.pendingTagEdit.pendingBeforeTags);
                Assert.IsNotNull(pendingUndoA.pendingTagEdit.undoRecord);

                gateway.ActivateSecondLibrary(true);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                string libraryKeyB = controller.LibraryKey;
                Assert.AreNotEqual(libraryKeyA, libraryKeyB);
                Assert.AreEqual("Pending Undo Switch B Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Switching libraries with a pending undo must not replay the undo POST.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                WorkspaceStateData detachedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(detachedA.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, detachedA.pendingTagEdit.state);
                Assert.AreEqual(libraryKeyA, detachedA.pendingTagEdit.libraryKey);
                Assert.AreEqual("tag-a", detachedA.pendingTagEdit.itemId);
                Assert.IsTrue(detachedA.pendingTagEdit.pendingWriteIsUndo);
                Assert.IsNotNull(detachedA.pendingTagEdit.undoRecord);
                WorkspaceStateData untouchedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(untouchedB.pendingTagEdit);
                Assert.IsNull(untouchedB.lastTagUndo);
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-b"));
                Assert.AreEqual("tag-b", controller.SelectedItemId);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.AreEqual(2, gateway.UpdateTagsCalls);

                gateway.ActivateSecondLibrary(false);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(libraryKeyA, controller.LibraryKey);
                Assert.AreEqual("Pending Undo Switch A Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState,
                    "Returning to A must restore its pending undo instead of dropping it or replaying.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Restoring the pending undo snapshot must be read-only.");
                Assert.IsNotNull(controller.Notice);
                Assert.IsTrue(controller.Notice.Contains("恢复") || controller.Notice.Contains("重新核对"),
                    "Restore should prompt manual reconciliation: " + controller.Notice);
                WorkspaceStateData restoredA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(restoredA.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, restoredA.pendingTagEdit.state);
                Assert.IsTrue(restoredA.pendingTagEdit.pendingWriteIsUndo);
                Assert.IsNotNull(restoredA.pendingTagEdit.undoRecord);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reconcile only confirms the existing undo and adds no write.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                Assert.IsNull(controller.LastTagUndo);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("撤销已生效", controller.Notice);
                WorkspaceStateData reconciledA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNull(reconciledA.pendingTagEdit);
                Assert.IsNull(reconciledA.lastTagUndo);
                WorkspaceStateData unchangedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(unchangedB.pendingTagEdit);
                Assert.IsNull(unchangedB.lastTagUndo);
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LibrarySwitchWithTagConflict_DetachesOriginalConflictAndRestoresWithoutWrites()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleConflictSwitchA_" + token,
                LibraryDisplayName = "Conflict Switch A Library",
                SecondLibraryRoot = "Z:/EagleConflictSwitchB_" + token,
                SecondLibraryDisplayName = "Conflict Switch B Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-a", name = "conflict_switch_a_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            gateway.SecondCatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-b", name = "conflict_switch_b_probe", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new[] { "OtherLibrary" }, folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKeyA = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-a"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                gateway.CatalogItems[0].tags = TagRules.Normalize(
                    new[] { "Original", "DraftTag", "External" });
                gateway.CatalogItems[0].lastModified += 7;
                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Conflict, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.IsNull(controller.LastTagUndo);
                Assert.IsNotNull(controller.SelectedItem);
                Assert.GreaterOrEqual(Array.IndexOf(controller.SelectedItem.tags, "External"), 0);
                WorkspaceStateData conflictA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(conflictA.pendingTagEdit);
                Assert.AreEqual(TagEditState.Conflict, conflictA.pendingTagEdit.state);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, conflictA.pendingTagEdit.draftTags);

                gateway.ActivateSecondLibrary(true);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                string libraryKeyB = controller.LibraryKey;
                Assert.AreNotEqual(libraryKeyA, libraryKeyB);
                Assert.AreEqual("Conflict Switch B Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0);
                WorkspaceStateData detachedConflictA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(detachedConflictA.pendingTagEdit);
                Assert.AreEqual(TagEditState.Conflict, detachedConflictA.pendingTagEdit.state);
                Assert.AreEqual(libraryKeyA, detachedConflictA.pendingTagEdit.libraryKey);
                Assert.AreEqual("tag-a", detachedConflictA.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, detachedConflictA.pendingTagEdit.draftTags);
                WorkspaceStateData untouchedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(untouchedB.pendingTagEdit);
                Assert.IsNull(untouchedB.lastTagUndo);
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-b"));
                Assert.AreEqual("tag-b", controller.SelectedItemId);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                gateway.ActivateSecondLibrary(false);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(libraryKeyA, controller.LibraryKey);
                Assert.AreEqual("Conflict Switch A Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Conflict, controller.TagState,
                    "Returning to A must restore its conflict state with user/remote separation intact.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.AreEqual(2, controller.TagSession.DraftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "DraftTag"), 0);
                Assert.IsTrue(Array.IndexOf(controller.TagSession.DraftTags, "External") < 0,
                    "The kept user draft must not merge External during switch restore.");
                Assert.IsNotNull(controller.TagSession.LatestRemoteItem);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.LatestRemoteItem.tags, "External"), 0);
                Assert.IsNotNull(controller.SelectedItem);
                Assert.GreaterOrEqual(Array.IndexOf(controller.SelectedItem.tags, "External"), 0);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Restoring a conflict on switch-back must never write.");
                Assert.IsNotNull(controller.Notice);
                Assert.IsTrue(controller.Notice.Contains("恢复") || controller.Notice.Contains("变化"),
                    "Restoring a conflict should explain the remote change: " + controller.Notice);
                WorkspaceStateData restoredConflictA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(restoredConflictA.pendingTagEdit);
                Assert.AreEqual(TagEditState.Conflict, restoredConflictA.pendingTagEdit.state);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, restoredConflictA.pendingTagEdit.draftTags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);

                controller.ReloadLatestTagConflict();
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsFalse(controller.IsTagDraftDirty);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "External"), 0);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("没有执行写入", controller.Notice);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0);
                controller.DiscardTagsForClose();
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                WorkspaceStateData clearedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNull(clearedA.pendingTagEdit);
                Assert.IsNull(clearedA.lastTagUndo);
                Assert.IsNull(new WorkspaceStateStore(projectRoot).Load(libraryKeyB).pendingTagEdit);
                Assert.GreaterOrEqual(Array.IndexOf(gateway.CatalogItems[0].tags, "External"), 0);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_LibrarySwitchWithNotAppliedDraft_DetachesToOriginalAndRetriesExplicitly()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleNotAppliedSwitchA_" + token,
                LibraryDisplayName = "Not Applied Switch A Library",
                SecondLibraryRoot = "Z:/EagleNotAppliedSwitchB_" + token,
                SecondLibraryDisplayName = "Not Applied Switch B Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-a", name = "not_applied_switch_a_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            gateway.SecondCatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-b", name = "not_applied_switch_b_probe", ext = "png",
                    size = 400, width = 16, height = 16,
                    tags = new[] { "OtherLibrary" }, folders = new[] { "fluid" },
                    modificationTime = 200, lastModified = 200
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKeyA = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-a"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                gateway.IgnoreNextUpdateTags = true;
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags,
                    "The simulated save write was a no-op.");

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.NotApplied, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconcile confirmed non-application without writing.");
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.AreEqual(2, controller.TagSession.DraftTags.Length);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "DraftTag"), 0);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("写入未生效", controller.Notice);
                WorkspaceStateData notAppliedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(notAppliedA.pendingTagEdit);
                Assert.AreEqual(TagEditState.NotApplied, notAppliedA.pendingTagEdit.state);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, notAppliedA.pendingTagEdit.draftTags);
                Assert.IsFalse(notAppliedA.pendingTagEdit.hasPendingWrite);

                gateway.ActivateSecondLibrary(true);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                string libraryKeyB = controller.LibraryKey;
                Assert.AreNotEqual(libraryKeyA, libraryKeyB);
                Assert.AreEqual("Not Applied Switch B Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.Detached, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                WorkspaceStateData detachedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(detachedA.pendingTagEdit);
                Assert.AreEqual(TagEditState.NotApplied, detachedA.pendingTagEdit.state);
                Assert.AreEqual(libraryKeyA, detachedA.pendingTagEdit.libraryKey);
                Assert.AreEqual("tag-a", detachedA.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, detachedA.pendingTagEdit.draftTags);
                WorkspaceStateData untouchedB = new WorkspaceStateStore(projectRoot).Load(libraryKeyB);
                Assert.IsNull(untouchedB.pendingTagEdit);
                Assert.IsNull(untouchedB.lastTagUndo);

                gateway.ActivateSecondLibrary(false);
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(libraryKeyA, controller.LibraryKey);
                Assert.AreEqual("Not Applied Switch A Library", controller.Snapshot.LibraryName);
                Assert.AreEqual(TagEditState.NotApplied, controller.TagState,
                    "Returning to A must restore the not-applied draft for an explicit retry.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Restoring a NotApplied draft must not retry the write automatically.");
                Assert.AreEqual("tag-a", controller.TagSession.ItemId);
                Assert.IsNotNull(controller.TagSession.DraftTags);
                Assert.GreaterOrEqual(Array.IndexOf(controller.TagSession.DraftTags, "DraftTag"), 0);
                Assert.IsFalse(string.IsNullOrEmpty(controller.Notice));
                WorkspaceStateData restoredA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNotNull(restoredA.pendingTagEdit);
                Assert.AreEqual(TagEditState.NotApplied, restoredA.pendingTagEdit.state);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, restoredA.pendingTagEdit.draftTags);

                Task<bool> retrySave = controller.SaveTagsAsync();
                yield return WaitForTask(retrySave);
                Assert.IsTrue(retrySave.Result,
                    "The restored NotApplied draft should save when the user explicitly retries.");
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Only the explicit manual retry sends a second write.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(new[] { "OtherLibrary" }, gateway.SecondCatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual("tag-a", controller.LastTagUndo.itemId);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                WorkspaceStateData savedA = new WorkspaceStateStore(projectRoot).Load(libraryKeyA);
                Assert.IsNull(savedA.pendingTagEdit);
                Assert.IsNotNull(savedA.lastTagUndo);
                Assert.IsNull(new WorkspaceStateStore(projectRoot).Load(libraryKeyB).pendingTagEdit);
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_RequestSaveForClose_InvokesOnlyWhenConfirmedAndPersistsPendingOnFailure()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleSaveForCloseTestLibrary_" + token,
                LibraryDisplayName = "Save For Close Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "save_for_close_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                int closeSavedCount = 0;
                controller.SavedForClose += () => closeSavedCount++;
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKey = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Assert.AreEqual(0, gateway.UpdateTagsCalls);
                Assert.AreEqual(0, closeSavedCount);

                yield return WaitForTask(controller.RequestSaveForCloseAsync());
                Assert.AreEqual(1, closeSavedCount,
                    "A confirmed save-for-close should notify the caller exactly once.");
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                WorkspaceStateData saved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(saved.pendingTagEdit);
                Assert.IsNotNull(saved.lastTagUndo);

                yield return WaitForTask(controller.BeginTagEditingAsync());
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                controller.AddTagToDraft("SecondDraft");
                Assert.IsTrue(controller.IsTagDraftDirty);
                gateway.FailReadAfterUpdate = true;
                yield return WaitForTask(controller.RequestSaveForCloseAsync());
                Assert.AreEqual(1, closeSavedCount,
                    "An unconfirmed save-for-close must not invoke SavedForClose and proceed to close.");
                Assert.AreEqual(2, gateway.UpdateTagsCalls);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(new[] { "Original", "DraftTag", "SecondDraft" }, gateway.CatalogItems[0].tags,
                    "The second write reached EAGLE even though readback failed.");
                Assert.IsFalse(string.IsNullOrEmpty(controller.Notice));
                WorkspaceStateData pending = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pending.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, pending.pendingTagEdit.state);
                Assert.AreEqual("tag-1", pending.pendingTagEdit.itemId);
                Assert.IsTrue(pending.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(new[] { "Original", "DraftTag", "SecondDraft" },
                    pending.pendingTagEdit.pendingDesiredTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" },
                    pending.pendingTagEdit.pendingBeforeTags);
                Assert.IsNotNull(pending.lastTagUndo,
                    "The previous saved undo record remains stored while a newer save is pending.");
                Assert.AreEqual(new[] { "Original" }, pending.lastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, pending.lastTagUndo.afterTags);

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Reconciling the save-for-close failure is read-only.");
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag", "SecondDraft" }, controller.LastTagUndo.afterTags);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNotNull(reconciled.lastTagUndo);
                Assert.AreEqual(1, closeSavedCount,
                    "Reconciling later must not retroactively fire a saved-for-close callback.");
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_OfflineUndo_PreservesRecordWithoutWriting_ThenUndoesAfterRefresh()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleOfflineUndoTestLibrary_" + token,
                LibraryDisplayName = "Offline Undo Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "offline_undo_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKey = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                WorkspaceStateData saved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(saved.lastTagUndo);
                Assert.IsNull(saved.pendingTagEdit);

                gateway.Offline = true;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(PickerConnectionState.Offline, controller.ConnectionState);
                Assert.IsTrue(controller.IsUsingStaleSnapshot);
                Assert.IsFalse(controller.IsConnected);
                Assert.IsNotNull(controller.LastTagUndo,
                    "Going offline must not discard the persisted tag undo record.");
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                yield return WaitForTask(controller.UndoLastTagSaveAsync());
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Offline undo must be rejected before any write or pending snapshot is sent.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNotNull(controller.LastTagUndo,
                    "The undo record must remain after offline rejection.");
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("离线", controller.Notice);
                StringAssert.Contains("撤销记录已保留", controller.Notice);
                WorkspaceStateData offlineRejected = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(offlineRejected.lastTagUndo);
                Assert.IsNull(offlineRejected.pendingTagEdit);

                gateway.Offline = false;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.IsFalse(controller.IsUsingStaleSnapshot);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                yield return WaitForTask(controller.UndoLastTagSaveAsync());
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "After reconnect, the retained undo performs exactly one write.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNull(controller.LastTagUndo);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("已撤销上次标签保存", controller.Notice);
                WorkspaceStateData undone = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(undone.pendingTagEdit);
                Assert.IsNull(undone.lastTagUndo);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_OfflineSave_RejectsWithoutWriteAndKeepsDraft_ThenSavesAfterRefresh()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleOfflineSaveTestLibrary_" + token,
                LibraryDisplayName = "Offline Save Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "offline_save_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKey = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual(0, gateway.UpdateTagsCalls);

                gateway.Offline = true;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(PickerConnectionState.Offline, controller.ConnectionState);
                Assert.IsFalse(controller.IsConnected);
                Assert.IsTrue(controller.IsUsingStaleSnapshot);
                Assert.AreEqual(TagEditState.Editing, controller.TagState,
                    "A failed offline refresh must not destroy the live tag draft.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);

                Task<bool> offlineSave = controller.SaveTagsAsync();
                yield return WaitForTask(offlineSave);
                Assert.IsFalse(offlineSave.Result);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Offline save must be rejected before any POST is sent.");
                Assert.AreEqual(new[] { "Original" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.IsNull(controller.LastTagUndo);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("离线", controller.Notice);
                StringAssert.Contains("草稿已保留", controller.Notice);
                WorkspaceStateData offlineDraft = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(offlineDraft.pendingTagEdit);
                Assert.AreEqual(TagEditState.Editing, offlineDraft.pendingTagEdit.state);
                Assert.AreEqual("tag-1", offlineDraft.pendingTagEdit.itemId);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, offlineDraft.pendingTagEdit.draftTags);
                Assert.IsFalse(offlineDraft.pendingTagEdit.hasPendingWrite);
                Assert.IsNull(offlineDraft.lastTagUndo);

                gateway.Offline = false;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.IsFalse(controller.IsUsingStaleSnapshot);
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsTagDraftDirty);
                Assert.AreEqual("tag-1", controller.TagSession.ItemId);
                Assert.AreEqual(0, gateway.UpdateTagsCalls,
                    "Online refresh alone must not automatically save the retained draft.");

                Task<bool> onlineSave = controller.SaveTagsAsync();
                yield return WaitForTask(onlineSave);
                Assert.IsTrue(onlineSave.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "The explicit save after reconnect sends exactly one write.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("已保存标签", controller.Notice);
                WorkspaceStateData saved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(saved.pendingTagEdit);
                Assert.IsNotNull(saved.lastTagUndo);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_OfflineReconcile_FailsSafelyWithoutWrite_ThenConfirmsAfterRefresh()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleOfflineReconcileTestLibrary_" + token,
                LibraryDisplayName = "Offline Reconcile Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "offline_reconcile_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKey = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                gateway.FailReadAfterUpdate = true;
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsFalse(saving.Result);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                WorkspaceStateData pending = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(pending.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, pending.pendingTagEdit.state);

                gateway.Offline = true;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(PickerConnectionState.Offline, controller.ConnectionState);
                Assert.IsTrue(controller.IsUsingStaleSnapshot);
                Assert.IsFalse(controller.IsConnected);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState,
                    "Going offline must preserve the pending write for later reconciliation.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState,
                    "Failed offline reconcile must leave the write pending rather than assume failure or success.");
                Assert.IsTrue(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconcile must never send a tag write even when the read fails.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNull(controller.LastTagUndo);
                Assert.IsNotNull(controller.Notice);
                Assert.IsTrue(controller.Notice.Contains("核对失败") || controller.Notice.Contains("仍未确认"),
                    "Offline reconcile should explain that confirmation remains pending: " + controller.Notice);
                WorkspaceStateData failedReconcile = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNotNull(failedReconcile.pendingTagEdit);
                Assert.AreEqual(TagEditState.PendingConfirmation, failedReconcile.pendingTagEdit.state);
                Assert.IsTrue(failedReconcile.pendingTagEdit.hasPendingWrite);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, failedReconcile.pendingTagEdit.pendingDesiredTags);
                Assert.IsNull(failedReconcile.lastTagUndo);

                gateway.Offline = false;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.AreEqual(TagEditState.PendingConfirmation, controller.TagState);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Reconnect/refresh must not replay the pending save automatically.");

                yield return WaitForTask(controller.ReconcileTagAsync());
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls,
                    "Successful reconcile is read-only and confirms the original single write.");
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual("tag-1", controller.LastTagUndo.itemId);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("标签写入已生效", controller.Notice);
                WorkspaceStateData reconciled = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(reconciled.pendingTagEdit);
                Assert.IsNotNull(reconciled.lastTagUndo);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator PickerController_OfflineBeginTagEditing_RejectedKeepsUndo_ThenOnlineEditSavesOnce()
        {
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var gateway = new UiFakeGateway
            {
                LibraryRoot = "Z:/EagleOfflineBeginTagTestLibrary_" + token,
                LibraryDisplayName = "Offline Begin Tag Test Library"
            };
            gateway.CatalogItems = new[]
            {
                new EagleItem
                {
                    id = "tag-1", name = "offline_begin_tag_probe", ext = "png",
                    size = 300, width = 16, height = 16,
                    tags = new[] { "Original" }, folders = new[] { "fluid" },
                    modificationTime = 100, lastModified = 100
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway,
                    new ProjectSettingsStore(projectRoot),
                    new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                yield return WaitForTask(controller.InitializeAsync());
                string libraryKey = controller.LibraryKey;
                yield return WaitForTask(controller.RequestSelectItemAsync("tag-1"));
                yield return WaitForTask(controller.BeginTagEditingAsync());
                controller.AddTagToDraft("DraftTag");
                Task<bool> saving = controller.SaveTagsAsync();
                yield return WaitForTask(saving);
                Assert.IsTrue(saving.Result);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.afterTags);

                gateway.Offline = true;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.AreEqual(PickerConnectionState.Offline, controller.ConnectionState);
                Assert.IsFalse(controller.IsConnected);
                Assert.IsTrue(controller.IsUsingStaleSnapshot);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);

                yield return WaitForTask(controller.BeginTagEditingAsync());
                Assert.AreEqual(TagEditState.Idle, controller.TagState,
                    "Offline begin-edit must be rejected without creating or loading a draft.");
                Assert.IsFalse(controller.IsEditingTags);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, gateway.CatalogItems[0].tags);
                Assert.IsNotNull(controller.LastTagUndo,
                    "Rejected offline begin-edit must not discard the existing undo record.");
                Assert.IsNotNull(controller.Notice);
                StringAssert.Contains("离线", controller.Notice);
                Assert.IsTrue(controller.Notice.Contains("禁用") || controller.Notice.Contains("刷新"),
                    "Offline begin-edit notice should explain why editing is unavailable: " + controller.Notice);
                WorkspaceStateData offlineWorkspace = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(offlineWorkspace.pendingTagEdit);
                Assert.IsNotNull(offlineWorkspace.lastTagUndo);

                gateway.Offline = false;
                yield return WaitForTask(controller.RefreshCatalogAsync());
                Assert.IsTrue(controller.IsConnected);
                Assert.IsFalse(controller.IsUsingStaleSnapshot);
                yield return WaitForTask(controller.BeginTagEditingAsync());
                Assert.AreEqual(TagEditState.Editing, controller.TagState);
                Assert.IsTrue(controller.IsEditingTags);
                Assert.IsFalse(controller.IsTagDraftDirty);
                Assert.AreEqual(1, gateway.UpdateTagsCalls);
                controller.AddTagToDraft("OnlineDraft");
                Assert.IsTrue(controller.IsTagDraftDirty);
                Task<bool> secondSave = controller.SaveTagsAsync();
                yield return WaitForTask(secondSave);
                Assert.IsTrue(secondSave.Result);
                Assert.AreEqual(2, gateway.UpdateTagsCalls,
                    "Only the explicit online save sends the next write.");
                Assert.AreEqual(new[] { "Original", "DraftTag", "OnlineDraft" }, gateway.CatalogItems[0].tags);
                Assert.AreEqual(TagEditState.Idle, controller.TagState);
                Assert.IsNotNull(controller.LastTagUndo);
                Assert.AreEqual(new[] { "Original", "DraftTag" }, controller.LastTagUndo.beforeTags);
                Assert.AreEqual(new[] { "Original", "DraftTag", "OnlineDraft" }, controller.LastTagUndo.afterTags);
                WorkspaceStateData saved = new WorkspaceStateStore(projectRoot).Load(libraryKey);
                Assert.IsNull(saved.pendingTagEdit);
                Assert.IsNotNull(saved.lastTagUndo);
                Assert.AreEqual(new[] { "Original", "DraftTag", "OnlineDraft" }, saved.lastTagUndo.afterTags);
            }
            finally
            {
                if (controller != null)
                    controller.Dispose();
            }
        }

        private static IEnumerator WaitForTask(Task task)
        {
            while (!task.IsCompleted)
                yield return null;
            if (task.IsFaulted && task.Exception != null)
                throw task.Exception;
            if (task.IsCanceled)
                Assert.Fail("Async task was canceled.");
        }
    }
}
