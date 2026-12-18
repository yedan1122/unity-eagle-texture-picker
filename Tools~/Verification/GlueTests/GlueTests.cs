using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Xunit;

namespace Yedan.EagleTexturePicker.GlueTests
{
    internal sealed class FakeEagleGateway : IEagleGateway
    {
        private readonly List<EagleItem> _items;

        public FakeEagleGateway(string libraryPath, string libraryName, IEnumerable<EagleItem> items)
        {
            LibraryPath = libraryPath;
            LibraryName = libraryName;
            _items = new List<EagleItem>(items ?? new EagleItem[0]);
            Offline = false;
            FilePathRequested = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            FilePathResult = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            ItemReadBlocked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ReleaseItemRead = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public string LibraryPath { get; set; }
        public string LibraryName { get; set; }
        public EagleFolder[] Folders { get; set; } = new EagleFolder[0];
        public bool Offline { get; set; }
        public bool DelayFilePath { get; set; }
        public int GetLibraryCalls { get; private set; }
        public int UpdateTagsCalls { get; private set; }
        public TaskCompletionSource<bool> FilePathRequested { get; private set; }
        public TaskCompletionSource<string> FilePathResult { get; private set; }
        public TaskCompletionSource<bool> ItemReadBlocked { get; private set; }
        public TaskCompletionSource<bool> ReleaseItemRead { get; private set; }
        public bool FailItemInfo { get; set; }
        public bool FailNextGetAfterUpdate { get; set; }
        public string BlockItemIdOnce { get; set; }
        private bool _failNextItemRead;

        public List<EagleItem> CurrentItems { get { return _items; } }

        public void SetItems(IEnumerable<EagleItem> items)
        {
            _items.Clear();
            _items.AddRange(items ?? new EagleItem[0]);
        }

        public void ResetFilePathGate()
        {
            FilePathRequested = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            FilePathResult = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public Task<EagleLibraryData> GetLibraryAsync(CancellationToken cancellationToken)
        {
            GetLibraryCalls++;
            if (Offline)
                throw new EagleApiException("stub offline", EagleApiErrorKind.Unreachable);
            return Task.FromResult(new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { path = LibraryPath, name = LibraryName },
                folders = Folders
            });
        }

        public Task<EagleItemPage> GetItemsPageAsync(int limit, int offset, CancellationToken cancellationToken)
        {
            if (Offline)
                throw new EagleApiException("stub offline", EagleApiErrorKind.Unreachable);
            var page = _items.Skip(offset).Take(limit).Select(TagRules.CloneItem).ToArray();
            return Task.FromResult(new EagleItemPage { items = page, limit = limit, offset = offset });
        }

        public async Task<string> GetItemFilePathAsync(string itemId, CancellationToken cancellationToken)
        {
            if (DelayFilePath)
            {
                FilePathRequested.TrySetResult(true);
                return await FilePathResult.Task.ConfigureAwait(false);
            }
            return null;
        }

        public async Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
        {
            if (Offline)
                throw new EagleApiException("stub offline", EagleApiErrorKind.Unreachable);
            if (FailItemInfo)
                throw new EagleApiException("simulated item info failure", EagleApiErrorKind.Unexpected);
            if (_failNextItemRead)
            {
                _failNextItemRead = false;
                throw new EagleApiException("simulated readback failure", EagleApiErrorKind.Unexpected);
            }
            EagleItem item = _items.FirstOrDefault(x => x.id == itemId);
            if (item == null)
                throw new EagleApiException("missing stub item " + itemId);
            EagleItem copy = TagRules.CloneItem(item);
            if (string.Equals(BlockItemIdOnce, itemId, StringComparison.Ordinal))
            {
                BlockItemIdOnce = null;
                ItemReadBlocked.TrySetResult(true);
                await ReleaseItemRead.Task.ConfigureAwait(false);
            }
            return copy;
        }

        public Task<EagleItem> UpdateItemTagsAsync(string itemId, string[] tags, CancellationToken cancellationToken)
        {
            if (Offline)
                throw new EagleApiException("stub offline", EagleApiErrorKind.Unreachable);
            UpdateTagsCalls++;
            EagleItem item = _items.FirstOrDefault(x => x.id == itemId);
            if (item == null)
                throw new EagleApiException("missing stub item " + itemId);
            item.tags = TagRules.Normalize(tags);
            item.lastModified += 1;
            if (FailNextGetAfterUpdate)
            {
                FailNextGetAfterUpdate = false;
                _failNextItemRead = true;
            }
            return Task.FromResult(TagRules.CloneItem(item));
        }
    }

    public sealed class GlueTests : IDisposable
    {
        private readonly string _root;
        private readonly string _projectRoot;
        private readonly string _libraryPath;
        private readonly List<PickerSessionController> _controllers = new List<PickerSessionController>();

        public GlueTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "EaglePickerGlueTests", Guid.NewGuid().ToString("N"));
            _projectRoot = Path.Combine(_root, "UnityProject");
            _libraryPath = Path.Combine(_root, "EagleLibrary");
            Directory.CreateDirectory(Path.Combine(_projectRoot, "Assets"));
            Directory.CreateDirectory(_libraryPath);
            Application.dataPath = Path.Combine(_projectRoot, "Assets");
            EditorPrefs.Reset();
            AssetDatabase.Reset();
            Undo.Reset();
        }

