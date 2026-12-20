using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// v2.1 justified, row-virtualized texture wall. Geometry comes only from
    /// JustifiedGridLayout; thumbnail completion never changes layout.
    /// </summary>
    internal sealed class JustifiedGridWallView
    {
        // Measured from native Eagle dark grid: 8px between adjacent cards,
        // ~16px outer padding on each side. These are logical px and remain
        // constant while the interactive window / center column resizes.
        private const float HorizontalPadding = 16f;
        internal const float HorizontalCardGap = 8f;
        // Native Eagle reserves 64 logical px between a row's preview frame
        // bottom and the next row's frame top (filename + dimensions strip).
        private const float CardMetaBandHeight = 64f;
        private const int PrefetchRows = 2;

        private sealed class CardView
        {
            public VisualElement element;
            public Image image;
            public Label placeholder;
            public EagleItem item;
            public string key;
            public bool bound;
        }

        private sealed class RowState
        {
            public VisualElement element;
            public string bindKey;
            public int rowIndex;
            public readonly List<CardView> cards = new List<CardView>();
        }

        private readonly VisualElement _host;
        private readonly PickerSessionController _controller;
        private readonly Action _openFocusOverlay;
        private readonly ScrollView _scrollView;
        private readonly VisualElement _canvas;
        private readonly VisualElement _backdropElement;
        private readonly DisplayBackdrop _backdrop;
        private readonly Dictionary<int, RowState> _activeRows = new Dictionary<int, RowState>();
        private readonly Stack<VisualElement> _rowPool = new Stack<VisualElement>();
        private readonly Dictionary<string, List<CardView>> _cardsByKey =
            new Dictionary<string, List<CardView>>(StringComparer.Ordinal);
        private readonly Dictionary<string, CardView> _cardsByItemId =
            new Dictionary<string, CardView>(StringComparer.Ordinal);

        public Action<EagleItem, Vector2> RightClickRequested;
        public Action<Vector2> BlankRightClicked;
        public Func<EagleItem, bool, Task> ActivateRequested;

        private IReadOnlyList<EagleItem> _items = new EagleItem[0];
        private JustifiedGridMetrics _metrics = new JustifiedGridMetrics();
        private long _resultVersion = -1;
        private string _signature = string.Empty;
        private string _lastSignature = string.Empty;
        private string _displaySignature = string.Empty;
        private bool _hasResult;
        private int _density = -1;
        private float _targetRowHeight = PickerDensityScale.TargetRowHeight(PickerDensityScale.DefaultIndex);
        private float _availableWidth;
        private float _viewportWidth;
        private float _viewportHeight;
        private float _lastScrollY = -1f;
        private int _rowCount;
        private bool _initialized;
        private long _lastThumbnailEpoch = -1;
        private float _lastAnchorOffset = float.NaN;
        private int _lastAnchorIndex = -1;
        private string _lastAnchorItem = string.Empty;
        private string _lastAnchorSignature = string.Empty;
        private QueryAnchorState _pendingAnchor;
        private bool _pendingResetTop;
        private bool _pendingAllowIndexFallback;
        private int _pendingAttempts;
        private string _pendingFocusItemId;
        private string _demandStamp = string.Empty;
        private bool _rowsNeedSync = true;
        private bool _disposed;
        private int _visibleFirst = -1;
        private int _visibleLast = -1;
        private float _safeLastTickWidth = -1f;

        public JustifiedGridWallView(
            VisualElement host, PickerSessionController controller, Action openFocusOverlay)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _openFocusOverlay = openFocusOverlay;
            _backdropElement = new VisualElement
            {
                name = "eagle-checker-backdrop",
                pickingMode = PickingMode.Ignore
            };
            _backdropElement.style.position = Position.Absolute;
            _backdropElement.style.left = 0f;
            _backdropElement.style.top = 0f;
            _backdropElement.style.right = 0f;
            _backdropElement.style.bottom = 0f;
            _host.Add(_backdropElement);
            _backdrop = new DisplayBackdrop(_backdropElement);
            _scrollView = new ScrollView(ScrollViewMode.Vertical)
            {
                name = "eagle-grid-scroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            _scrollView.style.flexGrow = 1f;
            _scrollView.style.flexShrink = 1f;
            _scrollView.style.width = Length.Percent(100f);
            _scrollView.style.height = Length.Percent(100f);
            _scrollView.AddToClassList("eagle-grid-scroll");
            EagleScrollViewStyler.Attach(_scrollView);
            _host.Add(_scrollView);

            _canvas = new VisualElement { name = "eagle-grid-rows-canvas" };
            _canvas.style.position = Position.Relative;
            _canvas.style.width = Length.Percent(100f);
            _canvas.style.height = 0f;
            _canvas.style.flexShrink = 0f;
            _canvas.style.marginLeft = HorizontalPadding;
            _scrollView.Add(_canvas);
            _scrollView.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            _canvas.RegisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            _scrollView.RegisterCallback<WheelEvent>(evt => { _rowsNeedSync = true; });
            _controller.Thumbnails.TextureChanged += OnTextureChanged;
        }

        public ScrollView ScrollView { get { return _scrollView; } }
        public int ActiveRowCount { get { return _activeRows.Count; } }
        public int ActiveCardCount { get { return _cardsByItemId.Count; } }
        public JustifiedGridMetrics LayoutMetrics { get { return _metrics; } }
        public float TargetRowHeight { get { return _targetRowHeight; } }
        public float RowWidth { get { return _availableWidth; } }
        public int RowCount { get { return _rowCount; } }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // Geometry may fire repeatedly during a drag; Tick coalesces all
            // width changes into one layout computation per stable frame.
            _rowsNeedSync = true;
        }

        public void RefreshFromController()
        {
            if (_disposed || _controller.Result == null)
            {
                if (!_disposed)
                    ClearAllRows();
                _hasResult = false;
                _items = new EagleItem[0];
                _pendingResetTop = false;
                _pendingAnchor = null;
                UpdateDemands();
                return;
            }
            _viewportWidth = SafeDimension(_scrollView.resolvedStyle.width);
            _viewportHeight = SafeDimension(_scrollView.resolvedStyle.height);
            if (_viewportWidth <= 0f || _viewportHeight <= 0f)
                return;
            _backdrop.Update(_viewportWidth, _viewportHeight,
                EditorGUIUtility.pixelsPerPoint, _controller.PreviewBackground);
            int desiredDensity = PickerDensityScale.Clamp(_controller.Density);
            float desiredTarget = PickerDensityScale.TargetRowHeight(desiredDensity);
            float available = Mathf.Max(80f, _viewportWidth - HorizontalPadding * 2f);
            bool layoutChanged = _initialized &&
                (desiredDensity != _density ||
                 Mathf.Abs(desiredTarget - _targetRowHeight) > 0.01f ||
                 Mathf.Abs(available - _availableWidth) > 0.5f);
            bool dataChanged = _initialized &&
                (_resultVersion != _controller.ResultVersion ||
                 !string.Equals(_signature, _controller.QuerySignature, StringComparison.Ordinal));
            PickerPreferencesData prefs = _controller.Preferences;
            string displaySignature = DisplaySignatureFor(prefs);
            bool displayChanged = _initialized && !string.Equals(displaySignature, _displaySignature, StringComparison.Ordinal);
            if (!_initialized || layoutChanged || dataChanged || displayChanged)
            {
                RebuildLayout(desiredDensity, desiredTarget, available, layoutChanged || dataChanged || displayChanged);
            }
            else
            {
                RefreshSelectionClasses();
                UpdateVisibleRowsNeeded();
            }
            _lastThumbnailEpoch = _controller.Thumbnails.Epoch;
            UpdateDemands();
            if (_rowsNeedSync && _hasResult)
                SyncRows(false);
        }

        private static float SafeDimension(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
        }

        private void RebuildLayout(int density, float targetRowHeight, float available, bool dataOrLayoutChanged)
        {
            QueryAnchorState currentAnchor = CaptureAnchor();
            if (_initialized && _lastSignature.Length > 0 && currentAnchor != null &&
                !string.IsNullOrEmpty(currentAnchor.itemId))
            {
                _controller.RecordAnchor(_lastSignature, currentAnchor.itemId,
                    currentAnchor.itemIndex, currentAnchor.offsetY, 0f);
            }
            string focusedBefore = CaptureFocusedItemId();
            string previousSignature = _lastSignature;
            bool signatureChanged = !string.Equals(
                previousSignature, _controller.QuerySignature, StringComparison.Ordinal);
            _items = _controller.Result != null ? _controller.Result.Items : new EagleItem[0];
            _resultVersion = _controller.ResultVersion;
            _signature = _controller.QuerySignature ?? string.Empty;
            _hasResult = _controller.Result != null;
            _density = density;
            _targetRowHeight = targetRowHeight;
            PickerPreferencesData prefs = _controller.Preferences;
            _displaySignature = DisplaySignatureFor(prefs);

            int count = _items.Count;
            var widths = new int[count];
            var heights = new int[count];
            for (int i = 0; i < count; i++)
            {
                EagleItem item = _items[i];
                widths[i] = item != null ? item.width : 0;
                heights[i] = item != null ? item.height : 0;
            }
            float metaBand = prefs.showNames || prefs.showDimensions ? CardMetaBandHeight : 0f;
            _metrics = JustifiedGridLayout.Compute(widths, heights, available, targetRowHeight,
                Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint), metaBand, HorizontalCardGap);
            _availableWidth = _metrics.AvailableWidth;
            _rowCount = _metrics.Rows.Count;
            _canvas.style.height = _metrics.TotalHeight;
            _canvas.style.width = _metrics.AvailableWidth;

            bool initial = !_initialized;
            _pendingAttempts = 0;
            if (initial || signatureChanged)
            {
                QueryAnchorState saved = _controller.GetSavedAnchor(_signature);
                if (saved != null && !string.IsNullOrEmpty(saved.itemId) && FindItemIndex(saved.itemId) >= 0)
                {
                    _pendingAnchor = saved;
                    _pendingResetTop = false;
                    _pendingAllowIndexFallback = false;
                }
                else
                {
                    _pendingAnchor = null;
                    _pendingResetTop = true;
                }
            }
            else
            {
                _pendingAnchor = currentAnchor;
                _pendingResetTop = currentAnchor == null;
                _pendingAllowIndexFallback = true;
            }
            if (!string.IsNullOrEmpty(focusedBefore))
                _pendingFocusItemId = focusedBefore;
            _lastSignature = _signature;
            _initialized = true;
            _rowsNeedSync = true;
            if (_metrics.TotalHeight <= 0f)
                ClearAllRows();
            else
                SyncRows(true);
            if (!string.IsNullOrEmpty(focusedBefore))
                FocusPendingCard();
        }

        private string CaptureFocusedItemId()
        {
            FocusController controller = _host.focusController;
            if (controller == null)
                return string.Empty;
            foreach (KeyValuePair<string, CardView> pair in _cardsByItemId)
            {
                if (pair.Value != null && pair.Value.bound &&
                    ReferenceEquals(controller.focusedElement, pair.Value.element))
                    return pair.Key;
            }
            return string.Empty;
        }

        private void UpdateVisibleRowsNeeded()
        {
            if (_rowCount <= 0)
                return;
            float scrollY = _scrollView.scrollOffset.y;
            int first = Mathf.Clamp(_metrics.FindFirstVisibleRow(scrollY), 0, _rowCount - 1);
            int last = Mathf.Clamp(_metrics.FindLastVisibleRow(scrollY, _viewportHeight), first, _rowCount - 1);
            _rowsNeedSync = _rowsNeedSync || _visibleFirst != first || _visibleLast != last;
        }

        public void Tick()
        {
            if (_disposed || _controller.Result == null)
                return;
            float width = SafeDimension(_scrollView.resolvedStyle.width);
            float height = SafeDimension(_scrollView.resolvedStyle.height);
            if (height <= 0f || width <= 0f)
                return;
            _viewportWidth = width;
            _viewportHeight = height;
            if (!_initialized || Mathf.Abs(width - _safeLastTickWidth) > 0.5f ||
                _controller.Density != _density ||
                _controller.ResultVersion != _resultVersion ||
                !string.Equals(_controller.QuerySignature, _signature, StringComparison.Ordinal) ||
                _controller.Thumbnails.Epoch != _lastThumbnailEpoch)
            {
                _safeLastTickWidth = width;
                RefreshFromController();
            }
            if (_pendingResetTop || _pendingAnchor != null)
                ApplyPendingViewportAnchor();
            float scrollY = _scrollView.scrollOffset.y;
            if (Mathf.Abs(scrollY - _lastScrollY) > 0.01f || _rowsNeedSync)
            {
                _lastScrollY = scrollY;
                SyncRows(false);
                UpdateDemands();
            }
            else
                UpdateDemands();
            if (_pendingFocusItemId != null)
                FocusPendingCard();
            if (_pendingAnchor == null && !_pendingResetTop)
                RecordCurrentAnchorIfChanged();
        }

        private void ApplyPendingViewportAnchor()
        {
            float maxOffset = Mathf.Max(0f, _metrics.TotalHeight - _viewportHeight);
            float desired = 0f;
            if (!_pendingResetTop && _pendingAnchor != null)
            {
                int index = FindItemIndex(_pendingAnchor.itemId);
                if (index < 0 && _pendingAllowIndexFallback)
                    index = Mathf.Clamp(_pendingAnchor.itemIndex, 0, Mathf.Max(0, _items.Count - 1));
                if (index >= 0 && _items.Count > 0)
                {
                    int row = _metrics.RowForItem(index);
                    if (row >= 0)
                    {
                        JustifiedGridRow anchorRow = _metrics.Rows[row];
                        // Row heights change with justified reflow. Keep the
                        // anchored item row as the first visible row instead of
                        // letting an old pixel offset spill into a later row.
                        float offset = Mathf.Clamp(_pendingAnchor.offsetY, 0f,
                            Mathf.Max(0f, anchorRow.Height - 0.5f));
                        desired = anchorRow.Top + offset;
                    }
                }
            }
            desired = Mathf.Clamp(desired, 0f, maxOffset);
            _scrollView.scrollOffset = new Vector2(0f, desired);
            float actual = _scrollView.scrollOffset.y;
            _pendingAttempts++;
            if (Mathf.Abs(actual - desired) <= 0.75f || _pendingAttempts >= 6)
            {
                _pendingAnchor = null;
                _pendingResetTop = false;
                _pendingAttempts = 0;
                _rowsNeedSync = true;
            }
        }

        private QueryAnchorState CaptureAnchor()
        {
            if (!_hasResult || _rowCount <= 0 || _items.Count == 0 || _metrics.Rows.Count == 0)
                return null;
            float scrollY = Mathf.Max(0f, _scrollView.scrollOffset.y);
            int rowIndex = Mathf.Clamp(_metrics.FindFirstVisibleRow(scrollY), 0, _rowCount - 1);
            JustifiedGridRow row = _metrics.Rows[rowIndex];
            int index = Mathf.Clamp(row.StartIndex, 0, _items.Count - 1);
            return new QueryAnchorState
            {
                signature = _lastSignature,
                itemId = _items[index].id,
                itemIndex = index,
                offsetY = Mathf.Clamp(scrollY - row.Top, 0f, Mathf.Max(0f, row.Height)),
                offsetX = 0f
            };
        }

        private void RecordCurrentAnchorIfChanged()
        {
            if (!_hasResult || _rowCount <= 0 || _lastSignature.Length == 0)
                return;
            QueryAnchorState anchor = CaptureAnchor();
            if (anchor == null)
                return;
            if (string.Equals(_lastAnchorSignature, _lastSignature, StringComparison.Ordinal) &&
                string.Equals(_lastAnchorItem, anchor.itemId, StringComparison.Ordinal) &&
                _lastAnchorIndex == anchor.itemIndex &&
                Mathf.Abs(_lastAnchorOffset - anchor.offsetY) < 1f)
                return;
            _lastAnchorSignature = _lastSignature;
            _lastAnchorItem = anchor.itemId;
            _lastAnchorIndex = anchor.itemIndex;
            _lastAnchorOffset = anchor.offsetY;
            _controller.RecordAnchor(
                _lastSignature, anchor.itemId, anchor.itemIndex, anchor.offsetY, 0f);
        }

        private void SyncRows(bool force)
        {
            if (_rowCount <= 0 || _items.Count == 0 || _viewportHeight <= 0f || _metrics.Rows.Count == 0)
            {
                ClearAllRows();
                _rowsNeedSync = false;
                return;
            }
            float scrollY = _scrollView.scrollOffset.y;
            int firstVisible = Mathf.Clamp(_metrics.FindFirstVisibleRow(scrollY), 0, _rowCount - 1);
            int lastVisible = Mathf.Clamp(
                _metrics.FindLastVisibleRow(scrollY, _viewportHeight), firstVisible, _rowCount - 1);
            _visibleFirst = firstVisible;
            _visibleLast = lastVisible;
            int from = Mathf.Max(0, firstVisible - PrefetchRows);
            int to = Mathf.Min(_rowCount - 1, lastVisible + PrefetchRows);
            var remove = new List<int>();
            foreach (KeyValuePair<int, RowState> pair in _activeRows)
            {
                if (pair.Key < from || pair.Key > to)
                    remove.Add(pair.Key);
            }
            for (int i = 0; i < remove.Count; i++)
                ReleaseRow(remove[i]);
            for (int rowIndex = from; rowIndex <= to; rowIndex++)
            {
                RowState row;
                JustifiedGridRow geometry = _metrics.Rows[rowIndex];
                string bindKey = _resultVersion + "|" + geometry.StartIndex + "|" +
                                 geometry.Count + "|" + geometry.Top.ToString("0.###") + "|" +
                                 geometry.Height.ToString("0.###") + "|" + geometry.Width.ToString("0.###");
                if (_activeRows.TryGetValue(rowIndex, out row) && !force && row.bindKey == bindKey)
                    continue;
                BindRow(rowIndex, bindKey, geometry);
            }
            for (int rowIndex = from; rowIndex <= to; rowIndex++)
            {
                RowState ordered;
                if (_activeRows.TryGetValue(rowIndex, out ordered))
                    ordered.element.BringToFront();
            }
            _rowsNeedSync = false;
        }

        private void BindRow(int rowIndex, string bindKey, JustifiedGridRow geometry)
        {
            RowState state;
            if (_activeRows.TryGetValue(rowIndex, out state))
            {
                UnregisterRowCards(state);
                state.element.Clear();
            }
            else
            {
                VisualElement element = _rowPool.Count > 0 ? _rowPool.Pop() : new VisualElement();
                element.AddToClassList("grid-row");
                element.style.position = Position.Absolute;
                element.style.flexDirection = FlexDirection.Row;
                element.style.alignItems = Align.FlexStart;
                element.style.left = 0f;
                if (element.parent == null)
                    _canvas.Add(element);
                state = new RowState { element = element, rowIndex = rowIndex };
                _activeRows[rowIndex] = state;
            }
            state.rowIndex = rowIndex;
            state.bindKey = bindKey;
            state.element.style.top = geometry.Top;
            state.element.style.height = geometry.Height + _metrics.LabelBandHeight;
            state.element.style.width = geometry.Width;
            for (int i = geometry.StartIndex; i <= geometry.EndIndex && i < _items.Count; i++)
            {
                CardView card = CreateCard(_items[i], _metrics.ItemWidth(i), geometry.Height,
                    i == geometry.EndIndex);
                // The justified metrics already include the native 8px gap in
                // each item's left edge. The row must position cards by those
                // metrics: a plain flex row only concatenates widths and would
                // silently discard the gaps (and leave the row short).
                card.element.style.position = Position.Absolute;
                card.element.style.left = _metrics.ItemLeft(i);
                card.element.style.top = 0f;
                state.cards.Add(card);
                state.element.Add(card.element);
            }
        }

        private void UnregisterRowCards(RowState row)
        {
            for (int i = 0; i < row.cards.Count; i++)
            {
                CardView card = row.cards[i];
                card.bound = false;
                List<CardView> list;
                if (_cardsByKey.TryGetValue(card.key ?? string.Empty, out list))
                {
                    list.Remove(card);
                    if (list.Count == 0)
                        _cardsByKey.Remove(card.key ?? string.Empty);
                }
                CardView current;
                if (_cardsByItemId.TryGetValue(card.item.id ?? string.Empty, out current) &&
                    ReferenceEquals(current, card))
                    _cardsByItemId.Remove(card.item.id ?? string.Empty);
            }
            row.cards.Clear();
        }

        private void ReleaseRow(int rowIndex)
        {
            RowState state;
            if (!_activeRows.TryGetValue(rowIndex, out state))
                return;
            UnregisterRowCards(state);
            state.element.RemoveFromHierarchy();
            state.element.Clear();
            state.bindKey = string.Empty;
            _rowPool.Push(state.element);
            _activeRows.Remove(rowIndex);
        }

        private void ClearAllRows()
        {
            var indices = new List<int>(_activeRows.Keys);
            for (int i = 0; i < indices.Count; i++)
                ReleaseRow(indices[i]);
            _visibleFirst = -1;
            _visibleLast = -1;
            _cardsByItemId.Clear();
            _cardsByKey.Clear();
            _rowsNeedSync = true;
        }

        private CardView CreateCard(EagleItem item, float itemWidth, float rowHeight, bool lastInRow)
        {
            var card = new CardView { item = item, bound = true };
            card.key = _controller.Thumbnails.GetKey(item);
            float metaBand = _metrics.LabelBandHeight;
            var root = new VisualElement();
            root.AddToClassList("texture-card");
            root.focusable = true;
            root.tabIndex = 0;
            root.style.width = itemWidth;
            root.style.height = rowHeight + metaBand;
            if (itemWidth < 48f)
                root.AddToClassList("is-micro-meta");
            card.element = root;
            var frame = new VisualElement { name = "texture-card-frame" };
            frame.AddToClassList("texture-card-frame");
            frame.style.width = Length.Percent(100f);
            frame.style.height = rowHeight;
            root.Add(frame);
            var thumb = new VisualElement();
            thumb.AddToClassList("texture-card-thumb");
            thumb.style.width = Length.Percent(100f);
            thumb.style.height = Length.Percent(100f);
            var image = new Image { scaleMode = ScaleMode.ScaleToFit };
            image.AddToClassList("texture-card-image");
            image.style.flexGrow = 1f;
            image.style.width = Length.Percent(100f);
            image.style.height = Length.Percent(100f);
            var placeholder = new Label("正在加载…");
            placeholder.AddToClassList("texture-card-placeholder");
            thumb.Add(image);
            thumb.Add(placeholder);
            PickerPreferencesData prefs = _controller.Preferences;
            string badgeText = prefs.showExtensionBadge ? FormatCardBadge(item) : string.Empty;
            var badge = new Label(badgeText) { name = "texture-card-format", pickingMode = PickingMode.Ignore };
            badge.AddToClassList("texture-card-format");
            if (string.IsNullOrEmpty(badgeText))
                badge.style.display = DisplayStyle.None;
            thumb.Add(badge);
            if (prefs.showAnnotationCount && !string.IsNullOrEmpty(item.annotation))
            {
                var annotationMark = new Label("✎") { pickingMode = PickingMode.Ignore };
                annotationMark.AddToClassList("texture-card-annotation-mark");
                annotationMark.tooltip = item.annotation;
                thumb.Add(annotationMark);
            }
            frame.Add(thumb);
            float pixel = 1f / Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
            var boundary = new VisualElement
            {
                name = "texture-card-boundary",
                pickingMode = PickingMode.Ignore
            };
            boundary.AddToClassList("texture-card-boundary");
            boundary.style.borderLeftWidth = pixel;
            boundary.style.borderRightWidth = pixel;
            boundary.style.borderTopWidth = pixel;
            boundary.style.borderBottomWidth = pixel;
            // Native cards are independent rounded preview modules. Their
            // physical 1px border stays inside the frame on all four edges;
            // extending it would consume one pixel from the measured 8px gap.
            boundary.style.right = 0f;
            boundary.style.bottom = 0f;
            frame.Add(boundary);
            var selection = new VisualElement { name = "texture-card-selection", pickingMode = PickingMode.Ignore };
            selection.AddToClassList("texture-card-selection");
            // Native selected previews use a 2 physical-px #3297FF ring
            // outside the normal #242528 hairline, separated by a 1px gap.
            float ringPixel = pixel * 2f;
            selection.style.borderLeftWidth = ringPixel;
            selection.style.borderRightWidth = ringPixel;
            selection.style.borderTopWidth = ringPixel;
            selection.style.borderBottomWidth = ringPixel;
            float ringInset = -pixel * 3f;
            selection.style.left = ringInset;
            selection.style.right = ringInset;
            selection.style.top = ringInset;
            selection.style.bottom = ringInset;
            frame.Add(selection);
            var meta = new VisualElement { name = "texture-card-meta", pickingMode = PickingMode.Ignore };
            meta.AddToClassList("texture-card-meta");
            meta.style.height = metaBand;
            string displayName = prefs.showNames
                ? FormatCardFileName(item, prefs.showExtensions) : string.Empty;
            var fileName = new Label(displayName) { name = "texture-card-filename" };
            fileName.AddToClassList("texture-card-name");
            fileName.tooltip = fileName.text;
            if (!prefs.showNames)
                fileName.style.display = DisplayStyle.None;
            var dimensions = new Label(FormatCardDimensions(item)) { name = "texture-card-dimensions" };
            dimensions.AddToClassList("texture-card-dimensions");
            if (!prefs.showDimensions)
                dimensions.style.display = DisplayStyle.None;
            meta.Add(fileName);
            meta.Add(dimensions);
            root.Add(meta);
            card.image = image;
            card.placeholder = placeholder;
            root.RegisterCallback<ClickEvent>(evt => OnCardClick(card, evt));
            root.RegisterCallback<PointerDownEvent>(evt => OnCardPointerDown(card, evt));
            root.RegisterCallback<KeyDownEvent>(evt => OnCardKeyDown(card, evt));
            placeholder.RegisterCallback<ClickEvent>(evt => OnPlaceholderClick(card, evt));
            _cardsByItemId[item.id ?? string.Empty] = card;
            List<CardView> list;
            if (!_cardsByKey.TryGetValue(card.key, out list))
            {
                list = new List<CardView>();
                _cardsByKey[card.key] = list;
            }
            list.Add(card);
            ApplySelectionClass(card);
            RefreshThumbnail(card);
            return card;
        }

        internal static string DisplaySignatureFor(PickerPreferencesData prefs)
        {
            return (prefs.showNames ? "1" : "0") + (prefs.showDimensions ? "1" : "0") +
                   (prefs.showExtensions ? "1" : "0") + (prefs.showExtensionBadge ? "1" : "0") +
                   (prefs.showAnnotationCount ? "1" : "0") + (prefs.thumbnailQuality ? "1" : "0");
        }

        internal static string FormatCardBadge(EagleItem item)
        {
            if (item == null)
                return string.Empty;
            string ext = (item.ext ?? string.Empty).Trim().TrimStart('.');
            return ext.Length == 0 ? string.Empty : ext.ToUpperInvariant();
        }

        internal static string FormatCardFileName(EagleItem item, bool includeExtension = true)
        {
            if (item == null)
                return string.Empty;
            string name = string.IsNullOrWhiteSpace(item.name) ? "未命名素材" : item.name.Trim();
            string ext = (item.ext ?? string.Empty).Trim().TrimStart('.');
            if (ext.Length == 0 || !includeExtension)
                return name;
            string suffix = "." + ext;
            return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name : name + suffix;
        }

        internal static string FormatCardDimensions(EagleItem item)
        {
            if (item == null || item.width <= 0 || item.height <= 0)
                return "—";
            return item.width + " × " + item.height;
        }

        private void OnCardPointerDown(CardView card, PointerDownEvent evt)
        {
            if (evt.button != 1 || RightClickRequested == null)
                return;
            evt.StopPropagation();
            RightClickRequested(card.item, new Vector2(evt.position.x, evt.position.y));
        }

        private void OnCanvasPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 1 || BlankRightClicked == null)
                return;
            evt.StopPropagation();
            BlankRightClicked(new Vector2(evt.position.x, evt.position.y));
        }

        private void OnPlaceholderClick(CardView card, ClickEvent evt)
        {
            if (card == null || evt.button != 0 ||
                string.IsNullOrEmpty(_controller.Thumbnails.GetError(card.item)))
                return;
            evt.StopPropagation();
            _controller.Thumbnails.Retry(card.item);
            RefreshThumbnail(card);
        }

        private void OnCardClick(CardView card, ClickEvent evt)
        {
            if (_disposed || evt.button != 0)
                return;
            card.element.Focus();
            if (evt.clickCount >= 2)
            {
                if (ActivateRequested != null)
                    _ = ActivateRequested(card.item, true);
                else
                    _ = ActivateCardAsync(card, true);
            }
            else
            {
                if (ActivateRequested != null)
                    _ = ActivateRequested(card.item, false);
                else
                    _ = ActivateCardAsync(card, false);
            }
            evt.StopPropagation();
        }

        private async Task ActivateCardAsync(CardView card, bool apply)
        {
            if (card == null || !card.bound)
                return;
            await _controller.RequestSelectItemAsync(card.item.id);
            if (apply && !_disposed &&
                string.Equals(_controller.SelectedItemId, card.item.id, StringComparison.Ordinal))
                await _controller.ApplySelectedAsync();
        }

        private void OnCardKeyDown(CardView card, KeyDownEvent evt)
        {
            if (_disposed || !ReferenceEquals(evt.target, card.element))
                return;
            switch (evt.keyCode)
            {
                case KeyCode.LeftArrow:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _ = MoveSelectionAsync(0, -1);
                    break;
                case KeyCode.RightArrow:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _ = MoveSelectionAsync(0, 1);
                    break;
                case KeyCode.UpArrow:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _ = MoveSelectionAsync(-1, 0);
                    break;
                case KeyCode.DownArrow:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _ = MoveSelectionAsync(1, 0);
                    break;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    _ = ApplyFromKeyboardAsync();
                    break;
                case KeyCode.Space:
                    evt.StopPropagation();
                    evt.PreventDefault();
                    if (_openFocusOverlay != null)
                        _openFocusOverlay();
                    break;
            }
        }

        private async Task ApplyFromKeyboardAsync()
        {
            if (_disposed)
                return;
            if (ActivateRequested != null && _controller.SelectedItem != null)
                await ActivateRequested(_controller.SelectedItem, true);
            else
                await _controller.ApplySelectedAsync();
        }

        private async Task MoveSelectionAsync(int deltaRow, int deltaColumn)
        {
            if (_disposed || _items.Count == 0 || _rowCount <= 0)
                return;
            int index = FindItemIndex(_controller.SelectedItemId);
            if (index < 0)
                index = 0;
            int row = _metrics.RowForItem(index);
            if (row < 0)
                return;
            int target = -1;
            if (deltaRow != 0)
            {
                int targetRow = Mathf.Clamp(row + deltaRow, 0, _rowCount - 1);
                if (targetRow == row)
                    return;
                target = _metrics.NearestIndexInRow(targetRow, _metrics.ItemCenterX(index));
            }
            else
            {
                int candidate = index + (deltaColumn < 0 ? -1 : 1);
                JustifiedGridRow geometry = _metrics.Rows[row];
                if (candidate >= geometry.StartIndex && candidate <= geometry.EndIndex)
                    target = candidate;
            }
            if (target < 0 || target >= _items.Count)
                return;
            string id = _items[target].id;
            if (!string.Equals(id, _controller.SelectedItemId, StringComparison.Ordinal))
                await _controller.RequestSelectItemAsync(id);
            if (!_disposed && string.Equals(_controller.SelectedItemId, id, StringComparison.Ordinal))
                FocusItem(id);
        }

        private void FocusItem(string id)
        {
            int index = FindItemIndex(id);
            int rowIndex = _metrics.RowForItem(index);
            if (index < 0 || rowIndex < 0)
                return;
            JustifiedGridRow row = _metrics.Rows[rowIndex];
            float scrollY = _scrollView.scrollOffset.y;
            if (row.Top < scrollY || row.Bottom > scrollY + _viewportHeight)
            {
                float desired = row.Top < scrollY ? row.Top : row.Bottom - _viewportHeight;
                desired = Mathf.Clamp(desired, 0f, Mathf.Max(0f, _metrics.TotalHeight - _viewportHeight));
                _scrollView.scrollOffset = new Vector2(0f, desired);
                _rowsNeedSync = true;
                SyncRows(false);
            }
            _pendingFocusItemId = id;
            FocusPendingCard();
        }

        private void FocusPendingCard()
        {
            if (string.IsNullOrEmpty(_pendingFocusItemId))
                return;
            CardView card;
            if (_cardsByItemId.TryGetValue(_pendingFocusItemId, out card) && card.bound)
            {
                card.element.Focus();
                _pendingFocusItemId = null;
            }
        }

        private void RefreshSelectionClasses()
        {
            foreach (CardView card in _cardsByItemId.Values)
                ApplySelectionClass(card);
        }

        private void ApplySelectionClass(CardView card)
        {
            if (card == null || card.element == null)
                return;
            bool selected = string.Equals(_controller.SelectedItemId, card.item.id, StringComparison.Ordinal);
            card.element.EnableInClassList("is-selected", selected);
        }

        private void OnTextureChanged(string key)
        {
            if (_disposed || string.IsNullOrEmpty(key))
                return;
            List<CardView> list;
            if (!_cardsByKey.TryGetValue(key, out list))
                return;
            // Only repaint this card's image. No geometry/dictionary rebuild.
            for (int i = 0; i < list.Count; i++)
                RefreshThumbnail(list[i]);
        }

        private void RefreshThumbnail(CardView card)
        {
            if (card == null || !card.bound)
                return;
            Texture2D texture = _controller.Thumbnails.GetCachedTexture(card.item);
            string error = _controller.Thumbnails.GetError(card.item);
            card.image.image = texture;
            card.image.style.display = texture != null ? DisplayStyle.Flex : DisplayStyle.None;
            card.placeholder.style.display = texture != null ? DisplayStyle.None : DisplayStyle.Flex;
            if (texture == null)
            {
                card.element.EnableInClassList("has-error", !string.IsNullOrEmpty(error));
                card.placeholder.text = !string.IsNullOrEmpty(error) ? "预览失败 · 点击重试" : "正在加载…";
                card.placeholder.tooltip = !string.IsNullOrEmpty(error) ? "单击重试。错误：" + error : string.Empty;
            }
            else
            {
                card.element.EnableInClassList("has-error", false);
                card.placeholder.tooltip = string.Empty;
            }
        }

        private void UpdateDemands()
        {
            if (_disposed)
                return;
            int firstVisible = -1, lastVisible = -1;
            if (_hasResult && _rowCount > 0 && _items.Count > 0 && _viewportHeight > 0f && _metrics.Rows.Count > 0)
            {
                float scrollY = _scrollView.scrollOffset.y;
                firstVisible = Mathf.Clamp(_metrics.FindFirstVisibleRow(scrollY), 0, _rowCount - 1);
                lastVisible = Mathf.Clamp(
                    _metrics.FindLastVisibleRow(scrollY, _viewportHeight), firstVisible, _rowCount - 1);
            }
            string stamp = _resultVersion + "|" + _signature + "|" + _controller.SelectedItemId + "|" +
                           _controller.ReferenceItemId + "|" + _density + "|" + firstVisible + "|" +
                           lastVisible + "|" + _controller.Thumbnails.Epoch;
            if (stamp == _demandStamp)
                return;
            _demandStamp = stamp;
            var demands = new List<ThumbnailDemand>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            AddDemand(demands, seen, _controller.SelectedItem, ThumbnailPriority.Current);
            AddDemand(demands, seen, _controller.ReferenceItem, ThumbnailPriority.Current);
            if (firstVisible >= 0)
            {
                for (int row = firstVisible; row <= lastVisible; row++)
                {
                    JustifiedGridRow geometry = _metrics.Rows[row];
                    for (int i = geometry.StartIndex; i <= geometry.EndIndex && i < _items.Count; i++)
                        AddDemand(demands, seen, _items[i], ThumbnailPriority.Visible);
                }
                int prefetchFrom = Mathf.Max(0, firstVisible - PrefetchRows);
                int prefetchTo = Mathf.Min(_rowCount - 1, lastVisible + PrefetchRows);
                for (int row = prefetchFrom; row <= prefetchTo; row++)
                {
                    if (row >= firstVisible && row <= lastVisible)
                        continue;
                    JustifiedGridRow geometry = _metrics.Rows[row];
                    for (int i = geometry.StartIndex; i <= geometry.EndIndex && i < _items.Count; i++)
                        AddDemand(demands, seen, _items[i], ThumbnailPriority.Prefetch);
                }
            }
            _controller.Thumbnails.SetDemands(demands);
        }

        private static void AddDemand(
            List<ThumbnailDemand> demands, HashSet<string> seen, EagleItem item, ThumbnailPriority priority)
        {
            if (item == null || string.IsNullOrEmpty(item.id) || !seen.Add(item.id))
                return;
            demands.Add(new ThumbnailDemand { item = item, priority = priority });
        }

        public int FindItemIndex(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return -1;
            for (int i = 0; i < _items.Count; i++)
                if (string.Equals(_items[i].id, itemId, StringComparison.Ordinal))
                    return i;
            return -1;
        }

        public VisualElement GetCardElement(string itemId)
        {
            CardView card;
            if (!string.IsNullOrEmpty(itemId) && _cardsByItemId.TryGetValue(itemId, out card))
                return card.element;
            return null;
        }

        public string GetCardItemId(VisualElement element)
        {
            if (element == null)
                return string.Empty;
            VisualElement current = element;
            while (current != null)
            {
                foreach (KeyValuePair<string, CardView> pair in _cardsByItemId)
                {
                    if (ReferenceEquals(pair.Value.element, current))
                        return pair.Key;
                }
                current = current.parent;
            }
            return string.Empty;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _backdrop.Dispose();
            _controller.Thumbnails.TextureChanged -= OnTextureChanged;
            _canvas.UnregisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            RightClickRequested = null;
            BlankRightClicked = null;
            ActivateRequested = null;
            ClearAllRows();
            _rowPool.Clear();
            if (_scrollView != null)
                _scrollView.RemoveFromHierarchy();
        }
    }
}
