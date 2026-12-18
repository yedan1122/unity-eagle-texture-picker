using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Yedan.EagleTexturePicker
{
    public sealed class EagleTexturePickerWindow : EditorWindow
    {
        private const string WindowTitle = "EAGLE 纹理选择器";
        private const string SearchControlName = "EagleTexturePickerSearch";
        private const string TagInputControlName = "EagleTexturePickerNewTag";
        private const int PageSize = 96;
        private const float GridGap = 8f;
        private const float GridCardHeightExtra = 40f;
        private const float GridMinCellWidthExtra = 32f;
        private static readonly float[] ThumbnailSizes = { 96f, 126f, 168f };
        private static readonly string[] ThumbnailSizeLabels = { "小", "中", "大" };
        private const int DefaultThumbnailSizeIndex = 1;
        private const float CategoryRailWidth = 214f;
        private const float DetailRailWidth = 286f;
        private const float CategoryRailMinWidth = 168f;
        private const float CategoryRailMaxWidth = 340f;
        private const float DetailRailMinWidth = 224f;
        private const float DetailRailMaxWidth = 380f;
        private const float CenterMinWidth = 320f;
        private const float RailGap = 8f;
        private const float WindowMinWidth = 960f;
        private const float WindowMinHeight = 620f;
        private const float CategoryRowHeight = 22f;
        private const float PagerHeight = 24f;
        private const float PagerButtonWidth = 88f;
        private const int MaxCachedThumbnails = 240;
        private const int MaxCachedGrayscaleThumbnails = 120;
        private static readonly int ThumbnailDecodeWorkers =
            Math.Max(2, Math.Min(16, Environment.ProcessorCount));

        private const string ViewShowColorKey = "EagleTexturePicker.View.ShowColor";
        private const string ViewShowTransparencyKey = "EagleTexturePicker.View.ShowTransparency";
        private const string ViewThumbnailSizeKey = "EagleTexturePicker.View.ThumbnailSize";
        private const string ViewCategoryWidthKey = "EagleTexturePicker.View.CategoryWidth";
        private const string ViewDetailWidthKey = "EagleTexturePicker.View.DetailWidth";

        private static readonly string[] SortLabels =
        {
            "相关度 / 最新", "名称", "最近修改", "分辨率", "文件大小"
        };

        private static EagleCatalog s_SharedCatalog;
        private static DateTime s_SharedCatalogLoadedAt;

        private sealed class ExtensionOption
        {
            public string extension;
            public string label;
        }

        private sealed class ThumbnailDecodeOutcome
        {
            public string itemId;
            public int epoch;
            public bool success;
            public string path;
            public int width;
            public int height;
            public byte[] rgbaBottomUp;
            public string error;
        }

        private sealed class ThumbnailDecodeRequest
        {
            public string itemId;
            public string libraryPath;
            public EagleItem item;
            public string knownPath;
            public int epoch;
        }

        private sealed class EagleCategoryNode
        {
            public string id;
            public string name;
            public int depth;
            public EagleCategoryNode parent;
            public readonly List<EagleCategoryNode> children = new List<EagleCategoryNode>();
            public EagleFolderOption option;
        }

        private EagleCatalog _catalog;
        private bool _loading;
        private string _error;
        private DateTime _loadedAt;

        private string _searchText = string.Empty;
        private string _appliedSearch = string.Empty;
        private bool _searchDirty;
        private double _searchDueAt;
        private bool _focusSearchField;

        private readonly List<EagleCategoryNode> _categoryRoots = new List<EagleCategoryNode>();
        private readonly Dictionary<string, EagleCategoryNode> _categoryNodesById =
            new Dictionary<string, EagleCategoryNode>(StringComparer.Ordinal);
        private readonly HashSet<string> _expandedCategoryIds = new HashSet<string>(StringComparer.Ordinal);
        private string _selectedFolderId;
        private bool _categoryInitialized;
        private Dictionary<string, int> _facetCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private int _facetTotalCount;
        private Vector2 _categoryScroll;
        private Vector2 _detailScroll;

        private readonly List<ExtensionOption> _extensionOptions = new List<ExtensionOption>();
        private string[] _extensionLabels = new string[0];
        private int _extensionOptionIndex;
        private int _sortIndex;
        private bool _rebuildRequested;

        private List<EagleItem> _results = new List<EagleItem>();
        private int _page;
        private Vector2 _scroll;
        private string _selectedItemId;

        private bool _showPreviewColor = true;
        private bool _showPreviewTransparency = true;
        private int _thumbnailSizeIndex = DefaultThumbnailSizeIndex;
        private float _categoryRailWidth = CategoryRailWidth;
        private float _detailRailWidth = DetailRailWidth;
        private int _draggingSplitter;
        private float _splitterDragStartMouseX;
        private float _splitterDragStartWidth;
        private int _lastGridColumnCount = -1;

        private bool _isTagEditing;
        private bool _tagDraftLoading;
        private bool _tagSaving;
        private string _tagEditItemId;
        private long _tagEditLastModified;
        private string[] _tagEditOriginalTags = new string[0];
        private readonly List<string> _tagDraft = new List<string>();
        private string _tagNewTagText = string.Empty;
        private string _tagEditError;
        private string _tagUndoItemId;
        private string _tagUndoItemName;
        private string[] _tagUndoPreviousTags;
        private long _tagUndoAfterLastModified;

        private UnityEngine.Object[] _targetObjects;
        private string _targetPropertyPath;
        private string _materialPropertyName;
        private string _targetLabel;
        private bool _isApplying;

        private string _statusText;
        private double _statusUntil;

        private readonly Dictionary<string, Texture2D> _thumbnails = new Dictionary<string, Texture2D>();
        private readonly LinkedList<string> _thumbnailOrder = new LinkedList<string>();
        private readonly Dictionary<string, Texture2D> _grayscaleThumbnails = new Dictionary<string, Texture2D>();
        private readonly LinkedList<string> _grayscaleThumbnailOrder = new LinkedList<string>();
        private readonly Dictionary<string, string> _thumbnailPathCache = new Dictionary<string, string>();
        private readonly HashSet<string> _thumbnailLoadFailures = new HashSet<string>();
        private readonly HashSet<string> _thumbnailLoading = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<ThumbnailDecodeRequest> _thumbnailPending = new List<ThumbnailDecodeRequest>();
        private readonly ConcurrentQueue<ThumbnailDecodeOutcome> _thumbnailCompleted =
            new ConcurrentQueue<ThumbnailDecodeOutcome>();
        private int _thumbnailBatchRunning;
        private int _thumbnailCacheEpoch;

        private GUIStyle _nameStyle;
        private GUIStyle _metaStyle;
        private GUIStyle _placeholderStyle;
        private GUIStyle _centerGreyStyle;
        private GUIStyle _accentMiniLabel;
        private GUIStyle _sectionHeadingStyle;
        private GUIStyle _categoryLabelStyle;
        private GUIStyle _categoryCountStyle;
        private GUIStyle _categoryHintStyle;
        private GUIStyle _detailNameStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _primaryButtonStyle;
        private GUIStyle _fieldLabelStyle;
        private GUIStyle _pagerLabelStyle;
        private GUIStyle _pagerButtonStyle;
        private static bool s_ThumbnailDecodeErrorLogged;

        [MenuItem("Tools/EAGLE/纹理选择器")]
        public static void OpenWindow()
        {
            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.Show();
            window.Focus();
        }

        [MenuItem("Tools/EAGLE/设置导入目录…")]
        public static void ChooseImportFolder()
        {
            string currentFolder = EagleTextureImporter.ImportFolder;
            string startFolder = ToProjectFullPath(currentFolder);

            string picked = EditorUtility.OpenFolderPanel("选择 EAGLE 纹理导入目录", startFolder, string.Empty);
            if (string.IsNullOrEmpty(picked))
                return;

            string dataPath = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string pickedFullPath = Path.GetFullPath(picked).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!pickedFullPath.StartsWith(dataPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "EAGLE 纹理选择器", "请选择当前 Unity 项目 Assets 目录内的子目录。", "好");
                return;
            }

            string relative = "Assets" + pickedFullPath.Substring(dataPath.Length).Replace('\\', '/');
            try
            {
                EagleTextureImporter.ImportFolder = relative;
                Debug.Log("[EAGLE 纹理选择器] 导入目录已设为 " + relative);
            }
            catch (ArgumentException exception)
            {
                EditorUtility.DisplayDialog("EAGLE 纹理选择器", exception.Message, "好");
            }
        }

        public static void OpenForMaterialProperty(UnityEngine.Object[] materials, string propertyName, string label)
        {
            if (materials == null || materials.Length == 0)
                throw new ArgumentException("没有可用的材质目标。", nameof(materials));
            if (string.IsNullOrEmpty(propertyName))
                throw new ArgumentException("没有提供材质纹理属性名。", nameof(propertyName));

            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.SetMaterialTarget(materials, propertyName, label);
            window.Show();
            window.Focus();
        }

        public static void OpenForProperty(SerializedProperty property)
        {
            if (property == null)
                throw new ArgumentNullException(nameof(property));
            if (property.propertyType != SerializedPropertyType.ObjectReference)
                throw new ArgumentException("EAGLE 纹理按钮只能用于对象引用（Texture）字段。", nameof(property));

            SerializedObject serializedObject = property.serializedObject;
            UnityEngine.Object[] targets = serializedObject.targetObjects;
            string owner = targets != null && targets.Length > 0 && targets[0] != null
                ? targets[0].name
                : "对象";
            string label = targets != null && targets.Length > 1
                ? targets.Length + " 个对象 · " + property.displayName
                : owner + " · " + property.displayName;
            OpenForTargets(targets, property.propertyPath, label);
        }

        public static void OpenForTargets(UnityEngine.Object[] targets, string propertyPath, string label)
        {
            if (targets == null || targets.Length == 0)
                throw new ArgumentException("没有可用的纹理字段目标。", nameof(targets));
            if (string.IsNullOrEmpty(propertyPath))
                throw new ArgumentException("没有提供纹理字段路径。", nameof(propertyPath));

            EagleTexturePickerWindow window = GetWindow<EagleTexturePickerWindow>(false, WindowTitle, true);
            window.minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            window.SetTarget(targets, propertyPath, label);
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            minSize = new Vector2(WindowMinWidth, WindowMinHeight);
            titleContent = new GUIContent(WindowTitle);
            LoadViewPreferences();
            EditorApplication.update -= PumpThumbnailLoading;
            EditorApplication.update += PumpThumbnailLoading;

            if (_catalog == null && s_SharedCatalog != null)
            {
                _catalog = s_SharedCatalog;
                _loadedAt = s_SharedCatalogLoadedAt;
                RebuildFilterOptions(_selectedFolderId, null);
                RebuildResults();
            }

            if (_catalog == null && !_loading)
                ReloadCatalog();
        }

        private void OnDisable()
        {
            EditorApplication.update -= PumpThumbnailLoading;
            SaveViewPreferences();
            ClearThumbnailCache();
        }

        private void SetTarget(UnityEngine.Object[] targets, string propertyPath, string label)
        {
            _targetObjects = targets;
            _targetPropertyPath = propertyPath;
            _materialPropertyName = null;
            _targetLabel = label;
            _focusSearchField = true;
            Repaint();
        }

        private void SetMaterialTarget(UnityEngine.Object[] materials, string propertyName, string label)
        {
            _targetObjects = materials;
            _targetPropertyPath = null;
            _materialPropertyName = propertyName;
            _targetLabel = label;
            _focusSearchField = true;
            Repaint();
        }

        private void ClearTarget()
        {
            _targetObjects = null;
            _targetPropertyPath = null;
            _materialPropertyName = null;
            _targetLabel = null;
            Repaint();
        }

        private void LoadViewPreferences()
        {
            _showPreviewColor = EditorPrefs.GetBool(ViewShowColorKey, true);
            _showPreviewTransparency = EditorPrefs.GetBool(ViewShowTransparencyKey, true);
            _thumbnailSizeIndex = Mathf.Clamp(
                EditorPrefs.GetInt(ViewThumbnailSizeKey, DefaultThumbnailSizeIndex),
                0,
                ThumbnailSizes.Length - 1);
            _categoryRailWidth = Mathf.Clamp(
                EditorPrefs.GetFloat(ViewCategoryWidthKey, CategoryRailWidth),
                CategoryRailMinWidth,
                CategoryRailMaxWidth);
            _detailRailWidth = Mathf.Clamp(
                EditorPrefs.GetFloat(ViewDetailWidthKey, DetailRailWidth),
                DetailRailMinWidth,
                DetailRailMaxWidth);
            _draggingSplitter = 0;
        }

        private void SaveViewPreferences()
        {
            try
            {
                EditorPrefs.SetBool(ViewShowColorKey, _showPreviewColor);
                EditorPrefs.SetBool(ViewShowTransparencyKey, _showPreviewTransparency);
                EditorPrefs.SetInt(ViewThumbnailSizeKey, _thumbnailSizeIndex);
                EditorPrefs.SetFloat(ViewCategoryWidthKey, _categoryRailWidth);
                EditorPrefs.SetFloat(ViewDetailWidthKey, _detailRailWidth);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[EAGLE 纹理选择器] 无法保存视图偏好：" + exception.Message);
            }
        }

        private float GetGridThumbnailSize()
        {
            return ThumbnailSizes[Mathf.Clamp(_thumbnailSizeIndex, 0, ThumbnailSizes.Length - 1)];
        }

        private float GetGridCellHeight()
        {
            return GetGridThumbnailSize() + GridCardHeightExtra;
        }

        private float GetGridMinCellWidth()
        {
            return GetGridThumbnailSize() + GridMinCellWidthExtra;
        }

        private int GetGridColumnCount()
        {
            float availableWidth = GetGridAvailableWidth();
            float minCellWidth = GetGridMinCellWidth();
            return Mathf.Max(1,
                Mathf.FloorToInt((availableWidth + GridGap) / (minCellWidth + GridGap)));
        }

        private void SetThumbnailSizeIndex(int index)
        {
            index = Mathf.Clamp(index, 0, ThumbnailSizes.Length - 1);
            if (index == _thumbnailSizeIndex)
                return;
            _thumbnailSizeIndex = index;
            SaveViewPreferences();
            EnsureSelectedVisibleAfterViewChange();
            Repaint();
        }

        private void ResetViewOptions()
        {
            _showPreviewColor = true;
            _showPreviewTransparency = true;
            _thumbnailSizeIndex = DefaultThumbnailSizeIndex;
            _categoryRailWidth = CategoryRailWidth;
            _detailRailWidth = DetailRailWidth;
            _draggingSplitter = 0;
            SaveViewPreferences();
            ClampPaneWidthsForWindow();
            EnsureSelectedVisibleAfterViewChange();
            Repaint();
        }

        private void EnsureSelectedVisibleAfterViewChange()
        {
            if (_results == null || _results.Count == 0)
                return;

            int pageStart = _page * PageSize;
            if (pageStart < 0 || pageStart >= _results.Count)
                return;
            int pageEnd = Mathf.Min(_results.Count, pageStart + PageSize);
            int withinPage = -1;
            for (int i = pageStart; i < pageEnd; i++)
            {
                if (string.Equals(_results[i].id, _selectedItemId, StringComparison.Ordinal))
                {
                    withinPage = i - pageStart;
                    break;
                }
            }
            if (withinPage < 0)
                return;

            int columns = GetGridColumnCount();
            int row = withinPage / columns;
            _scroll = new Vector2(0f, Mathf.Max(0f, row * (GetGridCellHeight() + GridGap) - 2f));
        }

        private void ClampPaneWidthsForWindow()
        {
            if (position.width <= 0f)
                return;
            float allowedForRails = Mathf.Max(
                CategoryRailMinWidth + DetailRailMinWidth,
                position.width - RailGap * 2f - 28f - CenterMinWidth);
            float total = _categoryRailWidth + _detailRailWidth;
            if (total <= allowedForRails)
                return;

            float leftSlack = Mathf.Max(0f, _categoryRailWidth - CategoryRailMinWidth);
            float rightSlack = Mathf.Max(0f, _detailRailWidth - DetailRailMinWidth);
            float slack = leftSlack + rightSlack;
            float excess = total - allowedForRails;
            if (slack <= 0f)
            {
                _categoryRailWidth = CategoryRailMinWidth;
                _detailRailWidth = DetailRailMinWidth;
                return;
            }

            float takeLeft = Mathf.Min(leftSlack, excess * (leftSlack / slack));
            float rest = excess - takeLeft;
            float takeRight = Mathf.Min(rightSlack, rest);
            _categoryRailWidth -= takeLeft;
            _detailRailWidth -= takeRight;
        }

        private void SetCategoryRailWidth(float width)
        {
            float availableForLeft = position.width - RailGap * 2f - 28f - CenterMinWidth - _detailRailWidth;
            float maxWidth = Mathf.Max(CategoryRailMinWidth,
                Mathf.Min(CategoryRailMaxWidth, availableForLeft));
            float next = Mathf.Clamp(width, CategoryRailMinWidth, maxWidth);
            if (Mathf.Approximately(next, _categoryRailWidth))
                return;
            _categoryRailWidth = next;
            EnsureSelectedVisibleAfterViewChange();
            Repaint();
        }

        private void SetDetailRailWidth(float width)
        {
            float availableForRight = position.width - RailGap * 2f - 28f - CenterMinWidth - _categoryRailWidth;
            float maxWidth = Mathf.Max(DetailRailMinWidth,
                Mathf.Min(DetailRailMaxWidth, availableForRight));
            float next = Mathf.Clamp(width, DetailRailMinWidth, maxWidth);
            if (Mathf.Approximately(next, _detailRailWidth))
                return;
            _detailRailWidth = next;
            EnsureSelectedVisibleAfterViewChange();
            Repaint();
        }

        private void Update()
        {
            SyncTagDirtyIndicator();

            if (_searchDirty && EditorApplication.timeSinceStartup >= _searchDueAt)
            {
                _searchDirty = false;
                ApplySearchImmediately();
                Repaint();
            }

            if (!string.IsNullOrEmpty(_statusText) && EditorApplication.timeSinceStartup >= _statusUntil)
            {
                _statusText = null;
                Repaint();
            }
        }

        public override void SaveChanges()
        {
            if (_isTagEditing && IsTagDraftDirty())
            {
                SaveTagDraftAsync(null, true);
                return;
            }
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            if (_isTagEditing)
                ResetTagDraftState();
            base.DiscardChanges();
        }

        private async void ReloadCatalog()
        {
            if (_loading)
                return;

            _loading = true;
            _error = null;
            Repaint();

            try
            {
                EagleCatalog loaded = await EagleApiClient.LoadCatalogAsync();
                if (this == null)
                    return;

                string previousFolderId = _selectedFolderId;

                string previousExtension = null;
                if (_extensionOptionIndex >= 0 && _extensionOptionIndex < _extensionOptions.Count)
                    previousExtension = _extensionOptions[_extensionOptionIndex].extension;

                _catalog = loaded;
                _loadedAt = DateTime.Now;
                s_SharedCatalog = loaded;
                s_SharedCatalogLoadedAt = _loadedAt;
                _thumbnailPathCache.Clear();
                _thumbnailLoadFailures.Clear();

                RebuildFilterOptions(previousFolderId, previousExtension);
                RebuildResults();
                SetStatus("已读取 EAGLE 素材列表。");
            }
            catch (Exception exception)
            {
                if (this == null)
                    return;
                _error = exception is EagleApiException
                    ? exception.Message
                    : "读取 EAGLE 素材库失败：" + exception.Message;
                Debug.LogWarning("[EAGLE 纹理选择器] " + exception);
            }
            finally
            {
                if (this != null)
                {
                    _loading = false;
                    Repaint();
                }
            }
        }

        private void RebuildFilterOptions(string previousFolderId, string previousExtension)
        {
            BuildCategoryTree();

            bool hadInitialized = _categoryInitialized;
            bool previousValid = previousFolderId == null || _categoryNodesById.ContainsKey(previousFolderId);
            _selectedFolderId = !hadInitialized || !previousValid
                ? FindDefaultCategoryId()
                : previousFolderId;
            _categoryInitialized = true;

            if (!hadInitialized || !previousValid)
            {
                if (!string.IsNullOrEmpty(_selectedFolderId))
                    ExpandCategorySelection(_selectedFolderId, true);
            }

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _catalog.items.Length; i++)
            {
                EagleItem item = _catalog.items[i];
                if (!EagleTextureImporter.IsImportableExtension(item.ext))
                    continue;
                int count;
                counts.TryGetValue(item.ext, out count);
                counts[item.ext] = count + 1;
            }

            _extensionOptions.Clear();
            int importableTotal = counts.Values.Sum();
            _extensionOptions.Add(new ExtensionOption
            {
                extension = null,
                label = "全部可导入（" + importableTotal.ToString("N0") + "）"
            });
            foreach (KeyValuePair<string, int> pair in counts
                         .OrderByDescending(pair => pair.Value)
                         .ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                _extensionOptions.Add(new ExtensionOption
                {
                    extension = pair.Key,
                    label = pair.Key.ToUpperInvariant() + "（" + pair.Value.ToString("N0") + "）"
                });
            }
            _extensionLabels = _extensionOptions.Select(option => option.label).ToArray();

            int extensionIndex = string.IsNullOrEmpty(previousExtension)
                ? 0
                : _extensionOptions.FindIndex(option =>
                    string.Equals(option.extension, previousExtension, StringComparison.OrdinalIgnoreCase));
            _extensionOptionIndex = extensionIndex >= 0 ? extensionIndex : 0;
        }

        private void BuildCategoryTree()
        {
            _categoryRoots.Clear();
            _categoryNodesById.Clear();
            if (_catalog == null || _catalog.folders == null)
                return;

            for (int i = 0; i < _catalog.folders.Length; i++)
                AddCategoryNode(_catalog.folders[i], null);
        }

        private void AddCategoryNode(EagleFolder folder, EagleCategoryNode parent)
        {
            if (folder == null || string.IsNullOrEmpty(folder.id))
                return;
            if (_categoryNodesById.ContainsKey(folder.id))
                return;

            var node = new EagleCategoryNode
            {
                id = folder.id,
                name = folder.name ?? string.Empty,
                depth = parent == null ? 0 : parent.depth + 1,
                parent = parent,
                option = new EagleFolderOption
                {
                    label = _catalog.GetFolderPath(folder.id),
                    folderIds = EagleCatalog.CollectFolderIds(folder)
                }
            };
            if (parent == null)
                _categoryRoots.Add(node);
            else
                parent.children.Add(node);
            _categoryNodesById[node.id] = node;

            if (folder.children == null)
                return;
            for (int i = 0; i < folder.children.Length; i++)
                AddCategoryNode(folder.children[i], node);
        }

        private string FindDefaultCategoryId()
        {
            for (int i = 0; i < _categoryRoots.Count; i++)
            {
                if (string.Equals(_categoryRoots[i].name, "特效纹理素材", StringComparison.Ordinal))
                    return _categoryRoots[i].id;
            }
            return _categoryRoots.Count > 0 ? _categoryRoots[0].id : null;
        }

        private void ExpandCategorySelection(string folderId, bool includeSelectedNode)
        {
            EagleCategoryNode node;
            if (string.IsNullOrEmpty(folderId) ||
                !_categoryNodesById.TryGetValue(folderId, out node))
            {
                return;
            }

            if (includeSelectedNode && node.children.Count > 0)
                _expandedCategoryIds.Add(node.id);
            while (node.parent != null)
            {
                node = node.parent;
                _expandedCategoryIds.Add(node.id);
            }
        }

        private void SelectCategory(string folderId)
        {
            if (string.Equals(_selectedFolderId, folderId, StringComparison.Ordinal))
                return;
            _selectedFolderId = folderId;
            if (!string.IsNullOrEmpty(folderId))
                ExpandCategorySelection(folderId, true);
            ApplySearchImmediately();
            Repaint();
        }

        private void ApplySearchImmediately()
        {
            _appliedSearch = (_searchText ?? string.Empty).Trim();
            _searchDirty = false;
            RebuildResults();
        }

        private void RebuildResults(bool preserveSelectedItem = false)
        {
            if (_catalog == null)
                return;

            string[] terms = _appliedSearch.Split(
                new[] { ' ', '\t', '\r', '\n', '，', ',' },
                StringSplitOptions.RemoveEmptyEntries);
            EagleCategoryNode selectedCategory = null;
            if (!string.IsNullOrEmpty(_selectedFolderId))
                _categoryNodesById.TryGetValue(_selectedFolderId, out selectedCategory);
            string extensionFilter = _extensionOptions.Count > 0
                ? _extensionOptions[Mathf.Clamp(_extensionOptionIndex, 0, _extensionOptions.Count - 1)].extension
                : null;

            var facetCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int facetTotal = 0;
            var filtered = new List<EagleItem>();
            for (int i = 0; i < _catalog.items.Length; i++)
            {
                EagleItem item = _catalog.items[i];
                if (!EagleTextureImporter.IsImportableExtension(item.ext))
                    continue;
                if (!string.IsNullOrEmpty(extensionFilter) &&
                    !string.Equals(item.ext, extensionFilter, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (terms.Length > 0 && !MatchesTerms(item, terms))
                    continue;

                facetTotal++;
                RecordFacetCounts(item, facetCounts);

                if (selectedCategory != null && !selectedCategory.option.Matches(item))
                    continue;
                filtered.Add(item);
            }

            _facetCounts = facetCounts;
            _facetTotalCount = facetTotal;
            SortResults(filtered);
            _results = filtered;
            _page = 0;
            _scroll = Vector2.zero;

            bool keepEditingSelection = _isTagEditing &&
                !string.IsNullOrEmpty(_tagEditItemId) &&
                string.Equals(_selectedItemId, _tagEditItemId, StringComparison.Ordinal);
            if (string.IsNullOrEmpty(_selectedItemId) ||
                (!preserveSelectedItem && !keepEditingSelection &&
                 !_results.Any(item => item.id == _selectedItemId)))
            {
                _selectedItemId = _results.Count > 0 ? _results[0].id : null;
            }
        }

        private void RecordFacetCounts(EagleItem item, Dictionary<string, int> counts)
        {
            if (item == null || item.folders == null || item.folders.Length == 0)
                return;

            HashSet<string> visited = null;
            for (int i = 0; i < item.folders.Length; i++)
            {
                EagleCategoryNode node;
                if (!_categoryNodesById.TryGetValue(item.folders[i], out node))
                    continue;

                while (node != null)
                {
                    if (visited == null)
                        visited = new HashSet<string>(StringComparer.Ordinal);
                    if (!visited.Add(node.id))
                        break;

                    int count;
                    counts.TryGetValue(node.id, out count);
                    counts[node.id] = count + 1;
                    node = node.parent;
                }
            }
        }

        private static bool MatchesTerms(EagleItem item, string[] terms)
        {
            for (int t = 0; t < terms.Length; t++)
            {
                string term = terms[t];
                if (ContainsText(item.name, term) ||
                    ContainsText(item.id, term) ||
                    ContainsText(item.annotation, term))
                {
                    continue;
                }

                bool tagHit = false;
                if (item.tags != null)
                {
                    for (int i = 0; i < item.tags.Length; i++)
                    {
                        if (ContainsText(item.tags[i], term))
                        {
                            tagHit = true;
                            break;
                        }
                    }
                }
                if (!tagHit)
                    return false;
            }
            return true;
        }

        private static bool ContainsText(string text, string term)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void SortResults(List<EagleItem> items)
        {
            int mode = _sortIndex;
            if (mode == 0 && !string.IsNullOrEmpty(_appliedSearch))
                mode = -1; // relevance

            Comparison<EagleItem> comparison;
            if (mode == 1)
            {
                comparison = (a, b) => CompareName(a, b);
            }
            else if (mode == 2)
            {
                comparison = (a, b) =>
                {
                    int result = b.lastModified.CompareTo(a.lastModified);
                    return result != 0 ? result : CompareName(a, b);
                };
            }
            else if (mode == 3)
            {
                comparison = (a, b) =>
                {
                    long areaA = (long)a.width * a.height;
                    long areaB = (long)b.width * b.height;
                    int result = areaB.CompareTo(areaA);
                    return result != 0 ? result : CompareName(a, b);
                };
            }
            else if (mode == 4)
            {
                comparison = (a, b) =>
                {
                    int result = b.size.CompareTo(a.size);
                    return result != 0 ? result : CompareName(a, b);
                };
            }
            else if (mode == -1)
            {
                comparison = (a, b) =>
                {
                    int scoreA = GetSearchScore(a, _appliedSearch);
                    int scoreB = GetSearchScore(b, _appliedSearch);
                    int result = scoreA.CompareTo(scoreB);
                    if (result != 0)
                        return result;
                    result = b.lastModified.CompareTo(a.lastModified);
                    return result != 0 ? result : CompareName(a, b);
                };
            }
            else
            {
                comparison = (a, b) =>
                {
                    int result = b.lastModified.CompareTo(a.lastModified);
                    return result != 0 ? result : CompareName(a, b);
                };
            }

            items.Sort(comparison);
        }

        private static int CompareName(EagleItem a, EagleItem b)
        {
            return string.Compare(a.name, b.name, StringComparison.CurrentCultureIgnoreCase);
        }

        private static int GetSearchScore(EagleItem item, string query)
        {
            if (string.IsNullOrEmpty(query))
                return 99;
            if (string.Equals(item.name, query, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (item.name != null && item.name.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                return 1;
            if (ContainsText(item.name, query))
                return 2;
            if (string.Equals(item.id, query, StringComparison.OrdinalIgnoreCase))
                return 0;
            if (item.tags != null && item.tags.Any(tag => ContainsText(tag, query)))
                return 3;
            if (ContainsText(item.annotation, query))
                return 4;
            return 5;
        }

        private void OnGUI()
        {
            EnsureStyles();
            ClampPaneWidthsForWindow();

            if (_catalog == null)
            {
                DrawEmptyState();
                return;
            }

            DrawTargetBar();
            DrawFilterToolbar();
            DrawViewOptionsBar();
            int gridColumns = GetGridColumnCount();
            if (gridColumns != _lastGridColumnCount)
            {
                _lastGridColumnCount = gridColumns;
                EnsureSelectedVisibleAfterViewChange();
            }
            if (!string.IsNullOrEmpty(_error))
                EditorGUILayout.HelpBox(_error, MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                DrawCategoryRail();
                DrawSplitter(1);

                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                {
                    DrawResultHeader();
                    DrawScopeBar();
                    DrawGrid();
                    DrawPager();
                }

                DrawSplitter(2);
                DrawDetails();
            }

            DrawFooter();
        }

        private void EnsureStyles()
        {
            if (_nameStyle != null)
                return;

            _nameStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                fontSize = 11
            };
            _metaStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
            _placeholderStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20
            };
            _centerGreyStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            _accentMiniLabel = new GUIStyle(EditorStyles.miniLabel)
            {
                fontStyle = FontStyle.Bold
            };
            _accentMiniLabel.normal.textColor = GetAccentColor();
            _sectionHeadingStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12
            };
            _categoryLabelStyle = new GUIStyle(EditorStyles.label)
            {
                wordWrap = false,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            _categoryCountStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip
            };
            _categoryHintStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                wordWrap = true
            };
            _detailNameStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                wordWrap = true
            };
            _badgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip,
                fontSize = 9
            };
            _badgeStyle.normal.textColor = Color.white;
            _primaryButtonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };
            _fieldLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _pagerLabelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _pagerButtonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _nameStyle.richText = false;
            _metaStyle.richText = false;
            _placeholderStyle.richText = false;
            _centerGreyStyle.richText = false;
            _accentMiniLabel.richText = false;
            _sectionHeadingStyle.richText = false;
            _categoryLabelStyle.richText = false;
            _categoryCountStyle.richText = false;
            _categoryHintStyle.richText = false;
            _detailNameStyle.richText = false;
            _badgeStyle.richText = false;
            _primaryButtonStyle.richText = false;
            _fieldLabelStyle.richText = false;
            _pagerLabelStyle.richText = false;
            _pagerButtonStyle.richText = false;
        }

        private void DrawTopBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("EAGLE 纹理选择器", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (_catalog != null)
                {
                    GUILayout.Label(
                        "库：" + _catalog.library.name + "  ·  " +
                        _catalog.items.Length.ToString("N0") + " 项  ·  " +
                        _loadedAt.ToString("HH:mm"),
                        EditorStyles.miniLabel);
                }
            }
        }

        private void DrawTargetBar()
        {
            if (_targetObjects != null && _targetObjects.Length > 0 &&
                _targetObjects.Any(target => target == null))
            {
                ClearTarget();
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (_targetObjects != null && _targetObjects.Length > 0)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("当前目标字段", _accentMiniLabel);
                        GUILayout.Space(6f);
                        GUILayout.Label("选择后写入此字段", EditorStyles.miniLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("取消目标", EditorStyles.miniButton, GUILayout.Width(64f)))
                            ClearTarget();
                    }
                    GUILayout.Label(
                        new GUIContent(_targetLabel ?? string.Empty, "选择后的纹理将写入此字段"),
                        EditorStyles.boldLabel);
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("独立浏览模式", _accentMiniLabel);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label("双击缩略图可直接导入", EditorStyles.miniLabel);
                    }
                    GUILayout.Label("选择纹理后导入并选中资产，不改当前对象的字段。", EditorStyles.miniLabel);
                }
            }
        }

        private void DrawFilterToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("搜索", _fieldLabelStyle, GUILayout.Width(24f), GUILayout.Height(18f));
                GUI.SetNextControlName(SearchControlName);
                string nextSearch = EditorGUILayout.TextField(
                    _searchText,
                    EditorStyles.toolbarSearchField,
                    GUILayout.MinWidth(160f),
                    GUILayout.ExpandWidth(true),
                    GUILayout.Height(18f));
                if (!string.Equals(nextSearch, _searchText, StringComparison.Ordinal))
                {
                    _searchText = nextSearch;
                    _searchDirty = true;
                    _searchDueAt = EditorApplication.timeSinceStartup + 0.25;
                }

                GUILayout.Space(6f);
                GUILayout.Label("格式", _fieldLabelStyle, GUILayout.Width(24f), GUILayout.Height(18f));
                int nextExtension = EditorGUILayout.Popup(
                    _extensionOptionIndex,
                    _extensionLabels,
                    GUILayout.Width(160f),
                    GUILayout.Height(18f));
                if (nextExtension != _extensionOptionIndex)
                {
                    _extensionOptionIndex = nextExtension;
                    _rebuildRequested = true;
                }

                GUILayout.Space(6f);
                GUILayout.Label("排序", _fieldLabelStyle, GUILayout.Width(24f), GUILayout.Height(18f));
                int nextSort = EditorGUILayout.Popup(
                    _sortIndex,
                    SortLabels,
                    GUILayout.Width(138f),
                    GUILayout.Height(18f));
                if (nextSort != _sortIndex)
                {
                    _sortIndex = nextSort;
                    _rebuildRequested = true;
                }

                GUILayout.Space(6f);
                using (new EditorGUI.DisabledScope(_loading))
                {
                    if (GUILayout.Button(_loading ? "读取中" : "刷新", EditorStyles.miniButton, GUILayout.Width(52f), GUILayout.Height(18f)))
                        ReloadCatalog();
                }
            }

            if (_focusSearchField)
            {
                _focusSearchField = false;
                EditorGUI.FocusTextInControl(SearchControlName);
            }

            if (Event.current.type == EventType.KeyDown &&
                Event.current.keyCode == KeyCode.Return &&
                GUI.GetNameOfFocusedControl() == SearchControlName)
            {
                Event.current.Use();
                ApplySearchImmediately();
                Repaint();
            }

            if (_rebuildRequested)
            {
                _rebuildRequested = false;
                ApplySearchImmediately();
            }
        }

        private void DrawViewOptionsBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("预览", _accentMiniLabel, GUILayout.Width(28f));

                bool nextColor = GUILayout.Toggle(
                    _showPreviewColor,
                    new GUIContent("显示颜色", "开：按原始 RGB 颜色显示；关：按灰度亮度显示。只影响预览。"),
                    EditorStyles.miniButton,
                    GUILayout.Width(68f),
                    GUILayout.Height(18f));
                if (nextColor != _showPreviewColor)
                {
                    _showPreviewColor = nextColor;
                    SaveViewPreferences();
                    Repaint();
                }

                bool nextTransparency = GUILayout.Toggle(
                    _showPreviewTransparency,
                    new GUIContent("启用透明显示", "开：按 Alpha 叠在透明棋盘格上；关：忽略 Alpha，按不透明原色显示。只影响预览。"),
                    EditorStyles.miniButton,
                    GUILayout.Width(88f),
                    GUILayout.Height(18f));
                if (nextTransparency != _showPreviewTransparency)
                {
                    _showPreviewTransparency = nextTransparency;
                    SaveViewPreferences();
                    Repaint();
                }

                GUILayout.Space(14f);
                GUILayout.Label(
                    new GUIContent("缩略图", "缩略图大小：小 96px / 中 126px / 大 168px"),
                    _fieldLabelStyle,
                    GUILayout.Height(18f));
                int nextSize = GUILayout.Toolbar(
                    _thumbnailSizeIndex,
                    ThumbnailSizeLabels,
                    EditorStyles.miniButton,
                    GUILayout.Width(96f),
                    GUILayout.Height(18f));
                if (nextSize != _thumbnailSizeIndex)
                    SetThumbnailSizeIndex(nextSize);

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("重置视图", EditorStyles.miniButton, GUILayout.Width(64f), GUILayout.Height(18f)))
                    ResetViewOptions();
            }
        }

        private void DrawResultHeader()
        {
            int total = _results.Count;
            int first = total == 0 ? 0 : _page * PageSize + 1;
            int last = Mathf.Min(total, (_page + 1) * PageSize);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(
                    total == 0
                        ? "没有匹配的纹理"
                        : "匹配 " + total.ToString("N0") + " 项  ·  显示 " +
                          first.ToString("N0") + "–" + last.ToString("N0"),
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (!string.IsNullOrEmpty(_statusText) &&
                    EditorApplication.timeSinceStartup < _statusUntil)
                {
                    GUILayout.Label(_statusText, EditorStyles.miniLabel);
                }
                else if (_loading)
                {
                    GUILayout.Label("正在刷新 EAGLE 素材列表…", EditorStyles.miniLabel);
                }
                else
                {
                    GUILayout.Label("单击选择  ·  双击可直接导入", EditorStyles.miniLabel);
                }
            }
        }

        private void DrawScopeBar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("搜索范围", _accentMiniLabel);
                if (GUILayout.Button("全部文件夹", EditorStyles.miniButton, GUILayout.Height(18f)))
                    SelectCategory(null);

                EagleCategoryNode selected;
                if (!string.IsNullOrEmpty(_selectedFolderId) &&
                    _categoryNodesById.TryGetValue(_selectedFolderId, out selected))
                {
                    var chain = new List<EagleCategoryNode>();
                    while (selected != null)
                    {
                        chain.Insert(0, selected);
                        selected = selected.parent;
                    }
                    for (int i = 0; i < chain.Count; i++)
                    {
                        GUILayout.Label("›", EditorStyles.miniLabel);
                        if (GUILayout.Button(chain[i].name, EditorStyles.miniButton, GUILayout.Height(18f)))
                            SelectCategory(chain[i].id);
                    }
                }
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawEmptyState()
        {
            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(520f)))
                {
                    if (_loading)
                    {
                        GUILayout.Label("正在读取 EAGLE 素材库…", _centerGreyStyle);
                        GUILayout.Space(6f);
                        GUILayout.Label("首次读取需要几秒钟。请确认 Eagle 正在运行并已打开素材库。", _centerGreyStyle);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox(
                            string.IsNullOrEmpty(_error) ? "尚未读取 EAGLE 素材库。" : _error,
                            MessageType.Error);
                        GUILayout.Space(6f);
                        if (GUILayout.Button("重试", GUILayout.Height(28f)))
                            ReloadCatalog();
                    }
                }
                GUILayout.FlexibleSpace();
            }
            GUILayout.FlexibleSpace();
        }

        private void DrawSplitter(int which)
        {
            Rect rect = GUILayoutUtility.GetRect(
                RailGap, 1f, GUILayout.Width(RailGap), GUILayout.ExpandHeight(true));
            Event current = Event.current;
            bool hovered = rect.Contains(current.mousePosition);
            bool dragging = _draggingSplitter == which;

            if (current.type == EventType.Repaint)
            {
                if (dragging || hovered)
                {
                    Color color = dragging
                        ? GetAccentColor()
                        : new Color(1f, 1f, 1f, EditorGUIUtility.isProSkin ? 0.16f : 0.24f);
                    float thickness = dragging ? 2f : 1f;
                    EditorGUI.DrawRect(
                        new Rect(
                            rect.x + (rect.width - thickness) * 0.5f,
                            rect.y + 4f,
                            thickness,
                            Mathf.Max(0f, rect.height - 8f)),
                        color);
                }
                if (hovered || dragging)
                {
                    EditorGUIUtility.AddCursorRect(
                        dragging ? new Rect(0f, rect.y, position.width, rect.height) : rect,
                        MouseCursor.ResizeHorizontal);
                }
            }

            if (current.type == EventType.MouseDown && current.button == 0 && hovered)
            {
                if (current.clickCount == 2)
                {
                    if (which == 1)
                        SetCategoryRailWidth(CategoryRailWidth);
                    else
                        SetDetailRailWidth(DetailRailWidth);
                    SaveViewPreferences();
                    current.Use();
                    Repaint();
                    return;
                }

                _draggingSplitter = which;
                _splitterDragStartMouseX = current.mousePosition.x;
                _splitterDragStartWidth = which == 1 ? _categoryRailWidth : _detailRailWidth;
                current.Use();
                Repaint();
            }
            else if (_draggingSplitter == which && current.type == EventType.MouseDrag)
            {
                float delta = current.mousePosition.x - _splitterDragStartMouseX;
                if (which == 1)
                    SetCategoryRailWidth(_splitterDragStartWidth + delta);
                else
                    SetDetailRailWidth(_splitterDragStartWidth - delta);
                current.Use();
                Repaint();
            }
            else if (_draggingSplitter == which && current.type == EventType.MouseUp)
            {
                _draggingSplitter = 0;
                SaveViewPreferences();
                current.Use();
                Repaint();
            }
        }

        private void DrawCategoryRail()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(_categoryRailWidth), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Label("分类", _sectionHeadingStyle);
                GUILayout.Label("点击分类筛选；箭头展开子类。数字为当前搜索 / 格式下的可导入数量。", _categoryHintStyle);
                GUILayout.Space(2f);

                using (var scroll = new EditorGUILayout.ScrollViewScope(_categoryScroll, GUILayout.ExpandHeight(true)))
                {
                    _categoryScroll = scroll.scrollPosition;
                    DrawAllCategoriesRow();
                    for (int i = 0; i < _categoryRoots.Count; i++)
                        DrawCategoryBranch(_categoryRoots[i]);
                }
            }
        }

        private void DrawAllCategoriesRow()
        {
            Rect rect = GUILayoutUtility.GetRect(1f, CategoryRowHeight, GUILayout.ExpandWidth(true));
            Event current = Event.current;
            bool selected = string.IsNullOrEmpty(_selectedFolderId);
            if (current.type == EventType.Repaint && selected)
                EditorGUI.DrawRect(rect, GetCategorySelectionColor());

            GUI.Label(
                new Rect(rect.x + 4f, rect.y, rect.width - 52f, rect.height),
                new GUIContent("全部文件夹", "所有 EAGLE 分类"),
                _categoryLabelStyle);
            GUI.Label(
                new Rect(rect.xMax - 48f, rect.y, 44f, rect.height),
                _facetTotalCount.ToString("N0"),
                _categoryCountStyle);

            if (current.type == EventType.MouseDown && current.button == 0 &&
                rect.Contains(current.mousePosition))
            {
                current.Use();
                SelectCategory(null);
                Repaint();
            }
        }

        private void DrawCategoryBranch(EagleCategoryNode node)
        {
            if (node == null)
                return;
            DrawCategoryRow(node);
            if (node.children.Count > 0 && _expandedCategoryIds.Contains(node.id))
            {
                for (int i = 0; i < node.children.Count; i++)
                    DrawCategoryBranch(node.children[i]);
            }
        }

        private void DrawCategoryRow(EagleCategoryNode node)
        {
            Rect rect = GUILayoutUtility.GetRect(1f, CategoryRowHeight, GUILayout.ExpandWidth(true));
            Event current = Event.current;
            bool selected = string.Equals(_selectedFolderId, node.id, StringComparison.Ordinal);
            bool hasChildren = node.children.Count > 0;
            bool expanded = hasChildren && _expandedCategoryIds.Contains(node.id);
            float indent = 4f + Mathf.Min(node.depth, 4) * 12f;
            Rect arrowRect = new Rect(rect.x + indent, rect.y, 16f, rect.height);
            float labelX = rect.x + indent + 16f;

            if (current.type == EventType.Repaint)
            {
                if (selected)
                    EditorGUI.DrawRect(rect, GetCategorySelectionColor());
                if (hasChildren)
                    GUI.Label(arrowRect, expanded ? "▾" : "▸", EditorStyles.miniLabel);
                GUI.Label(
                    new Rect(labelX, rect.y, Mathf.Max(20f, rect.xMax - 50f - labelX), rect.height),
                    new GUIContent(node.name, _catalog.GetFolderPath(node.id)),
                    _categoryLabelStyle);
                int count;
                _facetCounts.TryGetValue(node.id, out count);
                GUI.Label(
                    new Rect(rect.xMax - 48f, rect.y, 44f, rect.height),
                    count.ToString("N0"),
                    _categoryCountStyle);
            }

            if (current.type == EventType.MouseDown && current.button == 0 &&
                rect.Contains(current.mousePosition))
            {
                if (hasChildren && arrowRect.Contains(current.mousePosition))
                {
                    if (expanded)
                        _expandedCategoryIds.Remove(node.id);
                    else
                        _expandedCategoryIds.Add(node.id);
                    current.Use();
                    Repaint();
                }
                else
                {
                    current.Use();
                    SelectCategory(node.id);
                    Repaint();
                }
            }
        }

        private static Color GetCategorySelectionColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.13f, 0.24f, 0.38f, 1f)
                : new Color(0.68f, 0.80f, 0.96f, 1f);
        }

        private void DrawFooter()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string libraryState = _catalog == null
                    ? string.Empty
                    : "EAGLE 库 " + _catalog.library.name + "  ·  " +
                      _catalog.items.Length.ToString("N0") + " 项  ·  上次刷新 " +
                      _loadedAt.ToString("HH:mm");
                GUILayout.Label(libraryState, EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label("导入只复制到 Unity 项目，不修改 EAGLE 素材库", EditorStyles.miniLabel);
            }
        }

        private void DrawGrid()
        {
            using (var scrollView = new EditorGUILayout.ScrollViewScope(_scroll, GUILayout.ExpandHeight(true)))
            {
                _scroll = scrollView.scrollPosition;

                if (_results.Count == 0)
                {
                    GUILayout.Space(24f);
                    GUILayout.Label("没有匹配的纹理。试试更短的关键词，或在左侧切换分类。", _centerGreyStyle);
                    GUILayout.FlexibleSpace();
                    return;
                }

                int start = _page * PageSize;
                int end = Mathf.Min(_results.Count, start + PageSize);
                float availableWidth = GetGridAvailableWidth();
                int columns = GetGridColumnCount();
                float cellWidth = Mathf.Max(96f,
                    Mathf.Floor((availableWidth - GridGap * (columns - 1)) / columns));

                for (int rowStart = start; rowStart < end; rowStart += columns)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int column = 0; column < columns; column++)
                        {
                            int index = rowStart + column;
                            if (index >= end)
                                break;
                            if (column > 0)
                                GUILayout.Space(GridGap);
                            DrawCell(_results[index], cellWidth);
                        }
                        GUILayout.FlexibleSpace();
                    }
                    GUILayout.Space(GridGap);
                }

                GUILayout.Space(6f);
            }
        }

        private float GetGridAvailableWidth()
        {
            return Mathf.Max(120f,
                position.width - _categoryRailWidth - _detailRailWidth - RailGap * 2f - 28f);
        }

        private void DrawCell(EagleItem item, float cellWidth)
        {
            Rect rect = GUILayoutUtility.GetRect(cellWidth, GetGridCellHeight());
            Event current = Event.current;
            bool selected = item.id == _selectedItemId;

            if (current.type == EventType.Repaint)
            {
                Color cellBackground = EditorGUIUtility.isProSkin
                    ? new Color(0.17f, 0.17f, 0.17f, 1f)
                    : new Color(0.78f, 0.78f, 0.78f, 1f);
                if (selected)
                {
                    cellBackground = EditorGUIUtility.isProSkin
                        ? new Color(0.13f, 0.24f, 0.38f, 1f)
                        : new Color(0.68f, 0.80f, 0.96f, 1f);
                }
                EditorGUI.DrawRect(rect, cellBackground);
                if (selected)
                    DrawOutline(rect, GetAccentColor(), 2f);

                float thumbnailSize = Mathf.Min(GetGridThumbnailSize(), rect.width - 20f);
                Rect thumbnailRect = new Rect(
                    rect.x + (rect.width - thumbnailSize) * 0.5f,
                    rect.y + 4f,
                    thumbnailSize,
                    thumbnailSize);
                DrawThumbnail(thumbnailRect, item);

                if (selected)
                {
                    Rect badgeRect = new Rect(rect.xMax - 40f, rect.y + 7f, 34f, 16f);
                    EditorGUI.DrawRect(badgeRect, GetAccentColor());
                    GUI.Label(badgeRect, "已选", _badgeStyle);
                }

                Rect nameRect = new Rect(rect.x + 5f, thumbnailRect.yMax + 4f, rect.width - 10f, 16f);
                GUI.Label(
                    nameRect,
                    new GUIContent(FitLabel(item.name, _nameStyle, nameRect.width), item.name),
                    _nameStyle);

                string metadata = item.width > 0 && item.height > 0
                    ? item.width + "×" + item.height + " · " + item.ext.ToUpperInvariant()
                    : item.ext.ToUpperInvariant();
                GUI.Label(
                    new Rect(rect.x + 4f, nameRect.yMax, rect.width - 8f, 14f),
                    metadata,
                    _metaStyle);
            }

            if (current.type == EventType.MouseDown && current.button == 0 &&
                rect.Contains(current.mousePosition))
            {
                if (!TrySelectItem(item.id))
                {
                    current.Use();
                    Repaint();
                    return;
                }
                if (current.clickCount == 2 && !_isTagEditing && !_tagSaving)
                {
                    current.Use();
                    ApplySelected();
                }
                else
                {
                    current.Use();
                    GUIUtility.keyboardControl = 0;
                }
                Repaint();
            }
        }

        private static string FitLabel(string text, GUIStyle style, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            if (style.CalcSize(new GUIContent(text)).x <= maxWidth)
                return text;

            const string ellipsis = "…";
            for (int length = text.Length - 1; length > 0; length--)
            {
                string candidate = text.Substring(0, length).TrimEnd() + ellipsis;
                if (style.CalcSize(new GUIContent(candidate)).x <= maxWidth)
                    return candidate;
            }
            return ellipsis;
        }

        private void DrawThumbnail(Rect rect, EagleItem item)
        {
            Color previousColor = GUI.color;
            GUI.color = Color.white;
            EditorGUI.DrawRect(
                rect,
                EditorGUIUtility.isProSkin
                    ? new Color(0.09f, 0.09f, 0.09f, 1f)
                    : new Color(0.63f, 0.63f, 0.63f, 1f));

            Texture2D thumbnail = GetThumbnail(item);
            if (thumbnail != null)
            {
                if (!_showPreviewColor)
                {
                    Texture2D grayscale = GetGrayscaleThumbnail(item.id, thumbnail);
                    if (grayscale != null)
                        thumbnail = grayscale;
                }

                if (_showPreviewTransparency)
                {
                    Rect imageRect = GetAspectFitRect(rect, thumbnail.width, thumbnail.height);
                    DrawCheckerboard(imageRect);
                }
                GUI.DrawTexture(rect, thumbnail, ScaleMode.ScaleToFit, _showPreviewTransparency);
            }
            else
            {
                GUI.Label(rect, item.ext.ToUpperInvariant(), _placeholderStyle);
            }
            GUI.color = previousColor;
        }

        private static Rect GetAspectFitRect(Rect bounds, int width, int height)
        {
            if (width <= 0 || height <= 0 || bounds.width <= 0f || bounds.height <= 0f)
                return bounds;

            float textureAspect = width / (float)height;
            float boundsAspect = bounds.width / bounds.height;
            if (textureAspect > boundsAspect)
            {
                float fittedHeight = bounds.width / textureAspect;
                return new Rect(
                    bounds.x,
                    bounds.y + (bounds.height - fittedHeight) * 0.5f,
                    bounds.width,
                    fittedHeight);
            }

            float fittedWidth = bounds.height * textureAspect;
            return new Rect(
                bounds.x + (bounds.width - fittedWidth) * 0.5f,
                bounds.y,
                fittedWidth,
                bounds.height);
        }

        private static void DrawCheckerboard(Rect rect)
        {
            if (rect.width <= 0f || rect.height <= 0f)
                return;

            const float cell = 9f;
            Color light = EditorGUIUtility.isProSkin
                ? new Color(0.28f, 0.28f, 0.28f, 1f)
                : new Color(0.82f, 0.82f, 0.82f, 1f);
            Color dark = EditorGUIUtility.isProSkin
                ? new Color(0.19f, 0.19f, 0.19f, 1f)
                : new Color(0.69f, 0.69f, 0.69f, 1f);

            EditorGUI.DrawRect(rect, light);
            int rows = Mathf.CeilToInt(rect.height / cell);
            int columns = Mathf.CeilToInt(rect.width / cell);
            for (int row = 0; row < rows; row++)
            {
                float y = rect.y + row * cell;
                float height = Mathf.Min(cell, rect.yMax - y);
                for (int column = 0; column < columns; column++)
                {
                    if (((row + column) & 1) != 0)
                        continue;
                    float x = rect.x + column * cell;
                    float width = Mathf.Min(cell, rect.xMax - x);
                    EditorGUI.DrawRect(new Rect(x, y, width, height), dark);
                }
            }
        }

        private static void DrawOutline(Rect rect, Color color, float thickness)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static Color GetAccentColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.29f, 0.59f, 0.95f, 1f)
                : new Color(0.15f, 0.42f, 0.80f, 1f);
        }

        private void DrawPager()
        {
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(_results.Count / (float)PageSize));
            _page = Mathf.Clamp(_page, 0, pageCount - 1);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_page <= 0))
                {
                    if (GUILayout.Button(
                            "← 上一页",
                            _pagerButtonStyle,
                            GUILayout.Width(PagerButtonWidth),
                            GUILayout.Height(PagerHeight)))
                    {
                        int targetPage = _page - 1;
                        int targetIndex = targetPage * PageSize;
                        string targetId = targetIndex >= 0 && targetIndex < _results.Count
                            ? _results[targetIndex].id
                            : null;
                        if (TrySelectItem(targetId))
                        {
                            _page = targetPage;
                            _scroll = Vector2.zero;
                            Repaint();
                        }
                    }
                }
                GUILayout.Space(8f);
                GUILayout.Label(
                    "第 " + (_page + 1).ToString("N0") + " / " + pageCount.ToString("N0") + " 页",
                    _pagerLabelStyle,
                    GUILayout.Height(PagerHeight));
                GUILayout.Space(8f);
                using (new EditorGUI.DisabledScope(_page >= pageCount - 1))
                {
                    if (GUILayout.Button(
                            "下一页 →",
                            _pagerButtonStyle,
                            GUILayout.Width(PagerButtonWidth),
                            GUILayout.Height(PagerHeight)))
                    {
                        int targetPage = _page + 1;
                        int targetIndex = targetPage * PageSize;
                        string targetId = targetIndex >= 0 && targetIndex < _results.Count
                            ? _results[targetIndex].id
                            : null;
                        if (TrySelectItem(targetId))
                        {
                            _page = targetPage;
                            _scroll = Vector2.zero;
                            Repaint();
                        }
                    }
                }
                GUILayout.FlexibleSpace();
            }
        }

        private void DrawDetails()
        {
            EagleItem item = GetSelectedItem();
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox, GUILayout.Width(_detailRailWidth), GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("已选纹理", _sectionHeadingStyle);
                    GUILayout.FlexibleSpace();
                }

                if (item == null)
                {
                    GUILayout.Space(8f);
                    GUILayout.Label("在中间选一张纹理，这里显示大预览、信息与导入操作。", _categoryHintStyle);
                    GUILayout.FlexibleSpace();
                    return;
                }

                using (var scroll = new EditorGUILayout.ScrollViewScope(_detailScroll, GUILayout.ExpandHeight(true)))
                {
                    _detailScroll = scroll.scrollPosition;

                    Rect previewRect = GUILayoutUtility.GetRect(1f, 150f, GUILayout.ExpandWidth(true));
                    if (Event.current.type == EventType.Repaint)
                        DrawThumbnail(previewRect, item);

                    GUILayout.Space(4f);
                    GUILayout.Label(item.name, _detailNameStyle);

                    string metadata = item.ext.ToUpperInvariant();
                    if (item.width > 0 || item.height > 0)
                        metadata = item.width + "×" + item.height + "  ·  " + metadata;
                    if (item.size > 0)
                        metadata += "  ·  " + FormatSize(item.size);
                    GUILayout.Label(metadata, EditorStyles.miniLabel);

                    string folderText = BuildFolderSummary(item);
                    if (!string.IsNullOrEmpty(folderText))
                        GUILayout.Label("文件夹：" + folderText, EditorStyles.miniLabel);
                    GUILayout.Label("EAGLE ID：" + item.id, EditorStyles.miniLabel);
                    DrawTagSection(item);
                    if (!string.IsNullOrEmpty(item.annotation))
                        GUILayout.Label("备注：" + item.annotation, EditorStyles.miniLabel);
                }

                Rect divider = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint)
                    EditorGUI.DrawRect(divider, new Color(1f, 1f, 1f, 0.12f));
                GUILayout.Space(3f);

                GUILayout.Label("导入位置", EditorStyles.miniLabel);
                if (GUILayout.Button(
                        new GUIContent(EagleTextureImporter.ImportFolder, "点击更改导入目录"),
                        EditorStyles.linkLabel))
                {
                    ChooseImportFolder();
                }

                GUILayout.Space(4f);
                using (new EditorGUI.DisabledScope(_isApplying || _isTagEditing || _tagSaving))
                {
                    string buttonText = _isApplying
                        ? "导入中…"
                        : _targetObjects != null && _targetObjects.Length > 0
                            ? "导入并应用"
                            : "导入并选中";
                    Color previousBackground = GUI.backgroundColor;
                    GUI.backgroundColor = EditorGUIUtility.isProSkin
                        ? new Color(0.24f, 0.49f, 0.84f, 1f)
                        : new Color(0.55f, 0.73f, 0.96f, 1f);
                    bool applyClicked = GUILayout.Button(buttonText, _primaryButtonStyle, GUILayout.Height(36f));
                    GUI.backgroundColor = previousBackground;
                    if (applyClicked)
                        ApplySelected();
                }
                GUILayout.Label(
                    _isTagEditing
                        ? "请先保存或取消标签编辑"
                        : _targetObjects != null && _targetObjects.Length > 0
                        ? "将写入上方目标字段 · 可 Ctrl+Z 撤销"
                        : "导入后选中资产",
                    EditorStyles.centeredGreyMiniLabel);
                GUILayout.Space(2f);
            }
        }

        private void DrawTagSection(EagleItem item)
        {
            bool editingThis = _isTagEditing &&
                string.Equals(_tagEditItemId, item.id, StringComparison.Ordinal);
            if (!editingThis)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("标签", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(_tagSaving || _tagDraftLoading || _isApplying))
                    {
                        if (GUILayout.Button("编辑标签", EditorStyles.miniButton, GUILayout.Width(68f)))
                        {
                            BeginTagEditing(item.id);
                            return;
                        }
                    }
                }

                if (item.tags != null && item.tags.Length > 0)
                    GUILayout.Label(string.Join("、", item.tags), EditorStyles.wordWrappedMiniLabel);
                else
                    GUILayout.Label("暂无标签", EditorStyles.centeredGreyMiniLabel);

                if (!string.IsNullOrEmpty(_tagUndoItemId) &&
                    string.Equals(_tagUndoItemId, item.id, StringComparison.Ordinal))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("上次标签保存可撤销", EditorStyles.miniLabel);
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(_tagSaving))
                        {
                            if (GUILayout.Button("撤销保存", EditorStyles.miniButton, GUILayout.Width(68f)))
                                UndoLastTagSave();
                        }
                    }
                }
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("编辑标签", _sectionHeadingStyle);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(
                        _tagDraftLoading
                            ? "读取最新标签…"
                            : IsTagDraftDirty() ? "有未保存的更改" : "未修改",
                        _accentMiniLabel);
                }

                if (_tagDraftLoading)
                {
                    GUILayout.Label("正在从 EAGLE 重读此条目的最新标签…", _categoryHintStyle);
                    if (GUILayout.Button("取消", EditorStyles.miniButton, GUILayout.Width(52f)))
                    {
                        CancelTagEditing();
                        return;
                    }
                    return;
                }

                if (!string.IsNullOrEmpty(_tagEditError))
                    EditorGUILayout.HelpBox(_tagEditError, MessageType.Warning);

                using (new EditorGUI.DisabledScope(_tagSaving))
                {
                    if (_tagDraft.Count == 0)
                        GUILayout.Label("还没有标签，可在下面添加一个。", _categoryHintStyle);

                    for (int i = 0; i < _tagDraft.Count; i++)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Label(
                                _tagDraft[i],
                                EditorStyles.wordWrappedMiniLabel,
                                GUILayout.ExpandWidth(true));
                            if (GUILayout.Button("移除", EditorStyles.miniButton, GUILayout.Width(42f)))
                            {
                                _tagDraft.RemoveAt(i);
                                _tagEditError = null;
                                SyncTagDirtyIndicator();
                                Repaint();
                                i--;
                            }
                        }
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUI.SetNextControlName(TagInputControlName);
                        _tagNewTagText = EditorGUILayout.TextField(
                            _tagNewTagText,
                            GUILayout.MinWidth(80f),
                            GUILayout.ExpandWidth(true));
                        if (GUILayout.Button("添加", EditorStyles.miniButton, GUILayout.Width(44f)))
                            AddTagToDraft();
                    }
                    GUILayout.Label("一次输入一个标签；回车可添加。首尾空白会忽略。", _categoryHintStyle);

                    if (Event.current.type == EventType.KeyDown &&
                        Event.current.keyCode == KeyCode.Return &&
                        GUI.GetNameOfFocusedControl() == TagInputControlName)
                    {
                        Event.current.Use();
                        AddTagToDraft();
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(_tagSaving || !IsTagDraftDirty()))
                    {
                        if (GUILayout.Button(
                                _tagSaving ? "保存中…" : "保存到 EAGLE",
                                GUILayout.Height(26f),
                                GUILayout.ExpandWidth(true)))
                        {
                            SaveTagDraftAsync();
                        }
                    }
                    using (new EditorGUI.DisabledScope(_tagSaving))
                    {
                        if (GUILayout.Button(
                                "取消",
                                EditorStyles.miniButton,
                                GUILayout.Width(48f),
                                GUILayout.Height(26f)))
                        {
                            CancelTagEditing();
                            return;
                        }
                    }
                }
                GUILayout.Label("只写回此条目的标签；不改原图、缩略图或导入文件。", _categoryHintStyle);
            }
        }

        private static string[] NormalizeTags(IEnumerable<string> tags)
        {
            var result = new List<string>();
            if (tags == null)
                return result.ToArray();

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in tags)
            {
                if (raw == null)
                    continue;
                string trimmed = raw.Trim();
                if (trimmed.Length == 0)
                    continue;
                if (seen.Add(trimmed))
                    result.Add(trimmed);
            }
            return result.ToArray();
        }

        private static bool TagsEqual(IEnumerable<string> left, IEnumerable<string> right)
        {
            string[] a = NormalizeTags(left);
            string[] b = NormalizeTags(right);
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private bool IsTagDraftDirty()
        {
            return _isTagEditing && !TagsEqual(_tagDraft, _tagEditOriginalTags);
        }

        private void SyncTagDirtyIndicator()
        {
            bool dirty = _isTagEditing && IsTagDraftDirty();
            if (hasUnsavedChanges != dirty)
                hasUnsavedChanges = dirty;
            if (dirty)
                saveChangesMessage = "当前素材的标签修改尚未保存到 EAGLE。选择“保存”会先写回再关闭；选择“丢弃”会放弃这些草稿。";
        }

        private void ResetTagDraftState()
        {
            _isTagEditing = false;
            _tagDraftLoading = false;
            _tagEditItemId = null;
            _tagEditLastModified = 0L;
            _tagEditOriginalTags = new string[0];
            _tagDraft.Clear();
            _tagNewTagText = string.Empty;
            _tagEditError = null;
        }

        private void CancelTagEditing()
        {
            if (_tagSaving)
                return;
            ResetTagDraftState();
            SyncTagDirtyIndicator();
            Repaint();
        }

        private bool TrySelectItem(string itemId)
        {
            if (string.Equals(_selectedItemId, itemId, StringComparison.Ordinal))
                return true;

            if (_isTagEditing)
            {
                if (_tagSaving || _tagDraftLoading)
                    return false;

                if (IsTagDraftDirty())
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "未保存的标签修改",
                        "当前素材的标签修改尚未保存到 EAGLE。",
                        "保存修改",
                        "取消",
                        "放弃并切换");
                    if (choice == 0)
                    {
                        SaveTagDraftAsync(itemId);
                        return false;
                    }
                    if (choice != 2)
                        return false;
                }
                ResetTagDraftState();
                SyncTagDirtyIndicator();
            }

            _selectedItemId = itemId;
            return true;
        }

        private void AddTagToDraft()
        {
            if (_tagSaving || _tagDraftLoading)
                return;

            string value = (_tagNewTagText ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                _tagNewTagText = string.Empty;
                return;
            }

            for (int i = 0; i < _tagDraft.Count; i++)
            {
                if (string.Equals(_tagDraft[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    _tagEditError = "该标签已经在列表里了。";
                    _tagNewTagText = string.Empty;
                    Repaint();
                    return;
                }
            }

            _tagDraft.Add(value);
            _tagNewTagText = string.Empty;
            _tagEditError = null;
            SyncTagDirtyIndicator();
            EditorGUI.FocusTextInControl(TagInputControlName);
            Repaint();
        }

        private static void CopyItemFields(EagleItem target, EagleItem source)
        {
            if (target == null || source == null)
                return;
            target.id = source.id;
            target.name = source.name ?? string.Empty;
            target.ext = (source.ext ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
            target.size = source.size;
            target.width = source.width;
            target.height = source.height;
            target.tags = NormalizeTags(source.tags);
            target.folders = source.folders ?? new string[0];
            target.isDeleted = source.isDeleted;
            target.url = source.url;
            target.annotation = source.annotation;
            target.modificationTime = source.modificationTime;
            target.lastModified = source.lastModified;
        }

        private bool ApplyLocalItemFromEagle(EagleItem fresh)
        {
            if (fresh == null || _catalog == null)
                return false;
            EagleItem local;
            if (!_catalog.itemsById.TryGetValue(fresh.id, out local))
                return false;
            CopyItemFields(local, fresh);
            return true;
        }

        private void RebuildAfterTagChange(string selectedItemId)
        {
            int previousPage = _page;
            Vector2 previousScroll = _scroll;
            RebuildResults(true);
            if (!string.IsNullOrEmpty(selectedItemId) && _catalog.itemsById.ContainsKey(selectedItemId))
                _selectedItemId = selectedItemId;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(_results.Count / (float)PageSize));
            _page = Mathf.Clamp(previousPage, 0, pageCount - 1);
            _scroll = previousScroll;
        }

        private async void BeginTagEditing(string itemId)
        {
            if (_isTagEditing || _tagSaving || _tagDraftLoading || _catalog == null)
                return;

            EagleItem cached;
            if (!_catalog.itemsById.TryGetValue(itemId, out cached))
                return;

            _isTagEditing = true;
            _tagEditItemId = itemId;
            _tagDraftLoading = true;
            _tagEditError = null;
            _tagNewTagText = string.Empty;
            _tagEditOriginalTags = NormalizeTags(cached.tags);
            _tagDraft.Clear();
            _tagDraft.AddRange(_tagEditOriginalTags);
            _tagEditLastModified = cached.lastModified;
            SyncTagDirtyIndicator();
            Repaint();

            try
            {
                EagleItem fresh = await EagleApiClient.GetItemAsync(itemId);
                if (this == null)
                    return;
                if (!_isTagEditing ||
                    !string.Equals(_tagEditItemId, itemId, StringComparison.Ordinal))
                {
                    return;
                }
                if (fresh.isDeleted)
                {
                    _tagDraftLoading = false;
                    _tagEditError = "该素材已被移到 EAGLE 回收站，无法编辑标签。";
                    Repaint();
                    return;
                }

                bool changed = fresh.lastModified != _tagEditLastModified ||
                    !TagsEqual(fresh.tags, _tagEditOriginalTags);
                ApplyLocalItemFromEagle(fresh);

                _tagEditOriginalTags = NormalizeTags(fresh.tags);
                _tagDraft.Clear();
                _tagDraft.AddRange(_tagEditOriginalTags);
                _tagEditLastModified = fresh.lastModified;
                _tagDraftLoading = false;
                _tagNewTagText = string.Empty;
                RebuildAfterTagChange(itemId);
                if (changed)
                    SetStatus("EAGLE 中此素材的信息有更新，已载入最新标签。");
                SyncTagDirtyIndicator();
                Repaint();
            }
            catch (Exception exception)
            {
                if (this == null)
                    return;
                ResetTagDraftState();
                SyncTagDirtyIndicator();
                SetStatus("无法读取最新标签：" + exception.Message);
                Repaint();
            }
        }

        private async void SaveTagDraftAsync(string itemToSelectAfterSave = null, bool closeAfterSave = false)
        {
            if (_tagSaving || _tagDraftLoading || !_isTagEditing)
                return;

            string itemId = _tagEditItemId;
            EagleItem existing;
            if (string.IsNullOrEmpty(itemId) || _catalog == null ||
                !_catalog.itemsById.TryGetValue(itemId, out existing))
            {
                return;
            }

            string[] desired = NormalizeTags(_tagDraft);
            string[] previous = NormalizeTags(_tagEditOriginalTags);
            if (TagsEqual(desired, previous))
            {
                _tagEditError = "没有需要保存的标签更改。";
                Repaint();
                return;
            }

            long baseline = _tagEditLastModified;
            string itemName = existing.name;
            bool writeRequestAccepted = false;
            _tagSaving = true;
            _tagEditError = null;
            SyncTagDirtyIndicator();
            Repaint();

            try
            {
                EagleItem fresh = await EagleApiClient.GetItemAsync(itemId);
                if (this == null)
                    return;
                if (fresh.isDeleted)
                {
                    _tagEditError = "该素材已被移到 EAGLE 回收站，无法保存标签。";
                    return;
                }

                if (fresh.lastModified != baseline || !TagsEqual(fresh.tags, previous))
                {
                    ApplyLocalItemFromEagle(fresh);
                    _tagEditOriginalTags = NormalizeTags(fresh.tags);
                    _tagDraft.Clear();
                    _tagDraft.AddRange(_tagEditOriginalTags);
                    _tagNewTagText = string.Empty;
                    _tagEditLastModified = fresh.lastModified;
                    RebuildAfterTagChange(itemId);
                    _tagEditError = "EAGLE 中此素材已被修改，保存未执行。已载入最新标签，请重新编辑后再保存。";
                    SetStatus("标签未保存：EAGLE 中该素材已被修改。");
                    return;
                }

                await EagleApiClient.UpdateItemTagsAsync(itemId, desired);
                writeRequestAccepted = true;
                if (this == null)
                    return;

                EagleItem confirmed = await EagleApiClient.GetItemAsync(itemId);
                if (this == null)
                    return;
                if (!TagsEqual(confirmed.tags, desired))
                {
                    ApplyLocalItemFromEagle(confirmed);
                    _tagEditOriginalTags = NormalizeTags(confirmed.tags);
                    _tagDraft.Clear();
                    _tagDraft.AddRange(_tagEditOriginalTags);
                    _tagEditLastModified = confirmed.lastModified;
                    RebuildAfterTagChange(itemId);
                    _tagEditError = "EAGLE 已接受写入请求，但重新读取的标签与保存内容不一致。请刷新检查后重试。";
                    SetStatus("标签保存结果未通过回读确认。");
                    return;
                }

                ApplyLocalItemFromEagle(confirmed);
                _tagUndoItemId = itemId;
                _tagUndoItemName = confirmed.name ?? itemName;
                _tagUndoPreviousTags = previous;
                _tagUndoAfterLastModified = confirmed.lastModified;

                ResetTagDraftState();
                SyncTagDirtyIndicator();
                RebuildAfterTagChange(itemId);

                if (!string.IsNullOrEmpty(itemToSelectAfterSave) &&
                    _catalog.itemsById.ContainsKey(itemToSelectAfterSave))
                {
                    _selectedItemId = itemToSelectAfterSave;
                    int pendingIndex = _results.FindIndex(result => result.id == itemToSelectAfterSave);
                    if (pendingIndex >= 0)
                    {
                        int pendingPage = pendingIndex / PageSize;
                        if (pendingPage != _page)
                            _scroll = Vector2.zero;
                        _page = pendingPage;
                    }
                }

                if (_results.Any(result => result.id == itemId))
                    SetStatus("已保存标签到 EAGLE：" + _tagUndoItemName);
                else
                    SetStatus("已保存标签到 EAGLE；该素材不再符合当前筛选。");
                ShowNotification(new GUIContent("标签已保存到 EAGLE"));

                if (closeAfterSave)
                {
                    base.SaveChanges();
                    Close();
                }
            }
            catch (Exception exception)
            {
                if (this == null)
                {
                    Debug.LogWarning("[EAGLE 纹理选择器] 关闭前保存标签失败：" + exception);
                    return;
                }
                _tagEditError = writeRequestAccepted
                    ? "EAGLE 已接受写入请求，但回读确认失败：" + exception.Message +
                      "。请刷新检查标签是否写入，勿在确认前重复保存。"
                    : exception is EagleApiException
                        ? exception.Message
                        : "保存标签失败：" + exception.Message;
                SetStatus(writeRequestAccepted
                    ? "标签写入未通过回读确认，请刷新检查。"
                    : "标签保存失败：" + exception.Message);
            }
            finally
            {
                if (this != null)
                {
                    _tagSaving = false;
                    SyncTagDirtyIndicator();
                    Repaint();
                }
            }
        }

        private async void UndoLastTagSave()
        {
            if (_tagSaving || _isTagEditing || string.IsNullOrEmpty(_tagUndoItemId))
                return;

            string itemId = _tagUndoItemId;
            string itemName = _tagUndoItemName;
            string[] previous = NormalizeTags(_tagUndoPreviousTags);
            long expectedLastModified = _tagUndoAfterLastModified;
            _tagSaving = true;
            Repaint();

            try
            {
                EagleItem fresh = await EagleApiClient.GetItemAsync(itemId);
                if (this == null)
                    return;
                if (fresh.isDeleted)
                {
                    ClearTagUndo();
                    SetStatus("无法撤销：该素材已被移到 EAGLE 回收站。");
                    return;
                }
                if (fresh.lastModified != expectedLastModified)
                {
                    ApplyLocalItemFromEagle(fresh);
                    RebuildAfterTagChange(itemId);
                    ClearTagUndo();
                    SetStatus("无法撤销：EAGLE 中该素材的标签已被再次修改。");
                    return;
                }
                if (TagsEqual(fresh.tags, previous))
                {
                    ApplyLocalItemFromEagle(fresh);
                    RebuildAfterTagChange(itemId);
                    ClearTagUndo();
                    SetStatus("标签已与此前一致，无需撤销。");
                    return;
                }

                await EagleApiClient.UpdateItemTagsAsync(itemId, previous);
                EagleItem confirmed = await EagleApiClient.GetItemAsync(itemId);
                if (this == null)
                    return;
                if (!TagsEqual(confirmed.tags, previous))
                {
                    ApplyLocalItemFromEagle(confirmed);
                    RebuildAfterTagChange(itemId);
                    ClearTagUndo();
                    SetStatus("撤销未通过回读确认，请刷新检查标签。");
                    return;
                }

                ApplyLocalItemFromEagle(confirmed);
                RebuildAfterTagChange(itemId);
                ClearTagUndo();
                SetStatus("已撤销上次标签保存：" + itemName);
                ShowNotification(new GUIContent("已恢复此前的标签"));
            }
            catch (Exception exception)
            {
                if (this == null)
                    return;
                SetStatus("无法撤销标签保存：" + exception.Message);
            }
            finally
            {
                if (this != null)
                {
                    _tagSaving = false;
                    Repaint();
                }
            }
        }

        private void ClearTagUndo()
        {
            _tagUndoItemId = null;
            _tagUndoItemName = null;
            _tagUndoPreviousTags = null;
            _tagUndoAfterLastModified = 0L;
        }

        private string BuildFolderSummary(EagleItem item)
        {
            if (item.folders == null || item.folders.Length == 0 || _catalog == null)
                return string.Empty;
            string[] names = item.folders
                .Select(folderId => _catalog.GetFolderPath(folderId))
                .Where(path => !string.IsNullOrEmpty(path))
                .Distinct()
                .ToArray();
            return names.Length == 0 ? string.Empty : string.Join("；", names);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024 * 1024)
                return (bytes / 1024f).ToString("0.#") + " KB";
            return (bytes / (1024f * 1024f)).ToString("0.##") + " MB";
        }

        private EagleItem GetSelectedItem()
        {
            if (_catalog == null || string.IsNullOrEmpty(_selectedItemId))
                return null;
            EagleItem item;
            return _catalog.itemsById.TryGetValue(_selectedItemId, out item) ? item : null;
        }

        private Texture2D GetThumbnail(EagleItem item)
        {
            if (item == null)
                return null;
            if (_thumbnailLoadFailures.Contains(item.id))
                return null;

            Texture2D cached;
            if (_thumbnails.TryGetValue(item.id, out cached))
                return cached;

            if (_thumbnailLoading.Contains(item.id))
                return null;
            if (_catalog == null || _catalog.library == null ||
                string.IsNullOrEmpty(_catalog.library.path))
                return null;

            string knownPath;
            _thumbnailPathCache.TryGetValue(item.id, out knownPath);
            _thumbnailLoading.Add(item.id);
            _thumbnailPending.Add(new ThumbnailDecodeRequest
            {
                itemId = item.id,
                libraryPath = _catalog.library.path,
                item = item,
                knownPath = knownPath,
                epoch = _thumbnailCacheEpoch
            });
            EagleImageDecoder.EnsureFreeImageLoaded();
            return null;
        }

        private void PumpThumbnailLoading()
        {
            bool createdAny = false;
            ThumbnailDecodeOutcome outcome;
            while (_thumbnailCompleted.TryDequeue(out outcome))
            {
                if (outcome == null || outcome.epoch != _thumbnailCacheEpoch)
                    continue;
                string itemId = outcome.itemId;
                _thumbnailLoading.Remove(itemId);
                if (!string.IsNullOrEmpty(outcome.path))
                    _thumbnailPathCache[itemId] = outcome.path;
                if (string.IsNullOrEmpty(outcome.path))
                {
                    _thumbnailLoadFailures.Add(itemId);
                    continue;
                }
                if (!outcome.success)
                {
                    LogThumbnailDecodeError(outcome.error);
                    _thumbnailLoadFailures.Add(itemId);
                    continue;
                }

                Texture2D texture;
                string createError;
                if (!EagleImageDecoder.TryCreateTexture(
                        outcome.width, outcome.height, outcome.rgbaBottomUp, out texture, out createError))
                {
                    LogThumbnailDecodeError(createError);
                    _thumbnailLoadFailures.Add(itemId);
                    continue;
                }

                texture.name = "EagleThumbnail_" + itemId;
                texture.hideFlags = HideFlags.HideAndDontSave;
                _thumbnails[itemId] = texture;
                _thumbnailOrder.AddLast(itemId);
                TrimThumbnailCache();
                createdAny = true;
            }
            if (createdAny)
                Repaint();

            if (_thumbnailPending.Count > 0 && Volatile.Read(ref _thumbnailBatchRunning) == 0)
                StartThumbnailDecodeBatch();
        }

        private static void LogThumbnailDecodeError(string error)
        {
            if (s_ThumbnailDecodeErrorLogged)
                return;
            s_ThumbnailDecodeErrorLogged = true;
            Debug.LogWarning("[EAGLE 纹理选择器] 缩略图解码失败：" + error);
        }

        private void StartThumbnailDecodeBatch()
        {
            if (_thumbnailPending.Count == 0 || Volatile.Read(ref _thumbnailBatchRunning) != 0)
                return;

            var batch = new List<ThumbnailDecodeRequest>(_thumbnailPending);
            _thumbnailPending.Clear();
            int epoch = _thumbnailCacheEpoch;
            Interlocked.Exchange(ref _thumbnailBatchRunning, 1);
            try
            {
                _ = Task.Run(() => DecodeThumbnailBatch(batch, epoch));
            }
            catch
            {
                Interlocked.Exchange(ref _thumbnailBatchRunning, 0);
                throw;
            }
        }

        private void DecodeThumbnailBatch(List<ThumbnailDecodeRequest> batch, int epoch)
        {
            try
            {
                Parallel.For(0, batch.Count, new ParallelOptions
                {
                    MaxDegreeOfParallelism = ThumbnailDecodeWorkers
                }, index =>
                {
                    ThumbnailDecodeRequest request = batch[index];
                    if (Volatile.Read(ref _thumbnailCacheEpoch) != request.epoch)
                        return;
                    ThumbnailDecodeOutcome outcome = DecodeThumbnailOffMainThread(
                        request.itemId, request.libraryPath, request.item, request.knownPath);
                    outcome.itemId = request.itemId;
                    outcome.epoch = request.epoch;
                    _thumbnailCompleted.Enqueue(outcome);
                });
            }
            finally
            {
                Interlocked.Exchange(ref _thumbnailBatchRunning, 0);
            }
        }

        private static ThumbnailDecodeOutcome DecodeThumbnailOffMainThread(
            string itemId, string libraryPath, EagleItem item, string knownPath)
        {
            var outcome = new ThumbnailDecodeOutcome();
            try
            {
                string path = knownPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    path = EagleTextureFiles.FindPreviewSourcePath(libraryPath, item);
                outcome.path = path;
                if (string.IsNullOrEmpty(path))
                    return outcome;

                byte[] bytes = File.ReadAllBytes(path);
                int width;
                int height;
                byte[] rgba;
                string error;
                if (!EagleImageDecoder.TryDecodeRgba(
                        bytes, 512, out width, out height, out rgba, out error))
                {
                    outcome.error = error;
                    return outcome;
                }

                outcome.success = true;
                outcome.width = width;
                outcome.height = height;
                outcome.rgbaBottomUp = rgba;
            }
            catch (IOException exception)
            {
                outcome.error = exception.Message;
            }
            catch (UnauthorizedAccessException exception)
            {
                outcome.error = exception.Message;
            }
            catch (Exception exception)
            {
                outcome.error = exception.Message;
            }
            return outcome;
        }

        private Texture2D GetGrayscaleThumbnail(string itemId, Texture2D source)
        {
            Texture2D cached;
            if (_grayscaleThumbnails.TryGetValue(itemId, out cached))
                return cached;
            if (source == null)
                return null;

            try
            {
                Color32[] pixels = source.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 pixel = pixels[i];
                    byte luminance = (byte)((pixel.r * 77 + pixel.g * 150 + pixel.b * 29) >> 8);
                    pixel.r = luminance;
                    pixel.g = luminance;
                    pixel.b = luminance;
                    pixels[i] = pixel;
                }

                var grayscale = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                grayscale.SetPixels32(pixels);
                grayscale.Apply(false, false);
                grayscale.name = "EagleThumbnailGray_" + itemId;
                grayscale.hideFlags = HideFlags.HideAndDontSave;
                _grayscaleThumbnails[itemId] = grayscale;
                _grayscaleThumbnailOrder.AddLast(itemId);
                TrimGrayscaleThumbnailCache();
                return grayscale;
            }
            catch (Exception exception)
            {
                _grayscaleThumbnails[itemId] = null;
                Debug.LogWarning("[EAGLE 纹理选择器] 灰度预览失败：" + exception.Message);
                return null;
            }
        }

        private void TrimGrayscaleThumbnailCache()
        {
            while (_grayscaleThumbnailOrder.Count > MaxCachedGrayscaleThumbnails)
            {
                string oldestId = _grayscaleThumbnailOrder.First.Value;
                _grayscaleThumbnailOrder.RemoveFirst();
                Texture2D old;
                if (_grayscaleThumbnails.TryGetValue(oldestId, out old))
                {
                    _grayscaleThumbnails.Remove(oldestId);
                    if (old != null)
                        DestroyImmediate(old);
                }
            }
        }

        private void TrimThumbnailCache()
        {
            while (_thumbnailOrder.Count > MaxCachedThumbnails)
            {
                string oldestId = _thumbnailOrder.First.Value;
                _thumbnailOrder.RemoveFirst();
                Texture2D old;
                if (_thumbnails.TryGetValue(oldestId, out old))
                {
                    _thumbnails.Remove(oldestId);
                    if (old != null)
                        DestroyImmediate(old);
                }

                Texture2D oldGrayscale;
                if (_grayscaleThumbnails.TryGetValue(oldestId, out oldGrayscale))
                {
                    _grayscaleThumbnails.Remove(oldestId);
                    _grayscaleThumbnailOrder.Remove(oldestId);
                    if (oldGrayscale != null)
                        DestroyImmediate(oldGrayscale);
                }
            }
        }

        private void ClearThumbnailCache()
        {
            _thumbnailCacheEpoch++;
            _thumbnailLoading.Clear();
            _thumbnailPending.Clear();
            foreach (Texture2D texture in _thumbnails.Values)
            {
                if (texture != null)
                    DestroyImmediate(texture);
            }
            _thumbnails.Clear();
            _thumbnailOrder.Clear();
            foreach (Texture2D texture in _grayscaleThumbnails.Values)
            {
                if (texture != null)
                    DestroyImmediate(texture);
            }
            _grayscaleThumbnails.Clear();
            _grayscaleThumbnailOrder.Clear();
        }

        private async void ApplySelected()
        {
            if (_isApplying)
                return;

            EagleItem item = GetSelectedItem();
            if (item == null)
                return;
            if (_catalog == null || string.IsNullOrEmpty(_catalog.library.path))
                return;

            _isApplying = true;
            _error = null;
            Repaint();

            try
            {
                EagleImportResult result = await EagleTextureImporter.ImportAsync(item, _catalog.library.path);
                if (this == null)
                    return;

                if (_targetObjects != null && _targetObjects.Length > 0)
                {
                    ApplyToTarget(result.texture, item);
                    SetStatus("已应用到目标字段：" + item.name);
                    ShowNotification(new GUIContent("已应用 EAGLE 纹理"));
                }
                else
                {
                    Selection.activeObject = result.texture;
                    EditorGUIUtility.PingObject(result.texture);
                    SetStatus("已导入并选中：" + result.assetPath);
                    ShowNotification(new GUIContent("已导入 EAGLE 纹理"));
                }
            }
            catch (Exception exception)
            {
                if (this == null)
                    return;
                _error = exception is EagleApiException
                    ? exception.Message
                    : "EAGLE 纹理导入失败：" + exception.Message;
                Debug.LogWarning("[EAGLE 纹理选择器] " + exception);
            }
            finally
            {
                if (this != null)
                {
                    _isApplying = false;
                    Repaint();
                }
            }
        }

        private void ApplyToTarget(Texture2D texture, EagleItem item)
        {
            if (!string.IsNullOrEmpty(_materialPropertyName))
            {
                if (_targetObjects == null || _targetObjects.Length == 0)
                    throw new EagleApiException("没有可写入的材质目标，请重新从材质 Inspector 打开选择器。");

                int applied = 0;
                for (int i = 0; i < _targetObjects.Length; i++)
                {
                    var material = _targetObjects[i] as Material;
                    if (material == null || !material.HasProperty(_materialPropertyName))
                        continue;
                    Undo.RegisterCompleteObjectUndo(material, "EAGLE 纹理选择");
                    material.SetTexture(_materialPropertyName, texture);
                    EditorUtility.SetDirty(material);
                    applied++;
                }
                if (applied == 0)
                {
                    throw new EagleApiException(
                        "所选材质已经没有纹理属性 “" + _materialPropertyName + "”。请重新从材质 Inspector 打开选择器。");
                }
                return;
            }

            if (_targetObjects == null || _targetObjects.Length == 0 ||
                string.IsNullOrEmpty(_targetPropertyPath))
            {
                throw new EagleApiException("没有可写入的纹理字段目标，请重新从纹理字段打开选择器。");
            }

            var serializedObject = new SerializedObject(_targetObjects);
            serializedObject.Update();
            SerializedProperty property = serializedObject.FindProperty(_targetPropertyPath);
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            {
                throw new EagleApiException(
                    "目标纹理字段已不存在：" + (_targetLabel ?? _targetPropertyPath) +
                    "。请重新从纹理字段打开选择器。");
            }

            Undo.RegisterCompleteObjectUndo(_targetObjects, "EAGLE 纹理选择");
            property.objectReferenceValue = texture;
            serializedObject.ApplyModifiedProperties();
            for (int i = 0; i < _targetObjects.Length; i++)
                EditorUtility.SetDirty(_targetObjects[i]);
        }

        private void SetStatus(string text)
        {
            _statusText = text;
            _statusUntil = EditorApplication.timeSinceStartup + 8.0;
            Repaint();
        }

        private static string ToProjectFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