        public void Dispose()
        {
            foreach (PickerSessionController controller in _controllers)
                controller.Dispose();
            _controllers.Clear();
            Application.dataPath = Path.Combine(Path.GetTempPath(), "EagleStubProject", "Assets");
            EditorPrefs.Reset();
            try
            {
                if (Directory.Exists(_root))
                    Directory.Delete(_root, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static EagleItem Item(
            string id, string name, string ext = "png", string[] tags = null, string[] folders = null)
        {
            return new EagleItem
            {
                id = id,
                name = name,
                ext = ext,
                size = 128,
                width = 64,
                height = 64,
                tags = tags ?? new string[0],
                folders = folders ?? new string[0],
                modificationTime = 1000,
                lastModified = 2000,
                annotation = string.Empty
            };
        }

        private void WriteOriginal(EagleItem item, string content = "stub-image-bytes")
        {
            string info = Path.Combine(_libraryPath, "images", item.id + ".info");
            Directory.CreateDirectory(info);
            File.WriteAllText(Path.Combine(info, item.name + "." + item.ext), content);
        }

        private PickerSessionController NewController(FakeEagleGateway gateway)
        {
            var controller = new PickerSessionController(
                gateway,
                new ProjectSettingsStore(_projectRoot),
                new PickerPreferencesStore(),
                new WorkspaceStateStore(_projectRoot));
            _controllers.Add(controller);
            return controller;
        }

        private async Task<PickerSessionController> LoadedController(FakeEagleGateway gateway)
        {
            PickerSessionController controller = NewController(gateway);
            await controller.InitializeAsync();
            Assert.True(controller.IsConnected);
            Assert.False(controller.IsCatalogLoading);
            return controller;
        }

        private static async Task WaitUntilAsync(Func<bool> predicate, int timeoutMs = 5000)
        {
            var watch = Stopwatch.StartNew();
            while (!predicate())
            {
                if (watch.ElapsedMilliseconds > timeoutMs)
                    throw new TimeoutException("condition was not reached");
                await Task.Delay(5);
            }
        }

        private static Material NewMaterial(string name)
        {
            var shader = new Shader { name = "GlueTestShader" };
            shader.AddProperty("_MainTex");
            return new Material { name = name, shader = shader };
        }

        [Fact]
        public async Task InitialLoad_EmptyLibrary_IsConnectedEmptyAndNotError()
        {
            var gateway = new FakeEagleGateway(_libraryPath, "EmptyLib", new EagleItem[0]);
            PickerSessionController controller = await LoadedController(gateway);

            Assert.Equal(PickerConnectionState.Connected, controller.ConnectionState);
            Assert.NotNull(controller.Snapshot);
            Assert.Equal(0, controller.Snapshot.TotalCount);
            Assert.Equal(0, controller.Result.TotalCount);
            Assert.Contains("空素材库", controller.Notice);
            Assert.Null(controller.SelectedItem);
            Assert.Contains("请先选择", controller.GetApplyBlockedReason());
        }

        [Fact]
        public async Task Search_NewQueryRetainsMatchingSelectionAndClearsNonMatchingWithoutAutoSelect()
        {
            var gateway = new FakeEagleGateway(
                _libraryPath, "SearchLib",
                new[] { Item("a", "Alpha"), Item("b", "Beta"), Item("c", "AlphaTwo") });
            PickerSessionController controller = await LoadedController(gateway);
            Assert.Equal(3, controller.Result.TotalCount);
            Assert.Null(controller.SelectedItem);

            await controller.RequestSelectItemAsync("b");
            Assert.Equal("b", controller.SelectedItemId);
            controller.SetSearchText("alpha");
            controller.CommitSearchNow();
            await WaitUntilAsync(() => !controller.IsQuerying);
            Assert.Equal(2, controller.Result.TotalCount);
            Assert.Equal(string.Empty, controller.SelectedItemId);
            Assert.Null(controller.SelectedItem);

            await controller.RequestSelectItemAsync("a");
            controller.SetExtensionFilter("jpg");
            await WaitUntilAsync(() => !controller.IsQuerying);
            // unknown extension is rejected before starting a query
            Assert.Equal(string.Empty, controller.ExtensionFilter);
            Assert.Equal("a", controller.SelectedItemId);

            controller.SetSearchText("alp");
            controller.CommitSearchNow();
            await WaitUntilAsync(() => !controller.IsQuerying);
            Assert.Equal("a", controller.SelectedItemId);
            Assert.Equal(2, controller.Result.TotalCount);
        }

        [Fact]
        public async Task Apply_NewImportThenReuse_WritesMaterialAndKeepsIdFileName()
        {
            EagleItem alpha = Item("a1", "Alpha");
            WriteOriginal(alpha, "alpha-bytes");
            var gateway = new FakeEagleGateway(_libraryPath, "ApplyLib", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            Material material = NewMaterial("MaterialA");
            controller.SetTarget(UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { material }, "_MainTex", "MaterialA · _MainTex"));

            await controller.ApplySelectedAsync();

            ApplyReceipt first = controller.LastReceipt;
            Assert.NotNull(first);
            Assert.Equal(ApplyStatus.Completed, first.status);
            Assert.False(first.wasAlreadyImported);
            Assert.True(first.applied);
            Assert.Equal(1, first.appliedTargetCount);
            Assert.EndsWith("Alpha__a1.png", first.assetPath);
            Texture2D firstTexture = material.GetTexture("_MainTex") as Texture2D;
            Assert.NotNull(firstTexture);
            string fullPath = Path.Combine(
                _projectRoot, first.assetPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath));
            Assert.Equal("alpha-bytes", File.ReadAllText(fullPath));
            DateTime written = File.GetLastWriteTimeUtc(fullPath);
            var workspace = new WorkspaceStateStore(_projectRoot).Load(controller.LibraryKey);
            Assert.Single(workspace.receipts);
            Assert.Equal(ApplyStatus.Completed, workspace.receipts[0].status);

            await controller.ApplySelectedAsync();

            ApplyReceipt second = controller.LastReceipt;
            Assert.Equal(ApplyStatus.Completed, second.status);
            Assert.True(second.wasAlreadyImported);
            Assert.True(second.applied);
            Assert.Equal(first.assetPath, second.assetPath);
            Assert.Equal(written, File.GetLastWriteTimeUtc(fullPath));
            Assert.Single(workspace.receipts);
            Assert.Equal(ApplyStatus.Completed, workspace.receipts[0].status);
            Assert.Contains("复用", controller.Notice);
        }

        [Fact]
        public async Task Apply_RebindDuringSourceResolution_ImportsFileOnlyAndNeverWritesNewTarget()
        {
            EagleItem beta = Item("b1", "Beta");
            var gateway = new FakeEagleGateway(_libraryPath, "GateLib", new[] { beta }) { DelayFilePath = true };
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("b1");
            Material materialA = NewMaterial("MaterialA");
            Material materialB = NewMaterial("MaterialB");
            controller.SetTarget(UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { materialA }, "_MainTex", "MaterialA · _MainTex"));

            Task applying = controller.ApplySelectedAsync();
            Task signal = await Task.WhenAny(gateway.FilePathRequested.Task, Task.Delay(4000));
            Assert.Same(gateway.FilePathRequested.Task, signal);
            Assert.True(controller.IsApplying);

            controller.SetTarget(UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { materialB }, "_MainTex", "MaterialB · _MainTex"));
            WriteOriginal(beta, "beta-bytes");
            gateway.FilePathResult.SetResult(Path.Combine(
                _libraryPath, "images", beta.id + ".info", beta.name + "." + beta.ext));
            await applying;

            ApplyReceipt receipt = controller.LastReceipt;
            Assert.Equal(ApplyStatus.ImportedOnly, receipt.status);
            Assert.Contains("目标切换未应用", receipt.message);
            Assert.False(receipt.applied);
            Assert.Equal(1, receipt.expectedTargetCount);
            Assert.Null(materialA.GetTexture("_MainTex"));
            Assert.Null(materialB.GetTexture("_MainTex"));
            Assert.True(File.Exists(Path.Combine(
                _projectRoot, receipt.assetPath.Replace('/', Path.DirectorySeparatorChar))));
            Assert.False(controller.IsApplying);
        }

