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
    public sealed class V23TrialSessionTests
    {
        private sealed class TrialGateway : IEagleGateway
        {
            public Task<EagleLibraryData> GetLibraryAsync(CancellationToken token) =>
                Task.FromResult(new EagleLibraryData());
            public Task<EagleItemPage> GetItemsPageAsync(int limit, int offset, CancellationToken token) =>
                Task.FromResult(new EagleItemPage());
            public Task<string> GetItemFilePathAsync(string itemId, CancellationToken token) =>
                Task.FromResult<string>(null);
            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken token) =>
                Task.FromResult<EagleItem>(null);
            public Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags, CancellationToken token) =>
                Task.FromResult<EagleItem>(null);
        }

        [UnityTest]
        public IEnumerator Filters_AllSixOfficialConditionsUseRealMetadataAndQueryResults()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EagleItemListResponse parsedPalette = EagleJson.ParseItemListResponse(
                "{\"status\":\"success\",\"data\":[{\"id\":\"px\",\"name\":\"Pink\",\"ext\":\"png\",\"width\":64,\"height\":64,\"rating\":4," +
                "\"palettes\":[{\"color\":[216,27,96],\"ratio\":88.5},{\"color\":[10,20,30],\"ratio\":4}]}]}");
            Assert.IsNotNull(parsedPalette.data);
            Assert.AreEqual(1, parsedPalette.data.Length);
            Assert.AreEqual(4, parsedPalette.data[0].rating);
            Assert.IsNotNull(parsedPalette.data[0].palettes,
                "Gateway item/list JSON must retain palettes for real color filtering.");
            Assert.AreEqual(2, parsedPalette.data[0].palettes.Length);
            Assert.AreEqual(216, parsedPalette.data[0].palettes[0].color[0]);
            Assert.AreEqual(27, parsedPalette.data[0].palettes[0].color[1]);
            Assert.AreEqual(96, parsedPalette.data[0].palettes[0].color[2]);
            EagleItem a = MakeItem("a", "FireWide", 5);
            a.tags = new[] { "fire", "red" };
            a.folders = new[] { "fluid" };
            a.width = 1024; a.height = 512; a.rating = 5; a.ext = "png";
            a.palettes = new[] { new EaglePaletteColor { color = new[] { 255, 0, 0 }, ratio = 80f } };
            EagleItem b = MakeItem("b", "IceSquare", 4);
            b.tags = new[] { "ice" };
            b.folders = new[] { "flames" };
            b.width = 512; b.height = 512; b.rating = 2; b.ext = "dds";
            b.palettes = new[] { new EaglePaletteColor { color = new[] { 0, 0, 255 }, ratio = 90f } };
            EagleItem c = MakeItem("c", "FireTall", 3);
            c.tags = new[] { "fire", "ice" };
            c.folders = new[] { "flames" };
            c.width = 512; c.height = 1024; c.rating = 0; c.ext = "png";
            c.palettes = new[] { new EaglePaletteColor { color = new[] { 0, 255, 0 }, ratio = 90f } };
            EagleItem d = MakeItem("d", "TgaWide", 2);
            d.tags = new string[0];
            d.folders = new[] { "fluid" };
            d.width = 256; d.height = 128; d.rating = 3; d.ext = "tga";
            d.palettes = new[] { new EaglePaletteColor { color = new[] { 255, 255, 0 }, ratio = 90f } };
            var gateway = new CommitGateway
            {
                LibraryPath = _library,
                Items = new[] { a, b, c, d },
                Folders = new[]
                {
                    new EagleFolder { id = "fluid", name = "Fluid", children = new EagleFolder[0] },
                    new EagleFolder { id = "flames", name = "Flames", children = new EagleFolder[0] }
                }
            };
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(gateway,
                    new ProjectSettingsStore(projectRoot), new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                controller.ClearAllQueryFilters();
                yield return WaitForFilterCount(controller, 4);
                controller.ToggleTagFilter("fire");
                for (int i = 0; i < 160 && controller.Result.TotalCount != 2; i++) yield return null;
                Assert.AreEqual(2, controller.Result.TotalCount);
                controller.SetTagMatchAll(true);
                controller.ToggleTagFilter("ice");
                for (int i = 0; i < 160 && controller.Result.TotalCount != 1; i++) yield return null;
                Assert.AreEqual(1, controller.Result.TotalCount);
                Assert.AreEqual("c", controller.Result.Items[0].id);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);

                controller.ToggleFolderCondition("fluid");
                yield return WaitForFilterCount(controller, 2);
                controller.ToggleShapeFilter(CatalogShape.LongHorizontal);
                yield return WaitForFilterCount(controller, 2);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);

                controller.ToggleRatingFilter(5);
                yield return WaitForFilterCount(controller, 1);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);
                controller.ToggleUnratedFilter();
                yield return WaitForFilterCount(controller, 1);
                Assert.AreEqual("c", controller.Result.Items[0].id);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);

                controller.ToggleExtensionFilter("dds");
                yield return WaitForFilterCount(controller, 1);
                Assert.AreEqual("b", controller.Result.Items[0].id);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);

                controller.SetColorFilter("FF0000", 92f);
                yield return WaitForFilterCount(controller, 1);
                Assert.AreEqual("a", controller.Result.Items[0].id);
                controller.ClearConditionFilters();
                yield return WaitForFilterCount(controller, 4);
                Assert.AreEqual("Shape", CatalogQueryEngine.ClassifyShape(256, 128) == CatalogShape.LongHorizontal
                    ? "Shape" : "failed");
            }
            finally
            {
                if (controller != null) controller.Dispose();
            }
        }

        private static IEnumerator WaitForFilterCount(PickerSessionController controller, int expected)
        {
            for (int i = 0; i < 160 &&
                 (controller.Result == null || controller.Result.TotalCount != expected); i++)
                yield return null;
            Assert.IsNotNull(controller.Result);
            Assert.AreEqual(expected, controller.Result.TotalCount,
                "Unexpected filtered result count; query=" + controller.ActiveQuerySignature);
        }

        private sealed class CommitGateway : IEagleGateway
        {
            public string LibraryPath;
            public EagleItem[] Items = new EagleItem[0];
            public EagleFolder[] Folders = new[]
            {
                new EagleFolder { id = "fluid", name = "Fluid", children = new EagleFolder[0] }
            };
            public Task<EagleLibraryData> GetLibraryAsync(CancellationToken token) =>
                Task.FromResult(new EagleLibraryData
                {
                    library = new EagleLibraryDescriptor { path = LibraryPath, name = "V23 Commit Library" },
                    folders = Folders
                });
            public Task<EagleItemPage> GetItemsPageAsync(int limit, int offset, CancellationToken token) =>
                Task.FromResult(new EagleItemPage { items = offset == 0 ? Items : new EagleItem[0], offset = offset, limit = limit });
            public Task<string> GetItemFilePathAsync(string itemId, CancellationToken token) =>
                Task.FromResult<string>(null);
            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken token) =>
                Task.FromResult(Array.Find(Items, i => i != null && i.id == itemId));
            public Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags, CancellationToken token) =>
                Task.FromResult<EagleItem>(null);
        }

        private sealed class ControlledDecoder : IImageDecoder
        {
            public ManualResetEventSlim EnteredFirst = new ManualResetEventSlim(false);
            public ManualResetEventSlim ReleaseFirst = new ManualResetEventSlim(false);
            private int _calls;

            public bool TryDecode(byte[] sourceBytes, int maxDimension, out DecodedImage image, out string error)
            {
                int call = Interlocked.Increment(ref _calls);
                if (call == 1)
                {
                    EnteredFirst.Set();
                    ReleaseFirst.Wait(5000);
                }
                byte seed = sourceBytes != null && sourceBytes.Length > 0 ? sourceBytes[0] : (byte)0;
                const int size = 4;
                byte[] rgba = new byte[size * size * 4];
                byte r = (byte)Math.Min(255, 20 + seed * 13);
                byte g = (byte)Math.Min(255, 30 + seed * 7);
                byte b = (byte)Math.Min(255, 40 + seed * 3);
                for (int i = 0; i < rgba.Length; i += 4)
                {
                    rgba[i] = r; rgba[i + 1] = g; rgba[i + 2] = b; rgba[i + 3] = 255;
                }
                image = new DecodedImage { width = size, height = size, rgbaBottomUp = rgba };
                error = null;
                return true;
            }
        }

        private sealed class SolidColorDecoder : IImageDecoder
        {
            private readonly Color32 _color;
            public SolidColorDecoder(byte r, byte g, byte b) { _color = new Color32(r, g, b, 255); }
            public bool TryDecode(byte[] sourceBytes, int maxDimension, out DecodedImage image, out string error)
            {
                const int size = 8;
                byte[] rgba = new byte[size * size * 4];
                for (int i = 0; i < rgba.Length; i += 4)
                {
                    rgba[i] = _color.r; rgba[i + 1] = _color.g; rgba[i + 2] = _color.b; rgba[i + 3] = 255;
                }
                image = new DecodedImage { width = size, height = size, rgbaBottomUp = rgba };
                error = null;
                return true;
            }
        }

        private string _root;
        private string _library;
        private EagleTextureImporter _importer;
        private Material _material;
        private GameObject _go;
        private MeshRenderer _renderer;
        private Texture2D _oldTexture;
        private TextureTrialSession _session;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "EagleV23Trial_" + Guid.NewGuid().ToString("N"));
            _library = Path.Combine(_root, "Test.library");
            Directory.CreateDirectory(_library);
            _importer = new EagleTextureImporter(new TrialGateway(), _root);
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Assert.IsNotNull(shader);
            _material = new Material(shader) { name = "TrialMaterial" };
            Assert.IsTrue(_material.HasProperty("_MainTex"));
            _oldTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "PersistedOld" };
            _oldTexture.SetPixels32(new[] { new Color32(12, 34, 56, 255), new Color32(12, 34, 56, 255),
                new Color32(12, 34, 56, 255), new Color32(12, 34, 56, 255) });
            _oldTexture.Apply(false, false);
            _material.SetTexture("_MainTex", _oldTexture);
            _go = new GameObject("V23TrialRenderer");
            _renderer = _go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
        }

        [TearDown]
        public void TearDown()
        {
            if (_session != null) _session.Dispose();
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            if (_oldTexture != null) UnityEngine.Object.DestroyImmediate(_oldTexture);
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch { }
        }

        private EagleItem MakeItem(string id, string name, byte seed)
        {
            string info = Path.Combine(_library, "images", id + ".info");
            Directory.CreateDirectory(info);
            File.WriteAllBytes(Path.Combine(info, name + ".png"), new[] { seed, (byte)1, (byte)2 });
            return new EagleItem
            {
                id = id, name = name, ext = "png", width = 4, height = 4, size = 3,
                tags = new string[0], folders = new string[0],
                modificationTime = 100 + seed, lastModified = 100 + seed
            };
        }

        private static IEnumerator WaitTrial(TextureTrialSession session, TextureTrialPhase phase)
        {
            for (int i = 0; i < 500; i++)
            {
                if (session.Phase == phase) yield break;
                yield return null;
            }
            Assert.Fail("Trial did not reach " + phase + " (current " + session.Phase + ": " + session.Status.message + ")");
        }

        private static MaterialPropertyBlock ReadBlock(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, 0);
            return block;
        }

        private static Color RenderCenterPixel(Camera camera, RenderTexture target)
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var shot = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                shot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                shot.Apply(false, false);
                return shot.GetPixel(target.width / 2, target.height / 2);
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(shot);
            }
        }

        private static Mesh MakeQuad()
        {
            var mesh = new Mesh { name = "TrialProbeQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int CountDescendantsWithClass(VisualElement root, string className)
        {
            int count = 0;
            foreach (VisualElement child in root.Children())
            {
                if (child.ClassListContains(className))
                    count++;
                count += CountDescendantsWithClass(child, className);
            }
            return count;
        }

        private static List<string> CollectLabelTexts(VisualElement root)
        {
            var texts = new List<string>();
            foreach (VisualElement child in root.Children())
            {
                if (child is Label label && label.text != null)
                    texts.Add(label.text);
                if (child is Button button && !string.IsNullOrEmpty(button.text))
                    texts.Add(button.text);
                texts.AddRange(CollectLabelTexts(child));
            }
            return texts;
        }

        [UnityTest]
        public IEnumerator InteractionSemantics_LayoutUsesRealDropdownsFilterIsDedicatedAndSearchIsInline()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EagleItem a = MakeItem("a", "Alpha", 3);
            File.WriteAllBytes(Path.Combine(_library, "images", "a.info", "Alpha.png"), EncodeSolidPng(30, 150, 220));
            var gateway = new CommitGateway { LibraryPath = _library, Items = new[] { a } };
            PickerSessionController controller = null;
            PickerMinimalView view = null;
            try
            {
                controller = new PickerSessionController(gateway,
                    new ProjectSettingsStore(projectRoot), new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync("a");
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                Assert.IsNotNull(layout);
                var doc = new VisualElement();
                layout.CloneTree(doc);
                view = new PickerMinimalView(controller, doc, null);
                MethodInfo arrangement = typeof(PickerMinimalView).GetMethod(
                    "ShowToolbarArrangementPanel", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(arrangement);
                arrangement.Invoke(view, null);
                VisualElement popupItems = doc.Q("v2-popup-items");
                Assert.IsNotNull(popupItems);
                Assert.AreEqual(0, CountDescendantsWithClass(popupItems, "v2-layout-choice-group"),
                    "Arrangement must not use wrapping choice grids that overlap rows.");
                Assert.GreaterOrEqual(CountDescendantsWithClass(popupItems, "v2-layout-dropdown"), 2,
                    "Density and sort field each use one real disclosure dropdown.");
                var labels = CollectLabelTexts(popupItems);
                Assert.IsTrue(labels.Exists(l => l.StartsWith("自适应 · ") && l.EndsWith(" ▾")));
                Assert.IsTrue(labels.Contains("排列方式"));
                view.ClosePopup();

                MethodInfo filter = typeof(PickerMinimalView).GetMethod(
                    "ShowToolbarFilterMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(filter);
                filter.Invoke(view, null);
                Assert.IsFalse(view.IsPopupOpen,
                    "The funnel shows an inline horizontal condition bar, not a modal popup.");
                VisualElement filterBar = doc.Q("v2-filter-bar");
                Assert.IsNotNull(filterBar);
                Assert.AreEqual(DisplayStyle.Flex, filterBar.style.display.value);
                Assert.AreEqual("颜色", doc.Q<Button>("v2-filter-condition-color").text);
                Assert.AreEqual("标签", doc.Q<Button>("v2-filter-condition-tag").text);
                Assert.AreEqual("形状", doc.Q<Button>("v2-filter-condition-shape").text);
                Assert.AreEqual("评分", doc.Q<Button>("v2-filter-condition-rating").text);
                Assert.AreEqual("格式", doc.Q<Button>("v2-filter-condition-format").text);
                string folderChip = doc.Q<Button>("v2-filter-condition-folder").text;
                Assert.AreEqual("文件夹", folderChip,
                    "Sidebar directory navigation is not a top filter condition chip.");
                Assert.AreEqual("清除筛选", doc.Q<Button>("v2-filter-bar-clear").text);
                MethodInfo formatMenu = typeof(PickerMinimalView).GetMethod(
                    "ShowFilterFormatMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(formatMenu);
                formatMenu.Invoke(view, new object[] { doc.Q<Button>("v2-filter-condition-format") });
                Assert.IsTrue(view.IsPopupOpen);
                Assert.AreEqual(0, CountDescendantsWithClass(popupItems, "v2-layout-toggle-row"),
                    "Filter condition menus must not contain arrangement/display switches.");
                labels = CollectLabelTexts(popupItems);
                Assert.IsTrue(labels.Contains("格式"));
                Assert.IsTrue(labels.Contains("全部可导入"));
                Assert.IsTrue(labels.Contains("PNG") || labels.Contains("DDS") || labels.Contains("TGA"));
                Assert.IsTrue(labels.Contains("选择 左键  排除 右键"));
                Assert.GreaterOrEqual(CountDescendantsWithClass(popupItems, "v2-filter-checkbox"), 2,
                    "Condition rows use native-style checkboxes rather than a text-only menu.");
                Assert.IsFalse(doc.Q("v2-menu-filter-row").ClassListContains("is-hidden"),
                    "Condition submenu exposes its own in-menu search.");
                Assert.IsFalse(labels.Contains("布局方式") || labels.Contains("排列方式"));
                view.ClosePopup();
                Assert.AreEqual(DisplayStyle.Flex, filterBar.style.display.value,
                    "Closing a condition menu leaves the filter bar visible.");
                filter.Invoke(view, null);
                Assert.AreEqual(DisplayStyle.None, filterBar.style.display.value,
                    "The same funnel toggles the filter bar closed.");

                view.ShowSearch();
                Assert.IsFalse(view.IsPopupOpen,
                    "Search is inline in the top bar, matching EAGLE, not a modal overlay.");
                TextField inlineInput = doc.Q<TextField>("v2-toolbar-search-input");
                Assert.AreEqual("搜索", inlineInput.textEdition.placeholder,
                    "Inline search is always present with EAGLE's 搜索 placeholder.");
                Assert.AreEqual(DisplayStyle.None,
                    doc.Q<Label>("v2-toolbar-search-hint").style.display.value);
                Assert.IsFalse(string.IsNullOrEmpty(doc.Q<TextField>("v2-toolbar-search-input").tooltip));
                Assert.IsTrue(PickerSessionController.EffectiveQueryDescending(CatalogSortMode.Name, true));
                Assert.IsFalse(PickerSessionController.EffectiveQueryDescending(CatalogSortMode.Size, true),
                    "User-facing descending means largest-first, which reverses the engine natural Size comparator.");
                Assert.IsTrue(PickerSessionController.EffectiveQueryDescending(CatalogSortMode.Size, false),
                    "User-facing ascending means smallest-first for Size.");
                Assert.IsFalse(PickerSessionController.EffectiveQueryDescending(CatalogSortMode.RelevanceOrNewest, true),
                    "Relevance direction is not reversed to worst-match-first.");
            }
            finally
            {
                if (view != null) view.Dispose();
                if (controller != null) controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator InteractionSemantics_RailFilterFiltersLeftDirectoriesOnlyAndDensitySliderIsPointerDriven()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EagleItem a = MakeItem("a", "Alpha", 3);
            EagleItem b = MakeItem("b", "Beta", 4);
            File.WriteAllBytes(Path.Combine(_library, "images", "a.info", "Alpha.png"), EncodeSolidPng(30, 150, 220));
            File.WriteAllBytes(Path.Combine(_library, "images", "b.info", "Beta.png"), EncodeSolidPng(180, 60, 40));
            var gateway = new CommitGateway
            {
                LibraryPath = _library,
                Items = new[] { a, b },
                Folders = new[]
                {
                    new EagleFolder { id = "fluid", name = "Fluid", children = new EagleFolder[0] },
                    new EagleFolder { id = "flames", name = "Flames", children = new EagleFolder[0] }
                }
            };
            PickerSessionController controller = null;
            PickerMinimalView view = null;
            try
            {
                controller = new PickerSessionController(gateway,
                    new ProjectSettingsStore(projectRoot), new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync("a");
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                Assert.IsNotNull(layout);
                var doc = new VisualElement();
                layout.CloneTree(doc);
                view = new PickerMinimalView(controller, doc, null);
                TextField railFilter = doc.Q<TextField>("v2-rail-filter-input");
                Assert.IsNotNull(railFilter);
                Assert.AreEqual("筛选", railFilter.textEdition.placeholder);
                StringAssert.Contains("左侧目录", doc.Q<Button>("v2-rail-filter-button").tooltip);
                VisualElement toolbar = doc.Q("v2-top-toolbar");
                Assert.Less(toolbar.IndexOf(doc.Q("v2-density-control")),
                    toolbar.IndexOf(doc.Q("v2-toolbar-spacer")),
                    "Density slider sits after title (as native Eagle) rather than being pushed into the right icon group.");
                Assert.Less(toolbar.IndexOf(doc.Q("v2-toolbar-spacer")),
                    toolbar.IndexOf(doc.Q("v2-toolbar-sort")));

                int resultCountBefore = controller.Result != null ? controller.Result.TotalCount : -1;
                string folderBefore = controller.FolderId;
                string searchBefore = controller.SearchText;
                VisualElement categoryHost = doc.Q("v2-category-host");
                Assert.IsTrue(CollectLabelTexts(categoryHost).Contains("Fluid"));
                Assert.IsTrue(CollectLabelTexts(categoryHost).Contains("Flames"));
                view.SetRailCategoryFilterForTests("Flames");
                var filteredLabels = CollectLabelTexts(categoryHost);
                Assert.IsTrue(filteredLabels.Contains("Flames"));
                Assert.IsFalse(filteredLabels.Contains("Fluid"),
                    "Bottom-left filter narrows the left directory list, not the item grid query.");
                Assert.AreEqual(resultCountBefore, controller.Result.TotalCount);
                Assert.AreEqual(folderBefore, controller.FolderId);
                Assert.AreEqual(searchBefore, controller.SearchText);
                Assert.AreEqual("", controller.ExtensionFilter);
                view.SetRailCategoryFilterForTests(string.Empty);
                Assert.IsTrue(CollectLabelTexts(categoryHost).Contains("Fluid"));
                Assert.IsTrue(CollectLabelTexts(categoryHost).Contains("Flames"));

                // Seven stops on the native 88px track / 11px knob: every stop
                // must be reachable by a real pointer position, across the full travel.
                VisualElement densityKnob = doc.Q("v2-density-knob");
                Button densityMinus = doc.Q<Button>("v2-density-minus");
                Button densityPlus = doc.Q<Button>("v2-density-plus");
                Assert.IsNotNull(densityKnob);
                Assert.IsNotNull(densityMinus);
                Assert.IsNotNull(densityPlus);
                for (int i = 0; i < PickerDensityScale.Count; i++)
                {
                    float panelX = 5.5f + i * (77f / (PickerDensityScale.Count - 1));
                    view.SetDensityFromPointerForTests(panelX);
                    yield return null;
                    Assert.AreEqual(i, view.DensityForTests,
                        "Pointer at stop " + i + " must select density " + i + " (panelX=" + panelX + ").");
                    Assert.AreEqual(Mathf.Round(i * 77f / (PickerDensityScale.Count - 1)),
                        densityKnob.style.left.value.value, 0.01f,
                        "The knob must move to the pointer-selected stop " + i + ".");
                    Assert.AreEqual(i > PickerDensityScale.MinIndex, densityMinus.enabledSelf,
                        "Minus is enabled except at the smallest stop.");
                    Assert.AreEqual(i < PickerDensityScale.MaxIndex, densityPlus.enabledSelf,
                        "Plus is enabled except at the largest stop.");
                }
                view.SetDensityFromPointerForTests(0f);
                yield return null;
                Assert.AreEqual(PickerDensityScale.MinIndex, view.DensityForTests,
                    "Pointer left of the track clamps to the smallest stop.");
                view.SetDensityFromPointerForTests(120f);
                yield return null;
                Assert.AreEqual(PickerDensityScale.MaxIndex, view.DensityForTests,
                    "Pointer right of the track clamps to the largest stop.");
                ScrollView inspectorScroll = doc.Q<ScrollView>("v2-inspector-scroll");
                Assert.IsNotNull(inspectorScroll);
                Assert.IsTrue(inspectorScroll.ClassListContains("eagle-scroll"),
                    "Inspector rail uses the native-Eagle slim scrollbar skin.");
                VisualElement gridScroll = doc.Q("eagle-grid-scroll");
                Assert.IsNotNull(gridScroll);
                Assert.IsTrue(gridScroll.ClassListContains("eagle-scroll"),
                    "Image wall uses the same native-Eagle slim scrollbar skin.");

                // Right rail texture entries: one compact row per real slot;
                // exactly the controller's active channel is highlighted.
                Shader standard = Shader.Find("Standard");
                Assert.IsNotNull(standard);
                var channelMaterial = new Material(standard) { name = "演示物体材质" };
                try
                {
                    string channelFailure;
                    List<MaterialChannelGroup> channelGroups = MaterialChannelInventory.BuildGroups(
                        new[] { channelMaterial }, out channelFailure);
                    Assert.GreaterOrEqual(channelGroups[0].entries.Count, 3, channelFailure);
                    VisualElement channelSection = doc.Q("v2-channel-section");
                    VisualElement channelList = doc.Q("v2-channel-list");
                    view.SetMaterialChannels(channelGroups, channelMaterial, "_MainTex", string.Empty);
                    yield return null;
                    Assert.IsFalse(channelSection.ClassListContains("is-hidden"),
                        "Channel section is visible after selecting a material/object.");
                    Button materialGroup = channelList.Q<Button>(className: "v2-channel-group");
                    Assert.IsNotNull(materialGroup,
                        "Even a single Material gets a named group header above its texture slots.");
                    StringAssert.Contains("演示物体材质", materialGroup.text);
                    VisualElement channelRows = channelList.Q(className: "v2-channel-rows");
                    Assert.IsNotNull(channelRows);
                    Assert.AreEqual(channelGroups[0].entries.Count, channelRows.childCount);
                    int activeRows = 0;
                    VisualElement activeRow = null;
                    foreach (VisualElement child in channelRows.Children())
                    {
                        if (!child.ClassListContains("v2-channel-row"))
                            continue;
                        if (child.ClassListContains("is-active"))
                        {
                            activeRows++;
                            activeRow = child;
                        }
                    }
                    Assert.AreEqual(1, activeRows, "Only the current preview/import channel is highlighted.");
                    Assert.IsNotNull(activeRow);
                    Assert.IsTrue(CollectLabelTexts(activeRow).Contains("Albedo"),
                        "The active row uses the human-readable channel name.");
                    int initialRemoveButtons = 0;
                    int initialThumbnails = 0;
                    foreach (VisualElement rowChild in channelRows.Children())
                        foreach (VisualElement cell in rowChild.Children())
                        {
                            if (cell.ClassListContains("v2-channel-row-remove"))
                                initialRemoveButtons++;
                            var mainButton = cell as Button;
                            if (mainButton == null)
                                continue;
                            foreach (VisualElement inner in mainButton.Children())
                            {
                                if (!inner.ClassListContains("v2-channel-row-thumb"))
                                    continue;
                                initialThumbnails++;
                                Assert.IsTrue(inner.ClassListContains("is-empty"),
                                    "An unassigned slot shows the neutral dark thumbnail placeholder.");
                            }
                        }
                    Assert.AreEqual(channelGroups[0].entries.Count, initialThumbnails,
                        "Every channel row carries a thumbnail cell.");
                    Assert.AreEqual(0, initialRemoveButtons,
                        "Slots without a texture do not show an irrelevant remove control.");
                    MaterialChannelEntry metallic = MaterialChannelInventory.FindEntry(
                        channelGroups, channelMaterial, "_MetallicGlossMap");
                    Assert.IsNotNull(metallic);
                    view.SetMaterialChannels(channelGroups, channelMaterial,
                        metallic.propertyName, string.Empty);
                    yield return null;
                    Assert.AreEqual("Metallic", metallic.displayName);
                    var slotTexture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "移除入口测试" };
                    try
                    {
                        channelMaterial.SetTexture("_MainTex", slotTexture);
                        channelGroups = MaterialChannelInventory.BuildGroups(
                            new[] { channelMaterial }, out channelFailure);
                        view.SetMaterialChannels(channelGroups, channelMaterial,
                            metallic.propertyName, string.Empty);
                        yield return null;
                        channelRows = channelList.Q(className: "v2-channel-rows");
                        int removeButtons = 0;
                        int thumbnailMatches = 0;
                        string removeTooltip = string.Empty;
                        foreach (VisualElement rowChild in channelRows.Children())
                            foreach (VisualElement cell in rowChild.Children())
                            {
                                if (cell.ClassListContains("v2-channel-row-remove"))
                                {
                                    removeButtons++;
                                    removeTooltip = cell.tooltip ?? string.Empty;
                                }
                                var mainButton = cell as Button;
                                if (mainButton == null)
                                    continue;
                                foreach (VisualElement inner in mainButton.Children())
                                {
                                    var thumbnail = inner as Image;
                                    if (thumbnail != null && thumbnail.ClassListContains("v2-channel-row-thumb") &&
                                        ReferenceEquals(thumbnail.image, slotTexture))
                                        thumbnailMatches++;
                                }
                            }
                        Assert.AreEqual(1, removeButtons,
                            "Only the real slot with a texture gets a remove control.");
                        Assert.AreEqual(1, thumbnailMatches,
                            "The real assigned Texture2D is shown as that row's thumbnail.");
                        StringAssert.Contains("移除", removeTooltip);
                        StringAssert.Contains("撤销", removeTooltip);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(slotTexture);
                    }
                    view.ClearMaterialChannels();
                    Assert.IsTrue(channelSection.ClassListContains("is-hidden"),
                        "Property-field entry can hide channel section again.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(channelMaterial);
                }
            }
            finally
            {
                if (view != null) view.Dispose();
                if (controller != null) controller.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator TrialSession_MeshRendererActuallyChangesPixelsAndRestoreNeverTouchesMaterial()
        {
            if (string.Equals(SystemInfo.graphicsDeviceType.ToString(), "Null", StringComparison.Ordinal))
                Assert.Ignore("Requires a graphics device for real pixel readback.");
            Shader unlit = Shader.Find("Unlit/Texture");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            Assert.IsNotNull(unlit, "A built-in unlit texture shader is required for render probe.");
            Material material = new Material(unlit) { name = "RenderProbeMaterial", hideFlags = HideFlags.HideAndDontSave };
            Camera camera = null;
            RenderTexture target = null;
            Mesh quad = null;
            Texture2D red = null;
            try
            {
                red = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                red.SetPixels32(new[] { new Color32(230, 20, 20, 255), new Color32(230, 20, 20, 255),
                    new Color32(230, 20, 20, 255), new Color32(230, 20, 20, 255) });
                red.Apply(false, false);
                material.SetTexture("_MainTex", red);
                quad = MakeQuad();
                var filter = _go.AddComponent<MeshFilter>();
                filter.sharedMesh = quad;
                _renderer.sharedMaterial = material;
                _go.transform.position = Vector3.zero;
                var cameraGo = new GameObject("TrialProbeCamera") { hideFlags = HideFlags.HideAndDontSave };
                camera = cameraGo.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 0.65f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 10f;
                camera.transform.position = new Vector3(0f, 0f, -2f);
                camera.transform.rotation = Quaternion.identity;
                target = new RenderTexture(32, 32, 16, RenderTextureFormat.ARGB32);
                target.Create();
                Color before = RenderCenterPixel(camera, target);
                Assert.Greater(before.r, 0.45f, "Baseline render must show the persisted red material texture.");
                Assert.Less(before.g, 0.25f);

                EagleItem green = MakeItem("green", "TrialGreen", 8);
                _session = new TextureTrialSession(new SolidColorDecoder(32, 215, 70),
                    new EagleTextureImporter(new TrialGateway(), _root));
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, "_MainTex", "RenderProbeMaterial · _MainTex");
                _session.BindTarget(binding, "lib-key", _library);
                _session.RequestTrial(green, "lib-key", _library);
                yield return WaitTrial(_session, TextureTrialPhase.Active);
                Color during = RenderCenterPixel(camera, target);
                Assert.Greater(during.g, during.r * 1.5f,
                    "MaterialPropertyBlock trial must change the actual rendered Mesh pixels to green.");
                Assert.Greater(during.g, 0.35f);
                Assert.AreSame(red, material.GetTexture("_MainTex"), "Persistent Material stays red during trial.");
                _session.RestoreOriginal(true);
                Color after = RenderCenterPixel(camera, target);
                Assert.Greater(after.r, after.g * 1.5f, "After restore, the rendered Mesh returns to persisted red.");
                Assert.AreSame(red, material.GetTexture("_MainTex"));
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            }
            finally
            {
                if (_session != null) { _session.Dispose(); _session = null; }
                if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
                if (camera != null) UnityEngine.Object.DestroyImmediate(camera.gameObject);
                if (quad != null) UnityEngine.Object.DestroyImmediate(quad);
                if (red != null) UnityEngine.Object.DestroyImmediate(red);
                if (material != null) UnityEngine.Object.DestroyImmediate(material);
            }
        }

        [UnityTest]
        public IEnumerator TrialSession_ParticleRendererChangesRenderedPixelsWithoutRestartingSimulation()
        {
            if (string.Equals(SystemInfo.graphicsDeviceType.ToString(), "Null", StringComparison.Ordinal))
                Assert.Ignore("Requires a graphics device for real particle render readback.");
            Shader unlit = Shader.Find("Unlit/Texture");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            Assert.IsNotNull(unlit);
            var particleGo = new GameObject("TrialProbeParticle");
            Material material = new Material(unlit) { name = "ParticleProbeMaterial", hideFlags = HideFlags.HideAndDontSave };
            Camera camera = null;
            RenderTexture target = null;
            Texture2D red = null;
            try
            {
                red = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                var redPixels = new Color32[16];
                for (int i = 0; i < redPixels.Length; i++) redPixels[i] = new Color32(230, 20, 20, 255);
                red.SetPixels32(redPixels); red.Apply(false, false);
                material.SetTexture("_MainTex", red);
                var ps = particleGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = 5f;
                main.startSpeed = 0f;
                main.startSize = 1.2f;
                main.startRotation = 0f;
                main.maxParticles = 1;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                var shape = ps.shape;
                shape.enabled = false;
                var renderer = particleGo.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(renderer);
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                ps.Simulate(0.2f, true, true);
                Assert.Greater(ps.particleCount, 0, "Simulation must have one live particle before trial.");
                float originalTime = ps.time;
                uint originalSeed = ps.randomSeed;
                bool originalPlaying = ps.isPlaying;
                int originalCount = ps.particleCount;
                var cameraGo = new GameObject("TrialParticleCamera") { hideFlags = HideFlags.HideAndDontSave };
                camera = cameraGo.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 1f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 10f;
                camera.transform.position = new Vector3(0f, 0f, -2f);
                camera.transform.rotation = Quaternion.identity;
                target = new RenderTexture(48, 48, 16, RenderTextureFormat.ARGB32);
                target.Create();
                Color before = RenderCenterPixel(camera, target);
                Assert.Greater(before.r, 0.35f, "Baseline particle render must show red.");
                Assert.Less(before.g, 0.25f);

                _session = new TextureTrialSession(new SolidColorDecoder(32, 215, 70),
                    new EagleTextureImporter(new TrialGateway(), _root));
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { material }, "_MainTex", "ParticleProbeMaterial · _MainTex");
                _session.BindTarget(binding, "lib-key", _library);
                _session.RequestTrial(MakeItem("p", "ParticleGreen", 8), "lib-key", _library);
                yield return WaitTrial(_session, TextureTrialPhase.Active);
                Color during = RenderCenterPixel(camera, target);
                Assert.Greater(during.g, during.r * 1.5f,
                    "ParticleSystemRenderer MaterialPropertyBlock must change actual particle pixels.");
                Assert.AreEqual(originalTime, ps.time, 0.0001f, "Trial must not advance/restart particle simulation.");
                Assert.AreEqual(originalSeed, ps.randomSeed, "Trial must not reseed particles.");
                Assert.AreEqual(originalPlaying, ps.isPlaying, "Trial must not play/restart particles.");
                Assert.AreEqual(originalCount, ps.particleCount, "Trial must not emit or kill particles.");
                _session.RestoreOriginal(true);
                Color after = RenderCenterPixel(camera, target);
                Assert.Greater(after.r, after.g * 1.5f, "Particle render returns to persisted red after restore.");
                Assert.AreEqual(originalTime, ps.time, 0.0001f);
                Assert.AreEqual(originalSeed, ps.randomSeed);
                Assert.AreEqual(originalPlaying, ps.isPlaying);
                Assert.AreSame(red, material.GetTexture("_MainTex"));
            }
            finally
            {
                if (_session != null) { _session.Dispose(); _session = null; }
                if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
                if (camera != null) UnityEngine.Object.DestroyImmediate(camera.gameObject);
                if (particleGo != null) UnityEngine.Object.DestroyImmediate(particleGo);
                if (red != null) UnityEngine.Object.DestroyImmediate(red);
                if (material != null) UnityEngine.Object.DestroyImmediate(material);
            }
        }

        [UnityTest]
        public IEnumerator TrialSession_DecodesOriginalIntoPropertyBlockLeavesMaterialUntouchedAndRestoresBlock()
        {
            EagleItem a = MakeItem("a", "Alpha", 3);
            EagleItem b = MakeItem("b", "Beta", 9);
            var decoder = new ControlledDecoder();
            decoder.ReleaseFirst.Set();
            _session = new TextureTrialSession(decoder, _importer);
            var baseline = new MaterialPropertyBlock();
            baseline.SetColor("_Color", new Color(0.2f, 0.4f, 0.8f, 1f));
            baseline.SetFloat("_Metallic", 0.2f);
            _renderer.SetPropertyBlock(baseline, 0);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-key", _library);
            TextureTrialStatus status = _session.RequestTrial(a, "lib-key", _library);
            Assert.AreEqual(TextureTrialPhase.Decoding, status.phase);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            Assert.AreEqual("a", _session.Candidate.id);
            MaterialPropertyBlock during = ReadBlock(_renderer);
            Texture firstTexture = during.GetTexture("_MainTex");
            Assert.IsNotNull(firstTexture);
            Assert.AreEqual("EAGLE Trial Alpha", firstTexture.name);
            Assert.AreNotSame(_oldTexture, firstTexture);
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"),
                "Trial must never write the persistent Material.");
            Assert.AreEqual(4, ((Texture2D)firstTexture).width);
            Color existingColor = during.GetColor("_Color");
            Assert.AreEqual(0.2f, existingColor.r, 0.0005f,
                "Existing PropertyBlock values must be preserved in the composed block.");
            Assert.AreEqual(0.4f, existingColor.g, 0.0005f);
            Assert.AreEqual(0.8f, existingColor.b, 0.0005f);
            Assert.IsTrue(_session.Status.usesMaterialPropertyBlock);
            Assert.AreEqual(1, _session.Status.rendererCount);
            Assert.AreEqual(1, _session.Status.materialSlotCount);
            Assert.IsTrue(_session.Status.previewScope.Contains("MeshRenderer"));

            status = _session.RequestTrial(b, "lib-key", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            Assert.AreEqual("b", _session.Candidate.id);
            Texture secondTexture = ReadBlock(_renderer).GetTexture("_MainTex");
            Assert.AreNotSame(firstTexture, secondTexture, "Each candidate has its own temporary texture.");
            Assert.IsTrue(firstTexture == null, "Previous temporary texture is released when candidate changes.");
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            // Another tool concurrently changes other shader properties in this
            // same block while the trial target override remains ours.
            var concurrent = ReadBlock(_renderer);
            concurrent.SetColor("_Color", new Color(0.9f, 0.1f, 0.3f, 1f));
            concurrent.SetFloat("_Metallic", 0.77f);
            _renderer.SetPropertyBlock(concurrent, 0);
            Assert.AreSame(secondTexture, ReadBlock(_renderer).GetTexture("_MainTex"));
            status = _session.RestoreOriginal(true);
            Assert.AreEqual(TextureTrialPhase.Restored, status.phase);
            Assert.AreEqual("b", _session.Candidate.id, "Restore original keeps the selected candidate.");
            MaterialPropertyBlock after = ReadBlock(_renderer);
            Assert.IsNull(after.GetTexture("_MainTex"), "Restored original block had no _MainTex override.");
            Color restoredColor = after.GetColor("_Color");
            Assert.AreEqual(0.9f, restoredColor.r, 0.0005f,
                "Restore removes only its target and preserves concurrent external color edits.");
            Assert.AreEqual(0.1f, restoredColor.g, 0.0005f);
            Assert.AreEqual(0.3f, restoredColor.b, 0.0005f);
            Assert.AreEqual(0.77f, after.GetFloat("_Metallic"), 0.0005f,
                "Concurrent external float property edits are preserved too.");
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            Assert.IsTrue(secondTexture == null);
            TextureTrialMetrics metrics = _session.Metrics;
            Assert.AreEqual(2, metrics.temporaryTexturesCreated);
            Assert.AreEqual(2, metrics.temporaryTexturesReleased);
            Assert.AreEqual(0, metrics.liveTemporaryTextures);
            Assert.AreEqual(0L, metrics.liveTemporaryTextureBytes);
            Assert.AreEqual(64L, metrics.peakLiveTemporaryTextureBytes);
        }

        [UnityTest]
        public IEnumerator TrialSession_StaleGenerationCannotApplyAndExternalBlockChangeConflictsSafely()
        {
            EagleItem a = MakeItem("a", "Slow", 4);
            EagleItem b = MakeItem("b", "Fast", 8);
            var decoder = new ControlledDecoder();
            _session = new TextureTrialSession(decoder, _importer);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-key", _library);
            _session.RequestTrial(a, "lib-key", _library);
            Assert.IsTrue(decoder.EnteredFirst.Wait(5000), "first decode should start");
            int firstGeneration = _session.Status.generation;
            _session.RequestTrial(b, "lib-key", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            int finalGeneration = _session.Status.generation;
            Assert.Greater(finalGeneration, firstGeneration);
            Assert.AreEqual("b", _session.Candidate.id);
            Texture winning = ReadBlock(_renderer).GetTexture("_MainTex");
            Assert.IsNotNull(winning);
            decoder.ReleaseFirst.Set();
            for (int i = 0; i < 8; i++) yield return null;
            Assert.GreaterOrEqual(_session.Metrics.staleCompletionsDiscarded, 1,
                "Stale decode completion must be counted and discarded.");
            Assert.AreEqual("b", _session.Candidate.id);
            Assert.AreSame(winning, ReadBlock(_renderer).GetTexture("_MainTex"),
                "A late decode from an older generation must not replace the active candidate.");
            Assert.AreEqual(finalGeneration, _session.Status.generation);

            Texture2D external = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "ExternalToolTexture" };
            var externalBlock = ReadBlock(_renderer);
            externalBlock.SetTexture("_MainTex", external);
            _renderer.SetPropertyBlock(externalBlock, 0);
            for (int i = 0; i < 20 && _session.Phase != TextureTrialPhase.Conflict; i++)
                yield return null;
            Assert.AreEqual(TextureTrialPhase.Conflict, _session.Phase);
            Assert.AreSame(external, ReadBlock(_renderer).GetTexture("_MainTex"),
                "Conflict handling must not overwrite the external PropertyBlock.");
            Assert.AreEqual("b", _session.Candidate.id);
            Assert.IsFalse(_session.HasTemporaryTexture);
            Assert.AreEqual(0, _session.Metrics.liveTemporaryTextures);
            Assert.AreEqual(1, _session.Metrics.temporaryTexturesReleased);
            TextureTrialStatus restored = _session.RestoreOriginal(true);
            Assert.AreEqual(TextureTrialPhase.Restored, restored.phase);
            Assert.AreSame(external, ReadBlock(_renderer).GetTexture("_MainTex"),
                "Explicit recovery still leaves external state owner-controlled.");
            UnityEngine.Object.DestroyImmediate(external);
        }

        [UnityTest]
        public IEnumerator TrialMetrics_TrackContinuousSamplingRoundTripAndOwnedTextureRelease()
        {
            _session = new TextureTrialSession(new SolidColorDecoder(60, 140, 210), _importer);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-key", _library);
            long cpuBefore = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long gpuBefore = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver();
            System.Diagnostics.Stopwatch wall = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 6; i++)
            {
                EagleItem item = MakeItem("c" + i, "Candidate" + i, (byte)(i + 1));
                _session.RequestTrial(item, "lib-key", _library);
                yield return WaitTrial(_session, TextureTrialPhase.Active);
                Assert.AreEqual("c" + i, _session.Candidate.id);
                Texture current = ReadBlock(_renderer).GetTexture("_MainTex");
                Assert.IsNotNull(current);
                Assert.AreEqual("EAGLE Trial Candidate" + i, current.name);
            }
            wall.Stop();
            TextureTrialMetrics metrics = _session.Metrics;
            Assert.AreEqual(6, metrics.totalTrialsStarted);
            Assert.AreEqual(6, metrics.temporaryTexturesCreated);
            Assert.AreEqual(5, metrics.temporaryTexturesReleased,
                "Every superseded candidate texture is released before the next is applied.");
            Assert.AreEqual(1, metrics.liveTemporaryTextures);
            Assert.AreEqual(8L * 8L * 4L, metrics.liveTemporaryTextureBytes);
            Assert.AreEqual(8L * 8L * 4L, metrics.peakLiveTemporaryTextureBytes);
            Assert.AreEqual(0, metrics.staleCompletionsDiscarded);
            Assert.IsTrue(metrics.lastSamplingRoundTripMs > 0.0);
            Assert.IsTrue(metrics.peakSamplingRoundTripMs >= metrics.lastSamplingRoundTripMs);
            Assert.IsTrue(wall.Elapsed.TotalSeconds < 30.0);
            long cpuAfter = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            long gpuAfter = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver();
            Debug.Log("[V23-TRIAL-METRICS] selections=6 wallMs=" + wall.Elapsed.TotalMilliseconds.ToString("0.0",
                System.Globalization.CultureInfo.InvariantCulture) + " lastRoundTripMs=" +
                metrics.lastSamplingRoundTripMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                " peakRoundTripMs=" + metrics.peakSamplingRoundTripMs.ToString("0.00",
                System.Globalization.CultureInfo.InvariantCulture) + " tempBytesPeak=" + metrics.peakLiveTemporaryTextureBytes +
                " tempTexturesCreated=" + metrics.temporaryTexturesCreated + " released=" + metrics.temporaryTexturesReleased +
                " profilerCpuBefore=" + cpuBefore + " profilerCpuAfter=" + cpuAfter +
                " profilerGpuBefore=" + gpuBefore + " profilerGpuAfter=" + gpuAfter);
            _session.RestoreOriginal(true);
            TextureTrialMetrics final = _session.Metrics;
            Assert.AreEqual(6, final.temporaryTexturesReleased);
            Assert.AreEqual(0, final.liveTemporaryTextures);
            Assert.AreEqual(0L, final.liveTemporaryTextureBytes);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
        }

        [UnityTest]
        public IEnumerator TrialSession_LifecycleHooksRestoreBeforeRebindLibraryClearSavePlayReloadAndDispose()
        {
            _session = new TextureTrialSession(new SolidColorDecoder(50, 130, 210), _importer);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-a", _library);
            EagleItem item = MakeItem("life", "Lifecycle", 6);

            // Start and confirm one real active trial before each lifecycle action.
            _session.RequestTrial(item, "lib-a", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            Assert.IsNotNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            _session.BindTarget(binding, "lib-a-rebound", _library);
            Assert.AreEqual(TextureTrialPhase.Idle, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);
            Assert.AreEqual(0, _session.Metrics.liveTemporaryTextures);

            _session.RequestTrial(item, "lib-a-rebound", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            _session.NotifyLibraryChanged("lib-b", _library);
            Assert.AreEqual(TextureTrialPhase.Idle, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));

            MethodInfo sceneSaving = typeof(TextureTrialSession).GetMethod(
                "OnSceneSaving", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo playChanged = typeof(TextureTrialSession).GetMethod(
                "OnPlayModeStateChanged", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo reload = typeof(TextureTrialSession).GetMethod(
                "OnBeforeAssemblyReload", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(sceneSaving); Assert.IsNotNull(playChanged); Assert.IsNotNull(reload);

            _session.RequestTrial(item, "lib-b", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            sceneSaving.Invoke(_session, new object[] { default(UnityEngine.SceneManagement.Scene), "Temp.unity" });
            Assert.AreEqual(TextureTrialPhase.Restored, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);

            _session.RequestTrial(item, "lib-b", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            playChanged.Invoke(_session, new object[] { PlayModeStateChange.ExitingEditMode });
            Assert.AreEqual(TextureTrialPhase.Restored, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);

            _session.RequestTrial(item, "lib-b", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            reload.Invoke(_session, null);
            Assert.AreEqual(TextureTrialPhase.Restored, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);

            _session.RequestTrial(item, "lib-b", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            _session.ClearBinding("test clear");
            Assert.AreEqual(TextureTrialPhase.Idle, _session.Phase);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.IsNotNull(_session.Candidate);
            TextureTrialMetrics beforeDispose = _session.Metrics;
            Assert.AreEqual(beforeDispose.temporaryTexturesCreated, beforeDispose.temporaryTexturesReleased);
            Assert.AreEqual(0, beforeDispose.liveTemporaryTextures);

            _session.BindTarget(binding, "lib-b", _library);
            _session.RequestTrial(item, "lib-b", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            _session.Dispose();
            Assert.AreEqual(TextureTrialPhase.Disposed, _session.Phase);
            Assert.IsNull(_session.Candidate);
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            Assert.AreEqual(0, _session.Metrics.liveTemporaryTextures);
            _session = null;
        }

        private static int CountTrialTextureObjects()
        {
            int count = 0;
            Texture2D[] textures = Resources.FindObjectsOfTypeAll<Texture2D>();
            for (int i = 0; i < textures.Length; i++)
                if (textures[i] != null && textures[i].name != null &&
                    textures[i].name.StartsWith("EAGLE Trial ", StringComparison.Ordinal))
                    count++;
            return count;
        }

        [UnityTest]
        public IEnumerator TrialSession_UnityTextureObjectsAndProjectAssetsAreReleasedAfterRestoreAndCommitStop()
        {
            string[] pathsBefore = AssetDatabase.GetAllAssetPaths();
            var beforeSet = new HashSet<string>(pathsBefore, StringComparer.Ordinal);
            int texturesBefore = CountTrialTextureObjects();
            _session = new TextureTrialSession(new SolidColorDecoder(40, 160, 220), _importer);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-key", _library);
            EagleItem item = MakeItem("owned", "OwnedObject", 7);
            _session.RequestTrial(item, "lib-key", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            Assert.AreEqual(texturesBefore + 1, CountTrialTextureObjects(),
                "Exactly one hidden temporary Unity Texture2D exists during active trial.");
            foreach (string path in AssetDatabase.GetAllAssetPaths())
                Assert.IsTrue(beforeSet.Contains(path),
                    "Trial must not create or import any Project asset: " + path);
            _session.RestoreOriginal(true);
            Assert.AreEqual(texturesBefore, CountTrialTextureObjects(),
                "Restore destroys the Unity temporary texture object, not just a counter.");
            _session.RequestTrial(item, "lib-key", _library);
            yield return WaitTrial(_session, TextureTrialPhase.Active);
            Assert.AreEqual(texturesBefore + 1, CountTrialTextureObjects());
            _session.StopForCommit();
            Assert.AreEqual(TextureTrialPhase.Restored, _session.Phase);
            Assert.IsNull(_session.Candidate, "Commit stop clears the candidate before formal submission.");
            Assert.AreEqual(texturesBefore, CountTrialTextureObjects());
            Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
        }

        [UnityTest]
        public IEnumerator TrialSession_RestoresPreExistingTargetTextureOverrideAndOtherBlockValues()
        {
            Texture2D baselineOverride = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "BaselineOverride", hideFlags = HideFlags.HideAndDontSave
            };
            try
            {
                var baseline = new MaterialPropertyBlock();
                baseline.SetTexture("_MainTex", baselineOverride);
                baseline.SetColor("_Color", new Color(0.15f, 0.35f, 0.65f, 1f));
                _renderer.SetPropertyBlock(baseline, 0);
                _session = new TextureTrialSession(new SolidColorDecoder(90, 30, 180), _importer);
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
                _session.BindTarget(binding, "lib-key", _library);
                _session.RequestTrial(MakeItem("bo", "BaselineOverrideProbe", 2), "lib-key", _library);
                yield return WaitTrial(_session, TextureTrialPhase.Active);
                MaterialPropertyBlock active = ReadBlock(_renderer);
                Assert.AreNotSame(baselineOverride, active.GetTexture("_MainTex"));
                Assert.AreEqual("EAGLE Trial BaselineOverrideProbe", active.GetTexture("_MainTex").name);
                _session.RestoreOriginal(true);
                MaterialPropertyBlock restored = ReadBlock(_renderer);
                Assert.AreSame(baselineOverride, restored.GetTexture("_MainTex"),
                    "A pre-existing target override is restored to the exact original texture.");
                Color color = restored.GetColor("_Color");
                Assert.AreEqual(0.15f, color.r, 0.0005f);
                Assert.AreEqual(0.35f, color.g, 0.0005f);
                Assert.AreEqual(0.65f, color.b, 0.0005f);
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            }
            finally
            {
                if (_session != null) { _session.Dispose(); _session = null; }
                if (baselineOverride != null) UnityEngine.Object.DestroyImmediate(baselineOverride);
            }
        }

        [Test]
        public void TrialSession_UnsupportedRendererTypeDegradesExplicitlyWithoutFakeOverlay()
        {
            _renderer.sharedMaterial = null;
            var spriteGo = new GameObject("V23UnsupportedSpriteRenderer");
            try
            {
                var sprite = spriteGo.AddComponent<SpriteRenderer>();
                sprite.sharedMaterial = _material;
                _session = new TextureTrialSession(new SolidColorDecoder(10, 20, 30), _importer);
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
                _session.BindTarget(binding, "lib-key", _library);
                TextureTrialStatus status = _session.RequestTrial(
                    MakeItem("unsupported", "UnsupportedRenderer", 1), "lib-key", _library);
                Assert.AreEqual(TextureTrialPhase.Unsupported, status.phase);
                StringAssert.Contains("SpriteRenderer", status.message);
                StringAssert.Contains("暂不支持", status.message);
                StringAssert.Contains("SpriteRenderer", status.skippedScope);
                Assert.IsFalse(status.hasTemporaryTexture);
                Assert.IsNull(ReadBlock(sprite).GetTexture("_MainTex"));
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            }
            finally
            {
                if (_session != null) { _session.Dispose(); _session = null; }
                if (spriteGo != null) UnityEngine.Object.DestroyImmediate(spriteGo);
            }
        }

        [Test]
        public void TrialSession_DegradesExplicitlyWhenNoSupportedRendererUsesMaterial()
        {
            _renderer.sharedMaterial = null;
            _session = new TextureTrialSession(new ControlledDecoder(), _importer);
            UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
            _session.BindTarget(binding, "lib-key", _library);
            EagleItem a = MakeItem("a", "NoRenderer", 5);
            TextureTrialStatus status = _session.RequestTrial(a, "lib-key", _library);
            Assert.AreEqual(TextureTrialPhase.Unsupported, status.phase);
            StringAssert.Contains("没有使用目标材质", status.message);
            Assert.IsFalse(status.hasTemporaryTexture);
            Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
        }

        [Test]
        public void Version13MaterialEntry_MetadataAndOwnedBrandIconAreResolved()
        {
            var candidate = new MaterialHeaderCandidate
            {
                propertyName = "_MainTex", baseLabel = "Main (_MainTex)", friendlyName = "主贴图"
            };
            Assert.AreEqual("Main Texture", MaterialHeaderEntryAdapter.HumanizeShaderProperty("_MainTexture"));
            Assert.IsTrue(MaterialHeaderEntryAdapter.SupportsTexture2D(1));
            Assert.IsTrue(MaterialHeaderEntryAdapter.SupportsTexture2D(2));
            Assert.IsFalse(MaterialHeaderEntryAdapter.SupportsTexture2D(4));
            Texture2D headerIcon = MaterialHeaderEntryAdapter.HeaderIconForTests;
            Assert.IsNotNull(headerIcon);
            Assert.AreEqual("EagleIcon_BrandE_d100", headerIcon.name);
            Assert.AreEqual(16, headerIcon.width);
            Assert.AreEqual(16, headerIcon.height);
            Assert.AreEqual("主贴图", candidate.friendlyName);
            string failure;
            List<MaterialHeaderCandidate> candidates =
                MaterialHeaderEntryAdapter.CollectMaterialCandidates(
                    new UnityEngine.Object[] { _material }, out failure);
            Assert.AreEqual(string.Empty, failure);
            MaterialHeaderCandidate main = candidates.Find(c => c.propertyName == "_MainTex");
            Assert.IsNotNull(main);
            Assert.IsFalse(string.IsNullOrEmpty(main.friendlyName));
            Assert.AreEqual("PersistedOld", main.currentTextureName);
            Assert.AreEqual(" · 2×2", main.currentTextureDimensions);
            Assert.IsTrue(main.trialSupported,
                "A Texture2D slot used by a scene MeshRenderer is trial-capable.");
            StringAssert.Contains("使用中", main.usageSummary);
            Assert.IsNull(MaterialHeaderEntryAdapter.EnsureStyle().normal.background,
                "The button plate stays transparent; BrandE is drawn separately at 1:1.");
            GUIStyle headerStyle = MaterialHeaderEntryAdapter.EnsureStyle();
            Assert.IsNull(headerStyle.hover.background);
            Assert.IsNull(headerStyle.active.background);
            Assert.IsNull(headerStyle.focused.background);
            Assert.IsNull(headerStyle.onNormal.background,
                "No enabled-state miniButton plate may remain under the BrandE icon.");
            Assert.IsNull(headerStyle.onHover.background);
            Assert.IsNull(headerStyle.onActive.background,
                "No pressed/enabled bottom bevel or frame may draw beneath the icon.");
            Assert.IsNull(headerStyle.onFocused.background);
            Rect tallSlot = MaterialHeaderEntryAdapter.HeaderIconRect(new Rect(100f, 50f, 16f, 20f));
            Assert.AreEqual(100f, tallSlot.x, 0.001f);
            Assert.AreEqual(52f, tallSlot.y, 0.001f,
                "A tall header slot vertically centers the 16px icon with 2px above/below.");
            Assert.AreEqual(16f, tallSlot.width, 0.001f);
            Assert.AreEqual(16f, tallSlot.height, 0.001f,
                "The native BrandE asset keeps equal width and height instead of stretching to 16x20.");
            Rect wideSlot = MaterialHeaderEntryAdapter.HeaderIconRect(new Rect(10f, 20f, 20f, 16f));
            Assert.AreEqual(12f, wideSlot.x, 0.001f);
            Assert.AreEqual(20f, wideSlot.y, 0.001f);
            Assert.AreEqual(16f, wideSlot.width, 0.001f);
            Assert.AreEqual(16f, wideSlot.height, 0.001f);
            Assert.IsNotNull(typeof(ShaderUtil).GetMethod("IsShaderPropertyHidden",
                BindingFlags.Public | BindingFlags.Static),
                "Hidden shader properties can be identified on this Editor.");
            Assert.IsNotNull(typeof(ShaderUtil).GetMethod("GetTexDim",
                BindingFlags.Public | BindingFlags.Static),
                "Required texture dimensions can be identified on this Editor.");
            Shader standardShader = Shader.Find("Standard");
            Assert.IsNotNull(standardShader);
            for (int i = 0; i < ShaderUtil.GetPropertyCount(standardShader); i++)
            {
                if (ShaderUtil.GetPropertyType(standardShader, i) != ShaderUtil.ShaderPropertyType.TexEnv)
                    continue;
                string property = ShaderUtil.GetPropertyName(standardShader, i);
                if (MaterialHeaderEntryAdapter.IsHiddenShaderProperty(standardShader, i))
                    Assert.IsNull(candidates.Find(c => c.propertyName == property),
                        "Hidden/internal shader properties are not offered as friendly material slots.");
            }
            Shader cubeShader = Shader.Find("Skybox/Cubemap");
            if (cubeShader != null)
            {
                int cubeIndex = -1;
                for (int i = 0; i < ShaderUtil.GetPropertyCount(cubeShader); i++)
                    if (ShaderUtil.GetPropertyType(cubeShader, i) == ShaderUtil.ShaderPropertyType.TexEnv &&
                        !MaterialHeaderEntryAdapter.IsHiddenShaderProperty(cubeShader, i))
                    { cubeIndex = i; break; }
                if (cubeIndex >= 0)
                {
                    int dimension = MaterialHeaderEntryAdapter.GetRequiredTextureDimension(cubeShader, cubeIndex);
                    Assert.IsFalse(MaterialHeaderEntryAdapter.SupportsTexture2D(dimension),
                        "A cubemap-only slot must not be offered as a Texture2D trial/import target.");
                    var cubeMaterial = new Material(cubeShader);
                    try
                    {
                        string cubeFailure;
                        List<MaterialHeaderCandidate> cubeCandidates =
                            MaterialHeaderEntryAdapter.CollectMaterialCandidates(
                                new UnityEngine.Object[] { cubeMaterial }, out cubeFailure);
                        StringAssert.Contains("非 Texture2D", cubeFailure);
                        Assert.AreEqual(0, cubeCandidates.Count);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(cubeMaterial); }
                }
            }
        }

        [UnityTest]
        public IEnumerator RetiredTrialPanel_IsAbsentButSelectingTextureStillPreviewsOnMaterial()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EagleItem a = MakeItem("a", "Alpha", 3);
            EagleItem b = MakeItem("b", "Beta", 4);
            File.WriteAllBytes(Path.Combine(_library, "images", "a.info", "Alpha.png"), EncodeSolidPng(30, 150, 220));
            File.WriteAllBytes(Path.Combine(_library, "images", "b.info", "Beta.png"), EncodeSolidPng(180, 60, 40));
            var gateway = new CommitGateway { LibraryPath = _library, Items = new[] { a, b } };
            PickerSessionController controller = null;
            PickerMinimalView view = null;
            try
            {
                controller = new PickerSessionController(gateway,
                    new ProjectSettingsStore(projectRoot), new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync("a");
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                VisualTreeAsset layout = PickerUiAssets.LoadMinimalWorkbenchLayout();
                Assert.IsNotNull(layout);
                var doc = new VisualElement();
                layout.CloneTree(doc);
                view = new PickerMinimalView(controller, doc, null);

                // The realtime-trial module (status + restore/pin/A-B) and the
                // preview fixed-reference entry are retired from the UI.
                foreach (string retired in new[]
                {
                    "v2-trial-panel", "v2-trial-header", "v2-trial-channel", "v2-trial-state",
                    "v2-trial-message", "v2-trial-actions", "v2-trial-restore", "v2-trial-pin",
                    "v2-trial-compare", "v2-preview-reference", "v2-inspector-trial-details"
                })
                    Assert.IsNull(doc.Q(retired), retired + " must be removed from the workbench.");
                Assert.IsNull(doc.Q("v2-inspector-name"));
                Assert.IsNull(doc.Q("v2-inspector-details-toggle"));

                VisualElement details = doc.Q("v2-inspector-details");
                Assert.IsNotNull(details);
                Assert.IsTrue(details.ClassListContains("is-hidden"));
                Assert.AreEqual(DisplayStyle.None, details.style.display.value);
                Assert.IsNotNull(doc.Q("v2-inspector-preview-frame"));
                VisualElement railContent = doc.Q("v2-inspector-content");
                Assert.Less(railContent.IndexOf(doc.Q("v2-inspector-apply-row")),
                    railContent.IndexOf(doc.Q("v2-channel-section")),
                    "Texture channels move up directly below the apply action after removing the module.");
                Assert.Less(railContent.IndexOf(doc.Q("v2-channel-section")),
                    railContent.IndexOf(details));
                view.RefreshAll();
                yield return null;
                Assert.AreEqual(DisplayStyle.None, details.style.display.value);

                Texture original = _material.GetTexture("_MainTex");
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "RetiredTrial · _MainTex");
                controller.SetTarget(binding);
                Task reselect = controller.RequestSelectItemAsync("b");
                while (!reselect.IsCompleted) yield return null;
                reselect.GetAwaiter().GetResult();
                for (int i = 0; i < 300 && controller.Trial.Phase != TextureTrialPhase.Active; i++)
                    yield return null;
                Assert.IsTrue(controller.IsTrialActive,
                    "Selecting a texture with a bound Material must still preview it in the scene.");
                Assert.AreEqual(TextureTrialPhase.Active, controller.Trial.Phase, controller.Trial.Status.message);
                Assert.IsNotNull(controller.Trial.Candidate);
                Assert.AreSame(original, _material.GetTexture("_MainTex"),
                    "Scene preview remains temporary and must never overwrite the persisted Material.");
                Assert.IsNotNull(ReadBlock(_renderer).GetTexture("_MainTex"),
                    "Automatic preview is installed as a temporary Renderer PropertyBlock overlay.");
                controller.RestoreOriginalTrial();
                Assert.IsFalse(controller.IsTrialActive);
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"),
                    "Safety restore still clears the temporary preview overlay after the UI module is retired.");
                Assert.AreSame(original, _material.GetTexture("_MainTex"));
            }
            finally
            {
                if (view != null) view.Dispose();
                if (controller != null) controller.Dispose();
            }
        }
        [UnityTest]
        public IEnumerator WindowUnsavedPrompt_OffersConfirmImportRestoreCandidateOrContinueAndDiscardRestores()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EagleItem a = MakeItem("a", "Alpha", 3);
            File.WriteAllBytes(Path.Combine(_library, "images", "a.info", "Alpha.png"), EncodeSolidPng(30, 150, 220));
            var gateway = new CommitGateway { LibraryPath = _library, Items = new[] { a } };
            PickerSessionController controller = null;
            EagleTexturePickerWindow window = null;
            try
            {
                controller = new PickerSessionController(gateway,
                    new ProjectSettingsStore(projectRoot), new PickerPreferencesStore(),
                    new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync("a");
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "TrialMaterial · _MainTex");
                controller.SetTarget(binding);
                controller.RetryTrialForSelection();
                for (int i = 0; i < 300 && controller.Trial.Phase != TextureTrialPhase.Active; i++)
                    yield return null;
                Assert.AreEqual(TextureTrialPhase.Active, controller.Trial.Phase, controller.Trial.Status.message);
                window = ScriptableObject.CreateInstance<EagleTexturePickerWindow>();
                FieldInfo controllerField = typeof(EagleTexturePickerWindow).GetField(
                    "_controller", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(controllerField);
                controllerField.SetValue(window, controller);
                MethodInfo sync = typeof(EagleTexturePickerWindow).GetMethod(
                    "SyncUnsavedState", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(sync);
                sync.Invoke(window, null);
                Assert.IsTrue(window.hasUnsavedChanges, "Active uncommitted trial must block plain close with a prompt.");
                StringAssert.Contains("确认正式导入", window.saveChangesMessage);
                StringAssert.Contains("还原原状态", window.saveChangesMessage);
                StringAssert.Contains("继续试贴", window.saveChangesMessage);
                Assert.IsTrue(controller.Trial.IsActive);
                window.DiscardChanges();
                Assert.AreEqual(TextureTrialPhase.Restored, controller.Trial.Phase,
                    "Discard restores the original state instead of committing the trial.");
                Assert.IsNotNull(controller.Trial.Candidate,
                    "Candidate remains selected/persisted so it can be found after discard.");
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));
            }
            finally
            {
                if (window != null)
                {
                    controllerFieldClear(window);
                    UnityEngine.Object.DestroyImmediate(window);
                }
                if (controller != null) controller.Dispose();
            }
        }

        private static void controllerFieldClear(EagleTexturePickerWindow window)
        {
            FieldInfo field = typeof(EagleTexturePickerWindow).GetField(
                "_controller", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) field.SetValue(window, null);
        }

        [UnityTest]
        public IEnumerator WindowSaveClose_ConfirmsImportAppliesAndReleasesTrialBeforeClosing()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_ASSET_IMPORT_TESTS") != "1")
                Assert.Ignore("Set EAGLE_ASSET_IMPORT_TESTS=1 to run the real save-close commit test in isolation.");
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string assetFolder = "Assets/EagleV23CloseSave_" + token;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string library = Path.Combine(_root, "V23CloseSave.library");
            string itemId = "v23-close-save-probe";
            string sourcePath = Path.Combine(library, "images", itemId + ".info", "CloseSave.png");
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath));
            File.WriteAllBytes(sourcePath, EncodeSolidPng(40, 180, 90));
            EagleItem item = new EagleItem
            {
                id = itemId, name = "CloseSave", ext = "png", width = 8, height = 8, size = 50,
                tags = new string[0], folders = new[] { "fluid" }, modificationTime = 100, lastModified = 100
            };
            var gateway = new CommitGateway { LibraryPath = library, Items = new[] { item } };
            ProjectSettingsStore settings = new ProjectSettingsStore(projectRoot);
            string previousImportFolder = settings.ImportFolder;
            settings.SetImportFolder(assetFolder);
            PickerSessionController controller = null;
            EagleTexturePickerWindow window = null;
            try
            {
                controller = new PickerSessionController(gateway, settings,
                    new PickerPreferencesStore(), new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync(itemId);
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "CloseSaveMaterial · _MainTex");
                controller.SetTarget(binding);
                controller.RetryTrialForSelection();
                for (int i = 0; i < 300 && controller.Trial.Phase != TextureTrialPhase.Active; i++)
                    yield return null;
                Assert.AreEqual(TextureTrialPhase.Active, controller.Trial.Phase, controller.Trial.Status.message);
                window = ScriptableObject.CreateInstance<EagleTexturePickerWindow>();
                FieldInfo field = typeof(EagleTexturePickerWindow).GetField(
                    "_controller", BindingFlags.Instance | BindingFlags.NonPublic);
                field.SetValue(window, controller);
                window.SaveChanges();
                for (int i = 0; i < 600; i++)
                {
                    ApplyReceipt r = controller.LastReceipt;
                    if (r != null && r.status == ApplyStatus.Completed && !controller.Trial.IsActive)
                        break;
                    yield return null;
                }
                ApplyReceipt receipt = controller.LastReceipt;
                Assert.IsNotNull(receipt);
                Assert.AreEqual(ApplyStatus.Completed, receipt.status, receipt.message);
                Assert.IsFalse(controller.Trial.IsActive);
                Assert.IsNull(controller.Trial.Candidate);
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(receipt.assetPath);
                Assert.IsNotNull(imported);
                Assert.AreSame(imported, _material.GetTexture("_MainTex"));
                Assert.IsTrue(File.Exists(Path.Combine(projectRoot, receipt.assetPath)));
            }
            finally
            {
                if (window != null)
                {
                    controllerFieldClear(window);
                    UnityEngine.Object.DestroyImmediate(window);
                }
                if (controller != null) controller.Dispose();
                settings.SetImportFolder(previousImportFolder);
                if (AssetDatabase.IsValidFolder(assetFolder))
                    AssetDatabase.DeleteAsset(assetFolder);
            }
        }

        private static byte[] EncodeSolidPng(byte r, byte g, byte b)
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[64];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(r, g, b, 255);
                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                return ImageConversion.EncodeToPNG(texture);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        [UnityTest]
        public IEnumerator TrialThenFormalCommit_NoAssetsDuringTrialUndoRestoresPersistedAndStaleImportRejected()
        {
            if (Environment.GetEnvironmentVariable("EAGLE_ASSET_IMPORT_TESTS") != "1")
                Assert.Ignore("Set EAGLE_ASSET_IMPORT_TESTS=1 to run the real AssetDatabase commit test in isolation.");
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            string assetFolder = "Assets/EagleV23TrialCommitTest_" + token;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string library = Path.Combine(_root, "V23Commit.library");
            string itemId = "v23-commit-probe";
            string sourcePath = Path.Combine(library, "images", itemId + ".info", "CommitProbe.png");
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath));
            File.WriteAllBytes(sourcePath, EncodeSolidPng(35, 170, 210));
            EagleItem item = new EagleItem
            {
                id = itemId, name = "CommitProbe", ext = "png", width = 8, height = 8, size = 50,
                tags = new string[0], folders = new[] { "fluid" },
                modificationTime = 100, lastModified = 100
            };
            var gateway = new CommitGateway { LibraryPath = library, Items = new[] { item } };
            ProjectSettingsStore settings = new ProjectSettingsStore(projectRoot);
            string previousImportFolder = settings.ImportFolder;
            settings.SetImportFolder(assetFolder);
            PickerSessionController controller = null;
            try
            {
                controller = new PickerSessionController(
                    gateway, settings, new PickerPreferencesStore(), new WorkspaceStateStore(projectRoot));
                Task init = controller.InitializeAsync();
                while (!init.IsCompleted) yield return null;
                init.GetAwaiter().GetResult();
                Task select = controller.RequestSelectItemAsync(itemId);
                while (!select.IsCompleted) yield return null;
                select.GetAwaiter().GetResult();
                Assert.AreEqual(itemId, controller.SelectedItemId);
                // Fixture material/renderer are the real live target; old texture stays persisted.
                UnityTargetBinding binding = UnityTargetAdapter.CreateMaterialBinding(
                    new UnityEngine.Object[] { _material }, "_MainTex", "V23CommitMaterial · _MainTex");
                controller.SetTarget(binding);
                controller.RetryTrialForSelection();
                for (int i = 0; i < 300 && controller.Trial.Phase != TextureTrialPhase.Active; i++)
                    yield return null;
                Assert.AreEqual(TextureTrialPhase.Active, controller.Trial.Phase, controller.Trial.Status.message);
                Texture2D trialTexture = ReadBlock(_renderer).GetTexture("_MainTex") as Texture2D;
                Assert.IsNotNull(trialTexture);
                Assert.IsTrue(trialTexture.name.StartsWith("EAGLE Trial "), trialTexture.name);
                Assert.AreEqual(string.Empty, AssetDatabase.GetAssetPath(trialTexture));
                Assert.IsFalse(AssetDatabase.IsValidFolder(assetFolder),
                    "Trial selection must not create an import folder, asset, or .meta.");
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"));

                Task apply = controller.ApplySelectedAsync();
                while (!apply.IsCompleted) yield return null;
                apply.GetAwaiter().GetResult();
                ApplyReceipt receipt = controller.LastReceipt;
                Assert.IsNotNull(receipt);
                Assert.AreEqual(ApplyStatus.Completed, receipt.status, receipt.message);
                Assert.IsFalse(receipt.wasAlreadyImported);
                Assert.IsFalse(controller.Trial.IsActive,
                    "Formal commit stays on the real imported asset; trial overlay must be cleared.");
                Assert.IsNull(controller.Trial.Candidate);
                Assert.IsTrue(trialTexture == null, "Temporary trial texture is released before commit completes.");
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"),
                    "Renderer PropertyBlock override is cleared for formal import result.");
                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(receipt.assetPath);
                Assert.IsNotNull(imported);
                Assert.AreSame(imported, _material.GetTexture("_MainTex"));
                Assert.IsTrue(File.Exists(Path.Combine(projectRoot, receipt.assetPath)));
                Undo.PerformUndo();
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"),
                    "Undo restores the persisted Material texture, not a destroyed temporary texture.");
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));

                // Same Eagle id with changed original bytes must not reuse stale asset.
                File.WriteAllBytes(sourcePath, EncodeSolidPng(220, 55, 40));
                controller.RetryTrialForSelection();
                for (int i = 0; i < 300 && controller.Trial.Phase != TextureTrialPhase.Active; i++)
                    yield return null;
                Assert.AreEqual(TextureTrialPhase.Active, controller.Trial.Phase, controller.Trial.Status.message);
                Task staleApply = controller.ApplySelectedAsync();
                while (!staleApply.IsCompleted) yield return null;
                staleApply.GetAwaiter().GetResult();
                ApplyReceipt failed = controller.LastReceipt;
                Assert.IsNotNull(failed);
                Assert.AreEqual(ApplyStatus.Failed, failed.status, failed.message);
                StringAssert.Contains("不一致", failed.message);
                StringAssert.Contains("未覆盖", failed.message);
                Assert.IsFalse(failed.applied);
                Assert.AreSame(_oldTexture, _material.GetTexture("_MainTex"),
                    "Rejected stale import must not write the bound Material.");
                Assert.IsFalse(controller.Trial.IsActive);
                Assert.IsNull(ReadBlock(_renderer).GetTexture("_MainTex"));
            }
            finally
            {
                if (controller != null) controller.Dispose();
                settings.SetImportFolder(previousImportFolder);
                if (AssetDatabase.IsValidFolder(assetFolder))
                    AssetDatabase.DeleteAsset(assetFolder);
            }
        }
    }
}
