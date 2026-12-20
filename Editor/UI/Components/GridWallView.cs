using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Continuous, row-virtualized texture wall. Only rows intersecting the
    /// viewport plus two prefetch rows are bound; the ScrollView content is one
    /// spacer element whose height represents the full result set.
    /// </summary>
    internal sealed class GridWallView
    {
        // v2 seamless wall: cells fill the available row with no gaps and no
        // reserved caption/meta rows. Selection is an overlay-colored border.
        private const float GridGap = 0f;
        private const float RowHeightExtra = 0f;
        private const float MinCellWidthExtra = 0f;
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
        private long _resultVersion = -1;
        private string _signature = string.Empty;
        private string _lastSignature = string.Empty;
        private bool _hasResult;
        private int _density = -1;
        private int _columns = 1;
        private float _thumbSize = PickerDensityScale.TargetRowHeight(PickerDensityScale.DefaultIndex);
        private float _rowHeight = PickerDensityScale.TargetRowHeight(PickerDensityScale.DefaultIndex);
        private float _stride = 182f;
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
        private string _pendingAnchorSignature;
        private QueryAnchorState _pendingAnchor;
        private bool _pendingResetTop;
        private bool _pendingAllowIndexFallback;
        private int _pendingAttempts;
        private string _pendingFocusItemId;
        private string _demandStamp = string.Empty;
        private bool _rowsNeedSync = true;
        private bool _disposed;

        public GridWallView(
            VisualElement host, PickerSessionController controller, Action openFocusOverlay)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _openFocusOverlay = openFocusOverlay;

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
            _canvas.style.marginLeft = 10f;
            _scrollView.Add(_canvas);
            _scrollView.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            _canvas.RegisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            _scrollView.RegisterCallback<WheelEvent>(evt => { _rowsNeedSync = true; });
            _controller.Thumbnails.TextureChanged += OnTextureChanged;
        }

        public ScrollView ScrollView { get { return _scrollView; } }

        public int ActiveRowCount { get { return _activeRows.Count; } }
        public int ActiveCardCount { get { return _cardsByItemId.Count; } }
        public int ColumnCount { get { return _columns; } }
        public float RowHeight { get { return _rowHeight; } }
        public float RowStride { get { return _stride; } }
        public float RowWidth { get { return _availableWidth; } }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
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
            int desiredDensity = PickerDensityScale.Clamp(_controller.Density);
            float desiredThumb = PickerDensityScale.TargetRowHeight(desiredDensity);
            float available = Mathf.Max(120f, _viewportWidth - 22f);
            int desiredColumns = Mathf.Max(1, Mathf.FloorToInt(
                (available + GridGap) / (desiredThumb + MinCellWidthExtra + GridGap)));

            bool layoutChanged = _initialized &&
                (desiredDensity != _density || desiredColumns != _columns ||
                 Mathf.Abs(available - _availableWidth) > 0.5f);
            bool dataChanged = _initialized &&
                (_resultVersion != _controller.ResultVersion ||
                 !string.Equals(_signature, _controller.QuerySignature, StringComparison.Ordinal));
            bool firstBuild = !_initialized || _viewportHeight <= 0f || _viewportWidth <= 0f;
            if (!_initialized || layoutChanged || dataChanged || firstBuild)
            {
                RebuildLayout(
                    desiredDensity, desiredThumb, desiredColumns, available,
                    layoutChanged || dataChanged);
            }
            else
            {
                RefreshSelectionClasses();
                UpdateActiveRowPositions();
            }

            long thumbnailEpoch = _controller.Thumbnails.Epoch;
            if (_lastThumbnailEpoch != thumbnailEpoch && _hasResult)
            {
                _lastThumbnailEpoch = thumbnailEpoch;
                foreach (RowState row in _activeRows.Values)
                    row.bindKey = string.Empty;
                _rowsNeedSync = true;
            }
            UpdateDemands();
            if (_rowsNeedSync && _hasResult)
                SyncRows(false);
        }

        private static float SafeDimension(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? 0f : value;
        }

        private void RebuildLayout(
            int density, float thumbnailSize, int columns, float available, bool dataOrLayoutChanged)
        {
            QueryAnchorState currentAnchor = CaptureAnchor();
            bool hadRows = _initialized && _lastSignature.Length > 0 && currentAnchor != null;
            if (hadRows && !string.IsNullOrEmpty(currentAnchor.itemId))
            {
                _controller.RecordAnchor(
                    _lastSignature, currentAnchor.itemId, currentAnchor.itemIndex,
                    currentAnchor.offsetY, 0f);
            }
            string previousSignature = _lastSignature;
            bool signatureChanged = !string.Equals(
                previousSignature, _controller.QuerySignature, StringComparison.Ordinal);
            _items = _controller.Result != null ? _controller.Result.Items : new EagleItem[0];
            _resultVersion = _controller.ResultVersion;
            _signature = _controller.QuerySignature ?? string.Empty;
            _hasResult = _controller.Result != null;
            _density = density;
            _thumbSize = thumbnailSize;
            _columns = columns;
            _availableWidth = available;
            _rowHeight = thumbnailSize + RowHeightExtra;
            _stride = _rowHeight + GridGap;
            _rowCount = _items.Count == 0 ? 0 : Mathf.CeilToInt(_items.Count / (float)_columns);
            float totalHeight = Mathf.Max(0f, _rowCount * _stride - (_rowCount > 0 ? GridGap : 0f));
            _canvas.style.height = totalHeight;
            _canvas.style.width = available;

            bool initial = !_initialized;
            _pendingAnchorSignature = _signature;
            _pendingAttempts = 0;
            if (initial || signatureChanged)
            {
                QueryAnchorState saved = _controller.GetSavedAnchor(_signature);
                if (saved != null && !string.IsNullOrEmpty(saved.itemId) &&
                    FindItemIndex(saved.itemId) >= 0)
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
            _lastSignature = _signature;
            _initialized = true;
            _rowsNeedSync = true;
            if (totalHeight <= 0f)
            {
                ClearAllRows();
            }
            else
            {
                SyncRows(true);
            }
        }

        private void UpdateActiveRowPositions()
        {
            float top = _scrollView.scrollOffset.y;
            int first = Mathf.FloorToInt(top / Mathf.Max(1f, _stride));
            int last = Mathf.CeilToInt((top + Mathf.Max(1f, _viewportHeight)) / Mathf.Max(1f, _stride)) - 1;
            _rowsNeedSync = _rowsNeedSync ||
                            _visibleFirst != Mathf.Max(0, first) ||
                            _visibleLast != Mathf.Min(Mathf.Max(0, _rowCount - 1), last);
        }

        private int _visibleFirst = -1;
        private int _visibleLast = -1;

        public void Tick()
        {
            if (_disposed)
                return;
            if (_controller.Result == null)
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
            {
                UpdateDemands();
            }
            if (_pendingFocusItemId != null)
                FocusPendingCard();
            if (_pendingAnchor == null && !_pendingResetTop)
                RecordCurrentAnchorIfChanged();
        }

        private float _safeLastTickWidth = -1f;

        private void ApplyPendingViewportAnchor()
        {
            float totalHeight = Mathf.Max(0f, _rowCount * _stride - (_rowCount > 0 ? GridGap : 0f));
            float maxOffset = Mathf.Max(0f, totalHeight - _viewportHeight);
            float desired = 0f;
            if (!_pendingResetTop && _pendingAnchor != null)
            {
                int index = FindItemIndex(_pendingAnchor.itemId);
                if (index < 0 && _pendingAllowIndexFallback)
                    index = Mathf.Clamp(_pendingAnchor.itemIndex, 0, Mathf.Max(0, _items.Count - 1));
                if (index >= 0 && _items.Count > 0)
                {
                    int row = index / _columns;
                    desired = row * _stride + _pendingAnchor.offsetY;
                }
            }
            desired = Mathf.Clamp(desired, 0f, maxOffset);
            _scrollView.scrollOffset = new Vector2(0f, desired);
            float actual = _scrollView.scrollOffset.y;
            _pendingAttempts++;
            bool settled = Mathf.Abs(actual - desired) <= 0.75f || _pendingAttempts >= 6;
            if (settled)
            {
                _pendingAnchor = null;
                _pendingResetTop = false;
                _pendingAttempts = 0;
                _rowsNeedSync = true;
            }
        }

        private QueryAnchorState CaptureAnchor()
        {
            if (!_hasResult || _rowCount <= 0 || _items.Count == 0)
                return null;
            float scrollY = Mathf.Max(0f, _scrollView.scrollOffset.y);
            int row = Mathf.Clamp(Mathf.FloorToInt(scrollY / Mathf.Max(1f, _stride)), 0, _rowCount - 1);
            int index = Mathf.Clamp(row * _columns, 0, _items.Count - 1);
            return new QueryAnchorState
            {
                signature = _lastSignature,
                itemId = _items[index].id,
                itemIndex = index,
                offsetY = Mathf.Clamp(scrollY - row * _stride, 0f, Mathf.Max(0f, _stride)),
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
            if (_rowCount <= 0 || _items.Count == 0 || _viewportHeight <= 0f)
            {
                ClearAllRows();
                _rowsNeedSync = false;
                return;
            }
            float scrollY = _scrollView.scrollOffset.y;
            int firstVisible = Mathf.Clamp(
                Mathf.FloorToInt(scrollY / Mathf.Max(1f, _stride)), 0, _rowCount - 1);
            int lastVisible = Mathf.Clamp(
                Mathf.CeilToInt((scrollY + _viewportHeight) / Mathf.Max(1f, _stride)) - 1,
                firstVisible, _rowCount - 1);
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
                string bindKey = _resultVersion + "|" + _columns + "|" + _density + "|" +
                                 _availableWidth.ToString("0.##") + "|" +
                                 _lastThumbnailEpoch.ToString();
                if (_activeRows.TryGetValue(rowIndex, out row) && !force && row.bindKey == bindKey)
                    continue;
                BindRow(rowIndex, bindKey);
            }
            // Keep DOM order row-major so Tab / Shift+Tab follows visual order even
            // when recycled row elements are reused out of their original order.
            for (int rowIndex = from; rowIndex <= to; rowIndex++)
            {
                RowState ordered;
                if (_activeRows.TryGetValue(rowIndex, out ordered))
                    ordered.element.BringToFront();
            }
            _rowsNeedSync = false;
        }

        private void BindRow(int rowIndex, string bindKey)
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
            state.element.style.top = rowIndex * _stride;
            state.element.style.height = _rowHeight;
            state.element.style.width = _availableWidth;
            float cellWidth = (_availableWidth - GridGap * (_columns - 1)) / _columns;
            int start = rowIndex * _columns;
            for (int col = 0; col < _columns; col++)
            {
                int itemIndex = start + col;
                if (itemIndex >= _items.Count)
                    break;
                CardView card = CreateCard(_items[itemIndex], cellWidth, col == _columns - 1);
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

        private CardView CreateCard(EagleItem item, float cellWidth, bool lastColumn)
        {
            var card = new CardView { item = item, bound = true };
            card.key = _controller.Thumbnails.GetKey(item);
            var root = new VisualElement();
            root.AddToClassList("texture-card");
            root.focusable = true;
            root.tabIndex = 0;
            root.style.width = cellWidth;
            root.style.height = _rowHeight;
            if (!lastColumn)
                root.style.marginRight = GridGap;
            card.element = root;

            var thumb = new VisualElement();
            thumb.AddToClassList("texture-card-thumb");
            thumb.style.height = _thumbSize;
            var image = new Image { scaleMode = ScaleMode.ScaleToFit };
            image.AddToClassList("texture-card-image");
            image.style.flexGrow = 1f;
            image.style.width = Length.Percent(100f);
            image.style.height = Length.Percent(100f);
            var placeholder = new Label("正在加载…");
            placeholder.AddToClassList("texture-card-placeholder");
            thumb.Add(image);
            thumb.Add(placeholder);

            root.Add(thumb);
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
            if (card == null || evt.button != 0 || string.IsNullOrEmpty(_controller.Thumbnails.GetError(card.item)))
                return;
            evt.StopPropagation();
            _controller.Thumbnails.Retry(card.item);
            RefreshThumbnail(card);
        }

        private static string BuildMeta(EagleItem item)
        {
            string ext = (item.ext ?? string.Empty).ToUpperInvariant();
            if (item.width > 0 && item.height > 0)
                return item.width + " × " + item.height + (ext.Length > 0 ? " · " + ext : "");
            return ext.Length > 0 ? ext : "素材";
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
            if (!_disposed)
            {
                if (ActivateRequested != null && _controller.SelectedItem != null)
                    await ActivateRequested(_controller.SelectedItem, true);
                else
                    await _controller.ApplySelectedAsync();
            }
        }

        private async Task MoveSelectionAsync(int deltaRow, int deltaColumn)
        {
            if (_disposed || _items.Count == 0)
                return;
            int index = FindItemIndex(_controller.SelectedItemId);
            if (index < 0)
                index = 0;
            int row = index / _columns;
            int col = index % _columns;
            if (deltaColumn < 0)
                col = Mathf.Max(0, col - 1);
            else if (deltaColumn > 0)
                col = Mathf.Min(_columns - 1, col + 1);
            if (deltaRow < 0)
                row = Mathf.Max(0, row - 1);
            else if (deltaRow > 0)
                row = Mathf.Min(Mathf.Max(0, _rowCount - 1), row + 1);
            int target = Mathf.Min(row * _columns + col, _items.Count - 1);
            if (target < 0)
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
            if (index < 0)
                return;
            int row = index / _columns;
            float top = row * _stride;
            float bottom = top + _rowHeight;
            float scrollY = _scrollView.scrollOffset.y;
            if (top < scrollY || bottom > scrollY + _viewportHeight)
            {
                float desired = top < scrollY ? top : bottom - _viewportHeight;
                float totalHeight = Mathf.Max(0f, _rowCount * _stride - (_rowCount > 0 ? GridGap : 0f));
                desired = Mathf.Clamp(desired, 0f, Mathf.Max(0f, totalHeight - _viewportHeight));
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
            bool selected = string.Equals(
                _controller.SelectedItemId, card.item.id, StringComparison.Ordinal);
            card.element.EnableInClassList("is-selected", selected);
        }

        private void OnTextureChanged(string key)
        {
            if (_disposed || string.IsNullOrEmpty(key))
                return;
            List<CardView> list;
            if (!_cardsByKey.TryGetValue(key, out list))
                return;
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
                card.placeholder.tooltip = !string.IsNullOrEmpty(error)
                    ? "单击重试。错误：" + error
                    : string.Empty;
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
            int firstVisible = -1;
            int lastVisible = -1;
            if (_hasResult && _rowCount > 0 && _items.Count > 0 && _viewportHeight > 0f)
            {
                float scrollY = _scrollView.scrollOffset.y;
                firstVisible = Mathf.Clamp(Mathf.FloorToInt(scrollY / Mathf.Max(1f, _stride)), 0, _rowCount - 1);
                lastVisible = Mathf.Clamp(
                    Mathf.CeilToInt((scrollY + _viewportHeight) / Mathf.Max(1f, _stride)) - 1,
                    firstVisible, _rowCount - 1);
            }
            string stamp = _resultVersion + "|" + _signature + "|" + _controller.SelectedItemId + "|" +
                           _controller.ReferenceItemId + "|" + _columns + "|" + firstVisible + "|" +
                           lastVisible + "|" + _controller.Thumbnails.Epoch;
            if (stamp == _demandStamp)
                return;
            _demandStamp = stamp;
            var demands = new List<ThumbnailDemand>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            EagleItem selected = _controller.SelectedItem;
            EagleItem reference = _controller.ReferenceItem;
            AddDemand(demands, seen, selected, ThumbnailPriority.Current);
            AddDemand(demands, seen, reference, ThumbnailPriority.Current);
            if (firstVisible >= 0)
            {
                for (int row = firstVisible; row <= lastVisible; row++)
                {
                    int start = row * _columns;
                    for (int col = 0; col < _columns && start + col < _items.Count; col++)
                        AddDemand(demands, seen, _items[start + col], ThumbnailPriority.Visible);
                }
                int prefetchFrom = Mathf.Max(0, firstVisible - PrefetchRows);
                int prefetchTo = Mathf.Min(_rowCount - 1, lastVisible + PrefetchRows);
                for (int row = prefetchFrom; row <= prefetchTo; row++)
                {
                    if (row >= firstVisible && row <= lastVisible)
                        continue;
                    int start = row * _columns;
                    for (int col = 0; col < _columns && start + col < _items.Count; col++)
                        AddDemand(demands, seen, _items[start + col], ThumbnailPriority.Prefetch);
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
            {
                if (string.Equals(_items[i].id, itemId, StringComparison.Ordinal))
                    return i;
            }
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
