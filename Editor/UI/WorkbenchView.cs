using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// The UI Toolkit workbench. This class only presents controller state and
    /// forwards user intent to the session controller; it contains no EAGLE or
    /// asset-write logic.
    /// </summary>
    internal sealed class WorkbenchView : IDisposable
    {
        private enum LayoutMode
        {
            Wide = 0,
            Medium = 1,
            Narrow = 2
        }

        private enum GridOverlayAction
        {
            None = 0,
            Retry = 1,
            Refresh = 2,
            ClearFilters = 3,
            ViewAllFolders = 4
        }

        private readonly PickerSessionController _controller;
        private readonly VisualElement _root;
        private readonly VisualElement _gridHost;
        private readonly VisualElement _categoryRail;
        private readonly VisualElement _inspectionRail;
        private readonly VisualElement _categoryTreeHost;
        private readonly VisualElement _recentHost;
        private readonly VisualElement _breadcrumbHost;
        private readonly VisualElement _targetObjectsHost;
        private readonly VisualElement _receiptCard;
        private readonly VisualElement _noticeHost;
        private readonly VisualElement _gridStateOverlay;
        private readonly VisualElement _leftSplitter;
        private readonly VisualElement _rightSplitter;
        private readonly ScrollView _categoryScroll;
        private readonly TextField _searchField;
        private readonly Button _refreshButton;
        private readonly Button _formatButton;
        private readonly Button _sortButton;
        private readonly Button _viewButton;
        private readonly Button _moreButton;
        private readonly Button _categoryToggleButton;
        private readonly Button _densityCompactButton;
        private readonly Button _densityComfortableButton;
        private readonly Button _densityLargeButton;
        private readonly Button _statePrimaryButton;
        private readonly Button _stateSecondaryButton;
        private readonly Button _applyButton;
        private readonly Button _compactApplyButton;
        private readonly Button _importFolderButton;
        private readonly Button _importFolderCompactButton;
        private readonly Button _clearTargetButton;
        private readonly Button _receiptPathButton;
        private readonly Button _reconcileButton;
        private readonly Button _statusActionButton;
        private readonly Label _gridSummary;
        private readonly Label _gridCount;
        private readonly Label _gridFilter;
        private readonly Label _gridFooter;
        private readonly Label _stateTitle;
        private readonly Label _stateDetail;
        private readonly Label _itemName;
        private readonly Label _itemMeta;
        private readonly Label _itemFolder;
        private readonly Label _itemId;
        private readonly Label _itemAnnotation;
        private readonly Label _detailsNotice;
        private readonly Label _targetTitle;
        private readonly Label _targetSummary;
        private readonly Label _targetDetail;
        private readonly Label _pendingSummary;
        private readonly Label _applyHint;
        private readonly Label _receiptTitle;
        private readonly Label _receiptDetail;
        private readonly Label _compactTarget;
        private readonly Label _compactPending;
        private readonly Label _connectionLabel;
        private readonly Label _libraryLabel;
        private readonly Label _statusMessage;
        private readonly Label _thumbProgress;
        private readonly VisualElement _connectionDot;
        private readonly GridWallView _grid;
        private readonly PreviewPanelView _preview;
        private readonly TagEditorPanel _tags;

        private LayoutMode _layoutMode = LayoutMode.Wide;
        private bool _layoutInitialized;
        private float _rootWidth = 1280f;
        private bool _drawerOpen;
        private bool _detailsOpen;
        private GridOverlayAction _statePrimaryAction;
        private GridOverlayAction _stateSecondaryAction;
        private string _categoryTreeStamp = string.Empty;
        private string _targetObjectsStamp = string.Empty;
        private float _categoryScrollY;
        private int _dragSide;
        private float _dragStartX;
        private float _dragStartWidth;
        private bool _refreshing;
        private bool _disposed;

        public WorkbenchView(PickerSessionController controller, VisualElement documentRoot)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            if (documentRoot == null)
                throw new ArgumentNullException(nameof(documentRoot));
            _root = documentRoot.Q<VisualElement>("workbench-root");
            if (_root == null)
                throw new InvalidOperationException("工作台 UXML 缺少 workbench-root。");

            _gridHost = Required<VisualElement>("grid-list-host");
            _categoryRail = Required<VisualElement>("category-rail");
            _inspectionRail = Required<VisualElement>("inspection-rail");
            _categoryTreeHost = Required<VisualElement>("category-tree-host");
            _recentHost = Required<VisualElement>("recent-categories-host");
            _breadcrumbHost = Required<VisualElement>("breadcrumb-host");
            _targetObjectsHost = Required<VisualElement>("target-objects-foldout-host");
            _receiptCard = Required<VisualElement>("receipt-card");
            _noticeHost = Required<VisualElement>("notice-bar-host");
            _gridStateOverlay = Required<VisualElement>("grid-state-overlay");
            _leftSplitter = Required<VisualElement>("left-splitter");
            _rightSplitter = Required<VisualElement>("right-splitter");
            _categoryScroll = Required<ScrollView>("category-scroll");
            _searchField = Required<TextField>("search-field");
            _refreshButton = Required<Button>("refresh-button");
            _formatButton = Required<Button>("format-button");
            _sortButton = Required<Button>("sort-button");
            _viewButton = Required<Button>("view-button");
            _moreButton = Required<Button>("toolbar-more-button");
            _categoryToggleButton = Required<Button>("category-toggle-button");
            _densityCompactButton = Required<Button>("density-compact-button");
            _densityComfortableButton = Required<Button>("density-comfortable-button");
            _densityLargeButton = Required<Button>("density-large-button");
            _statePrimaryButton = Required<Button>("grid-state-primary-button");
            _stateSecondaryButton = Required<Button>("grid-state-secondary-button");
            _applyButton = Required<Button>("apply-button");
            _compactApplyButton = Required<Button>("compact-apply-button");
            _importFolderButton = Required<Button>("import-folder-button");
            _importFolderCompactButton = Required<Button>("import-folder-compact-button");
            _clearTargetButton = new Button(() => _controller.ClearTarget());
            _clearTargetButton.text = "清除目标 · 改为仅浏览";
            _clearTargetButton.tooltip = "解除本次目标会话；尚未提交的旧请求不会写入新目标，已导入文件保留。";
            _clearTargetButton.AddToClassList("btn");
            _clearTargetButton.AddToClassList("btn-quiet");
            _clearTargetButton.AddToClassList("btn-small");
            _clearTargetButton.AddToClassList("target-clear-button");
            _clearTargetButton.AddToClassList("is-hidden");
            VisualElement targetHostParent = _targetObjectsHost.parent;
            if (targetHostParent != null)
                targetHostParent.Insert(targetHostParent.IndexOf(_targetObjectsHost) + 1, _clearTargetButton);
            _receiptPathButton = Required<Button>("receipt-path-button");
            _reconcileButton = Required<Button>("reconcile-button");
            _statusActionButton = Required<Button>("status-action-button");
            _gridSummary = Required<Label>("grid-summary-label");
            _gridCount = Required<Label>("grid-count-label");
            _gridFilter = Required<Label>("grid-filter-label");
            _gridFooter = Required<Label>("grid-footer-label");
            _stateTitle = Required<Label>("grid-state-title");
            _stateDetail = Required<Label>("grid-state-detail");
            _itemName = Required<Label>("item-name-label");
            _itemMeta = Required<Label>("item-meta-label");
            _itemFolder = Required<Label>("item-folder-label");
            _itemId = Required<Label>("item-id-label");
            _itemAnnotation = Required<Label>("item-annotation-label");
            _detailsNotice = Required<Label>("details-notice-label");
            _targetTitle = Required<Label>("target-title-label");
            _targetSummary = Required<Label>("target-summary-label");
            _targetDetail = Required<Label>("target-detail-label");
            _pendingSummary = Required<Label>("pending-summary-label");
            _applyHint = Required<Label>("apply-hint-label");
            _receiptTitle = Required<Label>("receipt-title-label");
            _receiptDetail = Required<Label>("receipt-detail-label");
            _compactTarget = Required<Label>("compact-target-label");
            _compactPending = Required<Label>("compact-pending-label");
            _connectionLabel = Required<Label>("connection-label");
            _libraryLabel = Required<Label>("library-label");
            _statusMessage = Required<Label>("status-message-label");
            _thumbProgress = Required<Label>("thumbnail-progress-label");
            _connectionDot = Required<VisualElement>("connection-dot");

            ApplyTheme();
            WireStaticControls();
            _preview = new PreviewPanelView(_controller, _root);
            _tags = new TagEditorPanel(_controller, Required<VisualElement>("tag-section-host"));
            _grid = new GridWallView(_gridHost, _controller, () => _preview.OpenFocusOverlay(false));
            WireDynamicControls();

            float width = _root.resolvedStyle.width;
            if (!float.IsNaN(width) && width > 0f)
            {
                _rootWidth = width;
                _layoutMode = ComputeLayout(width);
            }
            _layoutInitialized = true;
            ApplyLayoutClasses();
            ApplyRailWidths();
            _controller.Changed += RefreshAll;
            _controller.Thumbnails.ProgressChanged += UpdateThumbProgressLabel;
            _root.RegisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);
            _root.RegisterCallback<KeyDownEvent>(OnRootKeyDown, TrickleDown.TrickleDown);
            EditorApplication.update += OnEditorUpdate;
            RefreshAll();
        }

        private T Required<T>(string name) where T : VisualElement
        {
            T element = _root.Q<T>(name);
            if (element == null)
                throw new InvalidOperationException("工作台 UXML 缺少必需元素：" + name);
            return element;
        }

        private void ApplyTheme()
        {
            bool dark = EditorGUIUtility.isProSkin;
            _root.RemoveFromClassList("theme-dark");
            _root.RemoveFromClassList("theme-light");
            _root.AddToClassList(dark ? "theme-dark" : "theme-light");
        }

        private void WireStaticControls()
        {
            _searchField.RegisterValueChangedCallback(evt => _controller.SetSearchText(evt.newValue));
            _searchField.RegisterCallback<KeyDownEvent>(OnSearchKeyDown);
            _refreshButton.clicked += () => { _ = _controller.RefreshCatalogAsync(); };
            _formatButton.clicked += ShowFormatMenu;
            _sortButton.clicked += ShowSortMenu;
            _viewButton.clicked += ShowViewMenu;
            _moreButton.clicked += ShowViewMenu;
            _categoryToggleButton.clicked += ToggleCategoryDrawer;
            Required<VisualElement>("drawer-scrim").RegisterCallback<ClickEvent>(evt =>
            {
                if (!_drawerOpen)
                    return;
                _drawerOpen = false;
                ApplyLayoutClasses();
                RefreshAll();
            });
            _densityCompactButton.clicked += () => _controller.SetDensity(PickerDensityScale.MinIndex);
            _densityComfortableButton.clicked += () => _controller.SetDensity(PickerDensityScale.DefaultIndex);
            _densityLargeButton.clicked += () => _controller.SetDensity(PickerDensityScale.MaxIndex);
            Required<Button>("narrow-back-button").clicked += CloseDetails;
        }

        private void WireDynamicControls()
        {
            _statePrimaryButton.clicked += () => RunGridOverlayAction(_statePrimaryAction);
            _stateSecondaryButton.clicked += () => RunGridOverlayAction(_stateSecondaryAction);
            _applyButton.clicked += () => { _ = _controller.ApplySelectedAsync(); };
            _compactApplyButton.clicked += () => { _ = _controller.ApplySelectedAsync(); };
            _importFolderButton.clicked += _controller.ChooseImportFolder;
            _importFolderCompactButton.clicked += _controller.ChooseImportFolder;
            _receiptPathButton.clicked += _controller.PingReceiptAsset;
            _reconcileButton.clicked += _controller.ReconcileLastOperation;
            _statusActionButton.clicked += OnStatusAction;

            _leftSplitter.RegisterCallback<PointerDownEvent>(evt => OnSplitterDown(evt, 1));
            _rightSplitter.RegisterCallback<PointerDownEvent>(evt => OnSplitterDown(evt, 2));
            _leftSplitter.RegisterCallback<PointerMoveEvent>(OnSplitterMove);
            _rightSplitter.RegisterCallback<PointerMoveEvent>(OnSplitterMove);
            _leftSplitter.RegisterCallback<PointerUpEvent>(OnSplitterUp);
            _rightSplitter.RegisterCallback<PointerUpEvent>(OnSplitterUp);
            _leftSplitter.RegisterCallback<PointerCancelEvent>(OnSplitterCancel);
            _rightSplitter.RegisterCallback<PointerCancelEvent>(OnSplitterCancel);
            _leftSplitter.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.clickCount >= 2)
                    _controller.ResetLeftRailWidth();
            });
            _rightSplitter.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.clickCount >= 2)
                    _controller.ResetRightRailWidth();
            });
        }

        private void OnEditorUpdate()
        {
            if (_disposed)
                return;
            _grid.Tick();
        }

        private void OnSearchKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _controller.CommitSearchNow();
            }
        }

        private void OnRootKeyDown(KeyDownEvent evt)
        {
            if (_disposed)
                return;
            bool control = evt.ctrlKey || evt.commandKey;
            if (control && evt.keyCode == KeyCode.F)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _searchField.Focus();
                _searchField.SelectAll();
                return;
            }
            if (control && evt.keyCode == KeyCode.R)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _ = _controller.RefreshCatalogAsync();
                return;
            }
            if (evt.keyCode != KeyCode.Escape)
                return;
            if (_preview.IsFocusOverlayOpen)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _preview.CloseFocusOverlay();
            }
            else if (_drawerOpen)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _drawerOpen = false;
                ApplyLayoutClasses();
                RefreshAll();
            }
            else if (_layoutMode == LayoutMode.Narrow && _detailsOpen)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                CloseDetails();
            }
            // A tag draft is deliberately never discarded by a single Escape.
        }

        private void OnRootGeometryChanged(GeometryChangedEvent evt)
        {
            if (_disposed)
                return;
            float width = evt.newRect.width;
            if (width <= 0f)
                return;
            _rootWidth = width;
            LayoutMode next = ComputeLayout(width);
            if (!_layoutInitialized || next != _layoutMode)
            {
                _layoutInitialized = true;
                _layoutMode = next;
                _drawerOpen = false;
                if (_layoutMode != LayoutMode.Narrow)
                    _detailsOpen = false;
                ApplyLayoutClasses();
                ApplyRailWidths();
                RefreshAll();
                _grid.Tick();
            }
        }

        private static LayoutMode ComputeLayout(float width)
        {
            if (width >= 1180f)
                return LayoutMode.Wide;
            if (width >= 900f)
                return LayoutMode.Medium;
            return LayoutMode.Narrow;
        }

        private void ApplyLayoutClasses()
        {
            _root.RemoveFromClassList("layout-wide");
            _root.RemoveFromClassList("layout-medium");
            _root.RemoveFromClassList("layout-narrow");
            _root.AddToClassList(
                _layoutMode == LayoutMode.Wide ? "layout-wide" :
                _layoutMode == LayoutMode.Medium ? "layout-medium" : "layout-narrow");
            _root.EnableInClassList("drawer-open", _drawerOpen && _layoutMode != LayoutMode.Wide);
            _root.EnableInClassList("details-open", _detailsOpen && _layoutMode == LayoutMode.Narrow);
            if (_layoutMode == LayoutMode.Narrow)
            {
                _viewButton.AddToClassList("is-hidden");
                _moreButton.RemoveFromClassList("is-hidden");
            }
            else
            {
                _viewButton.RemoveFromClassList("is-hidden");
                _moreButton.AddToClassList("is-hidden");
            }
            if (_layoutMode != LayoutMode.Wide)
            {
                _leftSplitter.RemoveFromClassList("is-dragging");
                _rightSplitter.RemoveFromClassList("is-dragging");
                _dragSide = 0;
            }
        }

        private void ApplyRailWidths()
        {
            if (_layoutMode == LayoutMode.Wide)
            {
                _categoryRail.style.width = _controller.LeftRailWidth;
                _inspectionRail.style.width = _controller.RightRailWidth;
            }
            else
            {
                _categoryRail.style.width = StyleKeyword.Null;
                _inspectionRail.style.width = StyleKeyword.Null;
            }
        }

        private void ToggleCategoryDrawer()
        {
            if (_layoutMode == LayoutMode.Wide)
                return;
            _drawerOpen = !_drawerOpen;
            ApplyLayoutClasses();
            RefreshAll();
        }

        private void SelectFolderFromUi(string folderId)
        {
            if (_layoutMode != LayoutMode.Wide)
            {
                _drawerOpen = false;
                ApplyLayoutClasses();
            }
            _controller.SelectFolder(folderId);
        }

        private void OpenDetails()
        {
            if (_layoutMode != LayoutMode.Narrow)
                return;
            _detailsOpen = true;
            ApplyLayoutClasses();
            RefreshAll();
        }

        private void CloseDetails()
        {
            if (!_detailsOpen)
                return;
            _detailsOpen = false;
            ApplyLayoutClasses();
            RefreshAll();
        }

        private void OnStatusAction()
        {
            if (_layoutMode != LayoutMode.Narrow)
                return;
            if (_detailsOpen)
                CloseDetails();
            else
                OpenDetails();
        }

        private void OnSplitterDown(PointerDownEvent evt, int side)
        {
            if (_layoutMode != LayoutMode.Wide || evt.button != 0)
                return;
            _dragSide = side;
            _dragStartX = evt.position.x;
            _dragStartWidth = side == 1 ? _controller.LeftRailWidth : _controller.RightRailWidth;
            VisualElement target = side == 1 ? _leftSplitter : _rightSplitter;
            target.AddToClassList("is-dragging");
            target.CapturePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnSplitterMove(PointerMoveEvent evt)
        {
            if (_dragSide == 0)
                return;
            float delta = evt.position.x - _dragStartX;
            if (_dragSide == 1)
                _controller.SetLeftRailWidth(_dragStartWidth + delta);
            else
                _controller.SetRightRailWidth(_dragStartWidth - delta);
            evt.StopPropagation();
        }

        private void OnSplitterUp(PointerUpEvent evt)
        {
            if (_dragSide == 0)
                return;
            FinishSplitterDrag(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnSplitterCancel(PointerCancelEvent evt)
        {
            if (_dragSide == 0)
                return;
            FinishSplitterDrag(evt.pointerId);
        }

        private void FinishSplitterDrag(int pointerId)
        {
            VisualElement left = _leftSplitter;
            VisualElement right = _rightSplitter;
            if (left.HasPointerCapture(pointerId))
                left.ReleasePointer(pointerId);
            if (right.HasPointerCapture(pointerId))
                right.ReleasePointer(pointerId);
            left.RemoveFromClassList("is-dragging");
            right.RemoveFromClassList("is-dragging");
            _dragSide = 0;
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (_disposed || _refreshing)
                return;
            if (_dragSide != 0)
            {
                ApplyRailWidths();
                return;
            }
            _refreshing = true;
            try
            {
                ApplyRailWidths();
                RefreshToolbar();
                RefreshCategoryTree();
                RefreshGridHeaderAndStates();
                RefreshInspector();
                _grid.RefreshFromController();
                _preview.Refresh();
                _tags.Refresh();
                RefreshApplyZone();
                RefreshStatusBar();
                RefreshNoticeBar();
            }
            finally
            {
                _refreshing = false;
            }
        }

        private void RefreshToolbar()
        {
            if (!string.Equals(_searchField.value ?? string.Empty, _controller.SearchText ?? string.Empty,
                    StringComparison.Ordinal))
                _searchField.SetValueWithoutNotify(_controller.SearchText ?? string.Empty);
            _refreshButton.text = _controller.IsCatalogLoading ? "刷新中…" : "刷新";
            _refreshButton.SetEnabled(!_controller.IsCatalogLoading);
            _formatButton.text = string.IsNullOrEmpty(_controller.ExtensionFilter)
                ? "格式 · 全部" : "格式 · " + _controller.ExtensionFilter.ToUpperInvariant();
            _sortButton.text = "排序 · " + SortShortLabel(_controller.SortMode);
            _viewButton.SetEnabled(true);
            _moreButton.SetEnabled(true);
            _formatButton.SetEnabled(_controller.Snapshot != null);
            _sortButton.SetEnabled(_controller.Snapshot != null);
            _viewButton.EnableInClassList("is-hidden", _layoutMode == LayoutMode.Narrow);
            _moreButton.EnableInClassList("is-hidden", _layoutMode != LayoutMode.Narrow);
            _densityCompactButton.EnableInClassList("is-selected", _controller.Density == PickerDensityScale.MinIndex);
            _densityComfortableButton.EnableInClassList("is-selected", _controller.Density == PickerDensityScale.DefaultIndex);
            _densityLargeButton.EnableInClassList("is-selected", _controller.Density == PickerDensityScale.MaxIndex);
        }

        private static string SortShortLabel(CatalogSortMode mode)
        {
            switch (mode)
            {
                case CatalogSortMode.Name: return "名称";
                case CatalogSortMode.Modified: return "最近修改";
                case CatalogSortMode.Resolution: return "分辨率";
                case CatalogSortMode.Size: return "大小";
                default: return "相关度 / 最新";
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 0)
                bytes = 0;
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024L * 1024L)
                return (bytes / 1024f).ToString("0.#") + " KB";
            return (bytes / (1024f * 1024f)).ToString("0.##") + " MB";
        }

        private void ShowFormatMenu()
        {
            if (_controller.Snapshot == null)
                return;
            var menu = new GenericMenu();
            string current = _controller.ExtensionFilter ?? string.Empty;
            menu.AddItem(new GUIContent("全部可导入（" + _controller.Snapshot.ImportableCount.ToString("N0") + "）"),
                current.Length == 0, () => _controller.SetExtensionFilter(string.Empty));
            for (int i = 0; i < _controller.Snapshot.Extensions.Count; i++)
            {
                string ext = _controller.Snapshot.Extensions[i];
                menu.AddItem(
                    new GUIContent(ext.ToUpperInvariant() + "（" +
                                   _controller.Snapshot.ExtensionCounts[ext].ToString("N0") + "）"),
                    string.Equals(ext, current, StringComparison.Ordinal),
                    () => _controller.SetExtensionFilter(ext));
            }
            menu.ShowAsContext();
        }

        private void ShowSortMenu()
        {
            var menu = new GenericMenu();
            string[] labels = { "相关度 / 最新", "名称", "最近修改", "分辨率", "文件大小" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                menu.AddItem(new GUIContent(labels[i]),
                    (int)_controller.SortMode == i,
                    () => _controller.SetSortMode((CatalogSortMode)index));
            }
            menu.ShowAsContext();
        }

        private void ShowViewMenu()
        {
            var menu = new GenericMenu();
            PickerPreferencesData prefs = _controller.Preferences;
            for (int i = 0; i < PickerDensityScale.Count; i++)
            {
                int index = i;
                menu.AddItem(new GUIContent("密度 / " + PickerDensityScale.MenuLabel(i)),
                    prefs.density == i, () => _controller.SetDensity(index));
            }
            string[] channelLabels = { "RGB", "R", "G", "B", "A", "明度灰度" };
            for (int i = 0; i < channelLabels.Length; i++)
            {
                int index = i;
                menu.AddItem(new GUIContent("预览通道 / " + channelLabels[i]),
                    prefs.previewChannel == i,
                    () => _controller.SetPreviewChannel((PreviewChannel)index));
            }
            string[] backgroundLabels = { "棋盘", "深色", "中性灰", "浅色" };
            for (int i = 0; i < backgroundLabels.Length; i++)
            {
                int index = i;
                menu.AddItem(new GUIContent("预览底色 / " + backgroundLabels[i]),
                    prefs.previewBackground == i,
                    () => _controller.SetPreviewBackground((PreviewBackground)index));
            }
            menu.AddItem(new GUIContent("透明合成 / 开"), prefs.showTransparency,
                () => _controller.SetShowTransparency(true));
            menu.AddItem(new GUIContent("透明合成 / 关"), !prefs.showTransparency,
                () => _controller.SetShowTransparency(false));
            menu.AddItem(new GUIContent("对比同步缩放 / 开"), prefs.syncCompareZoom,
                () => _controller.SetSyncCompareZoom(true));
            menu.AddItem(new GUIContent("对比同步缩放 / 关"), !prefs.syncCompareZoom,
                () => _controller.SetSyncCompareZoom(false));
            menu.AddItem(new GUIContent("对比模式 / 开"), prefs.compareMode,
                () => _controller.SetCompareMode(true));
            menu.AddItem(new GUIContent("对比模式 / 关"), !prefs.compareMode,
                () => _controller.SetCompareMode(false));
            menu.AddItem(new GUIContent("分栏 / 重置左栏宽度"), false, _controller.ResetLeftRailWidth);
            menu.AddItem(new GUIContent("分栏 / 重置右栏宽度"), false, _controller.ResetRightRailWidth);
            menu.AddItem(new GUIContent("重置全部视图偏好"), false, _controller.ResetAllViewPreferences);
            menu.ShowAsContext();
        }

        private void RefreshCategoryTree()
        {
            CatalogSnapshot snapshot = _controller.Snapshot;
            if (snapshot == null)
            {
                _categoryTreeHost.Clear();
                var loading = new Label(_controller.IsCatalogLoading ? "正在读取素材库…" : "尚未连接 EAGLE。");
                loading.AddToClassList("placeholder-note");
                _categoryTreeHost.Add(loading);
                _recentHost.Clear();
                _recentHost.AddToClassList("is-hidden");
                _categoryTreeStamp = string.Empty;
                return;
            }
            string stamp = snapshot.LibraryKey + "|" + _controller.ResultVersion + "|" +
                           _controller.FolderId + "|" + string.Join(",", _controller.ExpandedFolderIds) + "|" +
                           string.Join(",", _controller.RecentFolderIds);
            if (stamp == _categoryTreeStamp)
                return;
            _categoryTreeStamp = stamp;
            _categoryScrollY = _categoryScroll.scrollOffset.y;
            _categoryTreeHost.Clear();
            _categoryTreeHost.Add(MakeCategoryRow(null, "全部文件夹", 0, false,
                _controller.GetFolderCount(null)));
            for (int i = 0; i < snapshot.FolderRoots.Count; i++)
                AddCategoryBranch(snapshot.FolderRoots[i]);
            BuildRecentCategories(snapshot);
            if (_categoryScrollY > 0.5f)
            {
                float restoreY = _categoryScrollY;
                _categoryScroll.schedule.Execute(() =>
                {
                    if (!_disposed)
                        _categoryScroll.scrollOffset = new Vector2(0f, restoreY);
                }).StartingIn(0);
            }
        }

        private void AddCategoryBranch(CatalogFolderNode node)
        {
            if (node == null)
                return;
            _categoryTreeHost.Add(MakeCategoryRow(node, node.Name, node.Depth, node.HasChildren,
                _controller.GetFolderCount(node.Id)));
            if (!node.HasChildren || !_controller.IsFolderExpanded(node.Id))
                return;
            for (int i = 0; i < node.Children.Count; i++)
                AddCategoryBranch(node.Children[i]);
        }

        private VisualElement MakeCategoryRow(
            CatalogFolderNode node, string name, int depth, bool hasChildren, int count)
        {
            string id = node != null ? node.Id : string.Empty;
            bool selected = string.Equals(_controller.FolderId ?? string.Empty, id, StringComparison.Ordinal);
            var row = new VisualElement();
            row.AddToClassList("category-row");
            if (depth > 0)
                row.AddToClassList("category-row-depth-" + Mathf.Min(3, depth));
            if (selected)
                row.AddToClassList("is-selected");
            row.focusable = true;
            row.tabIndex = 0;
            row.tooltip = node != null ? node.Path : "当前搜索、格式条件下全部可导入素材";

            var caret = new Label(hasChildren
                ? (_controller.IsFolderExpanded(id) ? "▾" : "▸") : "·");
            caret.AddToClassList("category-row-caret");
            if (hasChildren)
            {
                caret.tooltip = "展开或折叠子分类";
                caret.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    _controller.ToggleFolderExpanded(id);
                });
            }
            var label = new Label(name ?? string.Empty);
            label.AddToClassList("category-row-label");
            var countLabel = new Label(count.ToString("N0"));
            countLabel.AddToClassList("category-row-count");
            row.Add(caret);
            row.Add(label);
            row.Add(countLabel);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button == 0)
                {
                    SelectFolderFromUi(id);
                    evt.StopPropagation();
                }
            });
            row.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (!ReferenceEquals(evt.target, row))
                    return;
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.Space)
                {
                    evt.StopPropagation();
                    evt.PreventDefault();
                    SelectFolderFromUi(id);
                }
                else if (hasChildren && (evt.keyCode == KeyCode.RightArrow || evt.keyCode == KeyCode.LeftArrow))
                {
                    evt.StopPropagation();
                    evt.PreventDefault();
                    bool expanded = _controller.IsFolderExpanded(id);
                    if ((evt.keyCode == KeyCode.RightArrow) != expanded)
                        _controller.ToggleFolderExpanded(id);
                }
            });
            return row;
        }

        private void BuildRecentCategories(CatalogSnapshot snapshot)
        {
            _recentHost.Clear();
            List<string> valid = new List<string>();
            for (int i = 0; i < _controller.RecentFolderIds.Count; i++)
            {
                string id = _controller.RecentFolderIds[i];
                if (snapshot.TryGetFolder(id, out _))
                    valid.Add(id);
            }
            if (valid.Count == 0)
            {
                _recentHost.AddToClassList("is-hidden");
                return;
            }
            _recentHost.RemoveFromClassList("is-hidden");
            var title = new Label("最近使用");
            title.AddToClassList("mini-label");
            _recentHost.Add(title);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < valid.Count; i++)
            {
                string id = valid[i];
                CatalogFolderNode node = snapshot.FindFolder(id);
                var button = new Button(() => SelectFolderFromUi(id));
                button.text = node != null ? node.Name : id;
                button.tooltip = node != null ? node.Path : id;
                button.AddToClassList("btn");
                button.AddToClassList("btn-quiet");
                button.AddToClassList("btn-small");
                row.Add(button);
            }
            _recentHost.Add(row);
        }

        private void RefreshGridHeaderAndStates()
        {
            CatalogSnapshot snapshot = _controller.Snapshot;
            CatalogQueryResult result = _controller.Result;
            BuildBreadcrumb(snapshot);
            if (snapshot == null)
            {
                _gridSummary.text = "尚未读取素材";
                _gridCount.text = _controller.IsCatalogLoading ? "正在连接素材库…" : "未连接";
            }
            else
            {
                _gridSummary.text = "当前匹配 " + (result != null ? result.TotalCount.ToString("N0") : "0") +
                                    " · 全库可导入 " + snapshot.ImportableCount.ToString("N0") +
                                    " · 目录条目 " + snapshot.TotalCount.ToString("N0");
                _gridCount.text = _controller.IsQuerying ? "正在更新结果…" :
                    result != null ? "当前范围 " + result.TotalCount.ToString("N0") + " 项" : "尚无结果";
            }
            _gridFooter.text = _controller.IsEditingTags
                ? "标签编辑中 · 先保存或取消标签，再导入或应用"
                : "方向键移动 · Enter 应用 · Space 大预览 · Ctrl+F 搜索";
            string filterText = BuildFilterSummary();
            _gridFilter.text = filterText;
            _gridFilter.EnableInClassList("is-hidden", string.IsNullOrEmpty(filterText));

            _statePrimaryAction = GridOverlayAction.None;
            _stateSecondaryAction = GridOverlayAction.None;
            _stateSecondaryButton.AddToClassList("is-hidden");
            bool showOverlay = false;
            if (snapshot == null)
            {
                showOverlay = true;
                _statePrimaryButton.text = "重试连接";
                _statePrimaryButton.SetEnabled(!_controller.IsCatalogLoading);
                _statePrimaryAction = GridOverlayAction.Retry;
                if (_controller.IsCatalogLoading || _controller.ConnectionState == PickerConnectionState.Connecting)
                {
                    _stateTitle.text = "正在连接 EAGLE";
                    _stateDetail.text = "读取本地素材库后即可搜索、预览并导入纹理。";
                }
                else
                {
                    _stateTitle.text = "无法连接 EAGLE";
                    _stateDetail.text = string.IsNullOrEmpty(_controller.ConnectionError)
                        ? "请确认 Eagle 已启动、已打开素材库，并允许本地 API 访问。"
                        : _controller.ConnectionError;
                }
            }
            else if (snapshot.TotalCount == 0 && _controller.ConnectionState != PickerConnectionState.Offline)
            {
                showOverlay = true;
                _stateTitle.text = "已连接，素材库为空";
                _stateDetail.text = "已连接 EAGLE 素材库 “" + snapshot.LibraryName +
                                    "”，但其中没有活动素材。请先在 Eagle 添加素材，再点击刷新。";
                _statePrimaryButton.text = "刷新素材库";
                _statePrimaryButton.SetEnabled(!_controller.IsCatalogLoading);
                _statePrimaryAction = GridOverlayAction.Refresh;
            }
            else if (result != null && result.TotalCount == 0)
            {
                showOverlay = true;
                _stateTitle.text = "没有匹配的纹理";
                _stateDetail.text = BuildZeroResultDetail(snapshot);
                bool hasFilters = !string.IsNullOrEmpty(_controller.FolderId) ||
                                  !string.IsNullOrEmpty(_controller.ExtensionFilter) ||
                                  !string.IsNullOrEmpty(_controller.AppliedSearch);
                if (hasFilters)
                {
                    _statePrimaryButton.text = "清除筛选并查看全部可导入";
                    _statePrimaryButton.SetEnabled(true);
                    _statePrimaryAction = GridOverlayAction.ClearFilters;
                    if (!string.IsNullOrEmpty(_controller.FolderId) &&
                        (!string.IsNullOrEmpty(_controller.AppliedSearch) ||
                         !string.IsNullOrEmpty(_controller.ExtensionFilter)))
                    {
                        _stateSecondaryButton.text = "保留关键词和格式，查看全部文件夹";
                        _stateSecondaryButton.SetEnabled(true);
                        _stateSecondaryButton.RemoveFromClassList("is-hidden");
                        _stateSecondaryAction = GridOverlayAction.ViewAllFolders;
                    }
                }
                else
                {
                    _statePrimaryButton.text = "刷新素材库";
                    _statePrimaryButton.SetEnabled(!_controller.IsCatalogLoading);
                    _statePrimaryAction = GridOverlayAction.Refresh;
                }
            }
            _gridStateOverlay.EnableInClassList("is-hidden", !showOverlay);
        }

        private string BuildFilterSummary()
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(_controller.ExtensionFilter))
                parts.Add("格式 " + _controller.ExtensionFilter.ToUpperInvariant());
            if (!string.IsNullOrEmpty(_controller.AppliedSearch))
                parts.Add("关键词 “" + _controller.AppliedSearch + "”");
            if (parts.Count == 0)
                return string.Empty;
            return "筛选：" + string.Join(" · ", parts.ToArray());
        }

        private string BuildZeroResultDetail(CatalogSnapshot snapshot)
        {
            string folder = string.IsNullOrEmpty(_controller.FolderId)
                ? "全部文件夹"
                : snapshot.GetFolderPath(_controller.FolderId);
            if (string.IsNullOrEmpty(folder))
                folder = "全部文件夹";
            var parts = new List<string> { "范围：" + folder };
            if (!string.IsNullOrEmpty(_controller.AppliedSearch))
                parts.Add("关键词：“" + _controller.AppliedSearch + "”");
            if (!string.IsNullOrEmpty(_controller.ExtensionFilter))
                parts.Add("格式：" + _controller.ExtensionFilter.ToUpperInvariant());
            return string.Join(" · ", parts.ToArray()) + "。当前条件下没有结果。可清除筛选，或放开目录范围。";
        }

        private void BuildBreadcrumb(CatalogSnapshot snapshot)
        {
            _breadcrumbHost.Clear();
            var all = new Button(() => SelectFolderFromUi(string.Empty));
            all.text = "全部文件夹";
            all.AddToClassList("breadcrumb-button");
            _breadcrumbHost.Add(all);
            if (snapshot == null)
                return;
            CatalogFolderNode node = snapshot.FindFolder(_controller.FolderId);
            if (node == null)
                return;
            var chain = new List<CatalogFolderNode>();
            for (CatalogFolderNode current = node; current != null; current = current.Parent)
                chain.Add(current);
            chain.Reverse();
            for (int i = 0; i < chain.Count; i++)
            {
                CatalogFolderNode current = chain[i];
                var separator = new Label("›");
                separator.AddToClassList("breadcrumb-separator");
                _breadcrumbHost.Add(separator);
                var part = new Button(() => SelectFolderFromUi(current.Id));
                part.text = current.Name;
                part.tooltip = current.Path;
                part.AddToClassList("breadcrumb-button");
                if (i == chain.Count - 1)
                    part.AddToClassList("is-selected");
                _breadcrumbHost.Add(part);
            }
        }

        private void RunGridOverlayAction(GridOverlayAction action)
        {
            switch (action)
            {
                case GridOverlayAction.Retry:
                case GridOverlayAction.Refresh:
                    _ = _controller.RefreshCatalogAsync();
                    break;
                case GridOverlayAction.ClearFilters:
                    _controller.ClearAllQueryFilters();
                    break;
                case GridOverlayAction.ViewAllFolders:
                    _controller.SelectFolder(string.Empty);
                    break;
            }
        }

        private void RefreshInspector()
        {
            EagleItem item = _controller.SelectedItem;
            if (item == null)
            {
                _itemName.text = "未选择素材";
                _itemMeta.text = "从中间网格选择一项，查看尺寸、格式与来源。";
                _itemFolder.text = "—";
                _itemId.text = "—";
                _itemAnnotation.text = "暂无备注";
            }
            else
            {
                _itemName.text = string.IsNullOrEmpty(item.name) ? "（未命名）" : item.name;
                _itemName.tooltip = item.name ?? string.Empty;
                _itemMeta.text = (item.ext ?? string.Empty).ToUpperInvariant() +
                                 " · " + item.width + "×" + item.height +
                                 " · " + FormatSize(item.size);
                _itemFolder.text = BuildItemFolderSummary(item);
                _itemFolder.tooltip = _itemFolder.text;
                _itemId.text = item.id ?? string.Empty;
                _itemAnnotation.text = string.IsNullOrEmpty(item.annotation) ? "暂无备注" : item.annotation;
            }
            bool outside = _controller.IsEditingItemOutsideResults;
            _detailsNotice.EnableInClassList("is-hidden", !outside);
            if (outside)
                _detailsNotice.text = "正在编辑的素材不在当前查询结果中；草稿仍保留，可继续保存或放弃。";
        }

        private string BuildItemFolderSummary(EagleItem item)
        {
            if (item == null || item.folders == null || item.folders.Length == 0 || _controller.Snapshot == null)
                return "未归类";
            var names = new List<string>();
            for (int i = 0; i < item.folders.Length; i++)
            {
                string path = _controller.Snapshot.GetFolderPath(item.folders[i]);
                if (!string.IsNullOrEmpty(path) && !names.Contains(path))
                    names.Add(path);
            }
            return names.Count == 0 ? "未归类" : string.Join("；", names.ToArray());
        }

        private void RefreshApplyZone()
        {
            TargetSnapshot target = _controller.TargetSnapshot;
            string validation = _controller.GetTargetValidationError();
            bool hasTarget = target != null && target.kind != PickerTargetKind.None;
            string fieldName = hasTarget
                ? (target.kind == PickerTargetKind.MaterialProperty
                    ? target.materialPropertyName : target.propertyPath)
                : string.Empty;
            _targetTitle.text = hasTarget ? "已绑定目标字段" : "独立导入（未绑定目标）";
            if (hasTarget)
            {
                _targetSummary.text = _controller.ProjectName + " → " + target.objectSummary + " → " + fieldName;
                _targetDetail.text = string.IsNullOrEmpty(validation)
                    ? "提交前核对：项目、对象、字段与下方素材。写入后可 Ctrl+Z 撤销字段引用。"
                    : "目标已失效：" + validation;
                _targetSummary.EnableInClassList("is-danger", !string.IsNullOrEmpty(validation));
            }
            else
            {
                _targetSummary.text = "未绑定目标 · 仅导入到当前项目并选中纹理";
                _targetDetail.text = "不会修改任何组件或材质字段；需要应用时请从字段旁 EAGLE 入口打开。";
                _targetSummary.EnableInClassList("is-danger", false);
            }
            RefreshTargetObjects(target, hasTarget, validation);
            _clearTargetButton.EnableInClassList("is-hidden", !hasTarget);
            _clearTargetButton.SetEnabled(hasTarget);

            EagleItem selected = _controller.SelectedItem;
            if (_controller.IsApplying)
            {
                _pendingSummary.text = "正在处理：" + _controller.ActiveApplyItemName +
                                       " · 当前新候选尚未提交。";
            }
            else if (selected != null)
            {
                _pendingSummary.text = hasTarget
                    ? "待应用：" + selected.name + " → " + fieldName
                    : "待导入并选中：" + selected.name;
            }
            else
            {
                _pendingSummary.text = "尚未选择待应用素材。";
            }

            _importFolderButton.text = "导入位置 · " + _controller.ImportFolder;
            _importFolderButton.tooltip = "点击选择 Unity 项目 Assets 内的目录；当前查找范围：" + _controller.ImportFolder;
            _importFolderButton.SetEnabled(!_controller.IsApplying);
            _importFolderCompactButton.tooltip = "导入目录：" + _controller.ImportFolder;
            _importFolderCompactButton.SetEnabled(!_controller.IsApplying);

            string blocked = _controller.GetApplyBlockedReason();
            bool canApply = string.IsNullOrEmpty(blocked);
            string applyText = _controller.IsApplying ? "正在处理…" :
                hasTarget ? "导入并应用" : "导入并选中";
            _applyButton.text = applyText;
            _compactApplyButton.text = _controller.IsApplying ? "处理中…" : (hasTarget ? "应用" : "导入");
            _applyButton.SetEnabled(canApply);
            _compactApplyButton.SetEnabled(canApply);
            _applyButton.tooltip = canApply
                ? "双击卡片或 Enter 也可执行；已导入 ID 在当前目录内复用，不覆盖文件。"
                : blocked;
            _compactApplyButton.tooltip = _applyButton.tooltip;
            _applyHint.text = canApply
                ? (hasTarget
                    ? "将写入上述字段 · Ctrl+Z 只撤销 Unity 字段修改，不删除导入文件或 Eagle 标签。"
                    : "只导入到当前 Unity 项目并选中；不修改任何组件字段。")
                : blocked;
            _compactTarget.text = hasTarget
                ? _controller.ProjectName + " → " + target.objectSummary + " → " + fieldName
                : "独立导入 · 未绑定目标";
            _compactPending.text = _controller.IsApplying
                ? "正在处理：" + _controller.ActiveApplyItemName
                : (selected != null ? "待处理：" + selected.name : "尚未选择素材");
            if (target == null)
                _targetObjectsStamp = string.Empty;
            RefreshReceipt();
        }

        private void RefreshTargetObjects(TargetSnapshot target, bool hasTarget, string validation)
        {
            string stamp = hasTarget
                ? target.sessionId + "|" + target.revision + "|" + target.objectNames.Length + "|" + validation
                : string.Empty;
            if (stamp == _targetObjectsStamp)
                return;
            _targetObjectsStamp = stamp;
            _targetObjectsHost.Clear();
            if (!hasTarget || target.objectNames == null || target.objectNames.Length == 0)
                return;
            var foldout = new Foldout();
            foldout.text = "对象名称（" + target.objectNames.Length + "）";
            foldout.value = false;
            foldout.AddToClassList("target-objects-foldout");
            for (int i = 0; i < target.objectNames.Length; i++)
            {
                var name = new Label(target.objectNames[i] ?? "（已失效对象）");
                name.AddToClassList("target-object-row");
                foldout.Add(name);
            }
            _targetObjectsHost.Add(foldout);
        }

        private void RefreshReceipt()
        {
            ApplyReceipt receipt = _controller.LastReceipt;
            if (receipt == null)
            {
                _receiptCard.AddToClassList("is-hidden");
                return;
            }
            _receiptCard.RemoveFromClassList("is-hidden");
            string title;
            switch (receipt.status)
            {
                case ApplyStatus.Completed:
                    title = receipt.wasAlreadyImported ? "已复用并应用" : "已导入并应用";
                    break;
                case ApplyStatus.ImportedOnly:
                    title = receipt.targetSummary == "仅浏览素材"
                        ? (receipt.wasAlreadyImported ? "已复用并选中" : "已导入并选中")
                        : "仅导入（未应用）";
                    break;
                case ApplyStatus.Failed:
                    title = "导入 / 应用失败";
                    break;
                case ApplyStatus.Canceled:
                    title = "操作已取消";
                    break;
                case ApplyStatus.NeedsReconcile:
                    title = "结果待核对";
                    break;
                default:
                    title = "正在处理";
                    break;
            }
            _receiptTitle.text = title;
            _receiptCard.EnableInClassList("is-danger",
                receipt.status == ApplyStatus.Failed ||
                receipt.status == ApplyStatus.Canceled ||
                receipt.status == ApplyStatus.NeedsReconcile);
            string detail = receipt.message ?? string.Empty;
            if (!string.IsNullOrEmpty(receipt.nextAction))
                detail += "\n" + receipt.nextAction;
            if (!string.IsNullOrEmpty(receipt.assetPath))
                detail += "\n导入文件：" + receipt.assetPath;
            _receiptDetail.text = detail;
            _receiptDetail.tooltip = detail;
            bool hasPath = !string.IsNullOrEmpty(receipt.assetPath);
            _receiptPathButton.EnableInClassList("is-hidden", !hasPath);
            _receiptPathButton.SetEnabled(hasPath);
            _reconcileButton.EnableInClassList("is-hidden", receipt.status != ApplyStatus.NeedsReconcile);
            _reconcileButton.SetEnabled(receipt.status == ApplyStatus.NeedsReconcile && !_controller.IsApplying);
            _reconcileButton.tooltip = "重新读取文件状态以核对上次操作；不会自动重试任何写入。";
        }

        private void RefreshStatusBar()
        {
            _connectionDot.RemoveFromClassList("is-connected");
            _connectionDot.RemoveFromClassList("is-warning");
            _connectionDot.RemoveFromClassList("is-error");
            _connectionDot.RemoveFromClassList("is-busy");
            if (_controller.IsCatalogLoading || _controller.ConnectionState == PickerConnectionState.Connecting)
            {
                _connectionDot.AddToClassList("is-busy");
                _connectionLabel.text = _controller.ConnectionState == PickerConnectionState.Connecting
                    ? "正在连接 EAGLE…" : "正在刷新 EAGLE…";
            }
            else if (_controller.ConnectionState == PickerConnectionState.Connected)
            {
                _connectionDot.AddToClassList("is-connected");
                _connectionLabel.text = "EAGLE 已连接";
            }
            else if (_controller.Snapshot != null)
            {
                _connectionDot.AddToClassList("is-warning");
                _connectionLabel.text = "EAGLE 离线 · 显示上次快照";
            }
            else
            {
                _connectionDot.AddToClassList("is-error");
                _connectionLabel.text = "EAGLE 未连接";
            }
            CatalogSnapshot snapshot = _controller.Snapshot;
            _libraryLabel.text = snapshot == null
                ? "素材库 —"
                : "库 " + snapshot.LibraryName + " · 可导入 " + snapshot.ImportableCount.ToString("N0");
            _libraryLabel.tooltip = snapshot != null ? snapshot.LibraryPath : string.Empty;
            if (_controller.IsApplying)
                _statusMessage.text = "正在处理：" + _controller.ActiveApplyItemName;
            else if (_controller.IsQuerying)
                _statusMessage.text = "正在查询…";
            else if (_controller.IsCatalogLoading)
                _statusMessage.text = "正在读取素材目录…";
            else if (_controller.LastLoadedAt.HasValue)
                _statusMessage.text = "上次刷新 " + _controller.LastLoadedAt.Value.ToString("HH:mm:ss");
            else if (!string.IsNullOrEmpty(_controller.ConnectionError))
                _statusMessage.text = "连接失败";
            else
                _statusMessage.text = "准备就绪";
            _statusMessage.tooltip = _controller.ConnectionError ?? string.Empty;
            UpdateThumbProgressLabel();

            bool canOpenDetails = _layoutMode == LayoutMode.Narrow &&
                                  (_controller.SelectedItem != null || _controller.IsEditingTags);
            _statusActionButton.EnableInClassList("is-hidden", !canOpenDetails);
            if (canOpenDetails)
            {
                _statusActionButton.text = _detailsOpen ? "返回网格" : "查看详情";
                _statusActionButton.SetEnabled(true);
            }
        }

        private void UpdateThumbProgressLabel()
        {
            if (_disposed || _thumbProgress == null)
                return;
            ThumbnailService service = _controller.Thumbnails;
            if (_controller.Snapshot == null)
            {
                _thumbProgress.text = string.Empty;
                return;
            }
            int queued = service.PendingCount + service.RunningDecodes;
            _thumbProgress.text = "缩略图 缓存 " + service.CachedCount +
                                  " · 队列 " + queued + " · 失败 " + service.FailedCount;
            _thumbProgress.tooltip = "缓存估算 " + FormatSize(service.CacheBytes) + " / 128 MB，等待上传 " +
                                     FormatSize(service.AwaitingUploadBytes) + " / 32 MB";
        }

        private void RefreshNoticeBar()
        {
            _noticeHost.Clear();
            string notice = _controller.Notice;
            if (string.IsNullOrEmpty(notice))
            {
                _noticeHost.AddToClassList("is-hidden");
                return;
            }
            _noticeHost.RemoveFromClassList("is-hidden");
            var bar = new VisualElement();
            bar.AddToClassList("notice-bar");
            bool warning = _controller.ConnectionState == PickerConnectionState.Offline ||
                           notice.Contains("失败") || notice.Contains("无法") || notice.Contains("待确认") ||
                           notice.Contains("待核对");
            bar.AddToClassList(warning ? "is-warning" : "is-info");
            var icon = new Label(warning ? "!" : "i");
            icon.AddToClassList("notice-bar-icon");
            var text = new Label(notice);
            text.AddToClassList("notice-bar-text");
            var close = new Button(() => _controller.DismissNotice());
            close.text = "×";
            close.tooltip = "关闭提示";
            close.AddToClassList("btn");
            close.AddToClassList("btn-quiet");
            close.AddToClassList("btn-small");
            close.AddToClassList("notice-bar-close-button");
            bar.Add(icon);
            bar.Add(text);
            bar.Add(close);
            _noticeHost.Add(bar);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            EditorApplication.update -= OnEditorUpdate;
            _controller.Changed -= RefreshAll;
            _controller.Thumbnails.ProgressChanged -= UpdateThumbProgressLabel;
            try
            {
                _grid.Dispose();
                _preview.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Eagle Texture Bridge] 关闭界面时清理失败：" + exception);
            }
        }
    }
}