        [Fact]
        public async Task RefreshOffline_KeepsSnapshotBlocksWriting_AndRecoversOnRetry()
        {
            EagleItem alpha = Item("a1", "Alpha");
            WriteOriginal(alpha);
            var gateway = new FakeEagleGateway(_libraryPath, "RecoveryLib", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            CatalogSnapshot snapshotBefore = controller.Snapshot;
            Material material = NewMaterial("MaterialA");
            controller.SetTarget(UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { material }, "_MainTex", "MaterialA · _MainTex"));

            gateway.Offline = true;
            await controller.RefreshCatalogAsync();
            Assert.Equal(PickerConnectionState.Offline, controller.ConnectionState);
            Assert.True(controller.IsUsingStaleSnapshot);
            Assert.Same(snapshotBefore, controller.Snapshot);
            Assert.False(controller.IsConnected);
            Assert.Contains("离线", controller.GetApplyBlockedReason());
            Assert.Contains("上次快照", controller.Notice);
            Assert.Contains("stub offline", controller.Notice);
            await controller.ApplySelectedAsync();
            Assert.Null(controller.LastReceipt);
            Assert.Null(material.GetTexture("_MainTex"));

            gateway.Offline = false;
            await controller.RefreshCatalogAsync();
            Assert.True(controller.IsConnected);
            Assert.False(controller.IsUsingStaleSnapshot);
            Assert.Equal(PickerConnectionState.Connected, controller.ConnectionState);
            await controller.ApplySelectedAsync();
            Assert.Equal(ApplyStatus.Completed, controller.LastReceipt.status);
            Assert.NotNull(material.GetTexture("_MainTex"));
        }

