using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    internal enum PickerRailDivider
    {
        None,
        Left,
        Right
    }

    /// <summary>
    /// Pure geometry for the two horizontal module dividers: generous hover
    /// hit area, and drag clamps that preserve both rails and a usable center
    /// gallery. Widths are logical pixels matching EditorWindow coordinates.
    /// </summary>
    internal static class PickerRailResize
    {
        public const float HitHalfWidth = 5f;
        public const float MinLeftWidth = 150f;
        public const float MaxLeftWidth = 460f;
        public const float MinRightWidth = 200f;
        public const float MaxRightWidth = 480f;
        public const float MinCenterWidth = 160f;

        public static PickerRailDivider Hit(
            float pointerX, float leftDividerCenterX, bool leftVisible,
            float rightDividerCenterX, bool rightVisible)
        {
            PickerRailDivider result = PickerRailDivider.None;
            float best = HitHalfWidth + 0.001f;
            if (leftVisible)
            {
                float distance = Mathf.Abs(pointerX - leftDividerCenterX);
                if (distance <= HitHalfWidth && distance < best)
                {
                    best = distance;
                    result = PickerRailDivider.Left;
                }
            }
            if (rightVisible)
            {
                float distance = Mathf.Abs(pointerX - rightDividerCenterX);
                if (distance <= HitHalfWidth && distance < best)
                {
                    best = distance;
                    result = PickerRailDivider.Right;
                }
            }
            return result;
        }

        private static float MaxAllowed(float configuredMax, float availableWidth,
            float otherRailWidth, float minimum)
        {
            float byCenter = availableWidth - otherRailWidth - MinCenterWidth;
            return Mathf.Min(configuredMax, Mathf.Max(minimum, byCenter));
        }

        public static float ResizeLeft(
            float startWidth, float pointerDeltaX, float availableWidth, float rightRailWidth)
        {
            float max = MaxAllowed(MaxLeftWidth, availableWidth, rightRailWidth, MinLeftWidth);
            return Mathf.Clamp(startWidth + pointerDeltaX, MinLeftWidth, max);
        }

        public static float ResizeRight(
            float startWidth, float pointerDeltaX, float availableWidth, float leftRailWidth)
        {
            float max = MaxAllowed(MaxRightWidth, availableWidth, leftRailWidth, MinRightWidth);
            return Mathf.Clamp(startWidth - pointerDeltaX, MinRightWidth, max);
        }
    }

    /// <summary>
    /// Marks workbench ScrollViews for the native EAGLE scrollbar styling and
    /// keeps the slim thumb visible while its drag is captured (even if the
    /// pointer leaves the content area while dragging).
    /// </summary>
    internal static class EagleScrollViewStyler
    {
        public static void Attach(ScrollView scroll)
        {
            if (scroll == null || scroll.ClassListContains("eagle-scroll-attached"))
                return;
            scroll.AddToClassList("eagle-scroll");
            scroll.AddToClassList("eagle-scroll-attached");
            scroll.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;
                Scroller scroller = scroll.verticalScroller;
                if (scroller == null)
                    return;
                if (scroller.worldBound.Contains(new Vector2(evt.position.x, evt.position.y)))
                    scroll.AddToClassList("is-dragging");
            }, TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerUpEvent>(
                evt => scroll.RemoveFromClassList("is-dragging"), TrickleDown.TrickleDown);
            scroll.RegisterCallback<PointerCancelEvent>(
                evt => scroll.RemoveFromClassList("is-dragging"), TrickleDown.TrickleDown);
        }

        public static void AttachAll(VisualElement root)
        {
            if (root == null)
                return;
            ScrollView scroll = root as ScrollView;
            if (scroll != null)
                Attach(scroll);
            foreach (VisualElement child in root.Children())
                AttachAll(child);
        }
    }

    /// <summary>
    /// v2 presentational shell. It owns no business state: catalog, selection,
    /// import/apply, thumbnails, previews, tag drafts and workspace persistence
    /// stay in the existing controller/services. Closing preview, info, tag or
    /// popup layers only hides presentation.
    /// </summary>
    internal sealed class PickerMinimalView : IDisposable
    {
        private readonly PickerSessionController _controller;
        private readonly VisualElement _root;
        private readonly VisualElement _frame;
        private readonly VisualElement _main;
        private readonly VisualElement _leftRail;
        private readonly VisualElement _wallRegion;
        private readonly VisualElement _verticalDivider;
        private readonly Label _libraryLabel;
        private readonly Label _libraryMark;
        private readonly Button _libraryCollapseButton;
        private readonly Label _emptyLabel;
        private readonly Label _noticeLabel;
        private readonly Button _applyButton;
        private readonly VisualElement _applyButtonRow;
        private readonly VisualElement _applyButtonIcon;
        private readonly Label _applyButtonLabel;
        private readonly Label _toolbarTitle;
        private readonly Label _toolbarCount;
        private readonly Button _densityMinusButton;
        private readonly Button _densityPlusButton;
        private readonly VisualElement _densityFill;
        private readonly VisualElement _densityKnob;
        private readonly VisualElement _densityTrack;
        private bool _densityDragging;
        private int _densityPointerId = -1;
        private const float DefaultRailWidth = 239f;
        private float _leftRailWidth = DefaultRailWidth;
        private float _rightRailWidth = DefaultRailWidth;
        private PickerRailDivider _hotRailDivider = PickerRailDivider.None;
        private PickerRailDivider _resizingRailDivider = PickerRailDivider.None;
        private int _railResizePointerId = -1;
        private float _railResizeStartPointerX;
        private float _railResizeStartWidth;
        private float _lastRailPointerX;
        private VisualElement _verticalDividerGlow;
        private VisualElement _inspectorDividerGlow;
        private readonly Button _toolbarSortButton;
        private readonly VisualElement _toolbarSortIcon;
        private readonly Button _toolbarFilterButton;
        private readonly VisualElement _toolbarFilterIcon;
        private readonly VisualElement _filterBar;
        private readonly Button _filterConditionColor;
        private readonly Button _filterConditionTag;
        private readonly Button _filterConditionFormat;
        private readonly Button _filterConditionFolder;
        private readonly Button _filterConditionShape;
        private readonly Button _filterConditionRating;
        private readonly Button _filterBarClear;
        private bool _filterBarOpen;
        private readonly Button _toolbarSearchButton;
        private readonly VisualElement _toolbarSearchIcon;
        private readonly VisualElement _toolbarSearchBox;
        private readonly Label _toolbarSearchCaret;
        private readonly Label _toolbarSearchHint;
        private readonly TextField _toolbarSearchInput;
        private readonly Button _toolbarSearchClear;
        private readonly Button _toolbarHelpButton;
        private readonly VisualElement _toolbarHelpIcon;
        private readonly Button _toolbarUpdateButton;
        private readonly VisualElement _toolbarUpdateIcon;
        private readonly Label _toolbarUpdateLabel;
        private bool _inlineSearchActive;
        private readonly Button _toolbarBackButton;
        private readonly Button _toolbarForwardButton;
        private readonly List<string> _folderHistory = new List<string>();
        private int _folderHistoryIndex = -1;
        private bool _historyNavigating;
        private string _historyLibraryKey = string.Empty;
        private readonly VisualElement _categoryHost;
        private readonly Button _railFilterButton;
        private readonly VisualElement _railFilterIcon;
        private readonly TextField _railFilterInput;
        private readonly Button _railFilterClear;
        private string _categoryFilterQuery = string.Empty;
        private bool _filterMenuOpen;
        private readonly List<VisualElement> _filterOptionRows = new List<VisualElement>();
        private readonly List<string> _filterOptionTexts = new List<string>();
        private VisualElement _filterMenuAnchor;
        private readonly ScrollView _categoryScroll;
        private readonly JustifiedGridWallView _grid;
        private readonly PickerCommandMenu _commands;
        private readonly EagleLocator _locator;
        private readonly PickerUpdateService _updateService;
        private PickerInstalledToolInfo _toolInfo;
        private PickerUpdateCheckResult _updateResult = new PickerUpdateCheckResult();
        private bool _updateCheckInFlight;
        private double _nextAutomaticUpdateCheckAt = -1d;
        private bool _aboutOpen;
        private bool _aboutDiagnosticsOpen;
        private Label _aboutFeedbackLabel;
        private string _aboutFeedback = string.Empty;

        private readonly VisualElement _popupLayer;
        private readonly VisualElement _popupPanel;
        private readonly VisualElement _popupItems;
        private readonly ScrollView _popupScroll;
        private readonly Label _popupTitle;
        private readonly Button _aboutCloseButton;
        private readonly VisualElement _searchRow;
        private readonly VisualElement _menuFilterRow;
        private readonly VisualElement _globalSearchRow;
        private readonly VisualElement _menuFilterIcon;
        private readonly TextField _menuFilter;
        private readonly Label _menuFilterHint;
        private readonly TextField _searchField;
        private readonly Button _searchApply;
        private readonly Button _searchClear;

        private readonly VisualElement _previewOverlay;
        private readonly VisualElement _previewStage;
        private readonly DisplayBackdrop _previewBackdrop;
        private readonly Image _previewImage;
        private readonly Label _previewTitle;
        private readonly Label _previewPlaceholder;
        private readonly Label _previewCaption;
        private readonly Button _previewRgb;
        private readonly Button _previewAlpha;
        private readonly Button _previewBackground;
        private readonly Button _previewFit;
        private readonly Button _previewOriginal;

        private readonly VisualElement _infoPanel;
        private readonly Label _infoName;
        private readonly Label _infoMeta;
        private readonly Label _infoId;
        private readonly Label _infoFolders;
        private readonly Label _infoAnnotation;
        private readonly Label _infoTags;
        private readonly Label _infoTarget;
        private readonly Label _infoReceipt;
        private readonly Button _infoTagsButton;
        private readonly Button _infoLocateButton;
        private readonly Button _infoReconcileButton;
        private readonly VisualElement _inspectorDivider;
        private readonly VisualElement _inspectorRail;
        private readonly Image _inspectorPreview;
        private readonly Label _inspectorPreviewEmpty;
        private readonly VisualElement _inspectorPreviewFrame;
        private readonly Label _inspectorPreviewBadge;
        private readonly VisualElement _inspectorPalette;
        private string _inspectorPaletteSignature = string.Empty;
        private readonly Label _inspectorAnnotation;
        private readonly Label _inspectorUrl;
        private readonly Label _inspectorTags;
        private readonly Button _inspectorAddTagButton;
        private readonly VisualElement _inspectorAddTagRow;
        private readonly VisualElement _inspectorAddTagIcon;
        private readonly Label _inspectorFolders;
        private readonly Label _inspectorTagsTitle;
        private readonly Label _inspectorFoldersTitle;
        private readonly Label _inspectorBasics;
        private readonly VisualElement _inspectorDetails;
        private readonly VisualElement _channelSection;
        private readonly VisualElement _channelList;
        private readonly Label _channelCount;
        private readonly Label _channelHint;
        private readonly HashSet<int> _collapsedChannelMaterials = new HashSet<int>();
        internal event Action<MaterialChannelEntry> ChannelSelected;
        internal event Action<MaterialChannelEntry> ChannelRemoveRequested;

        private readonly VisualElement _tagPanel;
        private readonly Label _tagTitle;
        private readonly Label _tagStatus;
        private readonly VisualElement _tagItems;
        private readonly TextField _tagInput;
        private readonly Button _tagAdd;
        private readonly Button _tagSave;
        private readonly Button _tagReconcile;
        private readonly Button _tagUndo;
        private readonly Button _tagReload;
        private readonly Button _tagAccept;
        private readonly Button _tagCancel;
        private readonly Label _tagError;

        private bool _popupOpen;
        private bool _previewOpen;
        private bool _infoOpen;
        private bool _tagOpen;
        private PreviewSlot _previewSlot = PreviewSlot.Candidate;
        private VisualElement _focusReturn;
        private string _focusReturnItemId = string.Empty;
        private VisualElement _lastRestoredFocusTarget;
        private bool _lastRestoreFellBack;
        private string _lastRestoreDiagnostic = string.Empty;
        private VisualElement _pendingRestoreTarget;
        private string _pendingRestoreItemId = string.Empty;
        private bool _pendingRestoreFallback;
        private bool _applyStateInitialized;
        private bool _lastApplyEnabled;
        private string _lastApplyLabel = string.Empty;
        private string _lastApplyReason = string.Empty;
        private bool _refreshing;
        private bool _disposed;

        public PickerMinimalView(PickerSessionController controller, VisualElement documentRoot, EagleLocator locator = null)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            if (documentRoot == null)
                throw new ArgumentNullException(nameof(documentRoot));
            EagleScrollViewStyler.AttachAll(documentRoot);
            _root = Required<VisualElement>(documentRoot, "workbench-root");
            _frame = Required<VisualElement>(documentRoot, "v2-frame");
            _main = Required<VisualElement>(documentRoot, "v2-main");
            _leftRail = Required<VisualElement>(documentRoot, "v2-left-rail");
            _wallRegion = Required<VisualElement>(documentRoot, "v2-wall-region");
            _verticalDivider = Required<VisualElement>(documentRoot, "v2-vdivider");
            _libraryLabel = Required<Label>(documentRoot, "v2-library-label");
            _libraryMark = Required<Label>(documentRoot, "v2-library-mark");
            _libraryCollapseButton = Required<Button>(documentRoot, "v2-library-collapse");
            _emptyLabel = Required<Label>(documentRoot, "v2-empty-label");
            _noticeLabel = Required<Label>(documentRoot, "v2-notice-label");
            _applyButton = Required<Button>(documentRoot, "apply-button");
            _applyButtonRow = Required<VisualElement>(documentRoot, "v2-inspector-apply-row");
            _applyButtonIcon = Required<VisualElement>(documentRoot, "v2-inspector-apply-icon");
            _applyButtonLabel = Required<Label>(documentRoot, "v2-inspector-apply-caption");
            _toolbarTitle = Required<Label>(documentRoot, "v2-toolbar-title");
            _toolbarCount = Required<Label>(documentRoot, "v2-toolbar-count");
            // Native Eagle's folder title sits alone; counts belong to the
            // sidebar rows, not as duplicated metadata in the toolbar.
            _toolbarCount.style.display = DisplayStyle.None;
            _densityMinusButton = Required<Button>(documentRoot, "v2-density-minus");
            _densityPlusButton = Required<Button>(documentRoot, "v2-density-plus");
            _densityFill = Required<VisualElement>(documentRoot, "v2-density-fill");
            _densityKnob = Required<VisualElement>(documentRoot, "v2-density-knob");
            _densityTrack = Required<VisualElement>(documentRoot, "v2-density-track");
            _toolbarSortButton = Required<Button>(documentRoot, "v2-toolbar-sort");
            _toolbarSortIcon = Required<VisualElement>(documentRoot, "v2-toolbar-sort-icon");
            _toolbarFilterButton = Required<Button>(documentRoot, "v2-toolbar-filter");
            _toolbarFilterIcon = Required<VisualElement>(documentRoot, "v2-toolbar-filter-icon");
            _filterBar = Required<VisualElement>(documentRoot, "v2-filter-bar");
            _filterConditionColor = Required<Button>(documentRoot, "v2-filter-condition-color");
            _filterConditionTag = Required<Button>(documentRoot, "v2-filter-condition-tag");
            _filterConditionFormat = Required<Button>(documentRoot, "v2-filter-condition-format");
            _filterConditionFolder = Required<Button>(documentRoot, "v2-filter-condition-folder");
            _filterConditionShape = Required<Button>(documentRoot, "v2-filter-condition-shape");
            _filterConditionRating = Required<Button>(documentRoot, "v2-filter-condition-rating");
            _filterBarClear = Required<Button>(documentRoot, "v2-filter-bar-clear");
            _toolbarSearchButton = Required<Button>(documentRoot, "v2-toolbar-search");
            _toolbarSearchIcon = Required<VisualElement>(documentRoot, "v2-toolbar-search-glyph");
            _toolbarSearchBox = Required<VisualElement>(documentRoot, "v2-toolbar-search-box");
            _toolbarSearchCaret = Required<Label>(documentRoot, "v2-toolbar-search-caret");
            _toolbarSearchHint = Required<Label>(documentRoot, "v2-toolbar-search-hint");
            _toolbarSearchInput = Required<TextField>(documentRoot, "v2-toolbar-search-input");
            _toolbarSearchClear = Required<Button>(documentRoot, "v2-toolbar-search-clear");
            _toolbarHelpButton = Required<Button>(documentRoot, "v2-toolbar-help");
            _toolbarHelpIcon = Required<VisualElement>(documentRoot, "v2-toolbar-help-icon");
            _toolbarUpdateButton = Required<Button>(documentRoot, "v2-toolbar-update");
            _toolbarUpdateIcon = Required<VisualElement>(documentRoot, "v2-toolbar-update-icon");
            _toolbarUpdateLabel = Required<Label>(documentRoot, "v2-toolbar-update-label");
#if UNITY_2023_1_OR_NEWER
            _toolbarSearchInput.textEdition.placeholder = "搜索";
#endif
            _toolbarBackButton = Required<Button>(documentRoot, "v2-toolbar-back");
            _toolbarForwardButton = Required<Button>(documentRoot, "v2-toolbar-forward");
            _categoryHost = Required<VisualElement>(documentRoot, "v2-category-host");
            _railFilterButton = Required<Button>(documentRoot, "v2-rail-filter-button");
            _railFilterIcon = Required<VisualElement>(documentRoot, "v2-rail-filter-icon");
            _railFilterInput = Required<TextField>(documentRoot, "v2-rail-filter-input");
#if UNITY_2023_1_OR_NEWER
            _railFilterInput.textEdition.placeholder = "筛选";
#endif
            _railFilterClear = Required<Button>(documentRoot, "v2-rail-filter-clear");
            _categoryScroll = Required<ScrollView>(documentRoot, "v2-category-scroll");

            _popupLayer = Required<VisualElement>(documentRoot, "v2-popup-layer");
            _popupPanel = Required<VisualElement>(documentRoot, "v2-popup-panel");
            _popupItems = Required<VisualElement>(documentRoot, "v2-popup-items");
            _popupScroll = Required<ScrollView>(documentRoot, "v2-popup-scroll");
            _popupTitle = Required<Label>(documentRoot, "v2-popup-title");
            _aboutCloseButton = Required<Button>(documentRoot, "v2-about-close");
            _searchRow = Required<VisualElement>(documentRoot, "v2-search-row");
            _menuFilterRow = Required<VisualElement>(documentRoot, "v2-menu-filter-row");
            _globalSearchRow = Required<VisualElement>(documentRoot, "v2-global-search-row");
            _menuFilterIcon = Required<VisualElement>(documentRoot, "v2-menu-filter-icon");
            _menuFilter = Required<TextField>(documentRoot, "v2-menu-filter");
            _menuFilterHint = Required<Label>(documentRoot, "v2-menu-filter-hint");
            _searchField = Required<TextField>(documentRoot, "search-field");
            _searchApply = Required<Button>(documentRoot, "v2-search-apply");
            _searchClear = Required<Button>(documentRoot, "v2-search-clear");

            _previewOverlay = Required<VisualElement>(documentRoot, "v2-preview-overlay");
            _previewStage = Required<VisualElement>(documentRoot, "v2-preview-stage");
            _previewBackdrop = new DisplayBackdrop(_previewStage);
            _previewImage = Required<Image>(documentRoot, "v2-preview-image");
            _previewTitle = Required<Label>(documentRoot, "v2-preview-title");
            _previewPlaceholder = Required<Label>(documentRoot, "v2-preview-placeholder");
            _previewCaption = Required<Label>(documentRoot, "v2-preview-caption");
            _previewRgb = Required<Button>(documentRoot, "v2-preview-rgb");
            _previewAlpha = Required<Button>(documentRoot, "v2-preview-a");
            _previewBackground = Required<Button>(documentRoot, "v2-preview-background");
            _previewFit = Required<Button>(documentRoot, "v2-preview-fit");
            _previewOriginal = Required<Button>(documentRoot, "v2-preview-original");

            _infoPanel = Required<VisualElement>(documentRoot, "v2-info-panel");
            _infoName = Required<Label>(documentRoot, "v2-info-name");
            _infoMeta = Required<Label>(documentRoot, "v2-info-meta");
            _infoId = Required<Label>(documentRoot, "v2-info-id");
            _infoFolders = Required<Label>(documentRoot, "v2-info-folders");
            _infoAnnotation = Required<Label>(documentRoot, "v2-info-annotation");
            _infoTags = Required<Label>(documentRoot, "v2-info-tags");
            _infoTarget = Required<Label>(documentRoot, "v2-info-target");
            _infoReceipt = Required<Label>(documentRoot, "v2-info-receipt");
            _infoTagsButton = Required<Button>(documentRoot, "v2-info-tags-button");
            _infoLocateButton = Required<Button>(documentRoot, "v2-info-locate-button");
            _infoReconcileButton = Required<Button>(documentRoot, "v2-info-reconcile-button");
            _inspectorDivider = Required<VisualElement>(documentRoot, "v2-inspector-divider");
            _inspectorRail = Required<VisualElement>(documentRoot, "v2-inspector-rail");
            _inspectorPreview = Required<Image>(documentRoot, "v2-inspector-preview");
            _inspectorPreview.scaleMode = ScaleMode.ScaleToFit;
            _inspectorPreviewEmpty = Required<Label>(documentRoot, "v2-inspector-preview-empty");
            _inspectorPreviewFrame = Required<VisualElement>(documentRoot, "v2-inspector-preview-frame");
            _inspectorPreviewBadge = Required<Label>(documentRoot, "v2-inspector-preview-badge");
            _inspectorPalette = Required<VisualElement>(documentRoot, "v2-inspector-palette");
            _inspectorAnnotation = Required<Label>(documentRoot, "v2-inspector-annotation");
            _inspectorUrl = Required<Label>(documentRoot, "v2-inspector-url");
            _inspectorTags = Required<Label>(documentRoot, "v2-inspector-tags");
            _inspectorAddTagButton = Required<Button>(documentRoot, "v2-inspector-add-tag");
            _inspectorAddTagRow = Required<VisualElement>(documentRoot, "v2-inspector-add-tag-row");
            _inspectorAddTagIcon = Required<VisualElement>(documentRoot, "v2-inspector-add-tag-icon");
            _inspectorFolders = Required<Label>(documentRoot, "v2-inspector-folders");
            _inspectorTagsTitle = Required<Label>(documentRoot, "v2-inspector-tags-title");
            _inspectorFoldersTitle = Required<Label>(documentRoot, "v2-inspector-folders-title");
            _inspectorBasics = Required<Label>(documentRoot, "v2-inspector-basics");
            _inspectorDetails = Required<VisualElement>(documentRoot, "v2-inspector-details");
            _channelSection = Required<VisualElement>(documentRoot, "v2-channel-section");
            _channelList = Required<VisualElement>(documentRoot, "v2-channel-list");
            _channelCount = Required<Label>(documentRoot, "v2-channel-count");
            _channelHint = Required<Label>(documentRoot, "v2-channel-hint");

            _tagPanel = Required<VisualElement>(documentRoot, "v2-tag-panel");
            _tagTitle = Required<Label>(documentRoot, "v2-tag-title");
            _tagStatus = Required<Label>(documentRoot, "v2-tag-status");
            _tagItems = Required<VisualElement>(documentRoot, "v2-tag-items");
            _tagInput = Required<TextField>(documentRoot, "v2-tag-input");
            _tagAdd = Required<Button>(documentRoot, "v2-tag-add");
            _tagSave = Required<Button>(documentRoot, "v2-tag-save");
            _tagReconcile = Required<Button>(documentRoot, "v2-tag-reconcile");
            _tagUndo = Required<Button>(documentRoot, "v2-tag-undo");
            _tagReload = Required<Button>(documentRoot, "v2-tag-reload");
            _tagAccept = Required<Button>(documentRoot, "v2-tag-accept");
            _tagCancel = Required<Button>(documentRoot, "v2-tag-cancel");
            _tagError = Required<Label>(documentRoot, "v2-tag-error");

            _root.focusable = true;
            float pp = Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
            float hairline = 1f / pp;
            _verticalDivider.style.width = hairline;
            _inspectorDivider.style.width = hairline;
            // Native panel structure: two equal full-height vertical rules meet
            // continuous top/bottom frame rules at T intersections. Never use
            // the old inset/floating divider treatment or different colors.
            _verticalDivider.style.marginTop = 0f;
            _verticalDivider.style.marginBottom = 0f;
            _inspectorDivider.style.marginTop = 0f;
            _inspectorDivider.style.marginBottom = 0f;
            _verticalDivider.style.backgroundColor = new StyleColor(new Color32(49, 49, 52, 255));
            _inspectorDivider.style.backgroundColor = new StyleColor(new Color32(49, 49, 52, 255));
            _verticalDividerGlow = CreateRailDividerGlow(_verticalDivider, "v2-vdivider-glow");
            _inspectorDividerGlow = CreateRailDividerGlow(_inspectorDivider, "v2-inspector-divider-glow");
            _frame.style.borderTopWidth = hairline;
            _frame.style.borderBottomWidth = hairline;
            _frame.style.borderTopColor = new StyleColor(new Color32(47, 47, 47, 255));
            _frame.style.borderBottomColor = new StyleColor(new Color32(47, 47, 47, 255));
            // Native Eagle current content window uses 239px side rails.
            // Old adjustable-rail preference is intentionally not preserved.
            _leftRail.style.width = _leftRailWidth;
            _inspectorRail.style.width = _rightRailWidth;
            _root.RemoveFromClassList("theme-light");
            _main.RegisterCallback<PointerMoveEvent>(OnRailDividerPointerMove, TrickleDown.TrickleDown);
            _main.RegisterCallback<PointerDownEvent>(OnRailDividerPointerDown, TrickleDown.TrickleDown);
            _main.RegisterCallback<PointerUpEvent>(OnRailDividerPointerUp, TrickleDown.TrickleDown);
            _main.RegisterCallback<PointerCancelEvent>(OnRailDividerPointerCancel, TrickleDown.TrickleDown);
            _main.RegisterCallback<PointerLeaveEvent>(OnRailDividerPointerLeave, TrickleDown.TrickleDown);
            _inspectorPreviewFrame.tooltip = "点击打开大图预览（Space）";
            _inspectorPreviewFrame.RegisterCallback<ClickEvent>(evt =>
            {
                if (_controller.SelectedItem != null)
                    OpenPreview(false);
            });
            _inspectorTags.tooltip = "点击编辑当前素材标签（T）";
            _inspectorTags.RegisterCallback<ClickEvent>(evt =>
            {
                if (_controller.SelectedItem != null && !_controller.IsApplying)
                    _ = OpenTagEditorAsync();
            });
            _inspectorAddTagButton.clicked += () =>
            {
                if (_controller.SelectedItem != null && !_controller.IsApplying)
                    _ = OpenTagEditorAsync();
            };
            _root.AddToClassList("theme-dark");

            _locator = locator ?? new EagleLocator(new EagleGateway(_controller.Preferences.endpoint));
            _updateService = new PickerUpdateService();
            _toolInfo = PickerToolFacts.ReadInstalled();
            _commands = new PickerCommandMenu(
                _controller, _locator, OnMenuUiAction,
                message =>
                {
                    if (!string.IsNullOrEmpty(message))
                        ShowNotice(message);
                });
            _grid = new JustifiedGridWallView(_gridHost(documentRoot), _controller, () => OpenPreview(false));
            _grid.RightClickRequested = OnCardRightClick;
            _grid.BlankRightClicked = OnBlankRightClick;
            _grid.ActivateRequested = OnGridActivateAsync;

            _controller.Changed += OnControllerChanged;
            _controller.Thumbnails.ProgressChanged += OnThumbnailProgress;
            _controller.Preview.Changed += OnPreviewChanged;
            EditorApplication.update += OnEditorUpdate;

            WireControls();
            ApplyBottomBarIcons();
            // Restored workspace selection may exist before any click; make
            // sure its large-preview raw pixels (and Inspector palette) begin
            // loading on first open, not only after the next selection event.
            _controller.SyncPreviewItems();
            RefreshAll();
            LoadUpdateCacheAndMaybeCheck();
        }

        private void ApplyBottomBarIcons()
        {
            float pp = EditorGUIUtility.pixelsPerPoint;
            // The toolbar keeps a 28px click target but the glyph itself is
            // 16 logical pixels, matching Help. Their d100 rasters are 28px
            // because these buttons were previously drawn at that size; use
            // the 56px d200 raster for the 16px child so the strokes stay crisp.
            float toolbarGlyphPp = Mathf.Max(2f, pp);
            Texture2D menuMagnifier = PickerIcons.Get(PickerIconKind.Search, pp);
            SetGlyphIcon(_toolbarSearchButton, _toolbarSearchIcon,
                PickerIcons.Get(PickerIconKind.Search, toolbarGlyphPp), "⌕");
            if (menuMagnifier != null)
                _menuFilterIcon.style.backgroundImage = new StyleBackground(menuMagnifier);
            // Info is authored as a 16-logical-pixel icon. The button has a
            // 28px hit target; assigning it directly to the Button background
            // made Unity stretch it to 28px and visibly blur it. Keep a native
            // 16px child and the selectable 28px parent.
            Texture2D helpIcon = PickerIcons.Get(PickerIconKind.Info, pp);
            SetGlyphIcon(_toolbarHelpButton, _toolbarHelpIcon, helpIcon, "?");
            Texture2D updateIcon = PickerIcons.Get(PickerIconKind.Refresh, pp);
            if (updateIcon != null)
                _toolbarUpdateIcon.style.backgroundImage = new StyleBackground(updateIcon);
            SetGlyphIcon(_toolbarSortButton, _toolbarSortIcon,
                PickerIcons.Get(PickerIconKind.Layout, toolbarGlyphPp), "▦");
            Texture2D funnelIcon = PickerIcons.Get(PickerIconKind.Filter, pp);
            SetGlyphIcon(_toolbarFilterButton, _toolbarFilterIcon,
                PickerIcons.Get(PickerIconKind.Filter, toolbarGlyphPp), "▽");
            if (funnelIcon != null)
                _railFilterIcon.style.backgroundImage = new StyleBackground(funnelIcon);
            Texture2D addIcon = PickerIcons.Get(PickerIconKind.Add, pp);
            if (addIcon != null)
                _inspectorAddTagIcon.style.backgroundImage = new StyleBackground(addIcon);
            SetActionIcon(_densityMinusButton, PickerIcons.Get(PickerIconKind.ZoomOut, pp), "−");
            SetActionIcon(_densityPlusButton, PickerIcons.Get(PickerIconKind.ZoomIn, pp), "＋");
            SetActionIcon(_toolbarBackButton, PickerIcons.Get(PickerIconKind.Prev, pp), "‹");
            SetActionIcon(_toolbarForwardButton, PickerIcons.Get(PickerIconKind.Next, pp), "›");
            Texture2D caretIcon = PickerIcons.Get(PickerIconKind.ChevronDown, pp);
            if (caretIcon != null)
            {
                _toolbarSearchCaret.text = string.Empty;
                _toolbarSearchCaret.style.backgroundImage = new StyleBackground(caretIcon);
            }
            Texture2D importIcon = PickerIcons.Get(PickerIconKind.Import, pp);
            if (importIcon != null)
                _applyButtonIcon.style.backgroundImage = new StyleBackground(importIcon);
            Texture2D libraryLogo = PickerIcons.Get(PickerIconKind.LibraryLogo, pp);
            if (libraryLogo != null)
            {
                _libraryMark.text = string.Empty;
                _libraryMark.style.backgroundImage = new StyleBackground(libraryLogo);
            }
            SetActionIcon(_libraryCollapseButton, PickerIcons.Get(PickerIconKind.ToggleSidebar, pp), string.Empty);
        }

        private static void SetActionIcon(Button button, Texture2D icon, string fallbackGlyph)
        {
            if (icon != null)
            {
                button.text = string.Empty;
                button.style.backgroundImage = new StyleBackground(icon);
            }
            else
                button.text = fallbackGlyph;
        }

        private static void SetGlyphIcon(
            Button button, VisualElement glyph, Texture2D icon, string fallbackGlyph)
        {
            glyph.style.display = icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (icon != null)
            {
                button.text = string.Empty;
                glyph.style.backgroundImage = new StyleBackground(icon);
            }
            else
                button.text = fallbackGlyph;
        }

        private static VisualElement _gridHost(VisualElement documentRoot)
        {
            return Required<VisualElement>(documentRoot, "grid-list-host");
        }

        private static T Required<T>(VisualElement root, string name) where T : VisualElement
        {
            T element = root.Q<T>(name);
            if (element == null)
                throw new InvalidOperationException("极简工作台 UXML 缺少必需元素：" + name);
            return element;
        }

        private bool RailDividerAvailable(PickerRailDivider divider)
        {
            if (_controller == null || _controller.Preferences == null)
                return false;
            if (divider == PickerRailDivider.Left)
                return _controller.Preferences.showLeftSidebar;
            if (divider == PickerRailDivider.Right)
                return _controller.Preferences.showInspector;
            return false;
        }

        private static float DividerCenterX(VisualElement divider)
        {
            if (divider == null)
                return float.NaN;
            Rect bounds = divider.worldBound;
            if (bounds.width <= 0f)
                return float.NaN;
            return bounds.x + bounds.width * 0.5f;
        }

        private PickerRailDivider RailDividerAt(float pointerX)
        {
            bool leftVisible = RailDividerAvailable(PickerRailDivider.Left);
            bool rightVisible = RailDividerAvailable(PickerRailDivider.Right);
            float leftX = leftVisible ? DividerCenterX(_verticalDivider) : float.NaN;
            float rightX = rightVisible ? DividerCenterX(_inspectorDivider) : float.NaN;
            leftVisible = leftVisible && !float.IsNaN(leftX);
            rightVisible = rightVisible && !float.IsNaN(rightX);
            return PickerRailResize.Hit(
                pointerX, leftVisible ? leftX : 0f, leftVisible,
                rightVisible ? rightX : 0f, rightVisible);
        }

        private void PaintRailDivider(VisualElement divider, bool highlighted)
        {
            if (divider == null)
                return;
            VisualElement glow = divider == _verticalDivider
                ? _verticalDividerGlow : _inspectorDividerGlow;
            if (glow == null)
                return;
            if (highlighted)
            {
                // Draw the 2px blue rule in an absolutely positioned,
                // picking-ignored child. The hairline divider itself keeps
                // its exact width/margins, so hover cannot reflow the grid or
                // change thumbnail widths/name wrapping.
                float pp = Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                float overhang = (2f - 1f / pp) * 0.5f;
                glow.style.left = -overhang;
                glow.style.right = -overhang;
                glow.style.display = DisplayStyle.Flex;
            }
            else
            {
                glow.style.left = 0f;
                glow.style.right = 0f;
                glow.style.display = DisplayStyle.None;
            }
        }

        private static VisualElement CreateRailDividerGlow(VisualElement parent, string name)
        {
            var glow = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            glow.style.position = Position.Absolute;
            glow.style.top = 0f;
            glow.style.bottom = 0f;
            glow.style.left = 0f;
            glow.style.right = 0f;
            glow.style.backgroundColor = new StyleColor(new Color32(50, 151, 255, 255));
            glow.style.display = DisplayStyle.None;
            parent.Add(glow);
            return glow;
        }

        private void UpdateRailDividerVisuals()
        {
            PaintRailDivider(_verticalDivider,
                _resizingRailDivider == PickerRailDivider.Left ||
                _hotRailDivider == PickerRailDivider.Left);
            PaintRailDivider(_inspectorDivider,
                _resizingRailDivider == PickerRailDivider.Right ||
                _hotRailDivider == PickerRailDivider.Right);
        }

        private void SetHotRailDivider(PickerRailDivider divider)
        {
            if (_hotRailDivider == divider)
                return;
            _hotRailDivider = divider;
            UpdateRailDividerVisuals();
        }

        internal void SetRailDividerHighlightForTests(bool left, bool right)
        {
            _hotRailDivider = left ? PickerRailDivider.Left :
                (right ? PickerRailDivider.Right : PickerRailDivider.None);
            UpdateRailDividerVisuals();
        }

        private void OnRailDividerPointerMove(PointerMoveEvent evt)
        {
            if (_disposed)
                return;
            _lastRailPointerX = evt.position.x;
            if (_resizingRailDivider == PickerRailDivider.None)
            {
                SetHotRailDivider(RailDividerAt(evt.position.x));
                return;
            }
            if (evt.pointerId != _railResizePointerId)
                return;
            float delta = evt.position.x - _railResizeStartPointerX;
            SetHotRailDivider(_resizingRailDivider);
            ApplyRailDividerResize(delta);
            evt.StopPropagation();
            evt.PreventDefault();
        }

        private void OnRailDividerPointerDown(PointerDownEvent evt)
        {
            if (_disposed || evt.button != 0 || _resizingRailDivider != PickerRailDivider.None)
                return;
            PickerRailDivider divider = RailDividerAt(evt.position.x);
            if (divider == PickerRailDivider.None)
                return;
            _resizingRailDivider = divider;
            _hotRailDivider = divider;
            _railResizePointerId = evt.pointerId;
            _railResizeStartPointerX = evt.position.x;
            _lastRailPointerX = evt.position.x;
            _railResizeStartWidth = divider == PickerRailDivider.Left
                ? _leftRailWidth : _rightRailWidth;
            _main.CapturePointer(evt.pointerId);
            UpdateRailDividerVisuals();
            evt.StopPropagation();
            evt.PreventDefault();
        }

        private void OnRailDividerPointerUp(PointerUpEvent evt)
        {
            if (_disposed || _resizingRailDivider == PickerRailDivider.None ||
                evt.pointerId != _railResizePointerId)
                return;
            PickerRailDivider finished = _resizingRailDivider;
            _lastRailPointerX = evt.position.x;
            EndRailDividerDrag(evt.pointerId);
            // Keep the just-resized rule blue through the pointer-up frame;
            // worldBound catches up with the new rail width on the next
            // editor tick, then re-hit-tests the resting pointer.
            _hotRailDivider = finished;
            UpdateRailDividerVisuals();
            EditorApplication.delayCall -= RefreshRailHoverAfterDrag;
            EditorApplication.delayCall += RefreshRailHoverAfterDrag;
            evt.StopPropagation();
            evt.PreventDefault();
        }

        private void RefreshRailHoverAfterDrag()
        {
            if (_disposed || _resizingRailDivider != PickerRailDivider.None)
                return;
            SetHotRailDivider(RailDividerAt(_lastRailPointerX));
        }

        private void OnRailDividerPointerCancel(PointerCancelEvent evt)
        {
            if (_disposed || _resizingRailDivider == PickerRailDivider.None ||
                evt.pointerId != _railResizePointerId)
                return;
            EndRailDividerDrag(evt.pointerId);
            UpdateRailDividerVisuals();
        }

        private void OnRailDividerPointerLeave(PointerLeaveEvent evt)
        {
            if (_disposed || _resizingRailDivider != PickerRailDivider.None)
                return;
            SetHotRailDivider(PickerRailDivider.None);
        }

        private void EndRailDividerDrag(int pointerId)
        {
            if (_main.HasPointerCapture(pointerId))
                _main.ReleasePointer(pointerId);
            _resizingRailDivider = PickerRailDivider.None;
            _railResizePointerId = -1;
        }

        private void ApplyRailDividerResize(float pointerDeltaX)
        {
            if (_controller == null || _controller.Preferences == null)
                return;
            float pp = Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
            float hairline = 1f / pp;
            bool leftVisible = RailDividerAvailable(PickerRailDivider.Left);
            bool rightVisible = RailDividerAvailable(PickerRailDivider.Right);
            float available = _main.resolvedStyle.width;
            if (float.IsNaN(available) || available <= 0f)
                available = _main.worldBound.width;
            available -= (leftVisible ? hairline : 0f) + (rightVisible ? hairline : 0f);
            if (_resizingRailDivider == PickerRailDivider.Left)
            {
                _leftRailWidth = PickerRailResize.ResizeLeft(
                    _railResizeStartWidth, pointerDeltaX, available,
                    rightVisible ? _rightRailWidth : 0f);
                _leftRail.style.width = _leftRailWidth;
            }
            else if (_resizingRailDivider == PickerRailDivider.Right)
            {
                _rightRailWidth = PickerRailResize.ResizeRight(
                    _railResizeStartWidth, pointerDeltaX, available,
                    leftVisible ? _leftRailWidth : 0f);
                _inspectorRail.style.width = _rightRailWidth;
            }
        }

        private void WireControls()
        {
            _root.RegisterCallback<KeyDownEvent>(OnRootKeyDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerDownEvent>(OnRootPointerDown);
            _wallRegion.RegisterCallback<PointerDownEvent>(OnWallPointerDown);
            _applyButton.clicked += () => { _ = ActivatePrimaryAsync(); };
            _toolbarSearchButton.clicked += ShowSearch;
            _toolbarSearchBox.RegisterCallback<ClickEvent>(evt =>
            {
                // Native search field is a single hit target. The icon button
                // keeps its own clicked handler; clicking the caret/hint also opens it.
                if (!(evt.target is Button))
                    ShowSearch();
            });
            _toolbarSortButton.clicked += ShowToolbarArrangementPanel;
            _toolbarFilterButton.clicked += ShowToolbarFilterMenu;
            _toolbarHelpButton.clicked += ShowAboutPanel;
            _toolbarUpdateButton.clicked += ShowAboutPanel;
            _aboutCloseButton.clicked += ClosePopup;
            _filterConditionColor.clicked += () => ShowFilterColorMenu(_filterConditionColor);
            _filterConditionTag.clicked += () => ShowFilterTagMenu(_filterConditionTag);
            _filterConditionFormat.clicked += () => ShowFilterFormatMenu(_filterConditionFormat);
            _filterConditionFolder.clicked += () => ShowFilterFolderMenu(_filterConditionFolder);
            _filterConditionShape.clicked += () => ShowFilterShapeMenu(_filterConditionShape);
            _filterConditionRating.clicked += () => ShowFilterRatingMenu(_filterConditionRating);
            _filterBarClear.clicked += () =>
            {
                ClearFilterConditions();
                RefreshAll();
            };
            _libraryCollapseButton.clicked += () =>
            {
                if (_disposed)
                    return;
                _controller.Preferences.showLeftSidebar = false;
                _controller.SaveDisplayPreferences();
            };
            _densityMinusButton.clicked += () =>
                _controller.SetDensity(PickerDensityScale.Clamp(_controller.Density - 1));
            _densityPlusButton.clicked += () =>
                _controller.SetDensity(PickerDensityScale.Clamp(_controller.Density + 1));
            _densityTrack.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;
                _densityDragging = true;
                _densityPointerId = evt.pointerId;
                _densityTrack.CapturePointer(evt.pointerId);
                SetDensityFromPointer(evt.position.x);
                evt.StopPropagation();
            });
            _densityTrack.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (!_densityDragging || evt.pointerId != _densityPointerId)
                    return;
                SetDensityFromPointer(evt.position.x);
                evt.StopPropagation();
            });
            _densityTrack.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (!_densityDragging || evt.pointerId != _densityPointerId)
                    return;
                SetDensityFromPointer(evt.position.x);
                _densityDragging = false;
                _densityTrack.ReleasePointer(evt.pointerId);
                _densityPointerId = -1;
                evt.StopPropagation();
            });
            _toolbarBackButton.clicked += () => NavigateFolderHistory(-1);
            _toolbarForwardButton.clicked += () => NavigateFolderHistory(1);
            _railFilterButton.clicked += FocusRailCategoryFilter;
            _railFilterInput.RegisterValueChangedCallback(evt =>
            {
                ApplyRailCategoryFilter(evt.newValue ?? string.Empty);
            });
            _railFilterInput.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _railFilterInput.SetValueWithoutNotify(string.Empty);
                    ApplyRailCategoryFilter(string.Empty);
                }
            });
            _railFilterClear.clicked += () =>
            {
                _railFilterInput.SetValueWithoutNotify(string.Empty);
                ApplyRailCategoryFilter(string.Empty);
                _railFilterInput.Focus();
            };
            _noticeLabel.RegisterCallback<ClickEvent>(evt => { evt.StopPropagation(); _controller.DismissNotice(); RefreshAll(); });

            _searchField.RegisterValueChangedCallback(evt => _controller.SetSearchText(evt.newValue ?? string.Empty));
            _searchField.RegisterCallback<KeyDownEvent>(OnSearchKeyDown);
            _toolbarSearchInput.RegisterValueChangedCallback(evt =>
            {
                if (!_inlineSearchActive)
                    return;
                _controller.SetSearchText(evt.newValue ?? string.Empty);
                bool hasText = !string.IsNullOrEmpty(evt.newValue);
                _toolbarSearchClear.EnableInClassList("is-hidden", !hasText);
                _toolbarSearchClear.style.display = hasText ? DisplayStyle.Flex : DisplayStyle.None;
            });
            _toolbarSearchInput.RegisterCallback<KeyDownEvent>(OnInlineSearchKeyDown);
            _toolbarSearchInput.RegisterCallback<FocusOutEvent>(evt =>
            {
                if (!_inlineSearchActive)
                    return;
                _controller.CommitSearchNow();
                EndInlineSearch(false);
                RefreshAll();
            });
            _toolbarSearchClear.clicked += () =>
            {
                _controller.ClearSearch();
                _toolbarSearchInput.SetValueWithoutNotify(string.Empty);
                _toolbarSearchClear.AddToClassList("is-hidden");
                _toolbarSearchClear.style.display = DisplayStyle.None;
                _toolbarSearchInput.Focus();
                RefreshAll();
            };
            _menuFilter.RegisterValueChangedCallback(evt =>
            {
                _menuFilterHint.style.display = string.IsNullOrEmpty(evt.newValue) ? DisplayStyle.Flex : DisplayStyle.None;
                if (_filterMenuOpen)
                    ApplyFilterMenuSearch(evt.newValue);
                else
                    FilterRenderedMenu(evt.newValue);
            });
            _searchApply.clicked += ApplySearch;
            _searchClear.clicked += () => { _controller.ClearSearch(); ClosePopup(); RefreshAll(); };
            _popupLayer.Q<VisualElement>("v2-popup-scrim").RegisterCallback<ClickEvent>(evt =>
            {
                if (ParentOfPopupOnly(evt.target))
                    ClosePopup();
            });

            _previewOverlay.Q<VisualElement>("v2-preview-scrim").RegisterCallback<ClickEvent>(evt =>
            {
                if (ParentOfPreviewOnly(evt.target))
                    ClosePreview();
            });
            _previewStage.RegisterCallback<GeometryChangedEvent>(evt => RefreshPreviewBackdrop());
            _popupPanel.RegisterCallback<GeometryChangedEvent>(OnAboutPanelGeometryChanged);
            Required<Button>(RootOf(_previewOverlay), "v2-preview-close").clicked += ClosePreview;
            _previewRgb.clicked += () => { _controller.SetPreviewChannel(PreviewChannel.Rgb); RefreshPreview(); };
            _previewAlpha.clicked += () => { _controller.SetPreviewChannel(PreviewChannel.Alpha); RefreshPreview(); };
            _previewBackground.clicked += () =>
            {
                _controller.SetPreviewBackground((PreviewBackground)(((int)_controller.PreviewBackground + 1) % 4));
                RefreshPreview();
            };
            _previewFit.clicked += () =>
            {
                _controller.Preview.RequestFit(_previewSlot);
                RefreshPreview();
            };
            _previewOriginal.clicked += () =>
            {
                _controller.Preview.RequestOriginal(_previewSlot);
                RefreshPreview();
            };

            Required<Button>(RootOf(_infoPanel), "v2-info-close").clicked += CloseInfoPanel;
            _infoTagsButton.clicked += () => { CloseInfoPanel(); _ = OpenTagEditorAsync(); };
            _infoLocateButton.clicked += () => { _ = ExecuteLocateFromInfoAsync(); };
            _infoReconcileButton.clicked += ReconcileLastOperation;
            Required<Button>(RootOf(_infoPanel), "v2-info-import-folder").clicked += _controller.ChooseImportFolder;

            Required<Button>(RootOf(_tagPanel), "v2-tag-close").clicked += CloseTagPanel;
            _tagInput.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    evt.PreventDefault();
                    AddDraftTagFromInput();
                }
            });
            _tagAdd.clicked += AddDraftTagFromInput;
            _tagSave.clicked += async () =>
            {
                await _controller.SaveTagsAsync();
                RefreshAll();
            };
            _tagReconcile.clicked += async () =>
            {
                await _controller.ReconcileTagAsync();
                RefreshAll();
            };
            _tagUndo.clicked += async () =>
            {
                await _controller.UndoLastTagSaveAsync();
                RefreshAll();
            };
            _tagReload.clicked += () => { _controller.ReloadLatestTagConflict(); RefreshAll(); };
            _tagAccept.clicked += () => { _controller.AcceptLatestBaselineKeepDraft(); RefreshAll(); };
            _tagCancel.clicked += () => { _controller.CancelTagEditing(); RefreshAll(); };
        }

        private static VisualElement RootOf(VisualElement element)
        {
            VisualElement current = element;
            while (current != null && current.parent != null && !current.ClassListContains("v2-overlay") &&
                   !current.ClassListContains("v2-side-panel"))
                current = current.parent;
            return current ?? element;
        }

        private bool ParentOfPopupOnly(object target)
        {
            return ReferenceEquals(target, _popupLayer.Q<VisualElement>("v2-popup-scrim"));
        }

        private bool ParentOfPreviewOnly(object target)
        {
            return ReferenceEquals(target, _previewOverlay.Q<VisualElement>("v2-preview-scrim"));
        }

        private void OnRootPointerDown(PointerDownEvent evt)
        {
            if (_disposed || evt.button != 1)
                return;
            if (_popupOpen || _previewOpen || _infoOpen || _tagOpen)
            {
                evt.StopPropagation();
                return;
            }
            if (ReferenceEquals(evt.target, _root) || ReferenceEquals(evt.target, _frame))
            {
                evt.StopPropagation();
                ShowEagleCanvasLayoutMenu(new Vector2(evt.position.x, evt.position.y));
            }
        }

        private void OnWallPointerDown(PointerDownEvent evt)
        {
            if (_disposed || evt.button != 1)
                return;
            evt.StopPropagation();
            ShowEagleCanvasLayoutMenu(new Vector2(evt.position.x, evt.position.y));
        }

        private void OnEditorUpdate()
        {
            if (_disposed)
                return;
            _grid.Tick();
            if (_pendingRestoreTarget != null)
                CompleteDeferredFocusRestore();
            // External Shader/property/target destruction does not fire a
            // controller event. Poll only the lightweight apply state and
            // touch the action button when its state/tooltip actually changes;
            // never rebuild or refresh the grid from this per-editor tick.
            RefreshApplyButtonState();
            if (_nextAutomaticUpdateCheckAt > 0d &&
                EditorApplication.timeSinceStartup >= _nextAutomaticUpdateCheckAt)
            {
                _nextAutomaticUpdateCheckAt = -1d;
                if (!_updateCheckInFlight)
                    _ = CheckForUpdatesAsync();
            }
        }

        private void OnControllerChanged()
        {
            if (!_disposed)
                RefreshAll();
        }

        private void OnThumbnailProgress()
        {
            if (_disposed)
                return;
            RefreshInspectorRail(_controller.SelectedItem);
            if (_popupOpen || _previewOpen || _infoOpen || _tagOpen)
                return;
            UpdateBusyAndButtons();
        }

        private void OnSearchKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                ApplySearch();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                ClosePopup();
            }
        }

        private void OnRootKeyDown(KeyDownEvent evt)
        {
            HandleRootKeyDown(evt);
        }

        internal bool HandleRootKeyDown(KeyDownEvent evt, object targetOverride = null)
        {
            if (_disposed || evt == null)
                return false;
            object target = targetOverride ?? evt.target;
            bool modalOpen = _popupOpen || _previewOpen || _tagOpen || _infoOpen;
            bool control = evt.ctrlKey || evt.commandKey;
            if (_inlineSearchActive && IsInsideToolbarSearch(target))
                return false;
            if (_inlineSearchActive && evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _controller.CommitSearchNow();
                EndInlineSearch(true);
                RefreshAll();
                return true;
            }
            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                if (_popupOpen)
                {
                    if (!StepMenuBack())
                        ClosePopup();
                }
                else if (_previewOpen) ClosePreview();
                else if (_tagOpen) CloseTagPanel();
                else if (_infoOpen) CloseInfoPanel();
                else if (_filterBarOpen) SetFilterBarOpen(false);
                return modalOpen;
            }
            if (modalOpen)
            {
                if (IsInsideAnyOverlay(target))
                    return false; // Preserve internal menu/field/button navigation.
                // The overlay owns input. Even if a recycled grid card still
                // has UI Toolkit focus, background arrows/Enter/Space/hotkeys
                // must never select/import while the menu or side panel is open.
                evt.StopPropagation();
                evt.PreventDefault();
                return true;
            }
            if (control && evt.shiftKey && evt.keyCode == KeyCode.F)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                ShowToolbarFilterMenu();
                return true;
            }
            if (control && evt.keyCode == KeyCode.F)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                ShowSearch();
                return true;
            }
            if (control && evt.keyCode == KeyCode.R)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _ = _controller.RefreshCatalogAsync();
                return true;
            }
            if (control && evt.keyCode == KeyCode.Alpha1)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _controller.SetPreviewChannel(PreviewChannel.Rgb);
                return true;
            }
            if (control && evt.keyCode == KeyCode.Alpha4)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _controller.SetPreviewChannel(PreviewChannel.Alpha);
                return true;
            }
            if (evt.keyCode == KeyCode.Space)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                OpenPreview(false);
                return true;
            }
            if (evt.keyCode == KeyCode.T)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _ = OpenTagEditorAsync();
                return true;
            }
            return false;
        }

        private bool IsInsideAnyOverlay(object target)
        {
            VisualElement element = target as VisualElement;
            while (element != null)
            {
                if (ReferenceEquals(element, _popupLayer) ||
                    ReferenceEquals(element, _previewOverlay) ||
                    ReferenceEquals(element, _tagPanel) ||
                    ReferenceEquals(element, _infoPanel))
                    return true;
                element = element.parent;
            }
            return false;
        }

        private void RememberBackgroundFocus(VisualElement fallback, string itemId = null)
        {
            if (!string.IsNullOrEmpty(itemId) && fallback != null)
            {
                // Right-click selects its target before the menu opens. The
                // previously focused card (possibly another item) must not
                // override the newly selected context item.
                _focusReturn = fallback;
                _focusReturnItemId = itemId;
                return;
            }
            VisualElement focused = null;
            try
            {
                PropertyInfo controllerProperty = typeof(VisualElement).GetProperty(
                    "focusController", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object controller = controllerProperty != null ? controllerProperty.GetValue(_root) : null;
                if (controller != null)
                {
                    PropertyInfo focusedProperty = controller.GetType().GetProperty(
                        "focusedElement", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (focusedProperty != null)
                        focused = focusedProperty.GetValue(controller) as VisualElement;
                }
            }
            catch
            {
                focused = null;
            }
            if (focused != null && !IsInsideAnyOverlay(focused))
            {
                _focusReturn = focused;
                _focusReturnItemId = _grid.GetCardItemId(focused);
                if (string.IsNullOrEmpty(_focusReturnItemId) && !string.IsNullOrEmpty(itemId))
                    _focusReturnItemId = itemId;
            }
            else if (fallback != null)
            {
                _focusReturn = fallback;
                _focusReturnItemId = !string.IsNullOrEmpty(itemId)
                    ? itemId : _grid.GetCardItemId(fallback);
            }
        }

        private bool TryFocusAttached(VisualElement element)
        {
            if (element == null || _root == null || element.panel == null ||
                _root.panel == null || !ReferenceEquals(element.panel, _root.panel))
                return false;
            try
            {
                element.Focus();
            }
            catch
            {
                return false;
            }
            return _root.focusController != null &&
                   ReferenceEquals(_root.focusController.focusedElement, element);
        }

        private void RestoreBackgroundFocus()
        {
            VisualElement target = _focusReturn;
            string itemId = _focusReturnItemId;
            _focusReturn = null;
            _focusReturnItemId = string.Empty;
            _pendingRestoreTarget = null;
            _pendingRestoreItemId = string.Empty;
            EditorApplication.delayCall -= CompleteDeferredFocusRestore;
            _lastRestoredFocusTarget = null;
            _lastRestoreFellBack = false;
            _lastRestoreDiagnostic = "item=" + (itemId ?? string.Empty) +
                                     ";targetPanel=" + (target != null && target.panel != null);
            VisualElement desired = null;
            bool fallback = false;
            if (!string.IsNullOrEmpty(itemId))
            {
                // Always prefer the current DOM for the remembered item. The
                // old element may have been recycled, or the original fallback
                // may have been root because the row had not been built yet.
                VisualElement currentCard = _grid.GetCardElement(itemId);
                desired = currentCard != null && currentCard.panel != null &&
                          _root.panel != null && ReferenceEquals(currentCard.panel, _root.panel)
                    ? currentCard : _root;
                fallback = ReferenceEquals(desired, _root);
            }
            else if (target != null && target.panel != null &&
                     _root.panel != null && ReferenceEquals(target.panel, _root.panel))
                desired = target;
            else
            {
                // Search/layout rebuild can recycle the originally focused
                // card. Reacquire the currently selected attached card.
                VisualElement selectedCard = _grid.GetCardElement(_controller.SelectedItemId);
                desired = selectedCard != null && selectedCard.panel != null &&
                          _root.panel != null && ReferenceEquals(selectedCard.panel, _root.panel)
                    ? selectedCard : _root;
                fallback = ReferenceEquals(desired, _root);
            }
            if (desired != null && TryFocusAttached(desired))
            {
                _lastRestoredFocusTarget = desired;
                _lastRestoreFellBack = fallback;
                return;
            }
            // During the key event that hides an overlay the old menu control
            // may still be registered as focused, so an immediate Focus() can
            // be refused. Retry after event dispatch on Unity's next tick; if
            // the row detached meanwhile, reacquire by item id then fall back.
            _lastRestoreDiagnostic += ";deferredImmediateFocusRefused=" + (desired != null);
            _pendingRestoreTarget = desired;
            _pendingRestoreItemId = itemId ?? string.Empty;
            _pendingRestoreFallback = fallback;
            EditorApplication.delayCall -= CompleteDeferredFocusRestore;
            EditorApplication.delayCall += CompleteDeferredFocusRestore;
        }

        private void CompleteDeferredFocusRestore()
        {
            EditorApplication.delayCall -= CompleteDeferredFocusRestore;
            if (_disposed)
                return;
            VisualElement desired = _pendingRestoreTarget;
            string itemId = _pendingRestoreItemId;
            bool fallback = _pendingRestoreFallback;
            _pendingRestoreTarget = null;
            _pendingRestoreItemId = string.Empty;
            _pendingRestoreFallback = false;
            if (!string.IsNullOrEmpty(itemId))
            {
                VisualElement currentCard = _grid.GetCardElement(itemId);
                if (currentCard != null && TryFocusAttached(currentCard))
                {
                    _lastRestoredFocusTarget = currentCard;
                    _lastRestoreFellBack = false;
                    return;
                }
                TryFocusAttached(_root);
                _lastRestoredFocusTarget = _root;
                _lastRestoreFellBack = true;
                return;
            }
            if (desired != null && TryFocusAttached(desired))
            {
                _lastRestoredFocusTarget = desired;
                _lastRestoreFellBack = fallback;
                return;
            }
            TryFocusAttached(_root);
            _lastRestoredFocusTarget = _root;
            _lastRestoreFellBack = true;
        }

        private void ApplySearch()
        {
            _controller.CommitSearchNow();
            ClosePopup();
            RefreshAll();
        }

        public void ShowSearch()
        {
            if (_disposed)
                return;
            if (_popupOpen)
                ClosePopup();
            CloseSidePanels();
            RememberBackgroundFocus(_toolbarSearchButton);
            _inlineSearchActive = true;
            _toolbarSearchHint.style.display = DisplayStyle.None;
            _toolbarSearchInput.SetValueWithoutNotify(_controller.SearchText ?? string.Empty);
            _toolbarSearchClear.EnableInClassList("is-hidden",
                string.IsNullOrEmpty(_controller.SearchText));
            _toolbarSearchClear.style.display = string.IsNullOrEmpty(_controller.SearchText)
                ? DisplayStyle.None : DisplayStyle.Flex;
            _toolbarSearchInput.Focus();
            _toolbarSearchInput.SelectAll();
        }

        private void OnInlineSearchKeyDown(KeyDownEvent evt)
        {
            if (!_inlineSearchActive)
                return;
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter ||
                evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _controller.CommitSearchNow();
                EndInlineSearch(true);
                RefreshAll();
            }
        }

        private void EndInlineSearch(bool restoreFocus)
        {
            if (!_inlineSearchActive)
                return;
            _inlineSearchActive = false;
            _toolbarSearchInput.Blur();
            _toolbarSearchClear.AddToClassList("is-hidden");
            _toolbarSearchClear.style.display = DisplayStyle.None;
            _toolbarSearchHint.style.display = DisplayStyle.None;
            if (restoreFocus)
                RestoreBackgroundFocus();
        }

        private bool IsInsideToolbarSearch(object target)
        {
            VisualElement element = target as VisualElement;
            while (element != null)
            {
                if (ReferenceEquals(element, _toolbarSearchBox))
                    return true;
                element = element.parent;
            }
            return false;
        }

        private PickerMenuModel _menuModel;
        private bool _menuInSubmenu;

        private void ShowMoreMenu()
        {
            if (_disposed)
                return;
            PickerMenuModel model = _commands.Build(PickerMenuSurface.More);
            ShowMenuAt(model, new Vector2(-1f, -1f), _toolbarFilterButton);
        }

        private void ShowToolbarArrangementPanel()
        {
            if (_disposed)
                return;
            Rect buttonBounds = _toolbarSortButton.worldBound;
            Rect rootBounds = _root.worldBound;
            var position = new Vector2(
                buttonBounds.xMin - rootBounds.xMin - 200f,
                buttonBounds.yMax - rootBounds.yMin + 4f);
            // Native toolbar arrangement keeps the selected material; only the
            // canvas's blank right-click gesture is allowed to clear selection.
            ShowEagleCanvasLayoutMenu(position, false);
        }

        private void ShowRailFilterMenu()
        {
            ShowFilterPanel(_railFilterButton);
        }

        private void ShowToolbarFilterMenu()
        {
            ShowFilterPanel(_toolbarFilterButton);
        }

        /// <summary>
        /// Toolbar funnel and Ctrl+Shift+F toggle the native-style horizontal
        /// filter condition bar below the toolbar. It is never the layout or
        /// display menu. Each chip opens its own condition list.
        /// </summary>
        private void ShowFilterPanel(VisualElement anchor)
        {
            if (_disposed)
                return;
            if (_popupOpen)
                ClosePopup();
            SetFilterBarOpen(!_filterBarOpen);
            if (_filterBarOpen)
                RememberBackgroundFocus(anchor);
        }

        private void SetFilterBarOpen(bool open)
        {
            _filterBarOpen = open;
            _filterBar.EnableInClassList("is-hidden", !open);
            _filterBar.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open && _popupOpen)
                ClosePopup();
        }

        private void ClearFilterConditions()
        {
            _controller.ClearConditionFilters();
        }

        private void BeginFilterMenu(VisualElement anchor)
        {
            _filterMenuAnchor = anchor;
            if (_aboutOpen)
                ClosePopup();
            CloseSidePanels();
            RememberBackgroundFocus(anchor);
            _popupOpen = true;
            _menuModel = null;
            _menuInSubmenu = false;
            _popupTitle.text = "筛选";
            _popupTitle.AddToClassList("is-hidden");
            _popupPanel.RemoveFromClassList("is-layout");
            _searchRow.RemoveFromClassList("is-hidden");
            _menuFilterRow.RemoveFromClassList("is-hidden");
            _globalSearchRow.AddToClassList("is-hidden");
            _menuFilter.SetValueWithoutNotify(string.Empty);
            _menuFilterHint.style.display = DisplayStyle.Flex;
            _filterMenuOpen = true;
            _filterOptionRows.Clear();
            _filterOptionTexts.Clear();
            _popupItems.Clear();
            _popupScroll.scrollOffset = Vector2.zero;
        }

        private void PresentFilterMenu()
        {
            _popupLayer.RemoveFromClassList("is-hidden");
            float rootWidth = _root.resolvedStyle.width;
            float rootHeight = _root.resolvedStyle.height;
            if (float.IsNaN(rootWidth) || rootWidth <= 0f) rootWidth = 640f;
            if (float.IsNaN(rootHeight) || rootHeight <= 0f) rootHeight = 480f;
            float preferredLeft = 245f;
            if (_filterMenuAnchor != null && _filterMenuAnchor.panel != null && _root.panel != null)
                preferredLeft = _filterMenuAnchor.worldBound.xMin - _root.worldBound.xMin;
            _popupPanel.style.left = Mathf.Max(8f, Mathf.Min(preferredLeft, rootWidth - 273f - 8f));
            _popupPanel.style.top = Mathf.Max(8f, Mathf.Min(78f, rootHeight - 100f));
            for (int i = 0; i < _popupItems.childCount; i++)
            {
                if (_popupItems[i] is Button)
                {
                    _popupItems[i].Focus();
                    break;
                }
            }
        }

        private void ShowFilterFormatMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            AddFilterHeading("格式");
            List<PickerExtensionOption> formats = _controller.GetExtensionMenuOptions();
            bool anyCondition = _controller.IncludedExtensions.Count > 0 || _controller.ExcludedExtensions.Count > 0;
            for (int i = 0; i < formats.Count; i++)
            {
                PickerExtensionOption option = formats[i];
                bool active = option.value == string.Empty
                    ? !anyCondition
                    : ContainsText(_controller.IncludedExtensions, option.value);
                bool excluded = option.value != string.Empty && ContainsText(_controller.ExcludedExtensions, option.value);
                AddFilterOption(option.label, option.count, active, excluded, () =>
                {
                    if (option.value == string.Empty)
                        _controller.SetExtensionFilter(string.Empty);
                    else
                        _controller.ToggleExtensionFilter(option.value, false);
                    RefreshAll();
                    ShowFilterFormatMenu(anchor);
                }, option.value == string.Empty ? (Action)null : () =>
                {
                    _controller.ToggleExtensionFilter(option.value, true);
                    RefreshAll();
                    ShowFilterFormatMenu(anchor);
                });
            }
            AddFilterFooter("选择 左键  排除 右键");
            PresentFilterMenu();
        }

        private void ShowFilterFolderMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            AddFilterHeading("目录");
            bool anyCondition = _controller.IncludedFolderIds.Count > 0 || _controller.ExcludedFolderIds.Count > 0;
            AddFilterOption("全部目录", string.Empty, !anyCondition, false,
                () => { _controller.ClearFolderConditions(); RefreshAll(); ShowFilterFolderMenu(anchor); });
            if (_controller.Snapshot != null)
            {
                IReadOnlyList<CatalogFolderNode> nodes = _controller.Snapshot.FolderNodesInOrder;
                for (int i = 0; i < nodes.Count; i++)
                {
                    CatalogFolderNode node = nodes[i];
                    string indent = new string(' ', Mathf.Clamp(node.Depth, 0, 6) * 2);
                    bool active = ContainsText(_controller.IncludedFolderIds, node.Id);
                    bool excluded = ContainsText(_controller.ExcludedFolderIds, node.Id);
                    AddFilterOption(indent + node.Name, _controller.GetFolderCount(node.Id).ToString("N0"),
                        active, excluded, () =>
                        {
                            _controller.ToggleFolderCondition(node.Id, false);
                            RefreshAll();
                            ShowFilterFolderMenu(anchor);
                        }, () =>
                        {
                            _controller.ToggleFolderCondition(node.Id, true);
                            RefreshAll();
                            ShowFilterFolderMenu(anchor);
                        });
                }
            }
            AddFilterFooter("选择 左键  排除 右键");
            PresentFilterMenu();
        }

        private void ShowFilterTagMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            AddFilterHeading("标签");
            var logic = new Button();
            logic.AddToClassList("v2-filter-logic");
            logic.text = "逻辑：" + (_controller.MatchAllTags ? "全部匹配（AND）" : "任一匹配（OR）") + "  ⇄";
            logic.tooltip = "切换已选包含标签的匹配逻辑；排除标签始终排除";
            logic.clicked += () =>
            {
                _controller.SetTagMatchAll(!_controller.MatchAllTags);
                RefreshAll();
                ShowFilterTagMenu(anchor);
            };
            _popupItems.Add(logic);
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            CatalogSnapshot snapshot = _controller.Snapshot;
            if (snapshot != null)
            {
                for (int i = 0; i < snapshot.Entries.Count; i++)
                {
                    CatalogEntry entry = snapshot.Entries[i];
                    if (!entry.IsImportable)
                        continue;
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int t = 0; t < entry.Tags.Count; t++)
                    {
                        string tag = (entry.Tags[t] ?? string.Empty).Trim();
                        if (tag.Length > 0 && seen.Add(tag))
                            counts[tag] = counts.TryGetValue(tag, out int n) ? n + 1 : 1;
                    }
                }
            }
            var tags = new List<string>(counts.Keys);
            tags.Sort(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tags.Count; i++)
            {
                string tag = tags[i];
                AddFilterOption(tag, counts[tag].ToString("N0"),
                    ContainsText(_controller.IncludedTags, tag), ContainsText(_controller.ExcludedTags, tag),
                    () =>
                    {
                        _controller.ToggleTagFilter(tag, false);
                        RefreshAll();
                        ShowFilterTagMenu(anchor);
                    }, () =>
                    {
                        _controller.ToggleTagFilter(tag, true);
                        RefreshAll();
                        ShowFilterTagMenu(anchor);
                    });
            }
            if (tags.Count == 0)
                AddFilterEmpty("当前库没有真实标签");
            AddFilterFooter("选择 左键  排除 右键");
            PresentFilterMenu();
        }

        private void ShowFilterShapeMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            AddFilterHeading("形状");
            CatalogShape[] shapeValues =
            {
                CatalogShape.Horizontal, CatalogShape.Vertical, CatalogShape.Square,
                CatalogShape.LongHorizontal, CatalogShape.LongVertical
            };
            string[] shapeLabels = { "横图", "竖图", "方形", "细长横图", "细长竖图" };
            var counts = new int[shapeValues.Length];
            CatalogSnapshot snapshot = _controller.Snapshot;
            if (snapshot != null)
            {
                for (int i = 0; i < snapshot.Entries.Count; i++)
                {
                    CatalogEntry entry = snapshot.Entries[i];
                    if (!entry.IsImportable)
                        continue;
                    CatalogShape shape = CatalogQueryEngine.ClassifyShape(entry.Width, entry.Height);
                    counts[(int)shape]++;
                }
            }
            for (int i = 0; i < shapeValues.Length; i++)
            {
                CatalogShape shape = shapeValues[i];
                AddFilterOption(shapeLabels[i], counts[i].ToString("N0"),
                    ContainsValue(_controller.Shapes, shape), false, () =>
                    {
                        _controller.ToggleShapeFilter(shape);
                        RefreshAll();
                        ShowFilterShapeMenu(anchor);
                    });
            }
            AddFilterOption("自定", "—", false, false, null, null, false);
            AddFilterFooter("左键选择 / 取消选择（自定宽高比未支持）");
            PresentFilterMenu();
        }

        private void ShowFilterRatingMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            AddFilterHeading("评分");
            var counts = new int[6];
            CatalogSnapshot snapshot = _controller.Snapshot;
            if (snapshot != null)
            {
                for (int i = 0; i < snapshot.Entries.Count; i++)
                {
                    CatalogEntry entry = snapshot.Entries[i];
                    if (!entry.IsImportable)
                        continue;
                    counts[Mathf.Clamp(entry.Rating, 0, 5)]++;
                }
            }
            AddFilterOption("尚未评分", counts[0].ToString("N0"), _controller.IncludeUnrated, false, () =>
            {
                _controller.ToggleUnratedFilter();
                RefreshAll();
                ShowFilterRatingMenu(anchor);
            });
            for (int rating = 5; rating >= 1; rating--)
            {
                int value = rating;
                string stars = new string('★', rating) + new string('☆', 5 - rating);
                AddFilterOption(stars, counts[rating].ToString("N0"),
                    ContainsValue(_controller.Ratings, value), false, () =>
                    {
                        _controller.ToggleRatingFilter(value);
                        RefreshAll();
                        ShowFilterRatingMenu(anchor);
                    });
            }
            AddFilterFooter("左键选择 / 取消选择");
            PresentFilterMenu();
        }

        private void ShowFilterColorMenu(VisualElement anchor)
        {
            BeginFilterMenu(anchor);
            _menuFilterRow.AddToClassList("is-hidden");
            AddFilterHeading("颜色");
            string[] swatches =
            {
                "E53935", "FB8C00", "FDD835", "43A047", "00ACC1", "1E88E5", "5E35B1", "D81B60",
                "6D4C41", "757575", "B0BEC5", "FFFFFF", "212121", "90CAF9", "FFCC80", "C8E6C9"
            };
            var grid = new VisualElement();
            grid.AddToClassList("v2-filter-color-grid");
            for (int i = 0; i < swatches.Length; i++)
            {
                string hex = swatches[i];
                var swatch = new Button();
                swatch.AddToClassList("v2-filter-color-swatch");
                if (string.Equals(_controller.ColorHex, hex, StringComparison.OrdinalIgnoreCase))
                    swatch.AddToClassList("is-active");
                swatch.style.backgroundColor = new StyleColor(ColorUtilityFromHex(hex));
                swatch.tooltip = "#" + hex;
                swatch.clicked += () =>
                {
                    _controller.SetColorFilter(hex, _controller.ColorAccuracy);
                    RefreshAll();
                    ShowFilterColorMenu(anchor);
                };
                grid.Add(swatch);
            }
            _popupItems.Add(grid);
            var hexField = new TextField();
            hexField.AddToClassList("v2-filter-color-hex");
#if UNITY_2023_1_OR_NEWER
            hexField.textEdition.placeholder = "#RRGGBB";
#endif
            hexField.SetValueWithoutNotify(_controller.ColorHex ?? string.Empty);
            hexField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    _controller.SetColorFilter(hexField.value, _controller.ColorAccuracy);
                    RefreshAll();
                    ShowFilterColorMenu(anchor);
                }
            });
            _popupItems.Add(hexField);
            var apply = new Button();
            apply.AddToClassList("v2-filter-color-apply");
            apply.text = "应用颜色（清除则恢复全部）";
            apply.clicked += () =>
            {
                _controller.SetColorFilter(hexField.value, _controller.ColorAccuracy);
                RefreshAll();
                ShowFilterColorMenu(anchor);
            };
            _popupItems.Add(apply);
            var accuracyRow = new VisualElement();
            accuracyRow.AddToClassList("v2-filter-accuracy-row");
            var accuracyLabel = new Label("准确度");
            accuracyLabel.AddToClassList("v2-filter-accuracy-label");
            accuracyRow.Add(accuracyLabel);
            float[] accuracyValues = { 40f, 70f, 92f };
            string[] accuracyLabels = { "宽松", "标准", "严格" };
            for (int i = 0; i < accuracyValues.Length; i++)
            {
                float value = accuracyValues[i];
                var button = new Button();
                button.AddToClassList("v2-filter-accuracy-button");
                if (Mathf.Abs(_controller.ColorAccuracy - value) < 1f)
                    button.AddToClassList("is-active");
                button.text = accuracyLabels[i] + " " + (int)value + "%";
                button.clicked += () =>
                {
                    _controller.SetColorFilter(_controller.ColorHex, value);
                    RefreshAll();
                    ShowFilterColorMenu(anchor);
                };
                accuracyRow.Add(button);
            }
            _popupItems.Add(accuracyRow);
            AddFilterFooter("点击色块或输入 #RRGGBB；颜色来自真实调色板元数据");
            PresentFilterMenu();
        }

        private static Color32 ColorUtilityFromHex(string hex)
        {
            int rgb = int.Parse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture);
            return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
        }

        private static bool ContainsText(IReadOnlyList<string> values, string value)
        {
            if (values == null)
                return false;
            for (int i = 0; i < values.Count; i++)
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool ContainsValue<T>(IReadOnlyList<T> values, T value)
        {
            if (values == null)
                return false;
            for (int i = 0; i < values.Count; i++)
                if (EqualityComparer<T>.Default.Equals(values[i], value))
                    return true;
            return false;
        }

        private static string FilterChipText(
            string fallback, IReadOnlyList<string> included, IReadOnlyList<string> excluded)
        {
            int total = (included != null ? included.Count : 0) + (excluded != null ? excluded.Count : 0);
            if (total == 0)
                return fallback;
            if (included != null && included.Count == 1 && (excluded == null || excluded.Count == 0))
                return included[0];
            if (excluded != null && excluded.Count == 1 && (included == null || included.Count == 0))
                return "排除 " + excluded[0];
            return fallback + " · " + total;
        }

        private static string ShapeFilterLabel(CatalogShape shape)
        {
            switch (shape)
            {
                case CatalogShape.Horizontal: return "横图";
                case CatalogShape.Vertical: return "竖图";
                case CatalogShape.Square: return "方形";
                case CatalogShape.LongHorizontal: return "细长横图";
                case CatalogShape.LongVertical: return "细长竖图";
                default: return "形状";
            }
        }

        private void AddFilterEmpty(string text)
        {
            var label = new Label(text);
            label.AddToClassList("v2-filter-heading");
            _popupItems.Add(label);
        }

        private void AddFilterFooter(string text)
        {
            var footer = new Label(text);
            footer.AddToClassList("v2-filter-footer");
            _popupItems.Add(footer);
        }

        private void ApplyFilterMenuSearch(string rawQuery)
        {
            string query = (rawQuery ?? string.Empty).Trim();
            for (int i = 0; i < _filterOptionRows.Count; i++)
            {
                bool visible = query.Length == 0 ||
                    _filterOptionTexts[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                _filterOptionRows[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void AddFilterBackRow(VisualElement anchor)
        {
            var back = new Button();
            back.AddToClassList("v2-filter-clear");
            back.text = "‹ 返回";
            back.clicked += () => ClosePopup();
            _popupItems.Add(back);
        }

        private void AddFilterMenuOption(string label, Action onClick)
        {
            var row = new Button();
            row.AddToClassList("v2-filter-option-row");
            var text = new Label(label);
            text.AddToClassList("v2-filter-option-label");
            row.Add(text);
            var arrow = new Label("›");
            arrow.AddToClassList("v2-filter-option-check");
            row.Add(arrow);
            row.clicked += onClick;
            _popupItems.Add(row);
        }

        private void AddFilterRootClear(VisualElement anchor)
        {
            AddLayoutSeparator();
            var clear = new Button();
            clear.AddToClassList("v2-filter-clear");
            clear.text = "清除筛选条件";
            clear.tooltip = "清除格式、集合与目录筛选；不修改顶部搜索文字";
            clear.clicked += () =>
            {
                ClearFilterConditions();
                RefreshAll();
                ShowFilterPanel(anchor);
            };
            _popupItems.Add(clear);
        }

        private void AddFilterHeading(string text)
        {
            var heading = new Label(text);
            heading.AddToClassList("v2-filter-heading");
            _popupItems.Add(heading);
        }

        private void AddFilterOption(
            string label, string count, bool active, bool excluded, Action onClick,
            Action onExclude = null, bool enabled = true)
        {
            var row = new Button();
            row.AddToClassList("v2-filter-option-row");
            row.SetEnabled(enabled);
            var check = new VisualElement();
            check.AddToClassList("v2-filter-checkbox");
            if (active || excluded)
                check.AddToClassList("is-checked");
            if (excluded)
            {
                check.AddToClassList("is-excluded");
                row.AddToClassList("is-excluded");
            }
            var tick = new Label(excluded ? "−" : (active ? "✓" : string.Empty));
            tick.AddToClassList("v2-filter-checkbox-tick");
            check.Add(tick);
            row.Add(check);
            var text = new Label(label);
            text.AddToClassList("v2-filter-option-label");
            row.Add(text);
            if (!string.IsNullOrEmpty(count))
            {
                var countLabel = new Label(count);
                countLabel.AddToClassList("v2-filter-option-count");
                row.Add(countLabel);
            }
            row.clicked += onClick;
            if (onExclude != null)
            {
                row.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 1)
                        return;
                    evt.StopPropagation();
                    onExclude();
                });
            }
            _popupItems.Add(row);
            _filterOptionRows.Add(row);
            _filterOptionTexts.Add(label ?? string.Empty);
        }

        private void ShowMenuAt(
            PickerMenuModel model, Vector2 position, VisualElement focusFallback = null, string focusItemId = null)
        {
            if (_disposed || model == null)
                return;
            if (_aboutOpen)
                ClosePopup();
            CloseSidePanels();
            RememberBackgroundFocus(focusFallback, focusItemId);
            _popupOpen = true;
            _menuModel = model;
            _popupTitle.text = model.title;
            _popupTitle.AddToClassList("is-hidden");
            _popupPanel.RemoveFromClassList("is-layout");
            _searchRow.RemoveFromClassList("is-hidden");
            _menuFilterRow.RemoveFromClassList("is-hidden");
            _globalSearchRow.AddToClassList("is-hidden");
            _menuFilter.SetValueWithoutNotify(string.Empty);
            _menuFilterHint.style.display = DisplayStyle.Flex;
            _menuFilterHint.style.display = DisplayStyle.Flex;
            _popupItems.Clear();
            _popupScroll.scrollOffset = Vector2.zero;
            _menuInSubmenu = false;
            Button firstEnabled = RenderMenuNodes(model, model.roots, false);
            _popupLayer.RemoveFromClassList("is-hidden");
            // Estimate the popup height from rows/headings; the ScrollView
            // caps the body at 390px. Always keep the whole panel inside the
            // current root so its leading primary action stays visible even
            // when opened near the bottom or right window edge.
            float estimatedHeight = 12f + 40f + model.items.Count * 28f + 10f;
            float rootWidth = _root.resolvedStyle.width;
            float rootHeight = _root.resolvedStyle.height;
            if (float.IsNaN(rootWidth) || rootWidth <= 0f) rootWidth = 640f;
            if (float.IsNaN(rootHeight) || rootHeight <= 0f) rootHeight = 480f;
            if (position.x < 0f || float.IsNaN(position.x) || float.IsNaN(position.y))
            {
                position = new Vector2(Mathf.Max(8f, rootWidth - 273f - 8f), Mathf.Max(8f, rootHeight - estimatedHeight - 44f));
            }
            else
            {
                position.x = Mathf.Min(position.x, Mathf.Max(8f, rootWidth - 273f - 8f));
                position.y = Mathf.Min(position.y, Mathf.Max(8f, rootHeight - estimatedHeight - 8f));
                position.y = Mathf.Max(8f, position.y);
            }
            _popupPanel.style.left = Mathf.Max(8f, position.x);
            _popupPanel.style.top = Mathf.Max(8f, position.y);
            if (firstEnabled != null)
                firstEnabled.Focus();
        }

        private Button RenderMenuNodes(PickerMenuModel model, IList<PickerMenuNode> nodes, bool submenu)
        {
            _popupItems.Clear();
            _popupScroll.scrollOffset = Vector2.zero;
            _menuInSubmenu = submenu;
            Button firstEnabled = null;
            if (submenu)
            {
                var back = new Button();
                back.AddToClassList("v2-menu-item");
                back.AddToClassList("v2-menu-back");
                back.text = "‹ 返回";
                back.clicked += () => RenderMenuNodes(model, model.roots, false).Focus();
                _popupItems.Add(back);
                firstEnabled = back;
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                PickerMenuNode node = nodes[i];
                bool groupBoundary = i > 0 && (node.HasChildren || nodes[i - 1].HasChildren);
                if ((groupBoundary || (node.item != null && node.item.separatorBefore)) && _popupItems.childCount > 0)
                {
                    var separator = new VisualElement();
                    separator.AddToClassList("v2-menu-separator");
                    _popupItems.Add(separator);
                }
                var button = new Button();
                button.AddToClassList("v2-menu-item");
                bool primary = node.item != null && node.item.primary;
                if (primary)
                    button.AddToClassList("v2-primary-menu-item");
                button.text = string.Empty;
                bool checkedNow = node.item != null && !string.IsNullOrEmpty(node.item.checkedMark);
                string displayLabel = node.label ?? string.Empty;
                if (checkedNow)
                {
                    string trimmed = displayLabel.TrimEnd();
                    if (trimmed.EndsWith("●", StringComparison.Ordinal) ||
                        trimmed.EndsWith("✓", StringComparison.Ordinal))
                        displayLabel = trimmed.Substring(0, trimmed.Length - 1).TrimEnd();
                }
                button.userData = displayLabel;
                var check = new Label(checkedNow ? "✓" : string.Empty);
                check.AddToClassList("v2-menu-check");
                PickerIconKind? menuIcon = MenuIconFor(node);
                if (!checkedNow && menuIcon.HasValue)
                {
                    Texture2D iconTexture = PickerIcons.Get(menuIcon.Value, EditorGUIUtility.pixelsPerPoint);
                    if (iconTexture != null)
                    {
                        check.text = string.Empty;
                        check.AddToClassList("has-asset");
                        check.style.backgroundImage = new StyleBackground(iconTexture);
                    }
                }
                button.Add(check);
                var label = new Label(displayLabel);
                label.AddToClassList("v2-menu-label");
                button.Add(label);
                if (!node.HasChildren && !string.IsNullOrEmpty(node.value) && node.item != null &&
                    node.item.command == PickerCommandKind.SetBackground)
                {
                    var current = new Label(string.Empty);
                    current.AddToClassList("v2-menu-current");
                    button.Add(current);
                }
                else if (node.HasChildren && !string.IsNullOrEmpty(node.value))
                {
                    var current = new Label(node.value);
                    current.AddToClassList("v2-menu-current");
                    button.Add(current);
                }
                var shortcut = new Label(node.shortcut ?? string.Empty);
                shortcut.AddToClassList("v2-menu-shortcut");
                button.Add(shortcut);
                if (node.HasChildren)
                {
                    var arrow = new Label("›");
                    arrow.AddToClassList("v2-menu-arrow");
                    button.Add(arrow);
                }
                button.tooltip = string.IsNullOrEmpty(node.disabledReason)
                    ? node.label + (string.IsNullOrEmpty(node.shortcut) ? string.Empty : "（" + node.shortcut + "）")
                    : node.disabledReason;
                button.SetEnabled(node.enabled);
                PickerMenuNode captured = node;
                button.clicked += () =>
                {
                    if (captured.HasChildren)
                        OpenSubmenu(captured);
                    else if (captured.item != null)
                        _ = InvokeMenuItemAsync(captured.item);
                };
                button.RegisterCallback<KeyDownEvent>(evt => OnMenuNodeKeyDown(evt, captured, button));
                _popupItems.Add(button);
                if (firstEnabled == null && node.enabled)
                    firstEnabled = button;
            }
            return firstEnabled;
        }

        private static PickerIconKind? MenuIconFor(PickerMenuNode node)
        {
            if (node == null)
                return null;
            if (node.HasChildren)
            {
                switch (node.label)
                {
                    case "更多操作":
                    case "更多":
                    case "清理与设置":
                        return PickerIconKind.MoreDots;
                    case "显示通道与背景":
                        return PickerIconKind.Preview;
                    case "排序":
                        return PickerIconKind.Sort;
                    case "格式筛选":
                        return PickerIconKind.Filter;
                    case "缩略图":
                        return PickerIconKind.Density;
                    default:
                        return null;
                }
            }
            if (node.item == null)
                return null;
            switch (node.item.command)
            {
                case PickerCommandKind.Apply:
                case PickerCommandKind.ChooseImportFolder:
                    return PickerIconKind.Import;
                case PickerCommandKind.OpenSearch:
                case PickerCommandKind.ClearSearch:
                    return PickerIconKind.Search;
                case PickerCommandKind.ClearFilters:
                    return PickerIconKind.Filter;
                case PickerCommandKind.SetExtension:
                    return PickerIconKind.Filter;
                case PickerCommandKind.SetSort:
                    return PickerIconKind.Sort;
                case PickerCommandKind.SetDensity:
                    return PickerIconKind.Density;
                case PickerCommandKind.OpenInfo:
                    return PickerIconKind.Info;
                case PickerCommandKind.RefreshCatalog:
                case PickerCommandKind.ResetViewPreferences:
                    return PickerIconKind.Refresh;
                case PickerCommandKind.OpenTagEditor:
                    return PickerIconKind.Tag;
                case PickerCommandKind.LocateInEagle:
                    return PickerIconKind.OpenExternal;
                case PickerCommandKind.ReconcileLastOperation:
                    return PickerIconKind.Refresh;
                case PickerCommandKind.OpenPreview:
                case PickerCommandKind.SetChannel:
                case PickerCommandKind.SetBackground:
                case PickerCommandKind.CycleBackground:
                    return PickerIconKind.Preview;
                default:
                    return null;
            }
        }

        private void FilterRenderedMenu(string query)
        {
            if (_disposed || _popupItems == null)
                return;
            string normalized = (query ?? string.Empty).Trim();
            bool filtering = normalized.Length > 0;
            for (int i = 0; i < _popupItems.childCount; i++)
            {
                VisualElement child = _popupItems[i];
                if (child.ClassListContains("v2-menu-separator"))
                {
                    child.style.display = filtering ? DisplayStyle.None : DisplayStyle.Flex;
                    continue;
                }
                if (!(child is Button button))
                    continue;
                string label = button.userData as string ?? string.Empty;
                bool visible = !filtering || button.ClassListContains("v2-menu-back") ||
                    label.IndexOf(normalized, StringComparison.OrdinalIgnoreCase) >= 0;
                child.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void OpenSubmenu(PickerMenuNode node)
        {
            if (_disposed || _menuModel == null || node == null || !node.HasChildren)
                return;
            if (!_commands.IsContextCurrent(_menuModel.context))
            {
                ClosePopup();
                ShowNotice("菜单上下文已变化，旧菜单已关闭。");
                return;
            }
            _popupTitle.text = _menuModel.title + " / " + node.label;
            _menuFilter.SetValueWithoutNotify(string.Empty);
            _menuFilterHint.style.display = DisplayStyle.Flex;
            Button first = RenderMenuNodes(_menuModel, node.children, true);
            if (first != null)
                first.Focus();
        }

        private void OnMenuNodeKeyDown(KeyDownEvent evt, PickerMenuNode node, Button button)
        {
            if (_disposed || evt == null)
                return;
            if (evt.keyCode == KeyCode.RightArrow && node.HasChildren)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                OpenSubmenu(node);
                return;
            }
            if ((evt.keyCode == KeyCode.LeftArrow || evt.keyCode == KeyCode.Backspace) &&
                _menuInSubmenu && _menuModel != null)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                _popupTitle.text = _menuModel.title;
                Button first = RenderMenuNodes(_menuModel, _menuModel.roots, false);
                if (first != null)
                    first.Focus();
                return;
            }
            if (evt.keyCode != KeyCode.DownArrow && evt.keyCode != KeyCode.UpArrow)
                return;
            evt.StopPropagation();
            evt.PreventDefault();
            int index = button.parent != null ? button.parent.IndexOf(button) : -1;
            int count = _popupItems.childCount;
            int next = index;
            for (int step = 0; step < count; step++)
            {
                next = (next + (evt.keyCode == KeyCode.DownArrow ? 1 : count - 1)) % count;
                VisualElement candidate = _popupItems[next];
                if (candidate is Button b && b.enabledSelf)
                {
                    b.Focus();
                    break;
                }
            }
        }

        private bool StepMenuBack()
        {
            if (!_popupOpen || !_menuInSubmenu || _menuModel == null)
                return false;
            _popupTitle.text = _menuModel.title;
            Button first = RenderMenuNodes(_menuModel, _menuModel.roots, false);
            if (first != null)
                first.Focus();
            return true;
        }

        public async Task InvokeMenuItemAsync(PickerMenuItem item)
        {
            ClosePopup();
            PickerCommandExecution execution = await _commands.ExecuteAsync(item);
            if (execution.result == PickerCommandResult.StaleContext ||
                execution.result == PickerCommandResult.Disabled ||
                execution.result == PickerCommandResult.AlreadyRunning)
            {
                if (!string.IsNullOrEmpty(execution.message))
                    ShowNotice(execution.message);
            }
            else if (!string.IsNullOrEmpty(execution.message))
                ShowNotice(execution.message);
            RefreshAll();
        }

        private async void OnCardRightClick(EagleItem item, Vector2 position)
        {
            await OpenCardMenuForItemAsync(item, position);
        }

        /// <summary>
        /// Shared right-click selection entry. Selection is awaited first, then
        /// the item/library/result are checked again. A cancelled or superseded
        /// selection never opens a menu for the wrong image.
        /// </summary>
        public async Task<bool> OpenCardMenuForItemAsync(EagleItem item, Vector2 position)
        {
            if (_disposed || item == null)
                return false;
            if (!_controller.IsApplying)
                await _controller.RequestSelectItemAsync(item.id);
            if (_disposed)
                return false;
            EagleItem current = _controller.SelectedItem;
            if (current == null || !string.Equals(current.id, item.id, StringComparison.Ordinal))
                return false;
            PickerMenuModel model = _commands.Build(PickerMenuSurface.Image, current.id);
            if (!_commands.IsContextCurrent(model.context))
                return false;
            ShowMenuAt(model, position, _grid.GetCardElement(current.id) ?? _root, current.id);
            return true;
        }

        private void OnBlankRightClick(Vector2 position)
        {
            if (_disposed)
                return;
            ShowEagleCanvasLayoutMenu(position);
        }

        private void ShowEagleCanvasLayoutMenu(Vector2 position, bool clearCanvasSelection = true)
        {
            if (_disposed)
                return;
            if (_aboutOpen)
                ClosePopup();
            if (clearCanvasSelection)
                _controller.ClearSelectionForCanvasMenu();
            CloseSidePanels();
            RememberBackgroundFocus(_root);
            _menuModel = null;
            _menuInSubmenu = false;
            _popupOpen = true;
            _popupTitle.text = "布局与显示";
            _popupTitle.AddToClassList("is-hidden");
            _popupPanel.AddToClassList("is-layout");
            _searchRow.AddToClassList("is-hidden");
            _menuFilter.SetValueWithoutNotify(string.Empty);
            _menuFilterHint.style.display = DisplayStyle.Flex;
            _popupItems.Clear();
            _popupScroll.scrollOffset = Vector2.zero;
            _popupLayer.RemoveFromClassList("is-hidden");
            int densityIndex = PickerDensityScale.Clamp(_controller.Density);
            string[] densityLabels = new string[PickerDensityScale.Count];
            for (int i = 0; i < densityLabels.Length; i++)
                densityLabels[i] = PickerDensityScale.MenuLabel(i);
            AddLayoutControlRow("布局方式", CreateLayoutDropdown(
                "自适应 · " + PickerDensityScale.Label(densityIndex) + " ▾",
                PickerDensityScale.Tooltip(densityIndex) + "；等效于顶部密度滑轨",
                () => ShowLayoutSelectSubmenu("布局方式", densityLabels, densityIndex,
                    index => _controller.SetDensity(index), position)));
            var qualityGroup = new VisualElement();
            qualityGroup.AddToClassList("v2-layout-segment");
            var performanceSegment = new Button();
            performanceSegment.AddToClassList("v2-layout-segment-button");
            performanceSegment.text = "性能";
            var qualitySegment = new Button();
            qualitySegment.AddToClassList("v2-layout-segment-button");
            qualitySegment.text = "质量";
            qualityGroup.tooltip = "性能：快速解码上限256px并清空旧缩略缓存；质量：原清晰度解码上限512px";
            System.Action syncQualitySegments = () =>
            {
                bool qualityOn = _controller.Preferences.thumbnailQuality;
                performanceSegment.EnableInClassList("is-active", !qualityOn);
                qualitySegment.EnableInClassList("is-active", qualityOn);
            };
            performanceSegment.clicked += () =>
            {
                _controller.SetThumbnailQuality(false);
                syncQualitySegments();
            };
            qualitySegment.clicked += () =>
            {
                _controller.SetThumbnailQuality(true);
                syncQualitySegments();
            };
            syncQualitySegments();
            qualityGroup.Add(performanceSegment);
            qualityGroup.Add(qualitySegment);
            AddLayoutControlRow("缩略图", qualityGroup);
            AddLayoutSeparator();
            string[] sortLabels = { "相关度 / 最新", "名称", "最近修改", "分辨率", "文件大小" };
            int sortIndex = Mathf.Clamp((int)_controller.SortMode, 0, 4);
            Button directionButton = null;
            System.Action syncDirection = () =>
            {
                if (directionButton == null)
                    return;
                bool applies = _controller.SortMode != CatalogSortMode.RelevanceOrNewest;
                directionButton.SetEnabled(applies);
                directionButton.text = !applies ? "—" : (_controller.Preferences.sortDescending ? "↓" : "↑");
                directionButton.tooltip = !applies
                    ? "相关度 / 最新：匹配优先，最新优先，方向不适用"
                    : (_controller.Preferences.sortDescending
                        ? "降序：新 / 大 / Z→A 优先；点击切换升序"
                        : "升序：旧 / 小 / A→Z 优先；点击切换降序");
            };
            Button sortButton = CreateLayoutDropdown(
                sortLabels[sortIndex] + " ▾",
                "选择排序依据（单选，不自动循环；保留当前排序方向）",
                () => ShowLayoutSelectSubmenu("排列方式", sortLabels, sortIndex,
                    index =>
                    {
                        _controller.SetSortMode((CatalogSortMode)index);
                        syncDirection();
                    }, position));
            directionButton = new Button();
            directionButton.AddToClassList("v2-layout-sort-direction");
            directionButton.clicked += () =>
            {
                bool next = !_controller.Preferences.sortDescending;
                _controller.SetSortDirection(next);
                syncDirection();
            };
            syncDirection();
            var sortGroup = new VisualElement();
            sortGroup.AddToClassList("v2-layout-control-group");
            sortGroup.Add(sortButton);
            sortGroup.Add(directionButton);
            AddLayoutControlRow("排列方式", sortGroup);
            AddLayoutSeparator();
            AddNativeLayoutToggle("显示名称", p => p.showNames, (p, v) => p.showNames = v);
            AddNativeLayoutToggle("显示简介 · 尺寸", p => p.showDimensions, (p, v) => p.showDimensions = v);
            AddNativeLayoutToggle("显示扩展名", p => p.showExtensions, (p, v) => p.showExtensions = v);
            AddNativeLayoutToggle("显示扩展名标签", p => p.showExtensionBadge, (p, v) => p.showExtensionBadge = v);
            AddNativeLayoutToggle("显示标注数", p => p.showAnnotationCount, (p, v) => p.showAnnotationCount = v);
            AddNativeLayoutToggle("显示子文件夹内容", p => p.showSubfolderContents, (p, v) => p.showSubfolderContents = v);
            AddLayoutSeparator();
            AddNativeLayoutToggle("显示侧栏", p => p.showLeftSidebar, (p, v) => p.showLeftSidebar = v);
            AddNativeLayoutToggle("显示检查器", p => p.showInspector, (p, v) => p.showInspector = v);
            AddLayoutSeparator();
            var refreshButton = new Button();
            refreshButton.AddToClassList("v2-layout-refresh");
            refreshButton.text = "刷新";
            refreshButton.tooltip = "重新读取 Eagle 素材库";
            refreshButton.clicked += () => { ClosePopup(); _ = _controller.RefreshCatalogAsync(); };
            _popupItems.Add(refreshButton);
            float rootWidth = _root.resolvedStyle.width;
            float rootHeight = _root.resolvedStyle.height;
            if (float.IsNaN(rootWidth) || rootWidth <= 0f) rootWidth = 640f;
            if (float.IsNaN(rootHeight) || rootHeight <= 0f) rootHeight = 480f;
            _popupPanel.style.left = Mathf.Clamp(position.x, 8f, Mathf.Max(8f, rootWidth - 314f - 8f));
            _popupPanel.style.top = Mathf.Clamp(position.y, 8f, Mathf.Max(8f, rootHeight - 500f));
            _popupScroll.style.maxHeight = Mathf.Max(140f, rootHeight - 28f);
            if (_popupItems.childCount > 0)
                _popupItems[0].Focus();
        }

        private Button CreateLayoutDropdown(string text, string tooltip, Action onClick)
        {
            var button = new Button();
            button.AddToClassList("v2-layout-dropdown");
            button.text = text;
            button.tooltip = tooltip;
            if (onClick != null)
                button.clicked += onClick;
            return button;
        }

        private void AddLayoutControlRow(string label, VisualElement control)
        {
            var row = new VisualElement();
            row.AddToClassList("v2-layout-control-row");
            var labelElement = new Label(label);
            labelElement.AddToClassList("v2-layout-label");
            row.Add(labelElement);
            row.Add(control);
            _popupItems.Add(row);
        }

        /// <summary>
        /// A real disclosure for native-style select rows: choosing an option
        /// applies it and returns to the layout panel; Back returns without a
        /// change. Unlike a cycling button, every value is listed and visible.
        /// </summary>
        private void ShowLayoutSelectSubmenu(
            string title, string[] options, int selectedIndex, Action<int> choose, Vector2 panelPosition)
        {
            if (_disposed || options == null)
                return;
            _popupItems.Clear();
            var heading = new Label(title);
            heading.AddToClassList("v2-layout-subtitle");
            _popupItems.Add(heading);
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var row = new Button();
                row.AddToClassList("v2-layout-option-row");
                var text = new Label(options[i]);
                text.AddToClassList("v2-layout-option-label");
                row.Add(text);
                var check = new Label(i == selectedIndex ? "✓" : string.Empty);
                check.AddToClassList("v2-layout-option-check");
                row.Add(check);
                row.clicked += () =>
                {
                    choose(index);
                    ShowEagleCanvasLayoutMenu(panelPosition, false);
                };
                _popupItems.Add(row);
            }
            var back = new Button();
            back.AddToClassList("v2-layout-back");
            back.text = "‹ 返回";
            back.clicked += () => ShowEagleCanvasLayoutMenu(panelPosition, false);
            _popupItems.Add(back);
            if (_popupItems.childCount > 1)
                _popupItems[1].Focus();
        }

        private void AddLayoutSeparator()
        {
            var separator = new VisualElement();
            separator.AddToClassList("v2-layout-separator");
            _popupItems.Add(separator);
        }

        private void AddNativeLayoutToggle(string label,
            Func<PickerPreferencesData, bool> read, Action<PickerPreferencesData, bool> write)
        {
            var button = new Button();
            button.AddToClassList("v2-layout-toggle-row");
            button.text = string.Empty;
            button.userData = label;
            var labelElement = new Label(label);
            labelElement.AddToClassList("v2-layout-label");
            button.Add(labelElement);
            var switchTrack = new VisualElement();
            switchTrack.AddToClassList("v2-layout-switch");
            var knob = new VisualElement();
            knob.AddToClassList("v2-layout-switch-knob");
            switchTrack.Add(knob);
            button.Add(switchTrack);
            System.Action sync = () =>
            {
                bool valueNow = read(_controller.Preferences);
                switchTrack.EnableInClassList("is-on", valueNow);
                knob.style.left = valueNow ? 15f : 2f;
            };
            sync();
            button.clicked += () =>
            {
                bool value = !read(_controller.Preferences);
                write(_controller.Preferences, value);
                _controller.SaveDisplayPreferences();
                sync();
            };
            _popupItems.Add(button);
        }

        private void OnFolderMenu(CatalogFolderNode node, Vector2 position)
        {
            if (_disposed || node == null)
                return;
            PickerMenuModel model = _commands.Build(PickerMenuSurface.Folder, "", node.Id, node.Name);
            if (_commands.IsContextCurrent(model.context))
                ShowMenuAt(model, position, _root);
        }

        private void OnFolderRowClicked(string folderId)
        {
            _controller.SelectFolder(folderId);
        }

        private void OnFolderArrowClicked(string folderId, ClickEvent evt)
        {
            evt.StopPropagation();
            _controller.ToggleFolderExpanded(folderId);
        }

        private void OnFolderRowDown(CatalogFolderNode node, PointerDownEvent evt)
        {
            if (evt.button != 1)
                return;
            evt.StopPropagation();
            OnFolderMenu(node, new Vector2(evt.position.x, evt.position.y));
        }

        private async Task OnGridActivateAsync(EagleItem item, bool apply)
        {
            if (_disposed || item == null)
                return;
            bool currentlySelected = string.Equals(_controller.SelectedItemId, item.id, StringComparison.Ordinal);
            if (apply && currentlySelected && _controller.IsApplying)
            {
                ShowNotice(_controller.GetApplyBlockedReason());
                return;
            }
            if (!currentlySelected || apply)
                await _controller.RequestSelectItemAsync(item.id);
            if (_disposed || !string.Equals(_controller.SelectedItemId, item.id, StringComparison.Ordinal))
                return;
            if (!apply)
                return;
            await ActivatePrimaryAsync();
        }

        private async Task ActivatePrimaryAsync()
        {
            if (_disposed)
                return;
            PickerMenuModel model = _commands.Build(PickerMenuSurface.Image, _controller.SelectedItemId);
            PickerMenuItem primary = null;
            for (int i = 0; i < model.items.Count; i++)
            {
                if (model.items[i].primary)
                {
                    primary = model.items[i];
                    break;
                }
            }
            if (primary == null)
                return;
            if (!_commands.IsContextCurrent(model.context))
                return;
            _applyButton.SetEnabled(false);
            PickerCommandExecution execution = await _commands.ExecuteAsync(primary);
            if (execution.result != PickerCommandResult.Executed && !string.IsNullOrEmpty(execution.message))
                ShowNotice(execution.message);
            RefreshAll();
        }

        private async Task ExecuteLocateFromInfoAsync()
        {
            if (_disposed || !_controller.IsConnected || _controller.SelectedItem == null)
                return;
            PickerMenuModel model = _commands.Build(PickerMenuSurface.Image, _controller.SelectedItemId);
            PickerMenuItem locate = null;
            for (int i = 0; i < model.items.Count; i++)
                if (model.items[i].command == PickerCommandKind.LocateInEagle)
                    locate = model.items[i];
            if (locate == null)
                return;
            PickerCommandExecution execution = await _commands.ExecuteAsync(locate);
            if (!string.IsNullOrEmpty(execution.message))
                ShowNotice(execution.message);
            RefreshAll();
        }

        private void ReconcileLastOperation()
        {
            _controller.ReconcileLastOperation();
            ShowNotice(_controller.Notice);
            RefreshAll();
        }

        private void OnMenuUiAction(PickerCommandKind command, string argument)
        {
            switch (command)
            {
                case PickerCommandKind.OpenPreview:
                    OpenPreview(false);
                    break;
                case PickerCommandKind.OpenTagEditor:
                    ClosePopup();
                    _ = OpenTagEditorAsync();
                    break;
                case PickerCommandKind.OpenInfo:
                    ClosePopup();
                    OpenInfoPanel();
                    break;
                case PickerCommandKind.OpenSearch:
                    ShowSearch();
                    break;
                case PickerCommandKind.ChooseImportFolder:
                    ClosePopup();
                    _controller.ChooseImportFolder();
                    break;
                case PickerCommandKind.CloseMenu:
                    ClosePopup();
                    break;
            }
        }

        public void OpenPreview(bool original)
        {
            if (_disposed)
                return;
            if (_controller.SelectedItem == null)
            {
                ShowNotice("请先选择一张纹理，再打开预览。");
                return;
            }
            ClosePopup();
            _infoOpen = false;
            _infoPanel.AddToClassList("is-hidden");
            RememberBackgroundFocus(_inspectorPreview);
            _previewSlot = PreviewSlot.Candidate;
            _previewOpen = true;
            _previewOverlay.RemoveFromClassList("is-hidden");
            _controller.SyncPreviewItems();
            if (original)
                _controller.Preview.RequestOriginal(_previewSlot);
            else
                _controller.Preview.RequestFit(_previewSlot);
            Button closeButton = _previewOverlay.Q<Button>("v2-preview-close");
            if (closeButton != null)
                closeButton.Focus();
            RefreshPreview();
        }

        public void ClosePreview()
        {
            _previewOpen = false;
            _previewOverlay.AddToClassList("is-hidden");
            RestoreBackgroundFocus();
        }

        private void OnPreviewChanged()
        {
            if (_disposed)
                return;
            RefreshPreview();
            RefreshInspectorPalette(_controller.SelectedItem);
        }

        private void RefreshPreview()
        {
            if (_disposed)
                return;
            RefreshPreviewBackdrop();
            bool usingOriginal = _controller.Preview.IsUsingOriginal(_previewSlot);
            PreviewSlotView view = _controller.Preview.GetSlot(_previewSlot);
            Texture2D texture = view != null && view.resource != null ? view.resource.texture : null;
            _previewImage.image = texture;
            _previewImage.scaleMode = ScaleMode.ScaleToFit;
            _previewImage.style.display = texture != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (view == null || view.item == null)
            {
                _previewTitle.text = "预览";
                _previewPlaceholder.text = _controller.IsConnected ? "请选择纹理" : "EAGLE 离线，请刷新连接";
                _previewPlaceholder.style.display = DisplayStyle.Flex;
                _previewCaption.text = string.Empty;
            }
            else
            {
                _previewTitle.text = "预览 · " + (view.item.name ?? "未命名");
                string placeholder = !string.IsNullOrEmpty(view.error) ? view.error
                    : (view.loading ? "正在读取预览…" : "暂无预览");
                _previewPlaceholder.text = placeholder;
                _previewPlaceholder.style.display = texture != null && string.IsNullOrEmpty(view.error)
                    ? DisplayStyle.None : DisplayStyle.Flex;
                _previewCaption.text = (view.caption ?? string.Empty) +
                                       (string.IsNullOrEmpty(view.error) ? string.Empty : " · " + view.error) +
                                       (usingOriginal ? " · 原图 100%" : " · 适合");
            }
            Highlight(_previewRgb, _controller.PreviewChannel == PreviewChannel.Rgb);
            Highlight(_previewAlpha, _controller.PreviewChannel == PreviewChannel.Alpha);
            string backgroundName;
            switch (_controller.PreviewBackground)
            {
                case PreviewBackground.Dark: backgroundName = "深色"; break;
                case PreviewBackground.Mid: backgroundName = "中性灰"; break;
                case PreviewBackground.Light: backgroundName = "浅色"; break;
                default: backgroundName = "棋盘格"; break;
            }
            _previewBackground.text = "切换底色 · " + backgroundName + " → 下一档";
            _previewBackground.tooltip = "依次切换：棋盘格 → 深色 → 中性灰 → 浅色（当前 " + backgroundName + "）";
        }

        private void RefreshPreviewBackdrop()
        {
            if (_disposed)
                return;
            var resolved = _previewStage.resolvedStyle;
            _previewBackdrop.Update(resolved.width, resolved.height,
                EditorGUIUtility.pixelsPerPoint, _controller.PreviewBackground);
        }

        private static void Highlight(Button button, bool active)
        {
            button.EnableInClassList("v2-chip-active", active);
        }

        public void OpenInfoPanel()
        {
            if (_disposed)
                return;
            ClosePopup();
            if (_tagOpen)
                CloseTagPanel();
            RememberBackgroundFocus(_applyButtonRow);
            _tagOpen = false;
            _tagPanel.AddToClassList("is-hidden");
            _infoOpen = true;
            _infoPanel.RemoveFromClassList("is-hidden");
            Button closeButton = _infoPanel.Q<Button>("v2-info-close");
            if (closeButton != null)
                closeButton.Focus();
            RefreshInfoPanel();
        }

        public void CloseInfoPanel()
        {
            _infoOpen = false;
            _infoPanel.AddToClassList("is-hidden");
            RestoreBackgroundFocus();
        }

        public async Task OpenTagEditorAsync()
        {
            if (_disposed)
                return;
            ClosePopup();
            if (_infoOpen)
                CloseInfoPanel();
            RememberBackgroundFocus(_inspectorAddTagButton);
            if (!_controller.IsEditingTags)
            {
                await _controller.BeginTagEditingAsync();
                if (_disposed)
                    return;
            }
            _tagOpen = true;
            _tagPanel.RemoveFromClassList("is-hidden");
            RefreshTagPanel();
            if (_controller.IsEditingTags)
                _tagInput.Focus();
            RefreshAll();
        }

        public void CloseTagPanel()
        {
            _tagOpen = false;
            _tagPanel.AddToClassList("is-hidden");
            RestoreBackgroundFocus();
        }

        public void AddDraftTagFromInput()
        {
            if (_disposed || _controller.IsTagBusy || !_controller.IsEditingTags)
                return;
            string text = (_tagInput.value ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(text))
                return;
            _controller.AddTagToDraft(text);
            _tagInput.SetValueWithoutNotify(string.Empty);
            RefreshTagPanel();
            RefreshAll();
        }

        /// <summary>
        /// Shows the always-available About &amp; Help panel in the existing
        /// modal popup layer. The native EditorWindow title bar cannot host
        /// arbitrary buttons; the toolbar's help button is the same visual
        /// corner without window-handle hacks.
        /// </summary>
        public void ShowAboutPanel()
        {
            if (_disposed)
                return;
            ClosePopup();
            CloseSidePanels();
            RememberBackgroundFocus(_toolbarHelpButton);
            _aboutOpen = true;
            _aboutDiagnosticsOpen = false;
            _aboutFeedback = string.Empty;
            _aboutFeedbackLabel = null;
            _popupOpen = true;
            _menuModel = null;
            _menuInSubmenu = false;
            _filterMenuOpen = false;
            _popupPanel.AddToClassList("is-about");
            _popupPanel.RemoveFromClassList("is-layout");
            _popupTitle.text = "关于与帮助";
            _popupTitle.RemoveFromClassList("is-hidden");
            _aboutCloseButton.RemoveFromClassList("is-hidden");
            _searchRow.AddToClassList("is-hidden");
            _popupLayer.RemoveFromClassList("is-hidden");
            _popupScroll.scrollOffset = Vector2.zero;
            RenderAboutPanel();
            PositionAboutPopup();
            _aboutCloseButton.Focus();
        }

        private void PositionAboutPopup()
        {
            float rootWidth = _root.resolvedStyle.width;
            float rootHeight = _root.resolvedStyle.height;
            if (float.IsNaN(rootWidth) || rootWidth <= 0f) rootWidth = 640f;
            if (float.IsNaN(rootHeight) || rootHeight <= 0f) rootHeight = 520f;
            float panelWidth = Mathf.Min(440f, Mathf.Max(280f, rootWidth - 16f));
            float panelHeight = Mathf.Min(640f, Mathf.Max(260f, rootHeight - 16f));
            _popupPanel.style.width = panelWidth;
            _popupPanel.style.minWidth = panelWidth;
            _popupPanel.style.maxWidth = panelWidth;
            _popupPanel.style.maxHeight = panelHeight;
            _popupPanel.style.left = Mathf.Max(8f, (rootWidth - panelWidth) * 0.5f);
            float currentHeight = _popupPanel.resolvedStyle.height;
            if (float.IsNaN(currentHeight) || currentHeight <= 0f)
                currentHeight = panelHeight;
            _popupPanel.style.top = Mathf.Max(8f, (rootHeight - currentHeight) * 0.5f);
            EditorApplication.delayCall -= CenterAboutPopupVertically;
            EditorApplication.delayCall += CenterAboutPopupVertically;
        }

        private void CenterAboutPopupVertically()
        {
            if (_disposed || !_aboutOpen)
                return;
            float rootHeight = _root.resolvedStyle.height;
            float actualHeight = _popupPanel.resolvedStyle.height;
            if (float.IsNaN(rootHeight) || float.IsNaN(actualHeight) || actualHeight <= 0f)
                return;
            _popupPanel.style.top = Mathf.Max(8f, (rootHeight - actualHeight) * 0.5f);
        }

        private void OnAboutPanelGeometryChanged(GeometryChangedEvent evt)
        {
            if (_disposed || !_aboutOpen)
                return;
            if (Mathf.Abs(evt.newRect.height - evt.oldRect.height) <= 0.1f)
                return;
            CenterAboutPopupVertically();
        }

        private static Label AddAboutLabel(
            VisualElement parent, string name, string text, string className)
        {
            var label = new Label(text ?? string.Empty);
            if (!string.IsNullOrEmpty(name))
                label.name = name;
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        private static Button AddAboutButton(
            VisualElement parent, string name, string text, string tooltip, string className, Action clicked)
        {
            var button = new Button();
            if (!string.IsNullOrEmpty(name))
                button.name = name;
            button.text = text ?? string.Empty;
            button.tooltip = tooltip ?? string.Empty;
            button.AddToClassList("v2-about-link");
            if (!string.IsNullOrEmpty(className))
                button.AddToClassList(className);
            button.clicked += clicked;
            parent.Add(button);
            return button;
        }

        private static Button AddAboutRowButton(
            VisualElement parent, string name, string text, string tooltip,
            string className, string arrowGlyph, Action clicked)
        {
            var button = new Button();
            button.name = name;
            button.text = string.Empty;
            button.tooltip = tooltip ?? string.Empty;
            button.AddToClassList("v2-about-row");
            if (!string.IsNullOrEmpty(className))
                button.AddToClassList(className);

            var label = new Label(text ?? string.Empty);
            label.AddToClassList("v2-about-row-label");
            label.pickingMode = PickingMode.Ignore;
            button.Add(label);

            var arrow = new Label(arrowGlyph ?? "›");
            arrow.AddToClassList("v2-about-row-arrow");
            arrow.pickingMode = PickingMode.Ignore;
            button.Add(arrow);

            button.clicked += clicked;
            parent.Add(button);
            return button;
        }

        private string UpdateStatusHeadline()
        {
            switch (_updateResult.state)
            {
                case PickerUpdateState.Checking: return "正在检查更新…";
                case PickerUpdateState.Available:
                    return _updateResult.latest != null &&
                           !string.IsNullOrEmpty(_updateResult.latest.version)
                        ? "发现新版本 v" + _updateResult.latest.version
                        : "发现新版本";
                case PickerUpdateState.UpToDate: return "已是最新版本 v" + _toolInfo.version;
                case PickerUpdateState.Failed: return "暂时无法检查更新";
                default: return "尚未检查更新";
            }
        }

        private string UpdateStateDetail()
        {
            if (_updateResult.state == PickerUpdateState.Available)
                return "可在 GitHub 查看说明并下载新包；不会自动替换当前版本。";
            if (_updateResult.state == PickerUpdateState.Failed)
                return "请检查网络后重试；不影响使用当前版本。";
            return string.Empty;
        }

        private void RenderAboutPanel()
        {
            if (_disposed || !_aboutOpen)
                return;
            _popupItems.Clear();
            _aboutFeedbackLabel = null;
            var body = new VisualElement();
            body.AddToClassList("v2-about-body");
            _popupItems.Add(body);

            AddAboutLabel(body, "v2-about-title", "Eagle Texture Bridge", "v2-about-brand");
            AddAboutLabel(body, "v2-about-version",
                "v" + _toolInfo.version + " · " + _toolInfo.sourceLabel,
                "v2-about-version");

            AddAboutLabel(body, "v2-about-update-heading", "版本与更新", "v2-about-section");
            VisualElement statusRow = new VisualElement();
            statusRow.AddToClassList("v2-about-status-row");
            body.Add(statusRow);
            var statusDot = new VisualElement();
            statusDot.AddToClassList("v2-about-status-dot");
            statusRow.Add(statusDot);
            Label status = AddAboutLabel(statusRow, "v2-about-update-status",
                UpdateStatusHeadline(), "v2-about-status");
            if (_updateResult.state == PickerUpdateState.Available)
            {
                statusDot.AddToClassList("is-available");
                status.AddToClassList("is-available");
            }
            else if (_updateResult.state == PickerUpdateState.UpToDate)
            {
                statusDot.AddToClassList("is-ok");
                status.AddToClassList("is-ok");
            }
            else if (_updateResult.state == PickerUpdateState.Failed)
            {
                statusDot.AddToClassList("is-warn");
                status.AddToClassList("is-warn");
            }

            string checkedText = _updateResult.checkedUtc == DateTime.MinValue
                ? string.Empty
                : "上次检查：" + _updateResult.checkedUtc.ToLocalTime()
                    .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            AddAboutLabel(body, "v2-about-checked-at", checkedText, "v2-about-meta");

            // Keep the state-detail and action rows present (min-height) even
            // when a state has no explanatory sentence, so checking/failure/
            // available do not cause the whole panel to jump vertically.
            AddAboutLabel(body, "v2-about-update-description", UpdateStateDetail(), "v2-about-text");

            VisualElement updateButtons = new VisualElement();
            updateButtons.AddToClassList("v2-about-actions");
            body.Add(updateButtons);
            if (_updateResult.state == PickerUpdateState.Available && _updateResult.latest != null)
            {
                PickerReleaseInfo latest = _updateResult.latest;
                string releaseUrl = !string.IsNullOrEmpty(latest.htmlUrl)
                    ? latest.htmlUrl : PickerToolLinks.ReleasesUrl;
                AddAboutButton(updateButtons, "v2-about-view-release",
                    "查看 v" + latest.version + " 发行说明", "在浏览器打开 GitHub 发行说明",
                    "is-primary", () => OpenToolUrl(releaseUrl));
                if (!string.IsNullOrEmpty(latest.packageDownloadUrl))
                {
                    AddAboutButton(updateButtons, "v2-about-download-package",
                        "下载更新包", "在浏览器下载 EagleTextureBridge-" + latest.version + ".tgz",
                        string.Empty, () => OpenToolUrl(latest.packageDownloadUrl));
                }
            }
            Button check = AddAboutButton(updateButtons, "v2-about-check-update",
                _updateResult.state == PickerUpdateState.Checking ? "检查中…" :
                (_updateResult.state == PickerUpdateState.Failed ? "重试" : "检查更新"),
                "从 GitHub Releases 检查正式版本；不包含预发布版本",
                string.Empty, () => { _ = CheckForUpdatesAsync(); });
            check.SetEnabled(_updateResult.state != PickerUpdateState.Checking);
            AddAboutButton(updateButtons, "v2-about-releases",
                _updateResult.state == PickerUpdateState.Available ? "全部发行说明" : "发行说明",
                "在浏览器打开 GitHub Releases",
                string.Empty, () => OpenToolUrl(PickerToolLinks.ReleasesUrl));

            AddAboutLabel(body, "v2-about-help-heading", "帮助与反馈", "v2-about-section");
            VisualElement helpList = new VisualElement();
            helpList.AddToClassList("v2-about-row-list");
            body.Add(helpList);
            AddAboutRowButton(helpList, "v2-about-readme", "使用说明",
                "在浏览器打开 README、使用说明与快捷键", string.Empty, "›",
                () => OpenToolUrl(PickerToolLinks.ReadmeUrl));
            AddAboutRowButton(helpList, "v2-about-install-guide", "安装与迁移",
                "在浏览器打开安装、迁移与常见问题文档", string.Empty, "›",
                () => OpenToolUrl(PickerToolLinks.InstallGuideUrl));
            AddAboutRowButton(helpList, "v2-about-issues", "问题反馈",
                "在浏览器打开 GitHub Issues", string.Empty, "›",
                () => OpenToolUrl(PickerToolLinks.IssuesUrl));
            AddAboutRowButton(helpList, "v2-about-repository", "GitHub 仓库",
                "在浏览器打开项目仓库", "is-secondary", "›",
                () => OpenToolUrl(PickerToolLinks.RepositoryUrl));
            AddAboutRowButton(helpList, "v2-about-notices", "第三方许可",
                "在浏览器打开 Third Party Notices 与致谢", "is-secondary", "›",
                () => OpenToolUrl(PickerToolLinks.ThirdPartyNoticesUrl));

            var divider = new VisualElement();
            divider.AddToClassList("v2-about-divider");
            body.Add(divider);
            AddAboutRowButton(body, "v2-about-diagnostics-toggle", "诊断信息",
                _aboutDiagnosticsOpen ? "收起诊断信息" : "展开诊断信息与复制按钮",
                "is-disclosure", _aboutDiagnosticsOpen ? "⌄" : "›", ToggleAboutDiagnostics);
            if (_aboutDiagnosticsOpen)
            {
                AddAboutLabel(body, "v2-about-diagnostics-description",
                    "仅包含插件、Unity 与系统版本、安装来源及更新状态；不含项目路径、素材库信息或账号认证信息。",
                    "v2-about-diagnostic-note");
                VisualElement diagnosticActions = new VisualElement();
                diagnosticActions.AddToClassList("v2-about-actions");
                body.Add(diagnosticActions);
                AddAboutButton(diagnosticActions, "v2-about-copy-diagnostics", "复制诊断信息",
                    "复制到系统剪贴板；不会上传", "is-copy", CopyDiagnosticInfo);
                Label feedback = AddAboutLabel(body, "v2-about-diagnostics-feedback",
                    _aboutFeedback, "v2-about-diagnostic-feedback");
                feedback.style.display = string.IsNullOrEmpty(_aboutFeedback)
                    ? DisplayStyle.None : DisplayStyle.Flex;
                _aboutFeedbackLabel = feedback;
            }

            var footerDivider = new VisualElement();
            footerDivider.AddToClassList("v2-about-divider");
            body.Add(footerDivider);
            AddAboutLabel(body, "v2-about-support-copy",
                "本工具免费使用。欢迎自愿支持作者；支持与否不影响任何功能、更新或使用权限。",
                "v2-about-footer");
            if (PickerToolLinks.HasSupportPage)
            {
                VisualElement supportActions = new VisualElement();
                supportActions.AddToClassList("v2-about-actions");
                body.Add(supportActions);
                AddAboutButton(supportActions, "v2-about-support", "自愿支持作者",
                    "在浏览器打开作者的支持页面", string.Empty,
                    () => OpenToolUrl(PickerToolLinks.SupportUrl));
            }
        }

        private void ToggleAboutDiagnostics()
        {
            if (_disposed || !_aboutOpen)
                return;
            _aboutDiagnosticsOpen = !_aboutDiagnosticsOpen;
            Vector2 offset = _popupScroll.scrollOffset;
            RenderAboutPanel();
            PositionAboutPopup();
            _popupScroll.scrollOffset = offset;
            Button toggle = _popupItems.Q<Button>("v2-about-diagnostics-toggle");
            if (toggle != null)
                toggle.Focus();
        }

        private void OpenToolUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;
            try
            {
                Application.OpenURL(url);
            }
            catch (Exception)
            {
                ShowNotice("无法打开链接，请稍后重试。");
            }
        }

        private void CopyDiagnosticInfo()
        {
            if (_disposed)
                return;
            try
            {
                string report = PickerDiagnosticReport.Build(
                    _toolInfo, _updateResult, Application.unityVersion, SystemInfo.operatingSystem);
                EditorGUIUtility.systemCopyBuffer = report;
                _aboutFeedback = "已复制；内容不包含路径、素材库或账号信息。";
            }
            catch (Exception)
            {
                _aboutFeedback = "复制失败，请重试。";
            }
            if (_aboutFeedbackLabel != null)
            {
                _aboutFeedbackLabel.text = _aboutFeedback;
                _aboutFeedbackLabel.style.display = DisplayStyle.Flex;
            }
        }

        private void LoadUpdateCacheAndMaybeCheck()
        {
            if (_disposed)
                return;
            PickerUpdateCheckResult cached = PickerUpdateCache.Read(_toolInfo.version);
            if (cached != null)
                _updateResult = cached;
            UpdateUpdatePresentation();
            // Defer the automatic network check so constructing a view (also
            // in the existing unit tests) never blocks or makes an immediate
            // web request. Actual editors check once after the window settles.
            if (!Application.isBatchMode &&
                (cached == null || !PickerUpdateCache.IsFresh(cached, DateTime.UtcNow)))
                _nextAutomaticUpdateCheckAt = EditorApplication.timeSinceStartup + 3.0;
        }

        /// <summary>
        /// Manual entry used by both the About panel and Eagle/检查更新.
        /// The checker is read-only: it never downloads or replaces a package.
        /// </summary>
        public async Task CheckForUpdatesAsync()
        {
            if (_disposed || _updateCheckInFlight)
                return;
            _updateCheckInFlight = true;
            _nextAutomaticUpdateCheckAt = -1d;
            _updateResult = new PickerUpdateCheckResult
            {
                state = PickerUpdateState.Checking,
                currentVersion = _toolInfo.version,
                message = "正在检查更新…",
                checkedUtc = _updateResult.checkedUtc
            };
            UpdateUpdatePresentation();
            RefreshAboutAfterUpdate(false);
            try
            {
                PickerUpdateCheckResult result = await _updateService.CheckAsync(_toolInfo.version);
                if (_disposed)
                    return;
                _updateResult = result;
                PickerUpdateCache.Store(result);
            }
            finally
            {
                _updateCheckInFlight = false;
                if (!_disposed)
                {
                    UpdateUpdatePresentation();
                    RefreshAboutAfterUpdate(true);
                }
            }
        }

        /// <summary>Entry used by the Unity top-level Eagle menu.</summary>
        public void CheckForUpdatesFromMenu()
        {
            if (_disposed)
                return;
            ShowAboutPanel();
            _ = CheckForUpdatesAsync();
        }

        private void RefreshAboutAfterUpdate(bool focusCheckButton)
        {
            if (_disposed || !_aboutOpen)
                return;
            Vector2 offset = _popupScroll.scrollOffset;
            RenderAboutPanel();
            PositionAboutPopup();
            _popupScroll.scrollOffset = offset;
            if (!focusCheckButton)
                return;
            Button check = _popupItems.Q<Button>("v2-about-check-update");
            if (check != null && check.enabledSelf)
                check.Focus();
        }

        private void UpdateUpdatePresentation()
        {
            if (_toolbarUpdateButton == null)
                return;
            bool available = !_disposed && _updateResult != null &&
                _updateResult.state == PickerUpdateState.Available && _updateResult.latest != null;
            _toolbarUpdateButton.EnableInClassList("is-hidden", !available);
            if (!available)
                return;
            string version = _updateResult.latest.version;
            _toolbarUpdateLabel.text = "更新 v" + version;
            _toolbarUpdateButton.tooltip = "发现新版本 v" + version + " — 点击查看更新说明";
        }

        public void ClosePopup()
        {
            bool wasOpen = _popupOpen;
            _popupOpen = false;
            _aboutOpen = false;
            _aboutDiagnosticsOpen = false;
            _aboutFeedbackLabel = null;
            _aboutFeedback = string.Empty;
            _menuModel = null;
            _menuInSubmenu = false;
            _filterMenuOpen = false;
            _popupPanel.RemoveFromClassList("is-about");
            _popupPanel.style.width = StyleKeyword.Null;
            _popupPanel.style.minWidth = StyleKeyword.Null;
            _popupPanel.style.maxWidth = StyleKeyword.Null;
            _popupPanel.style.maxHeight = StyleKeyword.Null;
            _popupLayer.AddToClassList("is-hidden");
            _aboutCloseButton.AddToClassList("is-hidden");
            if (wasOpen)
                RestoreBackgroundFocus();
        }

        private void CloseSidePanels()
        {
            if (_previewOpen)
                ClosePreview();
            if (_infoOpen)
                CloseInfoPanel();
            if (_tagOpen)
                CloseTagPanel();
        }

        private void ShowNotice(string message)
        {
            _noticeLabel.text = message ?? string.Empty;
            _noticeLabel.EnableInClassList("is-hidden", string.IsNullOrEmpty(message));
            _noticeLabel.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void RefreshAll()
        {
            if (_disposed || _refreshing)
                return;
            _refreshing = true;
            try
            {
                RefreshHeader();
                RefreshCategoryTree();
                _grid.RefreshFromController();
                RefreshInfoPanel();
                RefreshTagPanel();
                if (_previewOpen)
                    RefreshPreview();
                UpdateBusyAndButtons();
            }
            finally
            {
                _refreshing = false;
            }
        }

        private void RefreshHeader()
        {
            CatalogSnapshot snapshot = _controller.Snapshot;
            PickerPreferencesData displayPrefs = _controller.Preferences;
            _leftRail.style.display = displayPrefs.showLeftSidebar ? DisplayStyle.Flex : DisplayStyle.None;
            _verticalDivider.style.display = displayPrefs.showLeftSidebar ? DisplayStyle.Flex : DisplayStyle.None;
            _inspectorRail.style.display = displayPrefs.showInspector ? DisplayStyle.Flex : DisplayStyle.None;
            _inspectorDivider.style.display = displayPrefs.showInspector ? DisplayStyle.Flex : DisplayStyle.None;
            _libraryLabel.text = snapshot == null
                ? (_controller.IsCatalogLoading ? "正在连接素材库…" : "未连接素材库")
                : (_controller.IsConnected ? snapshot.LibraryName : snapshot.LibraryName + " · 离线快照");
            _libraryLabel.tooltip = snapshot != null ? snapshot.LibraryPath ?? string.Empty : string.Empty;
            string toolbarTitle = "全部";
            CatalogFolderNode scopeFolder = null;
            if (_controller.CollectionScope == CatalogCollectionScope.Uncategorized)
                toolbarTitle = "未分类";
            else if (_controller.CollectionScope == CatalogCollectionScope.Untagged)
                toolbarTitle = "未标签";
            else if (snapshot != null && !string.IsNullOrEmpty(_controller.FolderId) &&
                snapshot.TryGetFolder(_controller.FolderId, out scopeFolder) && scopeFolder != null)
                toolbarTitle = scopeFolder.Name;
            if (!string.IsNullOrEmpty(_controller.SearchText))
                toolbarTitle = "搜索：" + _controller.SearchText;
            _toolbarTitle.text = toolbarTitle;
            _toolbarTitle.tooltip = scopeFolder != null ? scopeFolder.Path : toolbarTitle;
            _toolbarCount.text = _controller.HasResult && _controller.Result != null
                ? _controller.Result.TotalCount.ToString("N0") : string.Empty;
            if (snapshot != null)
            {
                _filterConditionColor.text = string.IsNullOrEmpty(_controller.ColorHex)
                    ? "颜色" : "#" + _controller.ColorHex;
                _filterConditionTag.text = FilterChipText("标签", _controller.IncludedTags, _controller.ExcludedTags);
                string folderChip = FilterChipText("文件夹", _controller.IncludedFolderIds, _controller.ExcludedFolderIds);
                if (folderChip != "文件夹" && !folderChip.StartsWith("文件夹 ·", StringComparison.Ordinal) &&
                    _controller.IncludedFolderIds.Count == 1 && _controller.ExcludedFolderIds.Count == 0)
                {
                    CatalogFolderNode chipFolder;
                    if (snapshot.TryGetFolder(_controller.IncludedFolderIds[0], out chipFolder) && chipFolder != null)
                        folderChip = chipFolder.Name;
                }
                _filterConditionFolder.text = folderChip;
                int shapeCount = _controller.Shapes.Count;
                _filterConditionShape.text = shapeCount == 0 ? "形状" :
                    (shapeCount == 1 ? ShapeFilterLabel(_controller.Shapes[0]) : "形状 · " + shapeCount);
                int ratingCount = _controller.Ratings.Count + (_controller.IncludeUnrated ? 1 : 0);
                _filterConditionRating.text = ratingCount == 0 ? "评分" :
                    (ratingCount == 1 && _controller.IncludeUnrated ? "未评分" :
                        (ratingCount == 1 ? new string('★', _controller.Ratings[0]) : "评分 · " + ratingCount));
                string extChip = FilterChipText("格式", _controller.IncludedExtensions, _controller.ExcludedExtensions);
                _filterConditionFormat.text = extChip == "格式" ? "格式" : extChip.ToUpperInvariant();
            }
            _toolbarSearchHint.style.display = DisplayStyle.None;
            if (!_inlineSearchActive)
            {
                _toolbarSearchInput.SetValueWithoutNotify(_controller.SearchText ?? string.Empty);
                bool hasQuery = !string.IsNullOrEmpty(_controller.SearchText);
                _toolbarSearchClear.EnableInClassList("is-hidden", !hasQuery);
                _toolbarSearchClear.style.display = hasQuery ? DisplayStyle.Flex : DisplayStyle.None;
            }
            int density = PickerDensityScale.Clamp(_controller.Density);
            // Native 88px track with an 11px knob: 77px of travel shared by every stop.
            float knobLeft = Mathf.Round(density * 77f / (PickerDensityScale.Count - 1));
            _densityKnob.style.left = knobLeft;
            _densityFill.style.width = Mathf.Round(5.5f + knobLeft);
            _densityMinusButton.SetEnabled(density > PickerDensityScale.MinIndex);
            _densityPlusButton.SetEnabled(density < PickerDensityScale.MaxIndex);
            _densityMinusButton.tooltip = density > PickerDensityScale.MinIndex
                ? "缩小一档（当前：" + PickerDensityScale.Label(density) + "）"
                : "已是极小尺寸";
            _densityPlusButton.tooltip = density < PickerDensityScale.MaxIndex
                ? "放大一档（当前：" + PickerDensityScale.Label(density) + "）"
                : "已是极大尺寸";
            _densityTrack.tooltip = PickerDensityScale.Tooltip(density);
            UpdateFolderHistory(snapshot);
            string notice = _controller.Notice ?? string.Empty;
            if (notice != _lastControllerNotice)
            {
                _lastControllerNotice = notice;
                ShowNotice(notice);
            }
            bool noResult = snapshot != null && _controller.HasResult && _controller.Result != null && _controller.Result.TotalCount == 0;
            _emptyLabel.EnableInClassList("is-hidden", !noResult && !_controller.IsCatalogLoading && snapshot != null);
            _emptyLabel.style.display = noResult || (_controller.IsCatalogLoading && snapshot == null) ? DisplayStyle.Flex : DisplayStyle.None;
            if (noResult)
            {
                if (_controller.CollectionScope != CatalogCollectionScope.All &&
                    string.IsNullOrEmpty(_controller.SearchText) && string.IsNullOrEmpty(_controller.ExtensionFilter))
                    _emptyLabel.text = _controller.CollectionScope == CatalogCollectionScope.Uncategorized
                        ? "未分类集合中目前没有可导入的纹理。" : "未标签集合中目前没有可导入的纹理。";
                else
                    _emptyLabel.text = string.IsNullOrEmpty(_controller.SearchText) && string.IsNullOrEmpty(_controller.FolderId) && string.IsNullOrEmpty(_controller.ExtensionFilter)
                        ? "当前素材库没有可导入的纹理。"
                        : "没有匹配当前搜索、目录与格式条件的纹理。";
            }
            else if (_controller.IsCatalogLoading && snapshot == null)
                _emptyLabel.text = "正在读取 EAGLE 素材库…";
        }

        private string _lastControllerNotice = string.Empty;

        private void UpdateFolderHistory(CatalogSnapshot snapshot)
        {
            string libraryKey = snapshot != null ? snapshot.LibraryKey ?? string.Empty : string.Empty;
            string current = _controller.FolderId ?? string.Empty;
            if (_folderHistory.Count == 0 || !string.Equals(_historyLibraryKey, libraryKey, StringComparison.Ordinal))
            {
                _historyLibraryKey = libraryKey;
                _folderHistory.Clear();
                _folderHistory.Add(current);
                _folderHistoryIndex = 0;
            }
            else if (!string.Equals(_folderHistory[_folderHistoryIndex], current, StringComparison.Ordinal) &&
                     !_historyNavigating)
            {
                if (_folderHistoryIndex < _folderHistory.Count - 1)
                    _folderHistory.RemoveRange(_folderHistoryIndex + 1, _folderHistory.Count - _folderHistoryIndex - 1);
                _folderHistory.Add(current);
                _folderHistoryIndex = _folderHistory.Count - 1;
            }
            _toolbarBackButton.SetEnabled(_folderHistoryIndex > 0);
            _toolbarForwardButton.SetEnabled(_folderHistoryIndex >= 0 &&
                                               _folderHistoryIndex < _folderHistory.Count - 1);
            _toolbarBackButton.tooltip = _folderHistoryIndex > 0
                ? "返回上一个文件夹" : "没有更早的文件夹历史";
            _toolbarForwardButton.tooltip = _folderHistoryIndex >= 0 &&
                                             _folderHistoryIndex < _folderHistory.Count - 1
                ? "前进到下一个文件夹" : "没有更晚的文件夹历史";
        }

        private void NavigateFolderHistory(int delta)
        {
            int target = _folderHistoryIndex + delta;
            if (target < 0 || target >= _folderHistory.Count)
                return;
            string targetFolder = _folderHistory[target];
            _historyNavigating = true;
            try
            {
                _controller.SelectFolder(targetFolder);
                _folderHistoryIndex = target;
            }
            finally
            {
                _historyNavigating = false;
            }
            RefreshHeader();
        }

        internal bool RefreshApplyButtonState()
        {
            string label;
            if (_controller.IsApplying)
                label = "正在应用 " + _controller.ActiveApplyItemName;
            else if (_controller.HasTarget)
                label = "导入并应用";
            else
                label = "导入图片";
            string reason = _controller.GetApplyBlockedReason();
            bool enabled = string.IsNullOrEmpty(reason);
            if (_applyStateInitialized && enabled == _lastApplyEnabled &&
                string.Equals(label, _lastApplyLabel, StringComparison.Ordinal) &&
                string.Equals(reason, _lastApplyReason, StringComparison.Ordinal))
                return false;
            _applyStateInitialized = true;
            _lastApplyEnabled = enabled;
            _lastApplyLabel = label;
            _lastApplyReason = reason;
            _applyButton.SetEnabled(enabled);
            _applyButtonLabel.text = label;
            _applyButtonRow.EnableInClassList("is-disabled", !enabled);
            _applyButton.tooltip = enabled ? label + "（Enter）" : reason;
            return true;
        }

        internal bool RefreshActionBarForTests()
        {
            return RefreshApplyButtonState();
        }

        private void SetDensityFromPointer(float panelX)
        {
            float trackWidth = _densityTrack.resolvedStyle.width;
            float knobWidth = _densityKnob.resolvedStyle.width;
            if (float.IsNaN(trackWidth) || trackWidth <= 0f)
                trackWidth = 88f;
            if (float.IsNaN(knobWidth) || knobWidth <= 0f)
                knobWidth = 11f;
            float travel = Mathf.Max(1f, trackWidth - knobWidth);
            float localX = panelX - _densityTrack.worldBound.xMin - knobWidth * 0.5f;
            int lastIndex = PickerDensityScale.Count - 1;
            int density = PickerDensityScale.Clamp(
                Mathf.RoundToInt(Mathf.Clamp01(localX / travel) * lastIndex));
            if (density != _controller.Density)
                _controller.SetDensity(density);
        }

        private void FocusRailCategoryFilter()
        {
            _railFilterInput.Focus();
            _railFilterInput.SelectAll();
        }

        private void ApplyRailCategoryFilter(string query)
        {
            string normalized = query ?? string.Empty;
            _categoryFilterQuery = normalized;
            bool hasQuery = normalized.Length > 0;
            _railFilterClear.EnableInClassList("is-hidden", !hasQuery);
            _railFilterClear.style.display = hasQuery ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshCategoryTree();
        }

        internal void SetRailCategoryFilterForTests(string query)
        {
            _railFilterInput.SetValueWithoutNotify(query ?? string.Empty);
            ApplyRailCategoryFilter(query ?? string.Empty);
        }

        internal int DensityForTests
        {
            get { return _controller.Density; }
        }

        internal void SetDensityFromPointerForTests(float panelX)
        {
            SetDensityFromPointer(panelX);
        }

        private void UpdateBusyAndButtons()
        {
            RefreshApplyButtonState();
            _tagSave.SetEnabled(_controller.IsEditingTags && !_controller.IsTagBusy &&
                                (_controller.TagState == TagEditState.Editing || _controller.TagState == TagEditState.NotApplied ||
                                 _controller.TagState == TagEditState.Conflict));
            _tagReconcile.SetEnabled(_controller.TagState == TagEditState.PendingConfirmation && !_controller.IsTagBusy);
            _tagUndo.SetEnabled(_controller.LastTagUndo != null && !_controller.IsTagBusy && !_controller.IsApplying);
            _tagReload.SetEnabled(_controller.TagState == TagEditState.Conflict && !_controller.IsTagBusy);
            _tagAccept.SetEnabled(_controller.TagState == TagEditState.Conflict && !_controller.IsTagBusy);
            _tagCancel.SetEnabled(_controller.IsEditingTags && !_controller.IsTagBusy &&
                                  _controller.TagState != TagEditState.PendingConfirmation);
            _tagAdd.SetEnabled(_controller.IsEditingTags && !_controller.IsTagBusy &&
                               (_controller.TagState == TagEditState.Editing || _controller.TagState == TagEditState.NotApplied));
            _infoReconcileButton.SetEnabled(_controller.LastReceipt != null &&
                                            _controller.LastReceipt.status == ApplyStatus.NeedsReconcile);
            _infoLocateButton.SetEnabled(_controller.IsConnected && _controller.SelectedItem != null && !_controller.IsApplying);
            _infoTagsButton.SetEnabled(true);
        }

        private void RefreshCategoryTree()
        {
            _categoryHost.Clear();
            CatalogSnapshot snapshot = _controller.Snapshot;
            if (snapshot == null)
                return;
            string query = (_categoryFilterQuery ?? string.Empty).Trim();
            if (query.Length > 0)
            {
                if ("全部".IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int filteredAllCount = _controller.CollectionScope == CatalogCollectionScope.All
                        ? _controller.GetFolderCount(null)
                        : _controller.GetCollectionCount(CatalogCollectionScope.All);
                    AddCategoryRow(null, "全部", string.Empty, 0, filteredAllCount);
                }
                if ("未分类".IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    AddCollectionRow("未分类", CatalogCollectionScope.Uncategorized);
                if ("未标签".IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    AddCollectionRow("未标签", CatalogCollectionScope.Untagged);
                bool anyFolder = false;
                for (int i = 0; i < snapshot.FolderRoots.Count; i++)
                    if (FolderMatchesText(snapshot.FolderRoots[i], query))
                        anyFolder = true;
                if (anyFolder)
                {
                    var filteredSection = new Label("文件夹");
                    filteredSection.AddToClassList("v2-category-section");
                    _categoryHost.Add(filteredSection);
                    for (int i = 0; i < snapshot.FolderRoots.Count; i++)
                        AddFilteredCategoryBranch(snapshot.FolderRoots[i], query);
                }
                if (_categoryHost.childCount == 0)
                {
                    var empty = new Label("没有匹配的目录");
                    empty.AddToClassList("v2-category-section");
                    _categoryHost.Add(empty);
                }
                return;
            }
            int allCount = _controller.CollectionScope == CatalogCollectionScope.All
                ? _controller.GetFolderCount(null)
                : _controller.GetCollectionCount(CatalogCollectionScope.All);
            AddCategoryRow(null, "全部", string.Empty, 0, allCount);
            AddCollectionRow("未分类", CatalogCollectionScope.Uncategorized);
            AddCollectionRow("未标签", CatalogCollectionScope.Untagged);
            var section = new Label("文件夹 (" + snapshot.FolderCount + ")");
            section.AddToClassList("v2-category-section");
            _categoryHost.Add(section);
            for (int i = 0; i < snapshot.FolderRoots.Count; i++)
                AddCategoryBranch(snapshot.FolderRoots[i]);
        }

        private static bool ContainsDirectoryText(string text, string query)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool FolderMatchesText(CatalogFolderNode node, string query)
        {
            if (node == null)
                return false;
            if (ContainsDirectoryText(node.Name, query) || ContainsDirectoryText(node.Path, query))
                return true;
            for (int i = 0; i < node.Children.Count; i++)
                if (FolderMatchesText(node.Children[i], query))
                    return true;
            return false;
        }

        private void AddFilteredCategoryBranch(
            CatalogFolderNode node, string query, List<bool> ancestorEndsHere = null)
        {
            if (node == null || !FolderMatchesText(node, query))
                return;
            var matchingChildren = new List<CatalogFolderNode>();
            for (int i = 0; i < node.Children.Count; i++)
                if (FolderMatchesText(node.Children[i], query))
                    matchingChildren.Add(node.Children[i]);
            bool forceExpanded = matchingChildren.Count > 0;
            var endsHere = ancestorEndsHere ?? new List<bool>();
            AddCategoryRow(node, node.Name, node.Id, node.Depth, _controller.GetFolderCount(node.Id),
                endsHere, forceExpanded);
            for (int i = 0; i < matchingChildren.Count; i++)
            {
                bool lastChild = i == matchingChildren.Count - 1;
                var childEnds = new List<bool>(endsHere.Count + 1);
                for (int p = 0; p < endsHere.Count; p++)
                    childEnds.Add(endsHere[p] && lastChild);
                childEnds.Add(lastChild);
                AddFilteredCategoryBranch(matchingChildren[i], query, childEnds);
            }
        }

        private void AddCategoryBranch(CatalogFolderNode node, List<bool> ancestorEndsHere = null)
        {
            if (node == null)
                return;
            var endsHere = ancestorEndsHere ?? new List<bool>();
            AddCategoryRow(node, node.Name, node.Id, node.Depth, _controller.GetFolderCount(node.Id), endsHere);
            if (!_controller.IsFolderExpanded(node.Id))
                return;
            for (int i = 0; i < node.Children.Count; i++)
            {
                bool lastChild = i == node.Children.Count - 1;
                var childEnds = new List<bool>(endsHere.Count + 1);
                for (int p = 0; p < endsHere.Count; p++)
                    childEnds.Add(endsHere[p] && lastChild);
                childEnds.Add(lastChild);
                AddCategoryBranch(node.Children[i], childEnds);
            }
        }

        private void AddCategoryRow(CatalogFolderNode node, string label, string folderId, int depth, int count,
            List<bool> ancestorEndsHere = null, bool forceExpanded = false)
        {
            bool current = _controller.CollectionScope == CatalogCollectionScope.All &&
                string.Equals(_controller.FolderId ?? string.Empty, folderId ?? string.Empty, StringComparison.Ordinal);
            var row = new VisualElement();
            row.AddToClassList("v2-category-row");
            if (node != null)
                row.AddToClassList("is-folder-row");
            if (current)
                row.AddToClassList("is-current");
            // Native roots sit at icon center x29, children at x48.5, then +19 per depth.
            float rowPadding = node == null ? 17f : 1f + depth * 19f;
            row.style.paddingLeft = rowPadding;
            row.tooltip = node != null ? node.Path ?? label : "全部目录";
            var guides = ancestorEndsHere ?? new List<bool>();
            if (node != null && current)
            {
                var selectedBg = new VisualElement { name = "folder-current-bg", pickingMode = PickingMode.Ignore };
                selectedBg.AddToClassList("v2-category-current-bg");
                selectedBg.style.left = rowPadding + 10f;
                row.Add(selectedBg);
            }
            if (node != null)
            {
                float physicalPixel = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                bool expanded = node.HasChildren && (forceExpanded || _controller.IsFolderExpanded(node.Id));
                StyleColor lineColor = new StyleColor(new Color32(70, 72, 74, 255));
                for (int p = 0; p < guides.Count; p++)
                {
                    bool elbow = guides[p] && !expanded;
                    var guide = new VisualElement
                    {
                        name = "folder-tree-guide-" + p,
                        pickingMode = PickingMode.Ignore
                    };
                    guide.AddToClassList("v2-folder-tree-guide");
                    if (elbow)
                        guide.AddToClassList("is-elbow");
                    guide.style.left = 24f + p * 19f;
                    guide.style.borderLeftWidth = physicalPixel;
                    guide.style.borderLeftColor = lineColor;
                    if (elbow)
                    {
                        guide.style.width = 6f;
                        guide.style.height = 14f;
                        guide.style.borderBottomWidth = physicalPixel;
                        guide.style.borderBottomColor = lineColor;
                        guide.style.borderBottomLeftRadius = 6f;
                    }
                    else
                    {
                        guide.style.width = physicalPixel;
                        guide.style.height = 25f;
                        // A 1px background strip covers ~74.6% of the pixel at
                        // this fractional layout origin; compensate its source
                        // color so the composited straight run matches the
                        // native solid (70,72,74), while the elbow border keeps
                        // the un-compensated antialiased source color.
                        guide.style.backgroundColor = new StyleColor(new Color32(110, 112, 114, 255));
                    }
                    row.Add(guide);
                }
            }
            if (node == null)
            {
                row.Add(CreateCategoryIcon(PickerIconKind.SidebarAll));
                _categoryHost.Add(row);
            }
            else if (node.HasChildren)
            {
                var arrow = new Button(() => { _controller.ToggleFolderExpanded(node.Id); });
                bool effectiveExpanded = forceExpanded || _controller.IsFolderExpanded(node.Id);
                arrow.text = effectiveExpanded ? "▾" : "▸";
                arrow.AddToClassList("v2-category-arrow-button");
                arrow.tooltip = effectiveExpanded ? "收起子目录" : "展开子目录";
                arrow.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
                _categoryHost.Add(row);
                row.Add(arrow);
            }
            else
            {
                var spacer = new VisualElement { name = "category-indent" };
                spacer.style.width = 16f;
                spacer.style.flexShrink = 0f;
                _categoryHost.Add(row);
                row.Add(spacer);
            }
            if (node != null)
            {
                bool expanded = node.HasChildren && (forceExpanded || _controller.IsFolderExpanded(node.Id));
                row.Add(CreateCategoryIcon(expanded ? PickerIconKind.FolderOpen : PickerIconKind.FolderClose));
            }
            var text = new Label(label ?? string.Empty);
            text.AddToClassList("v2-category-label");
            row.Add(text);
            var countLabel = new Label(FormatSidebarCount(count));
            countLabel.AddToClassList("v2-category-count");
            row.Add(countLabel);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button == 0)
                    _controller.SelectFolder(folderId ?? string.Empty);
            });
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 1)
                    OnFolderMenu(node, new Vector2(evt.position.x, evt.position.y));
            });
        }

        private void AddCollectionRow(string label, CatalogCollectionScope scope)
        {
            bool current = _controller.CollectionScope == scope;
            var row = new VisualElement();
            row.AddToClassList("v2-category-row");
            if (current)
                row.AddToClassList("is-current");
            row.tooltip = scope == CatalogCollectionScope.Uncategorized
                ? "查看不属于任何文件夹的素材" : "查看尚未添加标签的素材";
            row.style.paddingLeft = 17f;
            row.Add(CreateCategoryIcon(scope == CatalogCollectionScope.Uncategorized
                ? PickerIconKind.SidebarUnfiled : PickerIconKind.SidebarUntagged));
            var text = new Label(label);
            text.AddToClassList("v2-category-label");
            row.Add(text);
            var count = new Label(FormatSidebarCount(_controller.GetCollectionCount(scope)));
            count.AddToClassList("v2-category-count");
            row.Add(count);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button == 0)
                    _controller.SelectCollectionScope(scope);
            });
            _categoryHost.Add(row);
        }

        internal static string FormatSidebarCount(int count)
        {
            return count.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static VisualElement CreateCategoryIcon(PickerIconKind kind)
        {
            var icon = new VisualElement();
            icon.AddToClassList("v2-category-icon");
            Texture2D texture = PickerIcons.Get(kind, EditorGUIUtility.pixelsPerPoint);
            if (texture != null)
                icon.style.backgroundImage = new StyleBackground(texture);
            return icon;
        }

        private void RefreshInfoPanel()
        {
            EagleItem selected = _controller.SelectedItem;
            RefreshInspectorRail(selected);
            if (selected == null)
            {
                _infoName.text = "未选择图片";
                _infoMeta.text = "从图墙选择纹理后，这里同步显示技术信息、目标与回执。";
                _infoId.text = "—";
                _infoFolders.text = "—";
                _infoAnnotation.text = "暂无备注";
                _infoTags.text = "暂无标签";
            }
            else
            {
                _infoName.text = string.IsNullOrEmpty(selected.name) ? "未命名" : selected.name;
                _infoMeta.text = selected.width + "×" + selected.height + " · " +
                                 ((selected.ext ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant() is string ext && ext.Length > 0 ? ext : "未知格式") +
                                 " · " + FormatBytes(selected.size);
                _infoId.text = "ID: " + (selected.id ?? string.Empty);
                if (selected.folders != null && selected.folders.Length > 0 && _controller.Snapshot != null)
                {
                    string folders = string.Empty;
                    for (int i = 0; i < selected.folders.Length && i < 3; i++)
                    {
                        if (i > 0) folders += " / ";
                        folders += _controller.Snapshot.GetFolderPath(selected.folders[i]);
                    }
                    _infoFolders.text = "目录: " + folders;
                }
                else
                    _infoFolders.text = "目录: 未分类";
                _infoAnnotation.text = string.IsNullOrEmpty(selected.annotation) ? "暂无备注" : selected.annotation;
                if (_controller.IsEditingTags && string.Equals(_controller.TagEditItemId, selected.id, StringComparison.Ordinal))
                {
                    string[] draft = _controller.TagSession.DraftTags ?? new string[0];
                    _infoTags.text = "标签草稿: " + (draft.Length == 0 ? "（空）" : string.Join("、", draft));
                }
                else
                {
                    string[] tags = selected.tags ?? new string[0];
                    _infoTags.text = "标签: " + (tags.Length == 0 ? "暂无" : string.Join("、", tags));
                }
            }
            TargetSnapshot target = _controller.TargetSnapshot;
            if (target == null)
                _infoTarget.text = "未绑定材质目标：主按钮仅导入并选中。";
            else
            {
                string validation = _controller.GetTargetValidationError();
                _infoTarget.text = "目标: " + (target.label ?? string.Empty) + " · " +
                                   (string.IsNullOrEmpty(target.materialPropertyName) ? target.propertyPath ?? string.Empty : target.materialPropertyName) +
                                   (string.IsNullOrEmpty(target.objectSummary) ? string.Empty : " · " + target.objectSummary) +
                                   (string.IsNullOrEmpty(validation) ? string.Empty : "\n" + validation);
            }
            ApplyReceipt receipt = _controller.LastReceipt;
            if (receipt == null)
                _infoReceipt.text = "尚无导入/应用回执。";
            else
            {
                string receiptText = "最近回执: " + ReceiptStatusText(receipt) +
                                     "\n素材: " + (receipt.itemName ?? string.Empty) +
                                     (string.IsNullOrEmpty(receipt.assetPath) ? string.Empty : "\n资产: " + receipt.assetPath) +
                                     (receipt.expectedTargetCount > 0
                                         ? "\n已应用目标: " + receipt.appliedTargetCount + " / " + receipt.expectedTargetCount
                                         : string.Empty);
                if (!string.IsNullOrEmpty(receipt.message))
                    receiptText += "\n" + receipt.message;
                if (!string.IsNullOrEmpty(receipt.nextAction))
                    receiptText += "\n" + receipt.nextAction;
                _infoReceipt.text = receiptText;
            }
            _infoReconcileButton.SetEnabled(receipt != null && receipt.status == ApplyStatus.NeedsReconcile);
            _infoLocateButton.SetEnabled(_controller.IsConnected && selected != null && !_controller.IsApplying);
        }

        private void RefreshInspectorPalette(EagleItem selected)
        {
            if (_disposed)
                return;
            if (selected == null)
            {
                if (_inspectorPaletteSignature.Length > 0 || _inspectorPalette.childCount > 0)
                {
                    _inspectorPalette.Clear();
                    _inspectorPaletteSignature = string.Empty;
                }
                _inspectorPalette.AddToClassList("is-hidden");
                _inspectorPalette.style.display = DisplayStyle.None;
                return;
            }
            PreviewSlotView view = _controller.Preview.GetSlot(PreviewSlot.Candidate);
            List<PreviewPaletteColor> colors = new List<PreviewPaletteColor>();
            PreviewResource resource = view != null ? view.resource : null;
            if (resource != null && resource.rawRgba != null && view.item != null &&
                string.Equals(view.item.id, selected.id, StringComparison.Ordinal) &&
                resource.width > 0 && resource.height > 0)
            {
                colors = PreviewPalette.Extract(resource.rawRgba, resource.width, resource.height, 8);
            }
            var signature = new StringBuilder(selected.id ?? string.Empty);
            signature.Append('|').Append(resource != null ? resource.version : -1);
            for (int i = 0; i < colors.Count; i++)
                signature.Append('|').Append(colors[i].r).Append(',').Append(colors[i].g).Append(',').Append(colors[i].b);
            string nextSignature = signature.ToString();
            if (string.Equals(nextSignature, _inspectorPaletteSignature, StringComparison.Ordinal))
                return;
            _inspectorPaletteSignature = nextSignature;
            _inspectorPalette.Clear();
            if (colors.Count == 0)
            {
                _inspectorPalette.AddToClassList("is-hidden");
                _inspectorPalette.style.display = DisplayStyle.None;
                return;
            }
            for (int i = 0; i < colors.Count; i++)
            {
                PreviewPaletteColor color = colors[i];
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("v2-inspector-palette-dot");
                dot.tooltip = "#" + color.r.ToString("X2") + color.g.ToString("X2") + color.b.ToString("X2");
                dot.style.backgroundColor = new StyleColor(new Color32(color.r, color.g, color.b, 255));
                _inspectorPalette.Add(dot);
            }
            _inspectorPalette.RemoveFromClassList("is-hidden");
            _inspectorPalette.style.display = DisplayStyle.None;
        }

        private void RefreshInspectorRail(EagleItem selected)
        {
            if (selected == null)
            {
                _inspectorPreview.image = null;
                _inspectorPreview.style.display = DisplayStyle.None;
                _inspectorPreviewEmpty.style.display = DisplayStyle.None;
                _inspectorPreviewFrame.style.display = DisplayStyle.None;
                _inspectorPreviewBadge.style.display = DisplayStyle.None;
                RefreshInspectorPalette(null);
                _applyButtonRow.style.display = DisplayStyle.None;
                _inspectorUrl.style.display = DisplayStyle.None;
                _inspectorTags.style.display = DisplayStyle.None;
                _inspectorAddTagRow.style.display = DisplayStyle.None;
                _inspectorTagsTitle.style.display = DisplayStyle.None;
                _inspectorFolders.style.display = DisplayStyle.None;
                _inspectorFoldersTitle.style.display = DisplayStyle.None;
                RefreshFolderInspector();
                ApplyInspectorDetailsVisibility(null);
                return;
            }
            _inspectorUrl.style.display = DisplayStyle.Flex;
            _applyButtonRow.style.display = DisplayStyle.Flex;
            _inspectorPreviewFrame.style.display = DisplayStyle.Flex;
            string previewFormat = (selected.ext ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant();
            _inspectorPreviewBadge.text = previewFormat;
            _inspectorPreviewBadge.style.display = string.IsNullOrEmpty(previewFormat) ? DisplayStyle.None : DisplayStyle.Flex;
            _inspectorTags.style.display = DisplayStyle.Flex;
            _inspectorAddTagRow.style.display = DisplayStyle.Flex;
            _inspectorTagsTitle.style.display = DisplayStyle.Flex;
            _inspectorFolders.style.display = DisplayStyle.Flex;
            _inspectorFoldersTitle.style.display = DisplayStyle.Flex;
            Texture2D preview = _controller.Thumbnails.GetCachedTexture(selected);
            _inspectorPreview.image = preview;
            _inspectorPreview.style.display = preview != null ? DisplayStyle.Flex : DisplayStyle.None;
            _inspectorPreviewEmpty.style.display = preview != null ? DisplayStyle.None : DisplayStyle.Flex;
            _inspectorPreviewEmpty.text = "正在加载预览…";
            RefreshInspectorPalette(selected);
            _inspectorAnnotation.text = string.IsNullOrEmpty(selected.annotation) ? "添加注释" : selected.annotation;
            _inspectorUrl.text = string.IsNullOrEmpty(selected.url) ? "http://" : selected.url;
            _inspectorAnnotation.EnableInClassList("v2-inspector-placeholder", string.IsNullOrEmpty(selected.annotation));
            _inspectorUrl.EnableInClassList("v2-inspector-placeholder", string.IsNullOrEmpty(selected.url));
            string[] tags = selected.tags ?? new string[0];
            _inspectorTags.text = tags.Length == 0 ? "无标签" : string.Join("  ", tags);
            // Native Eagle does not draw an empty "无标签" input box under
            // the Tags heading; it shows the heading and the add button.
            // Keep the existing label for populated tag values, in native
            // live-value brightness rather than placeholder grey.
            _inspectorTags.style.display = tags.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            _inspectorTags.EnableInClassList("v2-inspector-placeholder", tags.Length == 0);
            _inspectorTags.EnableInClassList("v2-inspector-live-value", tags.Length > 0);
            string folders = string.Empty;
            if (selected.folders != null && _controller.Snapshot != null)
            {
                for (int i = 0; i < selected.folders.Length; i++)
                {
                    if (i > 0) folders += " / ";
                    folders += _controller.Snapshot.GetFolderPath(selected.folders[i]);
                }
            }
            _inspectorFolders.text = string.IsNullOrEmpty(folders) ? "未分类" : folders;
            bool hasFolders = !string.IsNullOrEmpty(folders);
            _inspectorFolders.EnableInClassList("v2-inspector-placeholder", !hasFolders);
            _inspectorFolders.EnableInClassList("v2-inspector-live-value", hasFolders);
            string ext = (selected.ext ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant();
            string modified = "—";
            if (selected.modificationTime > 0)
            {
                try
                {
                    long ms = selected.modificationTime < 100000000000L
                        ? selected.modificationTime * 1000L : selected.modificationTime;
                    modified = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime
                        .ToString("yyyy/MM/dd HH:mm");
                }
                catch { modified = selected.modificationTime.ToString(); }
            }
            _inspectorBasics.text =
                "尺寸　" + JustifiedGridWallView.FormatCardDimensions(selected) + "\n" +
                "文件大小　" + FormatBytes(selected.size) + "\n" +
                "格式　" + (string.IsNullOrEmpty(ext) ? "未知" : ext) + "\n" +
                "修改时间　" + modified;
            ApplyInspectorDetailsVisibility(selected);
        }

        private void ApplyInspectorDetailsVisibility(EagleItem selected)
        {
            // Candidate name and the "详细信息" entry were removed from the
            // compact Inspector rail. The old details subtree stays inert in
            // the cloned asset (its metadata controls still exist for the
            // side panels), so it must never occupy rail space.
            _inspectorDetails.style.display = DisplayStyle.None;
            _inspectorDetails.AddToClassList("is-hidden");
            if (_inspectorPalette != null)
                _inspectorPalette.style.display = DisplayStyle.None;
        }

        internal void ClearMaterialChannels()
        {
            if (_channelSection == null)
                return;
            _channelList.Clear();
            _channelCount.text = string.Empty;
            _channelHint.text = string.Empty;
            _channelHint.AddToClassList("is-hidden");
            _channelHint.style.display = DisplayStyle.None;
            _channelSection.AddToClassList("is-hidden");
            _channelSection.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// Compact real channel list in the right rail. One row per actual
        /// Material texture slot; active row matches the controller's single
        /// binding. Clicking a row asks the window to bind that slot (this view
        /// never mutates a Material).
        /// </summary>
        internal void SetMaterialChannels(
            IReadOnlyList<MaterialChannelGroup> groups, Material activeMaterial,
            string activePropertyName, string hint)
        {
            if (_channelSection == null)
                return;
            _channelList.Clear();
            _channelSection.RemoveFromClassList("is-hidden");
            _channelSection.style.display = DisplayStyle.Flex;
            int count = 0;
            if (groups != null)
            {
                for (int g = 0; g < groups.Count; g++)
                {
                    MaterialChannelGroup group = groups[g];
                    if (group == null)
                        continue;
                    string materialName = string.IsNullOrEmpty(group.materialName)
                        ? "未命名材质" : group.materialName;
                    int materialId = group.material != null ? group.material.GetInstanceID() : 0;
                    bool collapsed = materialId != 0 && _collapsedChannelMaterials.Contains(materialId);
                    var materialHeader = new Button();
                    materialHeader.AddToClassList("v2-channel-group");
                    materialHeader.text = (collapsed ? "▸  " : "▾  ") + materialName;
                    materialHeader.tooltip = "材质：" + materialName + "（点击展开/折叠该材质的纹理槽位）";
                    var groupRows = new VisualElement();
                    groupRows.AddToClassList("v2-channel-rows");
                    if (collapsed)
                        groupRows.style.display = DisplayStyle.None;
                    materialHeader.clicked += () =>
                    {
                        bool nowCollapsed;
                        if (materialId != 0)
                        {
                            nowCollapsed = !_collapsedChannelMaterials.Contains(materialId);
                            if (nowCollapsed)
                                _collapsedChannelMaterials.Add(materialId);
                            else
                                _collapsedChannelMaterials.Remove(materialId);
                        }
                        else
                            nowCollapsed = groupRows.style.display.value == DisplayStyle.Flex;
                        materialHeader.text = (nowCollapsed ? "▸  " : "▾  ") + materialName;
                        groupRows.style.display = nowCollapsed ? DisplayStyle.None : DisplayStyle.Flex;
                    };
                    _channelList.Add(materialHeader);
                    _channelList.Add(groupRows);
                    for (int e = 0; e < group.entries.Count; e++)
                    {
                        MaterialChannelEntry entry = group.entries[e];
                        if (entry == null)
                            continue;
                        bool active = activeMaterial != null &&
                            ReferenceEquals(entry.material, activeMaterial) &&
                            string.Equals(entry.propertyName, activePropertyName ?? string.Empty,
                                StringComparison.Ordinal);
                        var row = new VisualElement();
                        row.AddToClassList("v2-channel-row");
                        if (active)
                            row.AddToClassList("is-active");
                        var main = new Button();
                        main.AddToClassList("v2-channel-row-main");
                        var thumb = new Image();
                        thumb.AddToClassList("v2-channel-row-thumb");
                        thumb.pickingMode = PickingMode.Ignore;
                        Texture currentTexture = entry.currentTexture;
                        Texture2D texture2D = currentTexture as Texture2D;
                        if (texture2D != null)
                        {
                            thumb.image = texture2D;
                            thumb.scaleMode = ScaleMode.ScaleToFit;
                        }
                        else
                            thumb.AddToClassList("is-empty");
                        main.Add(thumb);
                        var name = new Label(entry.displayName);
                        name.AddToClassList("v2-channel-row-name");
                        main.Add(name);
                        var meta = new Label(entry.HasCurrentTexture
                            ? (entry.candidate != null && !string.IsNullOrEmpty(entry.candidate.currentTextureDimensions)
                                ? entry.candidate.currentTextureDimensions : "已设置")
                            : "未设置");
                        meta.AddToClassList("v2-channel-row-meta");
                        main.Add(meta);
                        string tooltip = (active ? "当前预览 / 导入通道：" : "点击切换为预览 / 导入通道：") +
                                         entry.displayName + "（" + entry.propertyName + "）\n材质：" +
                                         (entry.material != null ? entry.material.name : "未知材质") +
                                         "\n当前贴图：" + (entry.HasCurrentTexture
                                             ? (string.IsNullOrEmpty(entry.currentTextureName)
                                                 ? "已设置" : entry.currentTextureName)
                                             : "未设置");
                        main.tooltip = tooltip;
                        MaterialChannelEntry captured = entry;
                        main.clicked += () =>
                        {
                            Action<MaterialChannelEntry> handler = ChannelSelected;
                            if (handler != null)
                                handler(captured);
                        };
                        row.Add(main);
                        if (entry.HasCurrentTexture)
                        {
                            var remove = new Button();
                            remove.AddToClassList("v2-channel-row-remove");
                            remove.text = "×";
                            remove.tooltip = "移除 " + entry.displayName +
                                " 通道的贴图（写入材质；影响使用此材质的对象，可用 Ctrl+Z 撤销）";
                            remove.clicked += () =>
                            {
                                Action<MaterialChannelEntry> handler = ChannelRemoveRequested;
                                if (handler != null)
                                    handler(captured);
                            };
                            row.Add(remove);
                        }
                        groupRows.Add(row);
                        count++;
                    }
                }
            }
            _channelCount.text = count > 0 ? count.ToString() : string.Empty;
            if (count == 0)
            {
                _channelHint.text = string.IsNullOrEmpty(hint)
                    ? "当前选择没有可用的材质贴图通道。" : hint;
                _channelHint.RemoveFromClassList("is-hidden");
                _channelHint.style.display = DisplayStyle.Flex;
            }
            else
            {
                _channelHint.text = string.Empty;
                _channelHint.AddToClassList("is-hidden");
                _channelHint.style.display = DisplayStyle.None;
            }
        }

        private void RefreshFolderInspector()
        {
            CatalogSnapshot snapshot = _controller.Snapshot;
            int count = 0;
            long totalBytes = 0;
            if (snapshot != null)
            {
                CatalogFolderNode selectedFolder = null;
                if (_controller.CollectionScope == CatalogCollectionScope.All &&
                    !string.IsNullOrEmpty(_controller.FolderId))
                    snapshot.TryGetFolder(_controller.FolderId, out selectedFolder);
                for (int i = 0; i < snapshot.Entries.Count; i++)
                {
                    CatalogEntry entry = snapshot.Entries[i];
                    if (!entry.IsImportable)
                        continue;
                    bool match;
                    if (_controller.CollectionScope == CatalogCollectionScope.Uncategorized)
                        match = entry.Folders == null || entry.Folders.Count == 0;
                    else if (_controller.CollectionScope == CatalogCollectionScope.Untagged)
                        match = entry.Tags == null || entry.Tags.Count == 0;
                    else if (selectedFolder != null)
                    {
                        match = false;
                        for (int f = 0; f < entry.Folders.Count; f++)
                        {
                            if (entry.Folders[f] == selectedFolder.Id)
                            {
                                match = true;
                                break;
                            }
                        }
                    }
                    else
                        match = true;
                    if (!match)
                        continue;
                    count++;
                    totalBytes += entry.Size;
                }
            }
            _inspectorAnnotation.text = "描述";
            _inspectorAnnotation.EnableInClassList("v2-inspector-placeholder", true);
            _inspectorUrl.EnableInClassList("v2-inspector-placeholder", true);
            _inspectorBasics.text =
                "文件数　" + count.ToString("N0") + "\n" +
                "占用空间　" + FormatBytes(totalBytes) + "\n" +
                "类型　文件夹";
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024f).ToString("0.#") + " KB";
            return (bytes / (1024f * 1024f)).ToString("0.##") + " MB";
        }

        private static string ReceiptStatusText(ApplyReceipt receipt)
        {
            if (receipt.applied && receipt.appliedTargetCount >= receipt.expectedTargetCount) return "已应用并读取确认";
            switch (receipt.status)
            {
                case ApplyStatus.Completed: return "已完成";
                case ApplyStatus.ImportedOnly: return "仅导入素材";
                case ApplyStatus.Failed: return "失败";
                case ApplyStatus.Canceled: return "已取消";
                case ApplyStatus.NeedsReconcile: return "待核对（未确认已应用）";
                default: return receipt.status.ToString();
            }
        }

        private void RefreshTagPanel()
        {
            _tagItems.Clear();
            TagEditSession session = _controller.TagSession;
            bool editing = _controller.IsEditingTags;
            _tagTitle.text = editing && !string.IsNullOrEmpty(_controller.TagEditItemName)
                ? "标签 · " + _controller.TagEditItemName : "标签";
            string status;
            switch (_controller.TagState)
            {
                case TagEditState.Editing: status = "编辑草稿 · 关闭弹层不会丢弃未保存标签。"; break;
                case TagEditState.NotApplied: status = "上次写入未生效 · 草稿保留，可手动再次保存。"; break;
                case TagEditState.Conflict: status = "发现外部标签变化：请重新载入最新，或采用最新基线保留草稿。"; break;
                case TagEditState.PendingConfirmation: status = "写入结果待核对：请点击“重新核对”，不会自动重试写入。"; break;
                case TagEditState.Detached: status = "草稿属于原素材库，切回该库后恢复。"; break;
                case TagEditState.Saved: status = "已保存并回读确认。"; break;
                case TagEditState.Idle: status = string.Empty; break;
                default: status = _controller.IsTagBusy ? "正在读取或保存标签…" : _controller.TagState.ToString(); break;
            }
            _tagStatus.text = status;
            _tagStatus.style.display = string.IsNullOrEmpty(status) ? DisplayStyle.None : DisplayStyle.Flex;
            _tagError.text = _controller.TagError ?? string.Empty;
            _tagError.style.display = string.IsNullOrEmpty(_tagError.text) ? DisplayStyle.None : DisplayStyle.Flex;
            if (editing && session != null)
            {
                string[] draft = session.DraftTags ?? new string[0];
                if (draft.Length == 0)
                {
                    var empty = new Label("草稿中没有标签，可在下方输入后添加。");
                    empty.AddToClassList("v2-info-text");
                    _tagItems.Add(empty);
                }
                for (int i = 0; i < draft.Length; i++)
                {
                    string tag = draft[i] ?? string.Empty;
                    var row = new VisualElement();
                    row.AddToClassList("v2-tag-row");
                    var label = new Label(tag);
                    label.AddToClassList("v2-tag-label");
                    row.Add(label);
                    int index = i;
                    var remove = new Button(() => { _controller.RemoveTagAt(index); RefreshTagPanel(); RefreshAll(); });
                    remove.text = "移除";
                    remove.AddToClassList("v2-tag-remove");
                    remove.SetEnabled(!_controller.IsTagBusy &&
                                      (_controller.TagState == TagEditState.Editing || _controller.TagState == TagEditState.NotApplied));
                    row.Add(remove);
                    _tagItems.Add(row);
                }
            }
            else
            {
                EagleItem selected = _controller.SelectedItem;
                string[] tags = selected != null && selected.tags != null ? selected.tags : new string[0];
                if (tags.Length == 0)
                {
                    var empty = new Label(selected == null ? "选择纹理后可查看标签。" : "暂无标签。");
                    empty.AddToClassList("v2-info-text");
                    _tagItems.Add(empty);
                }
                for (int i = 0; i < tags.Length; i++)
                {
                    var label = new Label(tags[i] ?? string.Empty);
                    label.AddToClassList("v2-info-text");
                    _tagItems.Add(label);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _previewBackdrop.Dispose();
            _controller.Changed -= OnControllerChanged;
            _controller.Thumbnails.ProgressChanged -= OnThumbnailProgress;
            _controller.Preview.Changed -= OnPreviewChanged;
            EditorApplication.update -= OnEditorUpdate;
            _focusReturn = null;
            _focusReturnItemId = string.Empty;
            _lastRestoredFocusTarget = null;
            _root.UnregisterCallback<KeyDownEvent>(OnRootKeyDown, TrickleDown.TrickleDown);
            _root.UnregisterCallback<PointerDownEvent>(OnRootPointerDown);
            _wallRegion.UnregisterCallback<PointerDownEvent>(OnWallPointerDown);
            _grid.Dispose();
        }

        // Reviews and tests need read-only access to visual controls without
        // reaching into private implementation through reflection.
        public PickerCommandMenu CommandMenu { get { return _commands; } }
        public bool IsPopupOpen { get { return _popupOpen; } }
        public bool IsAboutOpen { get { return _aboutOpen; } }
        public bool IsPreviewOpen { get { return _previewOpen; } }
        public bool IsInfoOpen { get { return _infoOpen; } }
        public bool IsTagPanelOpen { get { return _tagOpen; } }
        internal VisualElement FocusReturnTarget { get { return _focusReturn; } }
        internal string FocusReturnItemId { get { return _focusReturnItemId; } }
        internal VisualElement LastRestoredFocusTarget { get { return _lastRestoredFocusTarget; } }
        internal bool LastRestoreFellBack { get { return _lastRestoreFellBack; } }
        internal string LastRestoreDiagnostic { get { return _lastRestoreDiagnostic; } }
        internal bool HasPendingFocusRestore { get { return _pendingRestoreTarget != null; } }
        internal JustifiedGridWallView GridForTests { get { return _grid; } }
        internal string ApplyActionLabelForTests { get { return _lastApplyLabel; } }
        internal bool HasModalOverlay
        {
            get { return _popupOpen || _previewOpen || _infoOpen || _tagOpen; }
        }
    }
}
