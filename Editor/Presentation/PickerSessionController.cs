using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    internal enum PickerConnectionState
    {
        Connecting = 0,
        Connected = 1,
        Offline = 2
    }

    /// <summary>
    /// Owns the workbench's browse, view, edit and execution state. The UI reads
    /// properties and calls command methods; it never talks to EAGLE or writes
    /// Unity fields directly.
    /// </summary>
    internal sealed class PickerSessionController : IDisposable
    {
        public const double SearchDebounceSeconds = 0.2;
        private const double WorkspaceSaveDelaySeconds = 0.35;

        private readonly IEagleGateway _gateway;
        private readonly CatalogService _catalogService;
        private readonly ThumbnailService _thumbnails;
        private readonly PreviewService _preview;
        private readonly EagleTextureImporter _importer;
        private readonly ImportAndApplyService _applyService;
        private readonly TextureTrialSession _trial;
        private readonly ProjectSettingsStore _projectSettings;
        private readonly PickerPreferencesStore _preferences;
        private readonly WorkspaceStateStore _workspaceStore;
        private readonly TagEditSession _tagSession;
        private readonly CancellationTokenSource _lifetimeCts = new CancellationTokenSource();
        private readonly CancellationTokenSource _applyCts = new CancellationTokenSource();
        private readonly string _projectRoot;
        private readonly string _projectName;
        private readonly string _projectKey;

        private WorkspaceStateData _workspace;
        private CatalogSnapshot _snapshot;
        private CatalogQueryResult _result;
        private bool _hasResult;
        private string _activeSignature = string.Empty;
        private long _resultVersion;
        private PickerConnectionState _connection = PickerConnectionState.Connecting;
        private string _connectionError = string.Empty;
        private DateTime? _lastLoadedAt;
        private bool _loadingCatalog;
        private bool _querying;
        private int _querySequence;
        private CancellationTokenSource _queryCts;
        private long _catalogSequence;

        private string _searchText = string.Empty;
        private string _appliedSearch = string.Empty;
        private bool _searchDirty;
        private double _searchDueAt;
        private string _folderId;
        private CatalogCollectionScope _collectionScope = CatalogCollectionScope.All;
        private string _extension = string.Empty;
        private readonly List<string> _includedExtensions = new List<string>();
        private readonly List<string> _excludedExtensions = new List<string>();
        private readonly List<string> _includedTags = new List<string>();
        private readonly List<string> _excludedTags = new List<string>();
        private bool _matchAllTags;
        private readonly List<string> _includedFolderIds = new List<string>();
        private readonly List<string> _excludedFolderIds = new List<string>();
        private readonly List<CatalogShape> _shapes = new List<CatalogShape>();
        private readonly List<int> _ratings = new List<int>();
        private bool _includeUnrated;
        private string _colorHex = string.Empty;
        private float _colorAccuracy = 70f;
        private CatalogSortMode _sortMode = CatalogSortMode.RelevanceOrNewest;
        private string _selectedItemId = string.Empty;

        private UnityTargetBinding _targetBinding;
        private bool _isApplying;
        private string _activeApplyItemName = string.Empty;
        private ApplyReceipt _lastReceipt;

        private string _notice = string.Empty;
        private bool _workspaceDirty;
        private double _workspaceSaveDueAt;
        private bool _suspendTagSync;
        private string _tagOperationLibraryKey = string.Empty;
        private int _libraryContextVersion;
        private bool _disposed;
        private bool _initialized;

        public PickerSessionController(
            IEagleGateway gateway,
            ProjectSettingsStore projectSettings,
            PickerPreferencesStore preferences,
            WorkspaceStateStore workspaceStore,
            IImageDecoder imageDecoder = null)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _projectSettings = projectSettings ?? throw new ArgumentNullException(nameof(projectSettings));
            _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
            _workspaceStore = workspaceStore ?? throw new ArgumentNullException(nameof(workspaceStore));
            _projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            _projectName = Path.GetFileName(_projectRoot);
            _projectKey = PickerPathRules.ComputeProjectKey(Application.dataPath);

            IImageDecoder decoder = imageDecoder ?? new FreeImageDecoder();
            _catalogService = new CatalogService(_gateway);
            _importer = new EagleTextureImporter(_gateway, _projectRoot);
            _applyService = new ImportAndApplyService(_importer);
            _trial = new TextureTrialSession(decoder, _importer);
            _trial.Changed += OnTrialChanged;
            _thumbnails = new ThumbnailService(decoder);
            _preview = new PreviewService(decoder);
            _tagSession = new TagEditSession(new TagGatewayAdapter(_gateway));
            _tagSession.Changed += OnTagSessionChanged;
            EditorApplication.update += Tick;
        }

        public event Action Changed;
        public event Action SavedForClose;

        public ThumbnailService Thumbnails { get { return _thumbnails; } }
        public PreviewService Preview { get { return _preview; } }
        public PickerPreferencesData Preferences { get { return _preferences.Data; } }
        public ProjectSettingsStore ProjectSettings { get { return _projectSettings; } }
        public CatalogSnapshot Snapshot { get { return _snapshot; } }
        public CatalogQueryResult Result { get { return _result; } }
        public bool HasResult { get { return _hasResult; } }
        public long ResultVersion { get { return _resultVersion; } }
        public string QuerySignature { get { return _activeSignature; } }
        public PickerConnectionState ConnectionState { get { return _connection; } }
        public bool IsCatalogLoading { get { return _loadingCatalog; } }
        public bool IsQuerying { get { return _querying; } }
        public string ConnectionError { get { return _connectionError ?? string.Empty; } }
        public DateTime? LastLoadedAt { get { return _lastLoadedAt; } }
        public bool IsConnected { get { return _connection == PickerConnectionState.Connected && _snapshot != null; } }
        public bool IsUsingStaleSnapshot { get { return _snapshot != null && _connection != PickerConnectionState.Connected; } }
        public string Notice { get { return _notice ?? string.Empty; } }
        public string ProjectName { get { return _projectName; } }
        public string ProjectKey { get { return _projectKey; } }
        public string LibraryName { get { return _snapshot != null ? _snapshot.LibraryName : string.Empty; } }
        public string LibraryPath { get { return _snapshot != null ? _snapshot.LibraryPath : string.Empty; } }
        public string LibraryKey { get { return _snapshot != null ? _snapshot.LibraryKey : string.Empty; } }
        public string SearchText { get { return _searchText; } }
        public string AppliedSearch { get { return _appliedSearch; } }
        public string FolderId { get { return _folderId ?? string.Empty; } }
        public CatalogCollectionScope CollectionScope { get { return _collectionScope; } }
        public string ExtensionFilter { get { return _extension ?? string.Empty; } }
        public IReadOnlyList<string> IncludedExtensions { get { return _includedExtensions; } }
        public IReadOnlyList<string> ExcludedExtensions { get { return _excludedExtensions; } }
        public IReadOnlyList<string> IncludedTags { get { return _includedTags; } }
        public IReadOnlyList<string> ExcludedTags { get { return _excludedTags; } }
        public bool MatchAllTags { get { return _matchAllTags; } }
        public IReadOnlyList<string> IncludedFolderIds { get { return _includedFolderIds; } }
        public IReadOnlyList<string> ExcludedFolderIds { get { return _excludedFolderIds; } }
        public IReadOnlyList<CatalogShape> Shapes { get { return _shapes; } }
        public IReadOnlyList<int> Ratings { get { return _ratings; } }
        public bool IncludeUnrated { get { return _includeUnrated; } }
        public string ColorHex { get { return _colorHex ?? string.Empty; } }
        public float ColorAccuracy { get { return _colorAccuracy; } }
        public CatalogSortMode SortMode { get { return _sortMode; } }
        public string SelectedItemId { get { return _selectedItemId ?? string.Empty; } }
        public string ImportFolder { get { return _projectSettings.ImportFolder; } }
        public IReadOnlyList<string> RecentFolderIds
        {
            get { return _workspace != null ? (IReadOnlyList<string>)_workspace.recentFolderIds : new string[0]; }
        }
        public IReadOnlyList<string> ExpandedFolderIds
        {
            get { return _workspace != null ? (IReadOnlyList<string>)_workspace.expandedFolderIds : new string[0]; }
        }
        public ApplyReceipt LastReceipt { get { return _lastReceipt; } }
        public bool IsApplying
        {
            get { return _isApplying; }
        }
        public string ActiveApplyItemName { get { return _activeApplyItemName ?? string.Empty; } }
        public TagEditSession TagSession { get { return _tagSession; } }
        public TagEditState TagState { get { return _tagSession.State; } }
        public bool IsEditingTags
        {
            get
            {
                TagEditState state = _tagSession.State;
                return state == TagEditState.Loading ||
                       state == TagEditState.Editing ||
                       state == TagEditState.Conflict ||
                       state == TagEditState.PendingConfirmation ||
                       state == TagEditState.NotApplied ||
                       state == TagEditState.Saving ||
                       state == TagEditState.Saved;
            }
        }
        public bool IsTagDraftDirty { get { return _tagSession.IsDirty; } }
        public bool IsTagBusy { get { return _tagSession.IsBusy; } }
        public string TagEditItemId { get { return _tagSession.ItemId ?? string.Empty; } }
        public string TagEditItemName { get { return _tagSession.ItemName ?? string.Empty; } }
        public string TagError { get { return _tagSession.ErrorMessage ?? string.Empty; } }
        public bool IsEditingItemOutsideResults
        {
            get
            {
                return IsEditingTags &&
                       !string.IsNullOrEmpty(_tagSession.ItemId) &&
                       !IsInCurrentResults(_tagSession.ItemId);
            }
        }
        public TagUndoRecord LastTagUndo
        {
            get { return _workspace != null ? _workspace.lastTagUndo : null; }
        }

        public EagleItem SelectedItem
        {
            get
            {
                return _snapshot != null && !string.IsNullOrEmpty(_selectedItemId)
                    ? _snapshot.GetItem(_selectedItemId) : null;
            }
        }

        public EagleItem ReferenceItem
        {
            get
            {
                return _snapshot != null && _workspace != null &&
                       !string.IsNullOrEmpty(_workspace.referenceItemId)
                    ? _snapshot.GetItem(_workspace.referenceItemId) : null;
            }
        }

        public bool HasReference { get { return ReferenceItem != null; } }
        public string ReferenceItemId { get { return _workspace != null ? _workspace.referenceItemId ?? string.Empty : string.Empty; } }
        public bool CompareMode { get { return _preferences.Data.compareMode; } }
        public bool SyncCompareZoom { get { return _preferences.Data.syncCompareZoom; } }
        public PreviewChannel PreviewChannel { get { return (PreviewChannel)_preferences.Data.previewChannel; } }
        public PreviewBackground PreviewBackground { get { return (PreviewBackground)_preferences.Data.previewBackground; } }
        public bool ShowTransparency { get { return _preferences.Data.showTransparency; } }
        public int Density { get { return PickerDensityScale.Clamp(_preferences.Data.density); } }
        public float LeftRailWidth { get { return _preferences.Data.leftRailWidth; } }
        public float RightRailWidth { get { return _preferences.Data.rightRailWidth; } }
        public UnityTargetBinding CurrentTarget { get { return _targetBinding; } }
        public TextureTrialSession Trial { get { return _trial; } }
        public TextureTrialStatus TrialStatus { get { return _trial.Status; } }
        public bool IsTrialActive { get { return _trial.IsActive; } }
        public bool HasTarget { get { return _targetBinding != null && _targetBinding.snapshot != null; } }
        public string GetExistingImportAssetPath(EagleItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.id))
                return string.Empty;
            return _importer.FindExistingAssetPathReadOnly(_projectSettings.ImportFolder, item.id);
        }
        public TargetSnapshot TargetSnapshot
        {
            get { return _targetBinding != null ? _targetBinding.snapshot : null; }
        }

        public bool IsGrayscaleGrid
        {
            get { return PreviewChannel == PreviewChannel.Luminance; }
        }

        public bool IsAlphaGrid
        {
            get { return PreviewChannel == PreviewChannel.Alpha; }
        }

        public void Initialize()
        {
            _ = InitializeAsync();
        }

        public Task InitializeAsync()
        {
            if (_initialized || _disposed)
                return Task.CompletedTask;
            _initialized = true;
            string notices = CombineNotices(_projectSettings.LastNotice, _preferences.LastNotice);
            if (!string.IsNullOrEmpty(notices))
                _notice = notices;
            return RefreshCatalogAsync();
        }

        public void DismissNotice()
        {
            if (string.IsNullOrEmpty(_notice))
                return;
            _notice = string.Empty;
            Changed?.Invoke();
        }

        public void ShowNotice(string text)
        {
            SetNotice(text);
            Changed?.Invoke();
        }

        private void SetNotice(string text)
        {
            _notice = text ?? string.Empty;
        }

        private static string CombineNotices(string first, string second)
        {
            if (string.IsNullOrEmpty(first))
                return second ?? string.Empty;
            if (string.IsNullOrEmpty(second))
                return first;
            return first + "\n" + second;
        }

        // -----------------------------------------------------------------
        // Catalog loading, query, navigation
        // -----------------------------------------------------------------

        public async Task RefreshCatalogAsync()
        {
            if (_disposed || _loadingCatalog)
                return;
            _loadingCatalog = true;
            if (_snapshot == null)
                _connection = PickerConnectionState.Connecting;
            _connectionError = string.Empty;
            Changed?.Invoke();

            CancellationToken token = _lifetimeCts.Token;
            long request = ++_catalogSequence;
            try
            {
                CatalogLoadResult load = await _catalogService.LoadAsync(token).ConfigureAwait(true);
                if (_disposed || token.IsCancellationRequested || request != _catalogSequence)
                    return;
                await ApplyLoadedSnapshotAsync(load).ConfigureAwait(true);
                if (_disposed || token.IsCancellationRequested)
                    return;
                _connection = PickerConnectionState.Connected;
                _connectionError = string.Empty;
                _lastLoadedAt = DateTime.Now;
                _loadingCatalog = false;
                NoticeCatalogDelta(load.fetchedRowCount);
                Changed?.Invoke();
            }
            catch (OperationCanceledException)
            {
                if (!_disposed)
                {
                    _connectionError = "目录读取已取消，可重试。";
                    if (_snapshot == null)
                        _connection = PickerConnectionState.Offline;
                }
            }
            catch (Exception exception)
            {
                if (_disposed)
                    return;
                _connection = PickerConnectionState.Offline;
                _connectionError = exception is EagleApiException
                    ? exception.Message : "读取 EAGLE 素材库失败：" + exception.Message;
                if (_snapshot != null)
                    SetNotice("刷新失败，当前显示上次快照（" +
                              (_lastLoadedAt.HasValue ? _lastLoadedAt.Value.ToString("HH:mm:ss") : "时间未知") +
                              "）：" + _connectionError);
                else
                    SetNotice(_connectionError);
                Debug.LogWarning("[Eagle Texture Bridge] " + _connectionError);
            }
            finally
            {
                if (!_disposed)
                {
                    _loadingCatalog = false;
                    Changed?.Invoke();
                }
            }
        }

        private void NoticeCatalogDelta(int fetchedRowCount)
        {
            if (_snapshot == null)
                return;
            if (_snapshot.TotalCount == 0)
                SetNotice("已连接 EAGLE：" + _snapshot.LibraryName + " 当前为空素材库。请在 EAGLE 添加素材后刷新。");
            else if (_snapshot.SkippedItemCount > 0)
                SetNotice("已刷新素材库；原始 " + fetchedRowCount + " 行，活动去重后 " +
                          _snapshot.TotalCount + " 条，跳过 " + _snapshot.SkippedItemCount + " 行。");
            else if (_connectionError.Length > 0)
                _connectionError = string.Empty;
        }

        private async Task ApplyLoadedSnapshotAsync(CatalogLoadResult load)
        {
            CatalogSnapshot loaded = load.snapshot;
            string oldKey = _snapshot != null ? _snapshot.LibraryKey : string.Empty;
            bool libraryChanged = _snapshot == null ||
                                  !string.Equals(oldKey, loaded.LibraryKey, StringComparison.Ordinal);
            _snapshot = loaded;

            if (libraryChanged)
            {
                _trial.NotifyLibraryChanged(loaded.LibraryKey, loaded.LibraryPath);
                bool previousSuspend = _suspendTagSync;
                _suspendTagSync = true;
                try
                {
                    if (_workspace != null)
                        DetachTagSessionForStoredLibraryChange(oldKey);
                    _workspace = _workspaceStore.Load(loaded.LibraryKey);
                    _libraryContextVersion++;
                    RecoverInterruptedReceipts(_workspace);
                    RestoreBrowseStateFromWorkspace();
                    _lastReceipt = _workspace.receipts.Count > 0
                        ? _workspace.receipts[_workspace.receipts.Count - 1].Clone() : null;
                    if (_workspace.pendingTagEdit != null)
                        _notice = "已恢复未保存的标签草稿；正在重新读取最新值。";
                }
                finally
                {
                    _suspendTagSync = previousSuspend;
                }
            }
            else
            {
                PruneWorkspaceAgainstSnapshot();
            }

            _thumbnails.Configure(
                loaded.LibraryKey, loaded.LibraryPath, IsGrayscaleGrid, ShowTransparency, IsAlphaGrid,
                _preferences.Data.thumbnailQuality);
            _preview.ConfigureLibrary(loaded.LibraryKey, loaded.LibraryPath);
            SyncPreviewItems();

            await RunQueryAsync(false).ConfigureAwait(true);
            await RestorePendingTagWorkAsync().ConfigureAwait(true);
            await RestoreLastUndoAsync().ConfigureAwait(true);
            PruneWorkspaceAgainstSnapshot();
            MarkWorkspaceDirty();
            SaveWorkspaceNow();
            Changed?.Invoke();
        }

        private void RestoreBrowseStateFromWorkspace()
        {
            WorkspaceStateData state = _workspace;
            if (!state.viewInitialized)
            {
                _searchText = string.Empty;
                _appliedSearch = string.Empty;
                _extension = string.Empty;
                _sortMode = CatalogSortMode.RelevanceOrNewest;
                _folderId = FindDefaultFolderId();
                _selectedItemId = string.Empty;
                state.selectedItemId = string.Empty;
                state.referenceItemId = string.Empty;
                if (!string.IsNullOrEmpty(_folderId))
                    ExpandFolderPath(_folderId);
                state.viewInitialized = true;
            }
            else
            {
                _searchText = state.searchText ?? string.Empty;
                _appliedSearch = state.appliedSearch ?? string.Empty;
                _extension = state.extension ?? string.Empty;
                _sortMode = NormalizeSortMode(state.sortMode);
                _folderId = string.IsNullOrEmpty(state.folderId) ? null : state.folderId;
                _selectedItemId = state.selectedItemId ?? string.Empty;
            }
            _searchDirty = false;
            PruneWorkspaceAgainstSnapshot();
            if (!string.Equals((_searchText ?? string.Empty).Trim(), _appliedSearch ?? string.Empty,
                    StringComparison.Ordinal))
            {
                _searchDirty = true;
                _searchDueAt = EditorApplication.timeSinceStartup + SearchDebounceSeconds;
            }
        }

        private void OnTrialChanged()
        {
            if (!_disposed)
                Changed?.Invoke();
        }

        private string FindDefaultFolderId()
        {
            if (_snapshot == null)
                return null;
            for (int i = 0; i < _snapshot.FolderRoots.Count; i++)
            {
                if (string.Equals(_snapshot.FolderRoots[i].Name, "特效纹理素材", StringComparison.Ordinal))
                    return _snapshot.FolderRoots[i].Id;
            }
            return _snapshot.FolderRoots.Count > 0 ? _snapshot.FolderRoots[0].Id : null;
        }

        private void PruneWorkspaceAgainstSnapshot()
        {
            if (_snapshot == null || _workspace == null)
                return;

            if (!string.IsNullOrEmpty(_folderId) && !_snapshot.TryGetFolder(_folderId, out _))
            {
                _folderId = null;
                _workspace.folderId = string.Empty;
            }
            if (!string.IsNullOrEmpty(_extension) &&
                !_snapshot.ExtensionCounts.ContainsKey(_extension))
            {
                _extension = string.Empty;
                _workspace.extension = string.Empty;
            }
            if (!string.IsNullOrEmpty(_selectedItemId) && !_snapshot.ContainsItem(_selectedItemId))
            {
                _selectedItemId = string.Empty;
                _workspace.selectedItemId = string.Empty;
            }
            if (!string.IsNullOrEmpty(_workspace.referenceItemId) &&
                !_snapshot.ContainsItem(_workspace.referenceItemId))
                _workspace.referenceItemId = string.Empty;
            if (!string.IsNullOrEmpty(_tagSession.ItemId) &&
                !_snapshot.ContainsItem(_tagSession.ItemId))
            {
                // The tag transaction still owns the draft; keep the editing item
                // visible in the tag panel and record why it is not in the snapshot.
                _notice = "正在编辑的素材不在最新库快照中；草稿仍保留，不能用于导入。";
            }
            _workspace.recentFolderIds.RemoveAll(id => string.IsNullOrEmpty(id) || !_snapshot.TryGetFolder(id, out _));
            _workspace.expandedFolderIds.RemoveAll(id => string.IsNullOrEmpty(id) || !_snapshot.TryGetFolder(id, out _));
            List<QueryAnchorState> validAnchors = new List<QueryAnchorState>();
            for (int i = 0; i < _workspace.anchors.Count; i++)
            {
                if (!string.IsNullOrEmpty(_workspace.anchors[i].signature))
                    validAnchors.Add(_workspace.anchors[i]);
            }
            _workspace.anchors = validAnchors;
            if (_workspace.lastTagUndo != null &&
                !_snapshot.ContainsItem(_workspace.lastTagUndo.itemId))
                _workspace.lastTagUndo = null;
        }

        private static CatalogSortMode NormalizeSortMode(int value)
        {
            if (value < 0 || value > 4)
                return CatalogSortMode.RelevanceOrNewest;
            return (CatalogSortMode)value;
        }

        private CatalogQuery BuildQuery()
        {
            return new CatalogQuery
            {
                Search = _appliedSearch ?? string.Empty,
                FolderId = string.IsNullOrEmpty(_folderId) ? null : _folderId,
                Extension = string.IsNullOrEmpty(_extension) ? null : _extension,
                SortMode = _sortMode,
                Scope = _collectionScope,
                Descending = EffectiveQueryDescending(_sortMode, _preferences.Data.sortDescending),
                Extensions = _includedExtensions.Count == 0 ? null : _includedExtensions.ToArray(),
                ExcludedExtensions = _excludedExtensions.Count == 0 ? null : _excludedExtensions.ToArray(),
                IncludedTags = _includedTags.Count == 0 ? null : _includedTags.ToArray(),
                ExcludedTags = _excludedTags.Count == 0 ? null : _excludedTags.ToArray(),
                MatchAllTags = _matchAllTags,
                IncludedFolderIds = _includedFolderIds.Count == 0 ? null : _includedFolderIds.ToArray(),
                ExcludedFolderIds = _excludedFolderIds.Count == 0 ? null : _excludedFolderIds.ToArray(),
                Shapes = _shapes.Count == 0 ? null : _shapes.ToArray(),
                Ratings = _ratings.Count == 0 ? null : _ratings.ToArray(),
                IncludeUnrated = _includeUnrated,
                ColorHex = _colorHex,
                ColorAccuracy = _colorAccuracy
            };
        }

        public static string ComputeQuerySignature(string libraryKey, CatalogQuery query)
        {
            if (query == null)
                query = new CatalogQuery();
            string search = (query.Search ?? string.Empty).Trim().ToLowerInvariant();
            string folder = query.FolderId ?? string.Empty;
            string extension = CatalogFileFormats.NormalizeExtension(query.Extension);
            return (libraryKey ?? string.Empty) + "\n" + search + "\n" + folder + "\n" +
                   extension + "\n" + (int)query.SortMode +
                   (query.Scope == CatalogCollectionScope.All ? string.Empty : "\nscope:" + (int)query.Scope) +
                   (query.Descending ? "\ndesc:1" : string.Empty) +
                   SignatureFilterPart("ext", query.Extensions) +
                   SignatureFilterPart("xext", query.ExcludedExtensions) +
                   SignatureFilterPart("tag", query.IncludedTags) +
                   SignatureFilterPart("xtag", query.ExcludedTags) +
                   (query.MatchAllTags ? "\ntagAll:1" : string.Empty) +
                   SignatureFilterPart("dir", query.IncludedFolderIds) +
                   SignatureFilterPart("xdir", query.ExcludedFolderIds) +
                   SignatureFilterPart("shape", query.Shapes == null ? null : Array.ConvertAll(query.Shapes, v => ((int)v).ToString())) +
                   SignatureFilterPart("rating", query.Ratings == null ? null : Array.ConvertAll(query.Ratings, v => v.ToString())) +
                   (query.IncludeUnrated ? "\nunrated:1" : string.Empty) +
                   (string.IsNullOrWhiteSpace(query.ColorHex) ? string.Empty :
                       "\ncolor:" + query.ColorHex.Trim().ToLowerInvariant() + ":" + query.ColorAccuracy.ToString("0.#", CultureInfo.InvariantCulture));
        }

        private static string SignatureFilterPart(string name, IEnumerable<string> values)
        {
            if (values == null)
                return string.Empty;
            var list = new List<string>(values);
            if (list.Count == 0)
                return string.Empty;
            list.Sort(StringComparer.Ordinal);
            return "\n" + name + ":" + string.Join(",", list);
        }

        public static string ComputeQuerySignature(string libraryKey, string search, string folderId,
            string extension, CatalogSortMode sortMode)
        {
            return ComputeQuerySignature(libraryKey,
                new CatalogQuery(search, folderId, extension, sortMode));
        }

        public string ActiveQuerySignature
        {
            get
            {
                return ComputeQuerySignature(
                    _snapshot != null ? _snapshot.LibraryKey : string.Empty,
                    BuildQuery());
            }
        }

        private void StartQuery()
        {
            if (_snapshot == null)
                return;
            _querySequence++;
            if (_queryCts != null)
            {
                try { _queryCts.Cancel(); } catch (ObjectDisposedException) { }
                _queryCts.Dispose();
            }
            _queryCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token);
            _ = RunQueryCoreAsync(_querySequence, _snapshot, BuildQuery(), _queryCts.Token);
        }

        private async Task RunQueryAsync(bool showBusy)
        {
            if (_snapshot == null)
                return;
            _querySequence++;
            if (_queryCts != null)
            {
                try { _queryCts.Cancel(); } catch (ObjectDisposedException) { }
                _queryCts.Dispose();
            }
            _queryCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token);
            int sequence = _querySequence;
            await RunQueryCoreAsync(sequence, _snapshot, BuildQuery(), _queryCts.Token).ConfigureAwait(true);
        }

        private async Task RunQueryCoreAsync(
            int sequence, CatalogSnapshot snapshot, CatalogQuery query, CancellationToken token)
        {
            _querying = true;
            Changed?.Invoke();
            try
            {
                CatalogQueryResult result = await _catalogService.QueryAsync(snapshot, query, token)
                    .ConfigureAwait(true);
                if (_disposed || token.IsCancellationRequested || sequence != _querySequence ||
                    !ReferenceEquals(snapshot, _snapshot))
                    return;
                _result = result;
                _hasResult = true;
                _resultVersion++;
                _activeSignature = ComputeQuerySignature(snapshot.LibraryKey, query);
                _workspace.appliedSearch = query.Search ?? string.Empty;
                _workspace.selectedItemId = _selectedItemId ?? string.Empty;
                if (!string.IsNullOrEmpty(_selectedItemId) && !IsInCurrentResults(_selectedItemId))
                {
                    _selectedItemId = string.Empty;
                    _workspace.selectedItemId = string.Empty;
                    _trial.RestoreOriginal(false);
                }
                if (!string.IsNullOrEmpty(_workspace.referenceItemId) &&
                    !snapshot.ContainsItem(_workspace.referenceItemId))
                    _workspace.referenceItemId = string.Empty;
                SyncPreviewItems();
                MarkWorkspaceDirty();
            }
            catch (OperationCanceledException)
            {
                // A superseded query is intentionally ignored.
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                if (!_disposed && sequence == _querySequence)
                {
                    SetNotice("查询失败：" + exception.Message);
                    Debug.LogWarning("[Eagle Texture Bridge] 查询失败：" + exception);
                }
            }
            finally
            {
                if (!_disposed && sequence == _querySequence)
                {
                    _querying = false;
                    Changed?.Invoke();
                }
            }
        }

        private bool IsInCurrentResults(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _result == null)
                return false;
            IReadOnlyList<EagleItem> items = _result.Items;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].id, itemId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public int GetFolderCount(string folderId)
        {
            if (_result == null)
                return 0;
            if (string.IsNullOrEmpty(folderId))
                return _result.FacetTotal;
            int count;
            return _result.FacetCounts.TryGetValue(folderId, out count) ? count : 0;
        }

        public string[] GetExtensionOptions()
        {
            if (_snapshot == null)
                return new[] { "全部可导入" };
            var options = new List<string>
            {
                "全部可导入（" + _snapshot.ImportableCount.ToString("N0") + "）"
            };
            for (int i = 0; i < _snapshot.Extensions.Count; i++)
            {
                string ext = _snapshot.Extensions[i];
                options.Add(ext.ToUpperInvariant() + "（" +
                            _snapshot.ExtensionCounts[ext].ToString("N0") + "）");
            }
            return options.ToArray();
        }

        /// <summary>
        /// Structured menu options for v2.2: display label/count are separate
        /// from the normalized value passed to SetExtensionFilter.
        /// </summary>
        internal List<PickerExtensionOption> GetExtensionMenuOptions()
        {
            var result = new List<PickerExtensionOption>();
            int all = _snapshot != null ? _snapshot.ImportableCount : 0;
            result.Add(new PickerExtensionOption
            {
                label = "全部可导入",
                value = string.Empty,
                count = all.ToString("N0")
            });
            if (_snapshot != null)
            {
                for (int i = 0; i < _snapshot.Extensions.Count; i++)
                {
                    string ext = _snapshot.Extensions[i];
                    if (string.IsNullOrEmpty(ext))
                        continue;
                    result.Add(new PickerExtensionOption
                    {
                        label = ext.ToUpperInvariant(),
                        value = CatalogFileFormats.NormalizeExtension(ext),
                        count = _snapshot.ExtensionCounts[ext].ToString("N0")
                    });
                }
            }
            return result;
        }

        public void SetSearchText(string text)
        {
            text = text ?? string.Empty;
            if (string.Equals(_searchText, text, StringComparison.Ordinal))
                return;
            _searchText = text;
            if (_workspace != null)
            {
                _workspace.searchText = text;
                MarkWorkspaceDirty();
            }
            _searchDirty = true;
            _searchDueAt = EditorApplication.timeSinceStartup + SearchDebounceSeconds;
            Changed?.Invoke();
        }

        public void CommitSearchNow()
        {
            _searchDirty = false;
            string trimmed = (_searchText ?? string.Empty).Trim();
            if (string.Equals(trimmed, _appliedSearch, StringComparison.Ordinal) && _hasResult)
                return;
            _appliedSearch = trimmed;
            if (_workspace != null)
            {
                _workspace.appliedSearch = _appliedSearch;
                MarkWorkspaceDirty();
            }
            StartQuery();
        }

        public void ClearSearch()
        {
            _searchDirty = false;
            _searchText = string.Empty;
            _appliedSearch = string.Empty;
            if (_workspace != null)
            {
                _workspace.searchText = string.Empty;
                _workspace.appliedSearch = string.Empty;
                MarkWorkspaceDirty();
            }
            StartQuery();
            Changed?.Invoke();
        }

        public void SelectFolder(string folderId)
        {
            if (_snapshot == null)
                return;
            if (!string.IsNullOrEmpty(folderId) && !_snapshot.TryGetFolder(folderId, out _))
                return;
            string normalized = string.IsNullOrEmpty(folderId) ? null : folderId;
            bool scopeWasFiltered = _collectionScope != CatalogCollectionScope.All;
            if (!scopeWasFiltered &&
                string.Equals(_folderId ?? string.Empty, normalized ?? string.Empty, StringComparison.Ordinal))
                return;
            _collectionScope = CatalogCollectionScope.All;
            _folderId = normalized;
            _workspace.folderId = normalized ?? string.Empty;
            if (!string.IsNullOrEmpty(normalized))
            {
                ExpandFolderPath(normalized);
                AddRecentFolder(normalized);
            }
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        /// <summary>
        /// Switches to an Eagle cross-folder collection. Selecting a real
        /// folder or All via SelectFolder resets this scope to All.
        /// </summary>
        public void SelectCollectionScope(CatalogCollectionScope scope)
        {
            if (_snapshot == null || _collectionScope == scope)
                return;
            _collectionScope = scope;
            if (scope != CatalogCollectionScope.All)
            {
                _folderId = null;
                if (_workspace != null)
                    _workspace.folderId = string.Empty;
            }
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        public int GetCollectionCount(CatalogCollectionScope scope)
        {
            if (_snapshot == null || scope == CatalogCollectionScope.All)
                return _snapshot != null ? _snapshot.ImportableCount : 0;
            return new CatalogQueryEngine(_snapshot).Execute(new CatalogQuery { Scope = scope }).FacetTotal;
        }

        public void ToggleFolderExpanded(string folderId)
        {
            if (_snapshot == null || _workspace == null ||
                !_snapshot.TryGetFolder(folderId, out CatalogFolderNode node) || !node.HasChildren)
                return;
            if (_workspace.expandedFolderIds.Contains(folderId))
                _workspace.expandedFolderIds.Remove(folderId);
            else
                _workspace.expandedFolderIds.Add(folderId);
            MarkWorkspaceDirty();
            Changed?.Invoke();
        }

        public bool IsFolderExpanded(string folderId)
        {
            return _workspace != null && !string.IsNullOrEmpty(folderId) &&
                   _workspace.expandedFolderIds.Contains(folderId);
        }

        private void ExpandFolderPath(string folderId)
        {
            if (_snapshot == null || _workspace == null || !_snapshot.TryGetFolder(folderId, out CatalogFolderNode node))
                return;
            while (node != null)
            {
                if (node.HasChildren && !_workspace.expandedFolderIds.Contains(node.Id))
                    _workspace.expandedFolderIds.Add(node.Id);
                node = node.Parent;
            }
        }

        private void AddRecentFolder(string folderId)
        {
            if (_workspace == null || string.IsNullOrEmpty(folderId))
                return;
            _workspace.recentFolderIds.Remove(folderId);
            _workspace.recentFolderIds.Insert(0, folderId);
            while (_workspace.recentFolderIds.Count > 8)
                _workspace.recentFolderIds.RemoveAt(_workspace.recentFolderIds.Count - 1);
        }

        public void SetExtensionFilter(string extension)
        {
            string normalized = CatalogFileFormats.NormalizeExtension(extension);
            if (normalized.Length > 0 && _snapshot != null &&
                !_snapshot.ExtensionCounts.ContainsKey(normalized))
                return;
            if (string.Equals(_extension ?? string.Empty, normalized, StringComparison.Ordinal) &&
                _includedExtensions.Count == (normalized.Length == 0 ? 0 : 1) &&
                _excludedExtensions.Count == 0 &&
                (normalized.Length == 0 || string.Equals(_includedExtensions[0], normalized, StringComparison.Ordinal)))
                return;
            _extension = normalized;
            _includedExtensions.Clear();
            _excludedExtensions.Clear();
            if (normalized.Length > 0)
                _includedExtensions.Add(normalized);
            if (_workspace != null)
                _workspace.extension = normalized;
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleExtensionFilter(string extension, bool exclude = false)
        {
            string normalized = CatalogFileFormats.NormalizeExtension(extension);
            if (normalized.Length == 0)
                return;
            List<string> target = exclude ? _excludedExtensions : _includedExtensions;
            List<string> opposite = exclude ? _includedExtensions : _excludedExtensions;
            if (target.Contains(normalized))
                target.Remove(normalized);
            else
            {
                target.Add(normalized);
                opposite.Remove(normalized);
            }
            target.Sort(StringComparer.Ordinal);
            _extension = _includedExtensions.Count == 1 && _excludedExtensions.Count == 0
                ? _includedExtensions[0] : string.Empty;
            if (_workspace != null)
                _workspace.extension = _extension;
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleTagFilter(string tag, bool exclude = false)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return;
            string normalized = tag.Trim();
            List<string> target = exclude ? _excludedTags : _includedTags;
            List<string> opposite = exclude ? _includedTags : _excludedTags;
            string existing = target.Find(t => string.Equals(t, normalized, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                target.Remove(existing);
            else
            {
                target.Add(normalized);
                opposite.RemoveAll(t => string.Equals(t, normalized, StringComparison.OrdinalIgnoreCase));
            }
            target.Sort(StringComparer.OrdinalIgnoreCase);
            StartQuery();
            Changed?.Invoke();
        }

        public void SetTagMatchAll(bool matchAll)
        {
            if (_matchAllTags == matchAll)
                return;
            _matchAllTags = matchAll;
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleFolderCondition(string folderId, bool exclude = false)
        {
            if (string.IsNullOrEmpty(folderId))
                return;
            CatalogFolderNode ignored;
            if (_snapshot == null || !_snapshot.TryGetFolder(folderId, out ignored))
                return;
            List<string> target = exclude ? _excludedFolderIds : _includedFolderIds;
            List<string> opposite = exclude ? _includedFolderIds : _excludedFolderIds;
            if (target.Contains(folderId))
                target.Remove(folderId);
            else
            {
                target.Add(folderId);
                opposite.Remove(folderId);
            }
            target.Sort(StringComparer.Ordinal);
            StartQuery();
            Changed?.Invoke();
        }

        public void ClearFolderConditions()
        {
            if (_includedFolderIds.Count == 0 && _excludedFolderIds.Count == 0)
                return;
            _includedFolderIds.Clear();
            _excludedFolderIds.Clear();
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleShapeFilter(CatalogShape shape)
        {
            if (_shapes.Contains(shape))
                _shapes.Remove(shape);
            else
                _shapes.Add(shape);
            _shapes.Sort();
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleRatingFilter(int rating)
        {
            if (rating < 1 || rating > 5)
                return;
            if (_ratings.Contains(rating))
                _ratings.Remove(rating);
            else
                _ratings.Add(rating);
            _ratings.Sort();
            StartQuery();
            Changed?.Invoke();
        }

        public void ToggleUnratedFilter()
        {
            _includeUnrated = !_includeUnrated;
            StartQuery();
            Changed?.Invoke();
        }

        public void SetColorFilter(string hex, float accuracy)
        {
            string normalized = string.IsNullOrWhiteSpace(hex) ? string.Empty : hex.Trim().TrimStart('#').ToUpperInvariant();
            _colorHex = normalized;
            _colorAccuracy = Mathf.Clamp(accuracy, 0f, 100f);
            StartQuery();
            Changed?.Invoke();
        }

        public void SetSortMode(CatalogSortMode mode)
        {
            if (mode == _sortMode)
                return;
            _sortMode = mode;
            if (_workspace != null)
                _workspace.sortMode = (int)mode;
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        /// <summary>
        /// UI direction is user-facing: descending means larger/newer/Z→A
        /// priority; ascending means smaller/older/A→Z priority. The engine's
        /// Descending flag reverses each mode's natural comparator, so map it
        /// explicitly instead of conflating the two meanings. Relevance is
        /// always best-match-first (newest on ties), so direction does not apply.
        /// </summary>
        internal static bool EffectiveQueryDescending(CatalogSortMode mode, bool userDescending)
        {
            switch (mode)
            {
                case CatalogSortMode.Name:
                    return userDescending;
                case CatalogSortMode.Modified:
                case CatalogSortMode.Resolution:
                case CatalogSortMode.Size:
                    return !userDescending;
                default:
                    return false;
            }
        }

        public void ClearAllQueryFilters()
        {
            _searchDirty = false;
            _searchText = string.Empty;
            _appliedSearch = string.Empty;
            _folderId = null;
            _collectionScope = CatalogCollectionScope.All;
            _extension = string.Empty;
            _includedExtensions.Clear();
            _excludedExtensions.Clear();
            _includedTags.Clear();
            _excludedTags.Clear();
            _matchAllTags = false;
            _includedFolderIds.Clear();
            _excludedFolderIds.Clear();
            _shapes.Clear();
            _ratings.Clear();
            _includeUnrated = false;
            _colorHex = string.Empty;
            if (_workspace != null)
            {
                _workspace.searchText = string.Empty;
                _workspace.appliedSearch = string.Empty;
                _workspace.folderId = string.Empty;
                _workspace.extension = string.Empty;
            }
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        public void ClearConditionFilters()
        {
            _extension = string.Empty;
            _includedExtensions.Clear();
            _excludedExtensions.Clear();
            _includedTags.Clear();
            _excludedTags.Clear();
            _matchAllTags = false;
            _includedFolderIds.Clear();
            _excludedFolderIds.Clear();
            _shapes.Clear();
            _ratings.Clear();
            _includeUnrated = false;
            _colorHex = string.Empty;
            _collectionScope = CatalogCollectionScope.All;
            if (_workspace != null)
                _workspace.extension = string.Empty;
            MarkWorkspaceDirty();
            StartQuery();
            Changed?.Invoke();
        }

        // -----------------------------------------------------------------
        // Query anchors and view preferences
        // -----------------------------------------------------------------

        public QueryAnchorState GetSavedAnchor(string signature)
        {
            if (_workspace == null || string.IsNullOrEmpty(signature))
                return null;
            for (int i = 0; i < _workspace.anchors.Count; i++)
            {
                if (string.Equals(_workspace.anchors[i].signature, signature, StringComparison.Ordinal))
                {
                    QueryAnchorState found = _workspace.anchors[i];
                    return new QueryAnchorState
                    {
                        signature = found.signature,
                        itemId = found.itemId,
                        itemIndex = found.itemIndex,
                        offsetY = found.offsetY,
                        offsetX = found.offsetX
                    };
                }
            }
            return null;
        }

        public void RecordAnchor(string signature, string itemId, int itemIndex, float offsetY, float offsetX)
        {
            if (_workspace == null || string.IsNullOrEmpty(signature) || _disposed)
                return;
            QueryAnchorState found = null;
            for (int i = 0; i < _workspace.anchors.Count; i++)
            {
                if (string.Equals(_workspace.anchors[i].signature, signature, StringComparison.Ordinal))
                {
                    found = _workspace.anchors[i];
                    break;
                }
            }
            if (found == null)
            {
                found = new QueryAnchorState { signature = signature };
                _workspace.anchors.Add(found);
                while (_workspace.anchors.Count > 200)
                    _workspace.anchors.RemoveAt(0);
            }
            if (string.Equals(found.itemId, itemId, StringComparison.Ordinal) &&
                Math.Abs(found.offsetY - offsetY) < 0.5f &&
                Math.Abs(found.offsetX - offsetX) < 0.5f &&
                found.itemIndex == itemIndex)
                return;
            found.itemId = itemId ?? string.Empty;
            found.itemIndex = itemIndex;
            found.offsetY = offsetY;
            found.offsetX = offsetX;
            MarkWorkspaceDirty();
        }

        public void SetDensity(int density)
        {
            density = PickerDensityScale.Clamp(density);
            if (_preferences.Data.density == density)
                return;
            _preferences.Data.density = density;
            _preferences.Save();
            Changed?.Invoke();
        }

        public void SaveDisplayPreferences()
        {
            _preferences.Save();
            Changed?.Invoke();
        }

        public void SetSortDirection(bool descending)
        {
            if (_preferences.Data.sortDescending == descending)
                return;
            _preferences.Data.sortDescending = descending;
            _preferences.Save();
            StartQuery();
            Changed?.Invoke();
        }

        public void SetLeftRailWidth(float width)
        {
            float next = Mathf.Clamp(width, PickerPreferencesStore.MinLeftWidth, PickerPreferencesStore.MaxLeftWidth);
            if (Mathf.Approximately(next, _preferences.Data.leftRailWidth))
                return;
            _preferences.Data.leftRailWidth = next;
            _preferences.Save();
            Changed?.Invoke();
        }

        public void SetRightRailWidth(float width)
        {
            float next = Mathf.Clamp(width, PickerPreferencesStore.MinRightWidth, PickerPreferencesStore.MaxRightWidth);
            if (Mathf.Approximately(next, _preferences.Data.rightRailWidth))
                return;
            _preferences.Data.rightRailWidth = next;
            _preferences.Save();
            Changed?.Invoke();
        }

        public void ResetLeftRailWidth()
        {
            _preferences.ResetLeftWidth();
            Changed?.Invoke();
        }

        public void ResetRightRailWidth()
        {
            _preferences.ResetRightWidth();
            Changed?.Invoke();
        }

        public void SetPreviewChannel(PreviewChannel channel)
        {
            if ((int)channel == _preferences.Data.previewChannel)
                return;
            _preferences.Data.previewChannel = (int)channel;
            _preferences.Save();
            ApplyDisplayPreferences();
        }

        public void SetPreviewBackground(PreviewBackground background)
        {
            if ((int)background == _preferences.Data.previewBackground)
                return;
            _preferences.Data.previewBackground = (int)background;
            _preferences.Save();
            ApplyDisplayPreferences();
        }

        public void SetShowTransparency(bool show)
        {
            if (_preferences.Data.showTransparency == show)
                return;
            _preferences.Data.showTransparency = show;
            _preferences.Save();
            ApplyDisplayPreferences();
        }

        public void SetCompareMode(bool enabled)
        {
            if (_preferences.Data.compareMode == enabled)
                return;
            _preferences.Data.compareMode = enabled;
            _preferences.Save();
            Changed?.Invoke();
        }

        public void SetSyncCompareZoom(bool enabled)
        {
            if (_preferences.Data.syncCompareZoom == enabled)
                return;
            _preferences.Data.syncCompareZoom = enabled;
            _preferences.Save();
            Changed?.Invoke();
        }

        private void ApplyDisplayPreferences()
        {
            PreviewChannel channel = (PreviewChannel)_preferences.Data.previewChannel;
            PreviewBackground background = (PreviewBackground)_preferences.Data.previewBackground;
            bool showTransparency = _preferences.Data.showTransparency;
            _preview.SetDisplay(channel, background, showTransparency);
            _thumbnails.Configure(
                _snapshot != null ? _snapshot.LibraryKey : string.Empty,
                _snapshot != null ? _snapshot.LibraryPath : string.Empty,
                channel == PreviewChannel.Luminance, showTransparency, channel == PreviewChannel.Alpha,
                _preferences.Data.thumbnailQuality);
            Changed?.Invoke();
        }

        public void SetThumbnailQuality(bool quality)
        {
            if (_preferences.Data.thumbnailQuality == quality)
                return;
            _preferences.Data.thumbnailQuality = quality;
            _preferences.Save();
            ApplyDisplayPreferences();
        }

        public void ResetAllViewPreferences()
        {
            _preferences.ResetView();
            ApplyDisplayPreferences();
        }

        public void SyncPreviewItems()
        {
            _preview.SetItems(SelectedItem, ReferenceItem);
            _preview.ActiveSlot = PreviewSlot.Candidate;
        }

        // -----------------------------------------------------------------
        // Selection and reference
        // -----------------------------------------------------------------

        /// <summary>
        /// Native Eagle clears the active material selection when the user
        /// right-clicks the empty canvas; the Inspector then shows the current
        /// folder. Never discard an active tag transaction implicitly.
        /// </summary>
        public void ClearSelectionForCanvasMenu()
        {
            if (_disposed || string.IsNullOrEmpty(_selectedItemId))
                return;
            if (IsEditingTags)
            {
                // Only an untouched editing session can be dismissed by the
                // native blank-canvas gesture. Never discard a dirty draft,
                // pending write or unresolved confirmation implicitly.
                if (!CanDismissTagSessionForCanvasMenu(IsTagDraftDirty, IsTagBusy, TagState))
                    return;
                _tagSession.Cancel();
                SyncTagDraftFromSession();
            }
            _selectedItemId = string.Empty;
            _trial.RestoreOriginal(false);
            if (_workspace != null)
                _workspace.selectedItemId = string.Empty;
            MarkWorkspaceDirty();
            SyncPreviewItems();
            Changed?.Invoke();
        }

        internal static bool CanDismissTagSessionForCanvasMenu(
            bool draftIsDirty, bool busy, TagEditState state)
        {
            if (draftIsDirty || busy)
                return false;
            return state != TagEditState.Conflict &&
                   state != TagEditState.PendingConfirmation &&
                   state != TagEditState.NotApplied &&
                   state != TagEditState.Saved;
        }

        public async Task RequestSelectItemAsync(string itemId)
        {
            if (_disposed || string.IsNullOrEmpty(itemId) ||
                (_snapshot != null && !_snapshot.ContainsItem(itemId)))
                return;
            if (string.Equals(_selectedItemId, itemId, StringComparison.Ordinal))
                return;

            if (IsEditingTags && !string.Equals(_tagSession.ItemId, itemId, StringComparison.Ordinal))
            {
                if (_tagSession.IsBusy)
                    return;
                if (_tagSession.State == TagEditState.PendingConfirmation)
                {
                    SetNotice("标签写入结果仍待确认，请先“重新核对”；当前编辑对象保留。");
                    Changed?.Invoke();
                    return;
                }
                if (_tagSession.IsDirty || _tagSession.State == TagEditState.Conflict)
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "未保存的标签修改",
                        "当前素材的标签草稿尚未保存。你可以保存后切换、留在当前编辑，或放弃草稿并切换。",
                        "保存修改", "取消", "放弃并切换");
                    if (choice == 1)
                        return;
                    if (choice == 0)
                    {
                        bool saved = await SaveTagsCoreAsync().ConfigureAwait(true);
                        if (!saved)
                            return;
                    }
                    else
                    {
                        _tagSession.Cancel();
                        SyncTagDraftFromSession();
                    }
                }
                else
                {
                    _tagSession.Cancel();
                    SyncTagDraftFromSession();
                }
            }

            if (_disposed)
                return;
            _selectedItemId = itemId;
            if (_workspace != null)
                _workspace.selectedItemId = itemId;
            SyncPreviewItems();
            // Selecting a texture still previews it on the bound scene
            // Material as a temporary PropertyBlock overlay. Only the
            // right-rail trial control module (restore / fixed reference /
            // A-B buttons) was retired; the preview itself is required.
            if (_targetBinding != null && _snapshot != null)
                _trial.RequestTrial(SelectedItem, _snapshot.LibraryKey, _snapshot.LibraryPath);
            MarkWorkspaceDirty();
            Changed?.Invoke();
        }

        public Task PinSelectedAsReferenceAsync()
        {
            if (SelectedItem == null)
            {
                SetNotice("请先选择一张纹理，再固定为参考。");
                Changed?.Invoke();
                return Task.CompletedTask;
            }
            string id = SelectedItem.id;
            if (_workspace == null || string.Equals(_workspace.referenceItemId, id, StringComparison.Ordinal))
                return Task.CompletedTask;
            _workspace.referenceItemId = id;
            SyncPreviewItems();
            MarkWorkspaceDirty();
            SetNotice("已固定参考：" + SelectedItem.name + "。切换候选不会取消参考。");
            Changed?.Invoke();
            return Task.CompletedTask;
        }

        public void ClearReference()
        {
            if (_workspace == null || string.IsNullOrEmpty(_workspace.referenceItemId))
                return;
            _workspace.referenceItemId = string.Empty;
            SyncPreviewItems();
            MarkWorkspaceDirty();
            Changed?.Invoke();
        }

        public void SetTarget(UnityTargetBinding binding)
        {
            _targetBinding = binding;
            _trial.BindTarget(binding,
                _snapshot != null ? _snapshot.LibraryKey : string.Empty,
                _snapshot != null ? _snapshot.LibraryPath : string.Empty);
            Changed?.Invoke();
        }

        public void ClearTarget()
        {
            if (_targetBinding == null)
                return;
            _targetBinding = null;
            _trial.ClearBinding("目标已解除；已还原试贴并保留候选。");
            Changed?.Invoke();
        }

        public void RestoreOriginalTrial()
        {
            TextureTrialStatus status = _trial.RestoreOriginal(true);
            if (!string.IsNullOrEmpty(status.message))
                SetNotice(status.message);
            Changed?.Invoke();
        }

        public void RetryTrialForSelection()
        {
            if (_targetBinding == null || SelectedItem == null || _snapshot == null)
            {
                Changed?.Invoke();
                return;
            }
            _trial.RequestTrial(SelectedItem, _snapshot.LibraryKey, _snapshot.LibraryPath);
            Changed?.Invoke();
        }

        // -----------------------------------------------------------------
        // Tag edit transaction integration
        // -----------------------------------------------------------------

        private sealed class TagGatewayAdapter : ITagGateway
        {
            private readonly IEagleGateway _inner;

            public TagGatewayAdapter(IEagleGateway inner)
            {
                _inner = inner;
            }

            public Task<EagleItem> GetItemAsync(string itemId, CancellationToken cancellationToken)
            {
                return _inner.GetItemAsync(itemId, cancellationToken);
            }

            public Task<EagleItem> UpdateItemTagsAsync(
                string itemId, string[] normalizedTags, CancellationToken cancellationToken)
            {
                return _inner.UpdateItemTagsAsync(itemId, normalizedTags, cancellationToken);
            }

            public async Task<string> GetActiveLibraryKeyAsync(CancellationToken cancellationToken)
            {
                EagleLibraryData library = await _inner.GetLibraryAsync(cancellationToken).ConfigureAwait(true);
                return CatalogService.ComputeLibraryKey(library);
            }
        }

        private static TagUndoRecord CloneUndo(TagUndoRecord undo)
        {
            if (undo == null)
                return null;
            return new TagUndoRecord(undo.libraryKey, undo.itemId, undo.itemName,
                undo.beforeTags, undo.afterTags, undo.afterLastModified);
        }

        private void OnTagSessionChanged(object sender, EventArgs eventArgs)
        {
            if (_disposed || _suspendTagSync)
                return;
            if (!string.IsNullOrEmpty(_tagOperationLibraryKey) && _workspace != null &&
                !string.Equals(_tagOperationLibraryKey, _workspace.libraryKey, StringComparison.Ordinal))
            {
                // The in-flight tag command started in another library. Do not let
                // its intermediate notifications rewrite the active workspace.
                return;
            }
            SyncTagDraftFromSession();
            Changed?.Invoke();
        }

        private void SyncTagDraftFromSession()
        {
            if (_workspace == null || _disposed)
                return;
            string sessionLibraryKey = _tagSession.LibraryKey;
            if (!string.IsNullOrEmpty(sessionLibraryKey) &&
                !string.Equals(sessionLibraryKey, _workspace.libraryKey, StringComparison.Ordinal))
            {
                // A stale in-flight tag operation (for a library we already left)
                // must never rewrite the active library's draft/undo state.
                return;
            }
            TagEditState state = _tagSession.State;
            if (state == TagEditState.Detached || state == TagEditState.Loading ||
                state == TagEditState.Saving)
                return;
            if (state == TagEditState.Idle || state == TagEditState.Saved)
            {
                if (!string.IsNullOrEmpty(sessionLibraryKey))
                    _workspace.lastTagUndo = CloneUndo(_tagSession.UndoRecord);
                _workspace.pendingTagEdit = null;
                SaveWorkspaceNow();
                return;
            }
            TagEditSnapshot snapshot = _tagSession.ExportState();
            if (snapshot != null)
            {
                _workspace.lastTagUndo = CloneUndo(_tagSession.UndoRecord);
                _workspace.pendingTagEdit = snapshot;
                SaveWorkspaceNow();
            }
        }

        private void DetachTagSessionForStoredLibraryChange(string oldLibraryKey)
        {
            if (_tagSession == null)
                return;
            TagUndoRecord sessionUndo = CloneUndo(_tagSession.UndoRecord);
            if (sessionUndo != null && _workspace != null)
                _workspace.lastTagUndo = sessionUndo;
            TagEditSnapshot detached = _tagSession.DetachForLibraryChange();
            if (detached != null && _workspace != null)
            {
                _workspace.pendingTagEdit = detached;
                if (string.Equals(detached.libraryKey, oldLibraryKey, StringComparison.Ordinal))
                    _workspaceStore.Save(_workspace);
                else
                    PersistDetachedTagSnapshot(detached);
            }
            else if (sessionUndo != null && _workspace != null)
            {
                // DetachForLibraryChange intentionally clears a clean-session undo
                // in memory. Keep the old library's persisted undo record intact.
                _workspaceStore.Save(_workspace);
            }
        }

        private void PersistDetachedTagSnapshot(TagEditSnapshot snapshot)
        {
            if (snapshot == null || string.IsNullOrEmpty(snapshot.libraryKey))
                return;
            if (_workspace != null && string.Equals(_workspace.libraryKey, snapshot.libraryKey, StringComparison.Ordinal))
            {
                _workspace.pendingTagEdit = snapshot;
                SaveWorkspaceNow();
                return;
            }
            WorkspaceStateData owner = _workspaceStore.Load(snapshot.libraryKey);
            owner.pendingTagEdit = snapshot;
            _workspaceStore.Save(owner);
        }

        public async Task BeginTagEditingAsync()
        {
            if (_disposed || _snapshot == null)
                return;
            if (!IsConnected)
            {
                SetNotice("EAGLE 当前离线，标签写入与重读已禁用；请刷新连接。");
                Changed?.Invoke();
                return;
            }
            if (_isApplying)
            {
                SetNotice("正在完成上一次导入/应用，请等待后再编辑标签。");
                Changed?.Invoke();
                return;
            }
            if (IsEditingTags)
                return;
            if (_workspace != null && _workspace.pendingTagEdit != null)
            {
                await RestorePendingTagWorkAsync().ConfigureAwait(true);
                if (_disposed)
                    return;
                if (IsEditingTags || _workspace.pendingTagEdit != null)
                {
                    if (!IsEditingTags && string.IsNullOrEmpty(_notice))
                        SetNotice("尚有未恢复的标签草稿；请先刷新连接重试恢复，当前不会开始新的编辑。");
                    Changed?.Invoke();
                    return;
                }
            }
            EagleItem cached = SelectedItem;
            if (cached == null)
            {
                SetNotice("请先选择一张素材，再编辑标签。");
                Changed?.Invoke();
                return;
            }
            if (_tagSession.State == TagEditState.PendingConfirmation)
            {
                SetNotice("存在待确认的标签写入，请先重新核对。");
                Changed?.Invoke();
                return;
            }
            if (_tagSession.State != TagEditState.Idle &&
                _tagSession.State != TagEditState.Detached &&
                _tagSession.State != TagEditState.Saved)
            {
                SetNotice("当前仍有未结束的标签编辑，请先保存或取消。");
                Changed?.Invoke();
                return;
            }

            WorkspaceStateData commandWorkspace = _workspace;
            int commandContext = _libraryContextVersion;
            string commandLibraryKey = _snapshot.LibraryKey;
            string previousOperationKey = _tagOperationLibraryKey;
            _tagOperationLibraryKey = commandLibraryKey;
            TagBeginResult result;
            try
            {
                result = await _tagSession.BeginEditingAsync(
                    cached.id, cached, commandLibraryKey).ConfigureAwait(true);
            }
            finally
            {
                _tagOperationLibraryKey = previousOperationKey;
            }
            if (_disposed)
                return;
            if (commandContext != _libraryContextVersion ||
                !ReferenceEquals(commandWorkspace, _workspace))
            {
                if (result.Succeeded)
                {
                    TagEditSnapshot snapshot = _tagSession.ExportState();
                    if (snapshot != null)
                        PersistStaleSnapshotForLibrary(commandLibraryKey, snapshot);
                }
                await DetachAndRestoreCurrentTagContextAsync().ConfigureAwait(true);
                SetNotice(result.Error ??
                          "标签读取在素材库切换后完成；原库草稿已保留，当前素材库未受影响。");
                Changed?.Invoke();
                return;
            }
            if (result.Item != null)
                await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
            SetNotice(result.Error ?? (result.Changed
                ? "已载入 EAGLE 中最新的标签。"
                : string.Empty));
            SyncTagDraftFromSession();
            Changed?.Invoke();
        }

        public void AddTagToDraft(string tagText)
        {
            TagDraftEditResult result = _tagSession.AddDraft(tagText);
            if (!result.Succeeded)
                SetNotice(result.Error);
            else
                _notice = string.Empty;
            Changed?.Invoke();
        }

        public void RemoveTagAt(int index)
        {
            TagDraftEditResult result = _tagSession.RemoveDraftAt(index);
            if (!result.Succeeded)
                SetNotice(result.Error);
            Changed?.Invoke();
        }

        public void CancelTagEditing()
        {
            if (!IsEditingTags)
                return;
            if (_tagSession.IsBusy)
            {
                SetNotice("正在处理标签，请稍候。");
                Changed?.Invoke();
                return;
            }
            if (_tagSession.State == TagEditState.PendingConfirmation)
            {
                SetNotice("写入结果尚未确认，不能直接放弃；请先“重新核对”。");
                Changed?.Invoke();
                return;
            }
            if (_tagSession.IsDirty || _tagSession.State == TagEditState.Conflict)
            {
                if (!EditorUtility.DisplayDialog(
                        "放弃标签草稿？",
                        "当前标签修改尚未保存到 EAGLE。放弃后这些修改会被移除。",
                        "放弃草稿", "继续编辑"))
                    return;
            }
            _tagSession.Cancel();
            SyncTagDraftFromSession();
            _notice = string.Empty;
            Changed?.Invoke();
        }

        public void ReloadLatestTagConflict()
        {
            if (_tagSession.State != TagEditState.Conflict)
                return;
            if (!_tagSession.ReloadLatest())
            {
                SetNotice(_tagSession.ErrorMessage);
                Changed?.Invoke();
                return;
            }
            if (_tagSession.LatestRemoteItem != null)
                _ = ApplyRemoteItemUpdateAsync(_tagSession.LatestRemoteItem);
            SyncTagDraftFromSession();
            SetNotice("已放弃我的草稿并载入 EAGLE 最新标签；没有执行写入。");
            Changed?.Invoke();
        }

        public void AcceptLatestBaselineKeepDraft()
        {
            if (_tagSession.State != TagEditState.Conflict)
                return;
            if (!_tagSession.AcceptLatestBaselineKeepDraft())
            {
                SetNotice(_tagSession.ErrorMessage);
                Changed?.Invoke();
                return;
            }
            SyncTagDraftFromSession();
            SetNotice("已采用 EAGLE 最新标签为基线并保留我的草稿；请确认标签后手动保存。");
            Changed?.Invoke();
        }

        private TagEditSnapshot BuildPendingSaveSnapshot()
        {
            TagEditSnapshot snapshot = _tagSession.ExportState();
            if (snapshot == null)
                return null;
            snapshot.state = TagEditState.PendingConfirmation;
            snapshot.hasPendingWrite = true;
            snapshot.pendingWriteIsUndo = false;
            snapshot.pendingDesiredTags = TagRules.Clone(snapshot.draftTags);
            snapshot.pendingBeforeTags = TagRules.Clone(snapshot.baselineTags);
            snapshot.priorState = TagEditState.Idle;
            return snapshot;
        }

        private TagEditSnapshot BuildPendingUndoSnapshot(TagUndoRecord undo)
        {
            TagEditSnapshot snapshot = new TagEditSnapshot();
            snapshot.libraryKey = undo.libraryKey;
            snapshot.itemId = undo.itemId;
            snapshot.itemName = undo.itemName;
            snapshot.state = TagEditState.PendingConfirmation;
            snapshot.draftTags = TagRules.Clone(undo.afterTags);
            snapshot.baselineTags = TagRules.Clone(undo.afterTags);
            snapshot.baselineLastModified = undo.afterLastModified;
            snapshot.hasPendingWrite = true;
            snapshot.pendingWriteIsUndo = true;
            snapshot.pendingDesiredTags = TagRules.Clone(undo.beforeTags);
            snapshot.pendingBeforeTags = TagRules.Clone(undo.afterTags);
            snapshot.undoRecord = CloneUndo(undo);
            snapshot.priorState = _tagSession.State == TagEditState.Saved
                ? TagEditState.Saved : TagEditState.Idle;
            return snapshot;
        }

        public async Task<bool> SaveTagsAsync()
        {
            bool saved = await SaveTagsCoreAsync().ConfigureAwait(true);
            if (saved)
                _notice = "已保存标签到 EAGLE，并完成回读确认。";
            Changed?.Invoke();
            return saved;
        }

        private async Task<bool> SaveTagsCoreAsync()
        {
            if (_disposed || _tagSession == null)
                return false;
            if (!IsConnected)
            {
                SetNotice("EAGLE 当前离线，不能保存标签；草稿已保留。");
                Changed?.Invoke();
                return false;
            }
            if (_isApplying)
            {
                SetNotice("正在完成上一次导入/应用，暂时不能保存标签。");
                Changed?.Invoke();
                return false;
            }
            if (_tagSession.IsBusy)
                return false;
            if (_tagSession.State == TagEditState.Conflict)
            {
                SetNotice("EAGLE 中的标签存在冲突，请先重新载入或明确接受最新基线后再保存。");
                Changed?.Invoke();
                return false;
            }
            if (_tagSession.State == TagEditState.PendingConfirmation)
            {
                SetNotice("上次写入结果尚未确认，请先“重新核对”，不能重复保存。");
                Changed?.Invoke();
                return false;
            }
            if (_tagSession.State != TagEditState.Editing && _tagSession.State != TagEditState.NotApplied)
                return false;
            if (!_tagSession.IsDirty)
                return false;

            TagEditSnapshot pending = BuildPendingSaveSnapshot();
            if (pending != null && _workspace != null)
            {
                _workspace.pendingTagEdit = pending;
                SaveWorkspaceNow();
            }
            WorkspaceStateData commandWorkspace = _workspace;
            int commandContext = _libraryContextVersion;
            string commandLibraryKey = commandWorkspace != null ? commandWorkspace.libraryKey : string.Empty;
            string previousOperationKey = _tagOperationLibraryKey;
            _tagOperationLibraryKey = commandLibraryKey;
            TagSaveResult result;
            try
            {
                result = await _tagSession.SaveAsync(CancellationToken.None).ConfigureAwait(true);
            }
            finally
            {
                _tagOperationLibraryKey = previousOperationKey;
            }
            if (_disposed)
                return result.Outcome == TagSaveOutcome.Saved;
            if (commandContext != _libraryContextVersion ||
                !ReferenceEquals(commandWorkspace, _workspace))
            {
                PersistStaleSaveResult(commandLibraryKey, result);
                await DetachAndRestoreCurrentTagContextAsync().ConfigureAwait(true);
                SetNotice("标签保存期间素材库已切换；结果归属原素材库，当前素材库的草稿未被改写。");
                Changed?.Invoke();
                return false;
            }
            if (result.Outcome == TagSaveOutcome.Detached)
            {
                PersistDetachedTagSnapshot(result.DetachedSnapshot);
                SetNotice("素材库已切换，保存未在错误素材库执行；草稿已按原库暂存。请刷新以载入当前素材库。");
                Changed?.Invoke();
                return false;
            }
            if (result.Item != null)
                await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
            SyncTagDraftFromSession();
            if (result.Outcome == TagSaveOutcome.Saved)
            {
                _tagSession.Cancel();
                SyncTagDraftFromSession();
                SetNotice("已保存标签到 EAGLE，并完成回读确认。");
                return true;
            }
            SetNotice(result.Error ?? "标签未保存。");
            return false;
        }

        public async Task ReconcileTagAsync()
        {
            if (_disposed || _tagSession.State != TagEditState.PendingConfirmation)
                return;
            WorkspaceStateData commandWorkspace = _workspace;
            int commandContext = _libraryContextVersion;
            string commandLibraryKey = commandWorkspace != null ? commandWorkspace.libraryKey : string.Empty;
            string previousOperationKey = _tagOperationLibraryKey;
            _tagOperationLibraryKey = commandLibraryKey;
            TagReconcileResult result;
            try
            {
                result = await _tagSession.ReconcileAsync(CancellationToken.None).ConfigureAwait(true);
            }
            finally
            {
                _tagOperationLibraryKey = previousOperationKey;
            }
            if (_disposed)
                return;
            if (commandContext != _libraryContextVersion ||
                !ReferenceEquals(commandWorkspace, _workspace))
            {
                PersistStaleReconcileResult(commandLibraryKey, result);
                await DetachAndRestoreCurrentTagContextAsync().ConfigureAwait(true);
                SetNotice("核对期间素材库已切换；结果归属原素材库，当前素材库的草稿未被改写。");
                Changed?.Invoke();
                return;
            }
            if (result.Outcome == TagReconcileOutcome.Detached)
            {
                PersistDetachedTagSnapshot(result.DetachedSnapshot);
                SetNotice("素材库已切换，无法在错误素材库核对；待确认草稿已按原库暂存。请刷新连接。");
                Changed?.Invoke();
                return;
            }
            if (result.Item != null)
                await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
            SyncTagDraftFromSession();
            if (result.Outcome == TagReconcileOutcome.Saved)
            {
                if (_tagSession.State == TagEditState.Saved)
                {
                    _tagSession.Cancel();
                    SyncTagDraftFromSession();
                }
                SetNotice("重新核对完成：标签写入已生效。");
            }
            else if (result.Outcome == TagReconcileOutcome.Undone)
            {
                SetNotice("重新核对完成：撤销已生效，标签已恢复为保存前内容。");
            }
            else if (result.Outcome == TagReconcileOutcome.NotApplied)
            {
                SetNotice("重新核对完成：写入未生效；草稿仍保留，可检查后手动再次保存。");
            }
            else if (result.Outcome == TagReconcileOutcome.UndoNotApplied)
            {
                SetNotice("重新核对完成：撤销未生效，标签仍为上次保存后的内容；撤销记录已保留，可稍后手动再次撤销。");
            }
            else
            {
                SetNotice(result.Error ?? "重新核对未确认写入；草稿已保留，不会自动重试。");
            }
            Changed?.Invoke();
        }

        public async Task UndoLastTagSaveAsync()
        {
            if (_disposed)
                return;
            TagUndoRecord undo = _tagSession.UndoRecord;
            if (undo == null)
            {
                SetNotice("没有可撤销的标签保存。");
                Changed?.Invoke();
                return;
            }
            if (!IsConnected)
            {
                SetNotice("EAGLE 当前离线，不能撤销标签保存；撤销记录已保留。");
                Changed?.Invoke();
                return;
            }
            if (_isApplying || _tagSession.IsBusy)
                return;
            if (_tagSession.State == TagEditState.PendingConfirmation)
            {
                SetNotice("存在待确认的写入，请先重新核对。");
                Changed?.Invoke();
                return;
            }
            if (_workspace != null)
            {
                _workspace.pendingTagEdit = BuildPendingUndoSnapshot(undo);
                SaveWorkspaceNow();
            }
            WorkspaceStateData undoOwner = _workspace;
            int undoContext = _libraryContextVersion;
            string previousOperationKey = _tagOperationLibraryKey;
            _tagOperationLibraryKey = undoOwner != null ? undoOwner.libraryKey : undo.libraryKey;
            TagUndoResult result;
            try
            {
                result = await _tagSession.UndoLastSaveAsync(undo.itemId, CancellationToken.None)
                    .ConfigureAwait(true);
            }
            finally
            {
                _tagOperationLibraryKey = previousOperationKey;
            }
            if (_disposed)
                return;
            bool contextChanged = result.Outcome == TagUndoOutcome.Detached ||
                                  undoContext != _libraryContextVersion ||
                                  !ReferenceEquals(undoOwner, _workspace);
            if (contextChanged)
            {
                if (result.Outcome == TagUndoOutcome.PendingConfirmation ||
                    result.Outcome == TagUndoOutcome.Detached)
                {
                    TagEditSnapshot snapshot = result.DetachedSnapshot ?? _tagSession.ExportState();
                    if (snapshot != null)
                        PersistStaleSnapshotForLibrary(undo.libraryKey, snapshot);
                    else
                        PersistStaleFinalUndo(undo.libraryKey, undo);
                }
                else
                {
                    bool keepUndo = result.Outcome == TagUndoOutcome.Rejected ||
                                    result.Outcome == TagUndoOutcome.Failed ||
                                    result.Outcome == TagUndoOutcome.Cancelled ||
                                    result.Outcome == TagUndoOutcome.NotApplied;
                    PersistStaleFinalUndo(undo.libraryKey, keepUndo ? undo : null);
                }
                await DetachAndRestoreCurrentTagContextAsync().ConfigureAwait(true);
                SetNotice("素材库已切换，撤销只影响原素材库；原库记录已保留，当前素材库的草稿与撤销记录未被改写。");
                Changed?.Invoke();
                return;
            }
            if (result.Item != null)
                await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
            SyncTagDraftFromSession();
            if (result.Outcome == TagUndoOutcome.Undone)
                SetNotice("已撤销上次标签保存，并回读确认恢复原标签。");
            else if (result.Outcome == TagUndoOutcome.AlreadyRestored)
                SetNotice("EAGLE 中的标签此前已恢复为保存前内容。");
            else
                SetNotice(result.Error ?? "无法撤销上次标签保存。");
            Changed?.Invoke();
        }

        private void PersistStaleFinalUndo(string libraryKey, TagUndoRecord undoRecord)
        {
            if (string.IsNullOrEmpty(libraryKey))
                return;
            WorkspaceStateData stored = _workspaceStore.Load(libraryKey);
            stored.pendingTagEdit = null;
            stored.lastTagUndo = CloneUndo(undoRecord);
            _workspaceStore.Save(stored);
            if (_workspace != null &&
                string.Equals(_workspace.libraryKey, libraryKey, StringComparison.Ordinal))
            {
                _workspace.pendingTagEdit = stored.pendingTagEdit;
                _workspace.lastTagUndo = stored.lastTagUndo;
            }
        }

        private void PersistStaleSnapshotForLibrary(string libraryKey, TagEditSnapshot snapshot)
        {
            if (snapshot == null)
                return;
            if (string.IsNullOrEmpty(snapshot.libraryKey))
                snapshot.libraryKey = libraryKey ?? string.Empty;
            PersistDetachedTagSnapshot(snapshot);
        }

        private void PersistStaleSaveResult(string libraryKey, TagSaveResult result)
        {
            if (result == null)
                return;
            if (result.Outcome == TagSaveOutcome.Saved)
            {
                PersistStaleFinalUndo(libraryKey, result.UndoRecord);
                return;
            }
            TagEditSnapshot snapshot = result.DetachedSnapshot ?? _tagSession.ExportState();
            if (snapshot != null)
                PersistStaleSnapshotForLibrary(libraryKey, snapshot);
        }

        private void PersistStaleReconcileResult(string libraryKey, TagReconcileResult result)
        {
            if (result == null)
                return;
            if (result.Outcome == TagReconcileOutcome.Saved)
            {
                PersistStaleFinalUndo(libraryKey, result.UndoRecord);
                return;
            }
            if (result.Outcome == TagReconcileOutcome.Undone)
            {
                PersistStaleFinalUndo(libraryKey, null);
                return;
            }
            if (result.Outcome == TagReconcileOutcome.UndoNotApplied)
            {
                PersistStaleFinalUndo(libraryKey, result.UndoRecord);
                return;
            }
            TagEditSnapshot snapshot = result.DetachedSnapshot ?? _tagSession.ExportState();
            if (snapshot != null)
                PersistStaleSnapshotForLibrary(libraryKey, snapshot);
            else if (result.UndoCleared)
                PersistStaleFinalUndo(libraryKey, null);
        }

        private async Task DetachAndRestoreCurrentTagContextAsync()
        {
            if (_tagSession.State != TagEditState.Detached)
            {
                bool previousSuspend = _suspendTagSync;
                _suspendTagSync = true;
                try { _tagSession.DetachForLibraryChange(); }
                finally { _suspendTagSync = previousSuspend; }
            }
            await RestoreTagContextForCurrentLibraryAsync().ConfigureAwait(true);
        }

        private async Task RestoreTagContextForCurrentLibraryAsync()
        {
            if (_disposed || _workspace == null)
                return;
            await RestorePendingTagWorkAsync().ConfigureAwait(true);
            await RestoreLastUndoAsync().ConfigureAwait(true);
        }

        private async Task RestorePendingTagWorkAsync()
        {
            if (_workspace == null || _workspace.pendingTagEdit == null)
                return;
            if (_tagSession.State == TagEditState.PendingConfirmation ||
                _tagSession.State == TagEditState.Loading ||
                _tagSession.State == TagEditState.Saving ||
                _tagSession.IsBusy)
                return;
            TagEditSnapshot saved = _workspace.pendingTagEdit;
            if (!string.Equals(saved.libraryKey, _snapshot.LibraryKey, StringComparison.Ordinal))
                return;
            if (_tagSession.State != TagEditState.Idle && _tagSession.State != TagEditState.Detached &&
                _tagSession.State != TagEditState.Saved)
                return;
            _suspendTagSync = true;
            try
            {
                TagBeginResult result = await _tagSession.ResumeAsync(
                    saved, _snapshot.LibraryKey, CancellationToken.None).ConfigureAwait(true);
                if (_disposed)
                    return;
                bool restored = result.Outcome == TagBeginOutcome.Editing ||
                                result.Outcome == TagBeginOutcome.Conflict ||
                                result.Outcome == TagBeginOutcome.PendingConfirmation ||
                                result.Outcome == TagBeginOutcome.NotApplied;
                if (result.Item != null)
                    await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
                if (restored)
                {
                    SyncTagDraftFromSession();
                    if (result.Outcome == TagBeginOutcome.Conflict)
                        SetNotice("恢复标签草稿时发现 EAGLE 中已有变化，已保留我的草稿并显示当前值。");
                    else if (result.Outcome == TagBeginOutcome.PendingConfirmation)
                        SetNotice("已恢复上次未确认的标签写入，请先“重新核对”，不会自动重放。");
                    else if (result.Outcome == TagBeginOutcome.NotApplied)
                        SetNotice("已恢复上次未生效的标签草稿，可手动再次保存。");
                    else
                        SetNotice("已重新读取最新值并恢复标签草稿。");
                }
                else if (!string.IsNullOrEmpty(result.Error))
                {
                    SetNotice("草稿尚未恢复：" + result.Error);
                }
            }
            finally
            {
                _suspendTagSync = false;
            }
        }

        private async Task RestoreLastUndoAsync()
        {
            if (_workspace == null || _workspace.pendingTagEdit != null ||
                _workspace.lastTagUndo == null)
                return;
            if (_tagSession.State != TagEditState.Idle && _tagSession.State != TagEditState.Detached &&
                _tagSession.State != TagEditState.Saved)
                return;
            TagUndoRecord undo = _workspace.lastTagUndo;
            if (!string.Equals(undo.libraryKey, _snapshot.LibraryKey, StringComparison.Ordinal))
                return;
            var synthetic = new TagEditSnapshot
            {
                libraryKey = undo.libraryKey,
                itemId = undo.itemId,
                itemName = undo.itemName,
                state = TagEditState.Editing,
                draftTags = TagRules.Clone(undo.afterTags),
                baselineTags = TagRules.Clone(undo.afterTags),
                baselineLastModified = undo.afterLastModified,
                undoRecord = CloneUndo(undo)
            };
            _suspendTagSync = true;
            try
            {
                TagBeginResult result = await _tagSession.ResumeAsync(
                    synthetic, _snapshot.LibraryKey, CancellationToken.None).ConfigureAwait(true);
                if (_disposed)
                    return;
                if (result.Item != null)
                    await ApplyRemoteItemUpdateAsync(result.Item).ConfigureAwait(true);
                if (result.Outcome != TagBeginOutcome.Failed && result.Outcome != TagBeginOutcome.Rejected &&
                    result.Outcome != TagBeginOutcome.Cancelled)
                {
                    _tagSession.Cancel();
                    SyncTagDraftFromSession();
                }
            }
            finally
            {
                _suspendTagSync = false;
            }
        }

        private async Task ApplyRemoteItemUpdateAsync(EagleItem fresh)
        {
            if (fresh == null || _snapshot == null)
                return;
            CatalogSnapshot updated = _snapshot.WithUpdatedItem(fresh);
            bool changed = !ReferenceEquals(updated, _snapshot);
            if (changed)
            {
                _snapshot = updated;
                if (string.Equals(_selectedItemId, fresh.id, StringComparison.Ordinal) &&
                    !updated.ContainsItem(fresh.id))
                    _selectedItemId = string.Empty;
                if (_workspace != null &&
                    string.Equals(_workspace.referenceItemId, fresh.id, StringComparison.Ordinal) &&
                    !updated.ContainsItem(fresh.id))
                    _workspace.referenceItemId = string.Empty;
                SyncPreviewItems();
                await RunQueryAsync(false).ConfigureAwait(true);
                MarkWorkspaceDirty();
            }
        }

        // -----------------------------------------------------------------
        // Import and apply
        // -----------------------------------------------------------------

        public string GetApplyBlockedReason()
        {
            if (_isApplying)
                return "正在完成上一次导入/应用：" + _activeApplyItemName + "。当前新候选尚未提交。";
            if (_lastReceipt != null && _lastReceipt.status == ApplyStatus.NeedsReconcile)
                return "上次操作结果待核对，请先点击“重新核对”，再提交新的导入/应用请求。";
            if (_snapshot == null)
                return _connection == PickerConnectionState.Connecting ? "正在连接 EAGLE…" : "请先刷新连接 EAGLE。";
            if (!IsConnected)
                return "EAGLE 离线，仅显示上次快照；刷新连接后可导入。";
            if (_querying)
                return "正在更新查询结果，请稍候。";
            if (IsEditingTags)
                return _tagSession.State == TagEditState.Loading
                    ? "正在读取最新标签，请稍候。"
                    : "请先结束标签编辑。";
            if (SelectedItem == null)
                return "请先选择一张纹理。";
            if (_targetBinding != null && _targetBinding.snapshot != null)
            {
                // Revalidate the live Material/Component targets right before
                // the UI offers an apply. Destroyed targets or Shader/property
                // drift disable the action; ApplyService.EvaluateApplyGate
                // repeats the same validation at execution time.
                string targetError = GetTargetValidationError();
                if (!string.IsNullOrEmpty(targetError))
                    return "当前目标已失效，请重新从材质/字段入口绑定：" + targetError;
            }
            return string.Empty;
        }

        public bool CanApply
        {
            get { return string.IsNullOrEmpty(GetApplyBlockedReason()); }
        }

        public string GetTargetValidationError()
        {
            if (_targetBinding == null || _targetBinding.snapshot == null)
                return string.Empty;
            return UnityTargetAdapter.Validate(_targetBinding.snapshot, _targetBinding.objects) ?? string.Empty;
        }

        public async Task ApplySelectedAsync()
        {
            string blocked = GetApplyBlockedReason();
            if (!string.IsNullOrEmpty(blocked))
            {
                if (_isApplying)
                    SetNotice(blocked);
                Changed?.Invoke();
                return;
            }
            EagleItem item = SelectedItem;
            if (item == null || _snapshot == null)
                return;
            UnityTargetBinding binding = _targetBinding;
            // The trial is only an uncommitted presentation overlay. Remove
            // every temporary PropertyBlock/texture before the durable commit,
            // so Undo restores the previously persisted Material texture and
            // never points at a destroyed temporary texture.
            _trial.StopForCommit();
            ApplyRequest request = new ApplyRequest
            {
                requestId = Guid.NewGuid().ToString("N"),
                libraryKey = _snapshot.LibraryKey,
                libraryPath = _snapshot.LibraryPath,
                sourceRevision = SourceRevision.ForItem(item),
                itemSnapshot = TagRules.CloneItem(item),
                targetSnapshot = binding != null ? binding.snapshot.Clone() : null,
                importFolder = _projectSettings.ImportFolder,
                submittedAtUtcTicks = DateTime.UtcNow.Ticks
            };
            WorkspaceStateData ownerWorkspace = _workspace;
            ApplyReceipt initial = MakeInitialReceipt(request, binding);
            UpdateOwnerReceipt(ownerWorkspace, initial);
            if (ReferenceEquals(ownerWorkspace, _workspace))
                _lastReceipt = initial.Clone();
            _isApplying = true;
            _activeApplyItemName = item.name ?? item.id;
            _notice = string.Empty;
            PersistReceipt(ownerWorkspace, initial);
            Changed?.Invoke();
            try
            {
                ApplyReceipt final = await _applyService.ExecuteAsync(
                    request,
                    binding,
                    req => EvaluateApplyGate(ownerWorkspace, req, binding),
                    receipt => OnApplyProgress(ownerWorkspace, receipt, binding),
                    _applyCts.Token).ConfigureAwait(true);
                if (final != null)
                {
                    PersistReceipt(ownerWorkspace, final);
                    if (!_disposed && ReferenceEquals(ownerWorkspace, _workspace))
                        _lastReceipt = final.Clone();
                    if (!_disposed && _workspace != null &&
                        string.Equals(ownerWorkspace.libraryKey, _workspace.libraryKey, StringComparison.Ordinal))
                        SetNotice(final.message);
                }
            }
            catch (Exception exception)
            {
                var fallback = new ApplyReceipt
                {
                    requestId = request.requestId,
                    libraryKey = request.libraryKey,
                    itemId = request.itemSnapshot.id,
                    itemName = request.itemSnapshot.name,
                    sourceRevision = request.sourceRevision,
                    importFolder = request.importFolder,
                    message = "导入/应用出现未预期异常：" + exception.Message,
                    nextAction = "请重新核对当前状态；不会自动重试写入。",
                    status = ApplyStatus.NeedsReconcile,
                    updatedAtUtcTicks = DateTime.UtcNow.Ticks
                };
                PersistReceipt(ownerWorkspace, fallback);
                if (!_disposed && ReferenceEquals(ownerWorkspace, _workspace))
                    _lastReceipt = fallback.Clone();
                if (!_disposed)
                    SetNotice(fallback.message);
            }
            finally
            {
                _isApplying = false;
                _activeApplyItemName = string.Empty;
                if (!_disposed)
                    Changed?.Invoke();
            }
        }

        private static ApplyReceipt MakeInitialReceipt(ApplyRequest request, UnityTargetBinding binding)
        {
            return new ApplyReceipt
            {
                requestId = request.requestId,
                libraryKey = request.libraryKey,
                itemId = request.itemSnapshot.id,
                itemName = request.itemSnapshot.name,
                sourceRevision = request.sourceRevision,
                importFolder = request.importFolder,
                targetLabel = request.targetSnapshot != null ? request.targetSnapshot.label : string.Empty,
                targetSummary = DescribeTarget(request.targetSnapshot),
                expectedTargetCount = binding != null && binding.objects != null ? binding.objects.Length : 0,
                status = ApplyStatus.Validating,
                message = "已提交，准备校验。",
                updatedAtUtcTicks = DateTime.UtcNow.Ticks
            };
        }

        private static string DescribeTarget(TargetSnapshot snapshot)
        {
            if (snapshot == null || snapshot.kind == PickerTargetKind.None)
                return "仅浏览素材";
            string field = snapshot.kind == PickerTargetKind.MaterialProperty
                ? snapshot.materialPropertyName : snapshot.propertyPath;
            return snapshot.objectSummary + " · " + field;
        }

        private ApplyGateDecision EvaluateApplyGate(
            WorkspaceStateData ownerWorkspace, ApplyRequest request, UnityTargetBinding capturedBinding)
        {
            if (_disposed)
                return ApplyGateDecision.SessionClosed;
            if (_snapshot == null || _workspace == null ||
                !ReferenceEquals(ownerWorkspace, _workspace) ||
                !string.Equals(_snapshot.LibraryKey, request.libraryKey, StringComparison.Ordinal) ||
                !string.Equals(_workspace.libraryKey, request.libraryKey, StringComparison.Ordinal))
                return ApplyGateDecision.LibraryChanged;
            if (!request.HasTarget)
                return ApplyGateDecision.Proceed;
            if (_targetBinding == null ||
                !ReferenceEquals(_targetBinding, capturedBinding) ||
                _targetBinding.snapshot == null ||
                !string.Equals(_targetBinding.snapshot.sessionId, request.targetSnapshot.sessionId, StringComparison.Ordinal) ||
                _targetBinding.snapshot.revision != request.targetSnapshot.revision)
                return ApplyGateDecision.TargetChanged;
            string validation = UnityTargetAdapter.Validate(
                request.targetSnapshot, capturedBinding.objects);
            if (!string.IsNullOrEmpty(validation))
                return ApplyGateDecision.TargetInvalid;
            return ApplyGateDecision.Proceed;
        }

        private void OnApplyProgress(WorkspaceStateData ownerWorkspace, ApplyReceipt receipt, UnityTargetBinding binding)
        {
            if (ownerWorkspace == null || receipt == null)
                return;
            PersistReceipt(ownerWorkspace, receipt);
            if (!_disposed && _workspace != null && ReferenceEquals(ownerWorkspace, _workspace))
                _lastReceipt = receipt.Clone();
            if (!_disposed)
                Changed?.Invoke();
        }

        /// <summary>
        /// Persists one operation's progress without ever writing a stale full
        /// workspace snapshot over changes made after this controller lost
        /// ownership of the library context (library switch or window close).
        /// </summary>
        private void PersistReceipt(WorkspaceStateData ownerWorkspace, ApplyReceipt receipt)
        {
            if (receipt == null)
                return;
            if (_disposed || ownerWorkspace == null || !ReferenceEquals(ownerWorkspace, _workspace))
            {
                WorkspaceStateData fresh = _workspaceStore.Load(receipt.libraryKey);
                UpdateOwnerReceipt(fresh, receipt);
                _workspaceStore.Save(fresh);
                if (!_disposed && _workspace != null &&
                    string.Equals(_workspace.libraryKey, receipt.libraryKey, StringComparison.Ordinal))
                {
                    // The active workspace was reloaded while this request was
                    // still in flight (for example A -> B -> A). Merge the late
                    // receipt into the live object as well as the disk journal so
                    // the next debounce save cannot overwrite it with an old copy.
                    UpdateOwnerReceipt(_workspace, receipt);
                    _lastReceipt = receipt.Clone();
                }
                return;
            }
            UpdateOwnerReceipt(ownerWorkspace, receipt);
            _workspaceStore.Save(ownerWorkspace);
        }

        private static void UpdateOwnerReceipt(WorkspaceStateData owner, ApplyReceipt receipt)
        {
            if (owner == null || receipt == null)
                return;
            int index = -1;
            for (int i = 0; i < owner.receipts.Count; i++)
            {
                if (owner.receipts[i] != null &&
                    string.Equals(owner.receipts[i].requestId, receipt.requestId, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }
            if (index >= 0)
                owner.receipts[index] = receipt.Clone();
            else
                owner.receipts.Add(receipt.Clone());
            while (owner.receipts.Count > 8)
                owner.receipts.RemoveAt(0);
        }

        private static bool IsNonTerminalApply(ApplyStatus status)
        {
            return status == ApplyStatus.Validating ||
                   status == ApplyStatus.ResolvingSource ||
                   status == ApplyStatus.Importing ||
                   status == ApplyStatus.ReadyToApply ||
                   status == ApplyStatus.Applying;
        }

        private static void RecoverInterruptedReceipts(WorkspaceStateData workspace)
        {
            if (workspace == null || workspace.receipts == null)
                return;
            for (int i = 0; i < workspace.receipts.Count; i++)
            {
                ApplyReceipt receipt = workspace.receipts[i];
                if (receipt == null || !IsNonTerminalApply(receipt.status))
                    continue;
                receipt.status = ApplyStatus.NeedsReconcile;
                receipt.message = "上次导入/应用在关闭或脚本重载时中断，当前结果待核对；未自动重放。";
                receipt.nextAction = "请点击“重新核对”检查导入文件；不会自动重试字段写入。";
                receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            }
        }

        public void ReconcileLastOperation()
        {
            if (_lastReceipt == null || _lastReceipt.status != ApplyStatus.NeedsReconcile)
                return;
            ApplyReceipt receipt = _lastReceipt.Clone();
            string assetPath = receipt.assetPath ?? string.Empty;
            bool exists = false;
            if (!string.IsNullOrEmpty(assetPath))
            {
                try
                {
                    string fullPath = Path.GetFullPath(Path.Combine(
                        _projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
                    exists = File.Exists(fullPath);
                }
                catch (Exception)
                {
                    exists = false;
                }
            }
            else
            {
                assetPath = EagleTextureImporter.FindExistingAssetPath(
                    _projectRoot, receipt.importFolder, receipt.itemId);
                exists = !string.IsNullOrEmpty(assetPath);
            }

            receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            receipt.assetPath = assetPath;
            if (exists)
            {
                receipt.status = ApplyStatus.ImportedOnly;
                receipt.applied = false;
                receipt.message = "重新核对：导入文件已存在（" + assetPath +
                                  "）；但无法确认重载前的字段写入是否完成。未自动重放，请回读目标字段。";
                receipt.nextAction = "如需应用，请从当前字段入口重新绑定后显式提交。";
            }
            else
            {
                receipt.status = ApplyStatus.Failed;
                receipt.applied = false;
                receipt.message = "重新核对：未找到该素材的导入文件，无法确认上次操作；未自动重试。";
                receipt.nextAction = "请检查连接/原图后重新显式提交。";
            }
            _lastReceipt = receipt.Clone();
            if (_workspace != null)
            {
                UpdateOwnerReceipt(_workspace, receipt);
                _workspaceStore.Save(_workspace);
            }
            SetNotice(receipt.message);
            Changed?.Invoke();
        }

        // -----------------------------------------------------------------
        // Import folder, preferences, workspace persistence, lifecycle
        // -----------------------------------------------------------------

        public void ChooseImportFolder()
        {
            string currentFull = Path.GetFullPath(Path.Combine(
                _projectRoot, _projectSettings.ImportFolder.Replace('/', Path.DirectorySeparatorChar)));
            string picked = EditorUtility.OpenFolderPanel("选择 EAGLE 纹理导入目录", currentFull, string.Empty);
            if (string.IsNullOrEmpty(picked))
                return;
            string assetsRoot = Path.GetFullPath(Path.Combine(_projectRoot, "Assets"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string pickedFull = Path.GetFullPath(picked)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!pickedFull.StartsWith(assetsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(EagleTexturePickerWindow.WindowTitle,
                    "请选择当前 Unity 项目 Assets 目录内的子目录。", "好");
                return;
            }
            string relative = "Assets" + pickedFull.Substring(assetsRoot.Length).Replace('\\', '/');
            try
            {
                _projectSettings.SetImportFolder(relative);
                SetNotice("导入目录已设为 " + relative + "。下次导入的查找范围随之改变。");
            }
            catch (ArgumentException exception)
            {
                SetNotice(exception.Message);
            }
            Changed?.Invoke();
        }

        public void PingReceiptAsset()
        {
            if (_lastReceipt == null || string.IsNullOrEmpty(_lastReceipt.assetPath))
                return;
            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(_lastReceipt.assetPath);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
            else
            {
                SetNotice("当前导入目录/项目中找不到回执文件：" + _lastReceipt.assetPath);
                Changed?.Invoke();
            }
        }

        public async Task RequestSaveForCloseAsync()
        {
            if (!IsEditingTags || !_tagSession.IsDirty)
            {
                SavedForClose?.Invoke();
                return;
            }
            bool saved = await SaveTagsCoreAsync().ConfigureAwait(true);
            if (saved && !_disposed)
                SavedForClose?.Invoke();
        }

        public void DiscardTagsForClose()
        {
            if (_tagSession != null && IsEditingTags && !_tagSession.IsBusy &&
                _tagSession.State != TagEditState.PendingConfirmation)
            {
                _tagSession.Cancel();
                SyncTagDraftFromSession();
            }
        }

        private void MarkWorkspaceDirty()
        {
            _workspaceDirty = true;
            _workspaceSaveDueAt = EditorApplication.timeSinceStartup + WorkspaceSaveDelaySeconds;
        }

        private void SaveWorkspaceNow()
        {
            if (_workspace == null)
                return;
            _workspace.searchText = _searchText ?? string.Empty;
            _workspace.appliedSearch = _appliedSearch ?? string.Empty;
            _workspace.folderId = _folderId ?? string.Empty;
            _workspace.extension = _extension ?? string.Empty;
            _workspace.sortMode = (int)_sortMode;
            _workspace.selectedItemId = _selectedItemId ?? string.Empty;
            _workspaceStore.Save(_workspace);
            _workspaceDirty = false;
        }

        private void Tick()
        {
            if (_disposed)
                return;
            double now = EditorApplication.timeSinceStartup;
            if (_searchDirty && now >= _searchDueAt)
            {
                _searchDirty = false;
                CommitSearchNow();
            }
            if (_workspaceDirty && now >= _workspaceSaveDueAt)
                SaveWorkspaceNow();
        }

        private void FlushWorkspaceBeforeDispose()
        {
            if (_workspace == null)
                return;
            if (!_disposed && _tagSession != null)
            {
                string sessionLibraryKey = _tagSession.LibraryKey;
                bool belongsToCurrent = string.IsNullOrEmpty(sessionLibraryKey) ||
                                        string.Equals(sessionLibraryKey, _workspace.libraryKey, StringComparison.Ordinal);
                TagEditState state = _tagSession.State;
                if (!belongsToCurrent)
                {
                    if (state == TagEditState.Idle || state == TagEditState.Saved)
                    {
                        TagUndoRecord staleUndo = CloneUndo(_tagSession.UndoRecord);
                        if (staleUndo != null)
                        {
                            WorkspaceStateData owning = _workspaceStore.Load(sessionLibraryKey);
                            owning.lastTagUndo = staleUndo;
                            _workspaceStore.Save(owning);
                        }
                    }
                    else if (state != TagEditState.Detached && state != TagEditState.Loading &&
                             state != TagEditState.Saving)
                    {
                        TagEditSnapshot staleSnapshot = _tagSession.ExportState();
                        if (staleSnapshot != null)
                            PersistStaleSnapshotForLibrary(sessionLibraryKey, staleSnapshot);
                    }
                }
                else
                {
                    if (state != TagEditState.Detached && state != TagEditState.Idle &&
                        state != TagEditState.Loading && state != TagEditState.Saving &&
                        state != TagEditState.Saved)
                    {
                        TagEditSnapshot snapshot = _tagSession.ExportState();
                        if (snapshot != null)
                            _workspace.pendingTagEdit = snapshot;
                    }
                    TagUndoRecord currentUndo = CloneUndo(_tagSession.UndoRecord);
                    if ((state == TagEditState.Idle || state == TagEditState.Saved) &&
                        !string.IsNullOrEmpty(sessionLibraryKey) && currentUndo != null)
                        _workspace.lastTagUndo = currentUndo;
                }
            }
            SaveWorkspaceNow();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            if (_workspace != null && _isApplying)
                MarkActiveReceiptsInterruptedForClose(_workspace);
            FlushWorkspaceBeforeDispose();
            _disposed = true;
            try { _applyCts.Cancel(); } catch (ObjectDisposedException) { }
            EditorApplication.update -= Tick;
            if (_queryCts != null)
            {
                try { _queryCts.Cancel(); } catch (ObjectDisposedException) { }
                _queryCts.Dispose();
                _queryCts = null;
            }
            try { _lifetimeCts.Cancel(); } catch (ObjectDisposedException) { }
            _lifetimeCts.Dispose();
            if (_tagSession != null)
                _tagSession.Changed -= OnTagSessionChanged;
            if (_trial != null)
            {
                _trial.Changed -= OnTrialChanged;
                _trial.Dispose();
            }
            if (_thumbnails != null)
                _thumbnails.Dispose();
            if (_preview != null)
                _preview.Dispose();
        }

        private static void MarkActiveReceiptsInterruptedForClose(WorkspaceStateData workspace)
        {
            if (workspace == null || workspace.receipts == null)
                return;
            for (int i = 0; i < workspace.receipts.Count; i++)
            {
                ApplyReceipt receipt = workspace.receipts[i];
                if (receipt == null || !IsNonTerminalApply(receipt.status))
                    continue;
                receipt.status = ApplyStatus.NeedsReconcile;
                receipt.message = "窗口已关闭，在途导入/应用的结果待核对；不会自动重放写入。";
                receipt.nextAction = "重新打开后先点击“重新核对”；如窗口仍开着请忽略此条。";
                receipt.updatedAtUtcTicks = DateTime.UtcNow.Ticks;
            }
        }
    }
}