        [Fact]
        public async Task InterruptedReceipt_RecoversAsNeedsReconcile_AndBlocksNewApplyUntilChecked()
        {
            EagleItem alpha = Item("a1", "Alpha");
            WriteOriginal(alpha);
            var gateway = new FakeEagleGateway(_libraryPath, "JournalLib", new[] { alpha });
            string key = CatalogService.ComputeLibraryKey(await gateway.GetLibraryAsync(CancellationToken.None));
            var store = new WorkspaceStateStore(_projectRoot);
            var saved = new WorkspaceStateData { libraryKey = key, viewInitialized = true };
            saved.receipts.Add(new ApplyReceipt
            {
                requestId = "interrupted-1",
                libraryKey = key,
                itemId = alpha.id,
                itemName = alpha.name,
                importFolder = PickerPathRules.DefaultImportFolder,
                status = ApplyStatus.Applying,
                expectedTargetCount = 1,
                updatedAtUtcTicks = 123
            });
            Assert.True(store.Save(saved));

            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            Assert.NotNull(controller.LastReceipt);
            Assert.Equal(ApplyStatus.NeedsReconcile, controller.LastReceipt.status);
            Assert.Contains("未自动重放", controller.LastReceipt.message);
            Assert.Contains("待核对", controller.GetApplyBlockedReason());
            Assert.False(controller.CanApply);

            await controller.ApplySelectedAsync();
            Assert.Equal(ApplyStatus.NeedsReconcile, controller.LastReceipt.status);

            controller.ReconcileLastOperation();
            Assert.Equal(ApplyStatus.Failed, controller.LastReceipt.status);
            Assert.Contains("重新核对", controller.LastReceipt.message);
            Assert.DoesNotContain("待核对", controller.GetApplyBlockedReason());
            Assert.NotEqual(ApplyStatus.NeedsReconcile, controller.LastReceipt.status);
        }

        [Fact]
        public async Task TagSaveAndUndo_ControllerUpdatesSnapshotUndoAndWorkspace()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "Trail" });
            var gateway = new FakeEagleGateway(_libraryPath, "TagLib", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");

            await controller.BeginTagEditingAsync();
            Assert.True(controller.IsEditingTags);
            Assert.Equal(TagEditState.Editing, controller.TagState);
            controller.AddTagToDraft("Hero");
            Assert.True(controller.IsTagDraftDirty);
            Assert.True(await controller.SaveTagsAsync());

            Assert.False(controller.IsEditingTags);
            Assert.Equal(TagEditState.Idle, controller.TagState);
            Assert.Equal(new[] { "Trail", "Hero" }, controller.SelectedItem.tags);
            Assert.NotNull(controller.LastTagUndo);
            Assert.Equal(new[] { "Trail", "Hero" }, controller.LastTagUndo.afterTags);
            Assert.Equal(1, gateway.UpdateTagsCalls);
            var workspace = new WorkspaceStateStore(_projectRoot).Load(controller.LibraryKey);
            Assert.Null(workspace.pendingTagEdit);
            Assert.NotNull(workspace.lastTagUndo);
            Assert.Equal(new[] { "Trail" }, workspace.lastTagUndo.beforeTags);

            await controller.UndoLastTagSaveAsync();

            Assert.Equal(new[] { "Trail" }, controller.SelectedItem.tags);
            Assert.Null(controller.LastTagUndo);
            Assert.Equal(2, gateway.UpdateTagsCalls);
            workspace = new WorkspaceStateStore(_projectRoot).Load(controller.LibraryKey);
            Assert.Null(workspace.pendingTagEdit);
            Assert.Null(workspace.lastTagUndo);
        }

        [Fact]
        public async Task UncertainUndo_PendingConfirmation_KeepsValidResumableSnapshotAndReconciles()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "Trail" });
            var gateway = new FakeEagleGateway(_libraryPath, "UndoPendingLib", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            await controller.BeginTagEditingAsync();
            controller.AddTagToDraft("Hero");
            Assert.True(await controller.SaveTagsAsync());
            Assert.NotNull(controller.LastTagUndo);

            // The undo POST changes EAGLE tags, but its mandatory readback fails.
            gateway.FailNextGetAfterUpdate = true;
            await controller.UndoLastTagSaveAsync();

            Assert.Equal(TagEditState.PendingConfirmation, controller.TagState);
            Assert.True(controller.IsEditingTags);
            WorkspaceStateData saved = new WorkspaceStateStore(_projectRoot).Load(controller.LibraryKey);
            Assert.NotNull(saved.pendingTagEdit);
            Assert.Equal(TagEditState.PendingConfirmation, saved.pendingTagEdit.state);
            Assert.Equal("a1", saved.pendingTagEdit.itemId);
            Assert.Equal("Alpha", saved.pendingTagEdit.itemName);
            Assert.True(saved.pendingTagEdit.hasPendingWrite);
            Assert.True(saved.pendingTagEdit.pendingWriteIsUndo);
            Assert.Equal(new[] { "Trail" }, saved.pendingTagEdit.pendingDesiredTags);
            Assert.Equal(new[] { "Trail", "Hero" }, saved.pendingTagEdit.pendingBeforeTags);
            Assert.NotNull(saved.pendingTagEdit.undoRecord);
            Assert.Equal("a1", saved.pendingTagEdit.undoRecord.itemId);

            await controller.ReconcileTagAsync();

            Assert.Equal(TagEditState.Idle, controller.TagState);
            Assert.False(controller.IsEditingTags);
            Assert.Equal(new[] { "Trail" }, controller.SelectedItem.tags);
            Assert.Null(controller.LastTagUndo);
            WorkspaceStateData reconciled = new WorkspaceStateStore(_projectRoot).Load(controller.LibraryKey);
            Assert.Null(reconciled.pendingTagEdit);
            Assert.Null(reconciled.lastTagUndo);
        }

        [Fact]
        public async Task LibrarySwitch_PreservesPreviousLibraryTagUndoRecord()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "Trail" });
            var gateway = new FakeEagleGateway(_libraryPath, "BeforeSwitch", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            await controller.BeginTagEditingAsync();
            controller.AddTagToDraft("Hero");
            Assert.True(await controller.SaveTagsAsync());
            string oldKey = controller.LibraryKey;
            Assert.NotNull(controller.LastTagUndo);

            string newLibraryPath = Path.Combine(_root, "EagleLibraryB");
            Directory.CreateDirectory(newLibraryPath);
            gateway.LibraryPath = newLibraryPath;
            gateway.LibraryName = "AfterSwitch";
            gateway.SetItems(new[] { Item("b1", "Beta") });
            await controller.RefreshCatalogAsync();

            Assert.NotEqual(oldKey, controller.LibraryKey);
            Assert.Equal(TagEditState.Idle, controller.TagState);
            WorkspaceStateData oldWorkspace = new WorkspaceStateStore(_projectRoot).Load(oldKey);
            Assert.NotNull(oldWorkspace.lastTagUndo);
            Assert.Equal("a1", oldWorkspace.lastTagUndo.itemId);
            Assert.Equal(new[] { "Trail", "Hero" }, oldWorkspace.lastTagUndo.afterTags);
            Assert.Null(oldWorkspace.pendingTagEdit);
        }

        [Fact]
        public async Task PendingDraftRestoreFailure_IsNotOverwrittenByNextEditClick()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "Trail" });
            var gateway = new FakeEagleGateway(_libraryPath, "DraftRecoveryLib", new[] { alpha });
            string key = CatalogService.ComputeLibraryKey(await gateway.GetLibraryAsync(CancellationToken.None));
            var store = new WorkspaceStateStore(_projectRoot);
            var state = new WorkspaceStateData
            {
                libraryKey = key,
                viewInitialized = true,
                selectedItemId = "a1"
            };
            state.pendingTagEdit = new TagEditSnapshot
            {
                libraryKey = key,
                itemId = "a1",
                itemName = "Alpha",
                state = TagEditState.Editing,
                draftTags = new[] { "MyDraft" },
                baselineTags = new[] { "Trail" },
                baselineLastModified = alpha.lastModified
            };
            Assert.True(store.Save(state));

            gateway.FailItemInfo = true;
            PickerSessionController controller = await LoadedController(gateway);
            Assert.False(controller.IsEditingTags);
            Assert.NotNull(store.Load(key).pendingTagEdit);
            Assert.Contains("草稿尚未恢复", controller.Notice);

            gateway.FailItemInfo = false;
            await controller.BeginTagEditingAsync();

            Assert.True(controller.IsEditingTags);
            Assert.Equal(TagEditState.Editing, controller.TagState);
            Assert.Equal("a1", controller.TagSession.ItemId);
            Assert.Equal(new[] { "MyDraft" }, controller.TagSession.DraftTags);
            WorkspaceStateData restored = store.Load(key);
            Assert.NotNull(restored.pendingTagEdit);
            Assert.Equal(new[] { "MyDraft" }, restored.pendingTagEdit.draftTags);
        }

        [Fact]
        public async Task BeginTagEditing_FirstReadFinishingAfterSwitch_RestoresNewLibraryDraftSafely()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "AOriginal" });
            EagleItem beta = Item("b1", "Beta", tags: new[] { "BOriginal" });
            string pathB = Path.Combine(_root, "EagleLibraryBeginSwitchB");
            Directory.CreateDirectory(pathB);
            string keyB = CatalogService.ComputeLibraryKey(new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { path = pathB, name = "BeginSwitchB" },
                folders = new EagleFolder[0]
            });
            var store = new WorkspaceStateStore(_projectRoot);
            var stateB = new WorkspaceStateData
            {
                libraryKey = keyB, viewInitialized = true, selectedItemId = "b1"
            };
            stateB.pendingTagEdit = new TagEditSnapshot
            {
                libraryKey = keyB,
                itemId = "b1",
                itemName = "Beta",
                state = TagEditState.Editing,
                draftTags = new[] { "DraftB" },
                baselineTags = new[] { "BOriginal" },
                baselineLastModified = beta.lastModified
            };
            Assert.True(store.Save(stateB));

            var gateway = new FakeEagleGateway(_libraryPath, "BeginSwitchA", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            Assert.False(controller.IsEditingTags);
            Assert.Equal(string.Empty, controller.TagSession.LibraryKey ?? string.Empty);

            gateway.BlockItemIdOnce = "a1";
            Task beginning = controller.BeginTagEditingAsync();
            Task blocked = await Task.WhenAny(gateway.ItemReadBlocked.Task, Task.Delay(4000));
            Assert.Same(gateway.ItemReadBlocked.Task, blocked);

            gateway.LibraryPath = pathB;
            gateway.LibraryName = "BeginSwitchB";
            gateway.SetItems(new[] { beta });
            await controller.RefreshCatalogAsync();
            Assert.Equal(keyB, controller.LibraryKey);

            gateway.ReleaseItemRead.TrySetResult(true);
            await beginning;

            Assert.Equal(keyB, controller.LibraryKey);
            Assert.True(controller.IsEditingTags);
            Assert.Equal(TagEditState.Editing, controller.TagState);
            Assert.Equal("b1", controller.TagSession.ItemId);
            Assert.Equal(new[] { "DraftB" }, controller.TagSession.DraftTags);
            WorkspaceStateData savedB = store.Load(keyB);
            Assert.NotNull(savedB.pendingTagEdit);
            Assert.Equal("b1", savedB.pendingTagEdit.itemId);
            Assert.Equal(new[] { "DraftB" }, savedB.pendingTagEdit.draftTags);
        }

        [Fact]
        public async Task Undo_FinishingAfterLibrarySwitch_DoesNotEraseNewLibraryDraft()
        {
            EagleItem alpha = Item("a1", "Alpha", tags: new[] { "Trail" });
            EagleItem beta = Item("b1", "Beta", tags: new[] { "BOriginal" });
            string pathB = Path.Combine(_root, "EagleLibraryUndoSwitchB");
            Directory.CreateDirectory(pathB);
            string keyB = CatalogService.ComputeLibraryKey(new EagleLibraryData
            {
                library = new EagleLibraryDescriptor { path = pathB, name = "UndoSwitchB" },
                folders = new EagleFolder[0]
            });
            var store = new WorkspaceStateStore(_projectRoot);
            var stateB = new WorkspaceStateData
            {
                libraryKey = keyB, viewInitialized = true, selectedItemId = "b1"
            };
            stateB.pendingTagEdit = new TagEditSnapshot
            {
                libraryKey = keyB,
                itemId = "b1",
                itemName = "Beta",
                state = TagEditState.Editing,
                draftTags = new[] { "DraftB" },
                baselineTags = new[] { "BOriginal" },
                baselineLastModified = beta.lastModified
            };
            Assert.True(store.Save(stateB));

            var gateway = new FakeEagleGateway(_libraryPath, "UndoSwitchA", new[] { alpha });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("a1");
            await controller.BeginTagEditingAsync();
            controller.AddTagToDraft("Hero");
            Assert.True(await controller.SaveTagsAsync());
            string keyA = controller.LibraryKey;
            Assert.Equal(1, gateway.UpdateTagsCalls);

            gateway.BlockItemIdOnce = "a1";
            Task undoTask = controller.UndoLastTagSaveAsync();
            Task blocked = await Task.WhenAny(gateway.ItemReadBlocked.Task, Task.Delay(4000));
            Assert.Same(gateway.ItemReadBlocked.Task, blocked);
            Assert.True(controller.IsTagBusy);

            gateway.LibraryPath = pathB;
            gateway.LibraryName = "UndoSwitchB";
            gateway.SetItems(new[] { beta });
            await controller.RefreshCatalogAsync();
            Assert.Equal(keyB, controller.LibraryKey);

            gateway.ReleaseItemRead.TrySetResult(true);
            await undoTask;

            Assert.Equal(keyB, controller.LibraryKey);
            Assert.True(controller.IsEditingTags);
            Assert.Equal(TagEditState.Editing, controller.TagState);
            Assert.Equal("b1", controller.TagSession.ItemId);
            Assert.Equal(new[] { "DraftB" }, controller.TagSession.DraftTags);
            WorkspaceStateData savedB = store.Load(keyB);
            Assert.NotNull(savedB.pendingTagEdit);
            Assert.Equal("b1", savedB.pendingTagEdit.itemId);
            Assert.Equal(new[] { "DraftB" }, savedB.pendingTagEdit.draftTags);
            WorkspaceStateData savedA = store.Load(keyA);
            Assert.Null(savedA.pendingTagEdit);
            Assert.NotNull(savedA.lastTagUndo);
            Assert.Equal("a1", savedA.lastTagUndo.itemId);
            Assert.Equal(1, gateway.UpdateTagsCalls);
        }

        [Fact]
        public async Task DisposedController_InFlightApply_CannotOverwriteNewWorkspaceOrTarget()
        {
            EagleItem alpha = Item("a1", "Alpha");
            EagleItem beta = Item("b1", "Beta");
            var gateway = new FakeEagleGateway(_libraryPath, "CloseGuardLib", new[] { alpha, beta })
            {
                DelayFilePath = true
            };
            PickerSessionController first = NewController(gateway);
            await first.InitializeAsync();
            await first.RequestSelectItemAsync("a1");
            Material material = NewMaterial("ClosingMaterial");
            first.SetTarget(UnityTargetAdapter.CreateMaterialBinding(
                new UnityEngine.Object[] { material }, "_MainTex", "ClosingMaterial · _MainTex"));
            Task applying = first.ApplySelectedAsync();
            Task blocked = await Task.WhenAny(gateway.FilePathRequested.Task, Task.Delay(4000));
            Assert.Same(gateway.FilePathRequested.Task, blocked);
            Assert.True(first.IsApplying);
            string requestId = first.LastReceipt.requestId;
            string libraryKey = first.LibraryKey;

            first.Dispose();
            var store = new WorkspaceStateStore(_projectRoot);
            WorkspaceStateData afterClose = store.Load(libraryKey);
            Assert.Contains(afterClose.receipts, r => r.requestId == requestId && r.status == ApplyStatus.NeedsReconcile);

            gateway.DelayFilePath = false;
            PickerSessionController second = NewController(gateway);
            await second.InitializeAsync();
            Assert.True(second.IsConnected);
            Assert.NotNull(second.LastReceipt);
            Assert.Equal(ApplyStatus.NeedsReconcile, second.LastReceipt.status);
            await second.RequestSelectItemAsync("b1");
            await Task.Delay(450);
            EditorApplication.update?.Invoke();
            WorkspaceStateData beforeOldFinishes = store.Load(libraryKey);
            Assert.Equal("b1", beforeOldFinishes.selectedItemId);
            Assert.Contains(beforeOldFinishes.receipts, r => r.requestId == requestId && r.status == ApplyStatus.NeedsReconcile);
            Assert.Contains("待核对", second.GetApplyBlockedReason());

            WriteOriginal(alpha, "alpha-bytes");
            gateway.FilePathResult.TrySetResult(Path.Combine(
                _libraryPath, "images", alpha.id + ".info", alpha.name + "." + alpha.ext));
            await applying;

            WorkspaceStateData afterOldFinishes = store.Load(libraryKey);
            Assert.Equal("b1", afterOldFinishes.selectedItemId);
            ApplyReceipt merged = afterOldFinishes.receipts.Single(r => r.requestId == requestId);
            Assert.Equal(ApplyStatus.NeedsReconcile, merged.status);
            Assert.Null(material.GetTexture("_MainTex"));
            Assert.Contains("待核对", second.GetApplyBlockedReason());
        }

        [Fact]
        public async Task RefreshLibrarySwitch_DetachesDraftToOldLibraryAndLoadsNewState()
        {
            EagleItem oldItem = Item("old", "OldTexture", tags: new[] { "Old" });
            var gateway = new FakeEagleGateway(_libraryPath, "OldLibrary", new[] { oldItem });
            PickerSessionController controller = await LoadedController(gateway);
            await controller.RequestSelectItemAsync("old");
            await controller.BeginTagEditingAsync();
            controller.AddTagToDraft("MyDraft");
            Assert.True(controller.IsTagDraftDirty);
            string oldKey = controller.LibraryKey;
            WorkspaceStateData oldStateBefore = new WorkspaceStateStore(_projectRoot).Load(oldKey);

            string newLibraryPath = Path.Combine(_root, "EagleLibraryNew");
            Directory.CreateDirectory(newLibraryPath);
            gateway.LibraryPath = newLibraryPath;
            gateway.LibraryName = "NewLibrary";
            gateway.SetItems(new[] { Item("new1", "NewTexture") });
            await controller.RefreshCatalogAsync();

            Assert.True(controller.IsConnected);
            Assert.NotEqual(oldKey, controller.LibraryKey);
            Assert.Null(controller.SelectedItem);
            Assert.False(controller.IsEditingTags);
            Assert.Equal(TagEditState.Detached, controller.TagState);
            var savedOld = new WorkspaceStateStore(_projectRoot).Load(oldKey);
            Assert.NotNull(savedOld.pendingTagEdit);
            Assert.Equal(oldKey, savedOld.pendingTagEdit.libraryKey);
            Assert.Equal("old", savedOld.pendingTagEdit.itemId);
            Assert.Contains("MyDraft", savedOld.pendingTagEdit.draftTags);
            Assert.NotNull(oldStateBefore);
            Assert.True(File.Exists(new WorkspaceStateStore(_projectRoot).GetPath(controller.LibraryKey)));
            Assert.Equal(0, gateway.UpdateTagsCalls);
        }

        [Fact]
        public void WorkspaceStore_RoundTripsAnchorsDraftUndoAndReceipts()
        {
            string libraryKey = "lib-roundtrip";
            var store = new WorkspaceStateStore(_projectRoot);
            var state = new WorkspaceStateData
            {
                libraryKey = libraryKey,
                viewInitialized = true,
                searchText = "fire",
                appliedSearch = "fire",
                folderId = "folder-2",
                extension = "png",
                sortMode = 3,
                selectedItemId = "item-b",
                referenceItemId = "item-a",
                compareMode = true
            };
            state.anchors.Add(new QueryAnchorState
            {
                signature = "sig", itemId = "item-b", itemIndex = 20, offsetY = 7.5f, offsetX = 0f
            });
            state.recentFolderIds.Add("folder-2");
            state.expandedFolderIds.Add("folder-2");
            state.pendingTagEdit = new TagEditSnapshot
            {
                libraryKey = libraryKey,
                itemId = "item-b",
                itemName = "Fire",
                state = TagEditState.PendingConfirmation,
                draftTags = new[] { "MyDraft" },
                baselineTags = new[] { "Old" },
                baselineLastModified = 42,
                hasPendingWrite = true,
                pendingWriteIsUndo = false,
                pendingDesiredTags = new[] { "MyDraft" },
                pendingBeforeTags = new[] { "Old" },
                undoRecord = new TagUndoRecord
                {
                    libraryKey = libraryKey,
                    itemId = "item-b",
                    itemName = "Fire",
                    beforeTags = new[] { "Old" },
                    afterTags = new[] { "MyDraft" },
                    afterLastModified = 42
                },
                priorState = TagEditState.Idle
            };
            state.lastTagUndo = new TagUndoRecord
            {
                libraryKey = libraryKey,
                itemId = "item-a",
                itemName = "Smoke",
                beforeTags = new[] { "A" },
                afterTags = new[] { "B" },
                afterLastModified = 55
            };
            state.receipts.Add(new ApplyReceipt
            {
                requestId = "req-1", libraryKey = libraryKey, itemId = "item-b",
                itemName = "Fire", assetPath = "Assets/EagleImports/Fire__item-b.png",
                status = ApplyStatus.NeedsReconcile, applied = false,
                updatedAtUtcTicks = 12345
            });

            Assert.True(store.Save(state));
            WorkspaceStateData loaded = new WorkspaceStateStore(_projectRoot).Load(libraryKey);

            Assert.True(loaded.viewInitialized);
            Assert.Equal("fire", loaded.searchText);
            Assert.Equal("folder-2", loaded.folderId);
            Assert.Equal("png", loaded.extension);
            Assert.Equal(3, loaded.sortMode);
            Assert.Equal("item-b", loaded.selectedItemId);
            Assert.Equal("item-a", loaded.referenceItemId);
            Assert.True(loaded.compareMode);
            Assert.Single(loaded.anchors);
            Assert.Equal(7.5f, loaded.anchors[0].offsetY);
            Assert.Single(loaded.recentFolderIds);
            Assert.Single(loaded.expandedFolderIds);
            Assert.NotNull(loaded.pendingTagEdit);
            Assert.Equal(TagEditState.PendingConfirmation, loaded.pendingTagEdit.state);
            Assert.Equal(new[] { "MyDraft" }, loaded.pendingTagEdit.draftTags);
            Assert.Equal(new[] { "MyDraft" }, loaded.pendingTagEdit.pendingDesiredTags);
            Assert.True(loaded.pendingTagEdit.hasPendingWrite);
            Assert.NotNull(loaded.pendingTagEdit.undoRecord);
            Assert.Equal(42, loaded.pendingTagEdit.undoRecord.afterLastModified);
            Assert.NotNull(loaded.lastTagUndo);
            Assert.Equal(new[] { "B" }, loaded.lastTagUndo.afterTags);
            Assert.Single(loaded.receipts);
            Assert.Equal(ApplyStatus.NeedsReconcile, loaded.receipts[0].status);
            Assert.Equal("req-1", loaded.receipts[0].requestId);
        }

        [Fact]
        public void Preferences_MigratesLegacyValuesWithoutDeletingKeys_AndClampsWidths()
        {
            EditorPrefs.SetBool("EagleTexturePicker.View.ShowColor", false);
            EditorPrefs.SetBool("EagleTexturePicker.View.ShowTransparency", false);
            EditorPrefs.SetInt("EagleTexturePicker.View.ThumbnailSize", 2);
            EditorPrefs.SetFloat("EagleTexturePicker.View.CategoryWidth", 900f);
            EditorPrefs.SetFloat("EagleTexturePicker.View.DetailWidth", 20f);
            EditorPrefs.SetString("EagleTexturePicker.Endpoint", "http://127.0.0.1:5000/");

            var prefs = new PickerPreferencesStore();

            Assert.True(prefs.Data.migratedFromLegacy);
            Assert.Equal((int)PreviewChannel.Luminance, prefs.Data.previewChannel);
            Assert.False(prefs.Data.showTransparency);
            Assert.Equal(2, prefs.Data.density);
            Assert.Equal(PickerPreferencesStore.MaxLeftWidth, prefs.Data.leftRailWidth);
            Assert.Equal(PickerPreferencesStore.MinRightWidth, prefs.Data.rightRailWidth);
            Assert.Equal("http://127.0.0.1:5000", prefs.Data.endpoint);
            Assert.True(EditorPrefs.HasKey("EagleTexturePicker.View.ShowColor"));
            Assert.False(EditorPrefs.GetBool("EagleTexturePicker.View.ShowColor", true));
            Assert.True(EditorPrefs.HasKey("EagleTexturePicker.Preferences.v2"));
            Assert.Contains("\"schemaVersion\":2", EditorPrefs.GetString("EagleTexturePicker.Preferences.v2", ""));

            prefs.Data.leftRailWidth = 240f;
            prefs.Save();
            var reloaded = new PickerPreferencesStore();
            Assert.Equal(240f, reloaded.Data.leftRailWidth);
            Assert.False(reloaded.Data.showTransparency);
            reloaded.ResetView();
            var reset = new PickerPreferencesStore();
            Assert.Equal(PickerPreferencesStore.DefaultLeftWidth, reset.Data.leftRailWidth);
            Assert.Equal(1, reset.Data.density);
            Assert.True(reset.Data.showTransparency);
        }

        [Fact]
        public void ProjectSettings_MigratesImportFolderPerProjectAndKeepsLegacyValue()
        {
            EditorPrefs.SetString("EagleTexturePicker.ImportFolder", "Assets/Old Textures/");
            var settings = new ProjectSettingsStore(_projectRoot);
            Assert.Equal("Assets/Old Textures", settings.ImportFolder);
            Assert.True(settings.Data.migratedFromLegacy);
            Assert.True(File.Exists(Path.Combine(_projectRoot, "ProjectSettings", ProjectSettingsStore.FileName)));
            Assert.Equal("Assets/Old Textures/", EditorPrefs.GetString("EagleTexturePicker.ImportFolder", ""));
            Assert.Equal("Assets/Old Textures", new ProjectSettingsStore(_projectRoot).ImportFolder);

            string secondProject = Path.Combine(_root, "SecondProject");
            Directory.CreateDirectory(secondProject);
            var second = new ProjectSettingsStore(secondProject);
            Assert.Equal("Assets/Old Textures", second.ImportFolder);

            EditorPrefs.SetString("EagleTexturePicker.ImportFolder", "Assets/../Outside");
            string thirdProject = Path.Combine(_root, "ThirdProject");
            Directory.CreateDirectory(thirdProject);
            var third = new ProjectSettingsStore(thirdProject);
            Assert.Equal(PickerPathRules.DefaultImportFolder, third.ImportFolder);
            Assert.Contains("旧版导入目录不在 Assets/", third.LastNotice);
            Assert.Equal("Assets/../Outside", EditorPrefs.GetString("EagleTexturePicker.ImportFolder", ""));
        }
    }
}
