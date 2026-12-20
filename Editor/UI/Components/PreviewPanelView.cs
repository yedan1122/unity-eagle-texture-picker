using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Presentation layer for the channel-aware preview, pinned reference and
    /// same-window focus overlay. All pixels, budgets and request generations
    /// belong to PreviewService.
    /// </summary>
    internal sealed class PreviewPanelView
    {
        private sealed class FocusPane
        {
            public PreviewSlot slot;
            public bool originalMode;
            public VisualElement root;
            public Label title;
            public Image image;
            public Label placeholder;
            public ScrollView scroll;
        }

        private readonly PickerSessionController _controller;
        private readonly VisualElement _root;
        private readonly VisualElement _stage;
        private readonly Label _placeholder;
        private readonly Image _panelImage;
        private readonly Label _caption;
        private readonly Label _note;
        private readonly Label _referenceSummary;
        private readonly Button _focusButton;
        private readonly Button _pinButton;
        private readonly Button _compareButton;
        private readonly Button _switchButton;
        private readonly Button _backgroundButton;
        private readonly Button _originalButton;
        private readonly Button _fitButton;
        private readonly Button[] _channelButtons;
        private readonly Button[] _focusChannelButtons;
        private readonly VisualElement _focusOverlay;
        private readonly VisualElement _focusBody;
        private readonly Label _focusTitle;
        private readonly Label _focusPlaceholder;
        private readonly Label _focusCaption;
        private readonly Button _focusCloseButton;
        private Button _focusSwitchButton;
        private readonly List<FocusPane> _focusPanes = new List<FocusPane>();
        private PreviewSlot _panelSlot = PreviewSlot.Candidate;
        private bool _focusOpen;
        private string _focusPaneKey = string.Empty;
        private bool _refreshing;

        public PreviewPanelView(PickerSessionController controller, VisualElement root)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _stage = root.Q<VisualElement>("preview-stage");
            _placeholder = root.Q<Label>("preview-placeholder-label");
            _caption = root.Q<Label>("preview-caption-label");
            _note = root.Q<Label>("preview-note-label");
            _referenceSummary = root.Q<Label>("reference-summary-label");
            _focusButton = root.Q<Button>("focus-preview-button");
            _pinButton = root.Q<Button>("pin-reference-button");
            _compareButton = root.Q<Button>("compare-button");
            _switchButton = root.Q<Button>("reference-switch-button");
            _backgroundButton = root.Q<Button>("background-cycle-button");
            _originalButton = root.Q<Button>("original-preview-button");
            _fitButton = root.Q<Button>("fit-preview-button");
            _channelButtons = new[]
            {
                root.Q<Button>("channel-rgb-button"),
                root.Q<Button>("channel-r-button"),
                root.Q<Button>("channel-g-button"),
                root.Q<Button>("channel-b-button"),
                root.Q<Button>("channel-a-button"),
                root.Q<Button>("channel-luma-button")
            };
            _focusChannelButtons = new[]
            {
                root.Q<Button>("focus-channel-rgb-button"),
                root.Q<Button>("focus-channel-r-button"),
                root.Q<Button>("focus-channel-g-button"),
                root.Q<Button>("focus-channel-b-button"),
                root.Q<Button>("focus-channel-a-button"),
                root.Q<Button>("focus-channel-luma-button")
            };

            _panelImage = new Image { name = "preview-panel-image", scaleMode = ScaleMode.ScaleToFit };
            _panelImage.AddToClassList("preview-image");
            _panelImage.style.display = DisplayStyle.None;
            _stage.Add(_panelImage);

            _focusOverlay = root.Q<VisualElement>("focus-overlay");
            _focusBody = root.Q<VisualElement>("focus-preview-body");
            _focusTitle = root.Q<Label>("focus-title-label");
            _focusPlaceholder = root.Q<Label>("focus-placeholder-label");
            _focusCaption = root.Q<Label>("focus-caption-label");
            _focusCloseButton = root.Q<Button>("focus-close-button");

            for (int i = 0; i < _channelButtons.Length; i++)
            {
                PreviewChannel channel = (PreviewChannel)i;
                if (_channelButtons[i] != null)
                    _channelButtons[i].clicked += () => OnChannel(channel);
                if (_focusChannelButtons[i] != null)
                    _focusChannelButtons[i].clicked += () => OnChannel(channel);
            }
            _backgroundButton.clicked += OnCycleBackground;
            _originalButton.clicked += OnOriginalClicked;
            _fitButton.clicked += OnFitClicked;
            _focusButton.clicked += () => OpenFocusOverlay(false);
            _pinButton.clicked += OnPinClicked;
            _compareButton.clicked += OnCompareClicked;
            _switchButton.clicked += OnSwitchReference;
            _focusCloseButton.clicked += CloseFocusOverlay;

            if (_focusOverlay != null)
            {
                _focusOverlay.focusable = true;
                _focusOverlay.tabIndex = -1;
                _focusOverlay.RegisterCallback<KeyDownEvent>(OnFocusOverlayKeyDown);
            }
            _controller.Preview.Changed += Refresh;
        }

        public bool IsFocusOverlayOpen { get { return _focusOpen; } }

        private PreviewChannel ActiveChannel
        {
            get { return _controller.PreviewChannel; }
        }

        private bool ShowReferencePaneInPanel
        {
            get
            {
                bool hasCandidate = _controller.SelectedItem != null;
                bool hasReference = _controller.ReferenceItem != null;
                if (!hasReference)
                    return false;
                if (!hasCandidate)
                    return true;
                return _controller.CompareMode && _panelSlot == PreviewSlot.Reference;
            }
        }

        private PreviewSlot EffectivePanelSlot
        {
            get { return ShowReferencePaneInPanel ? PreviewSlot.Reference : PreviewSlot.Candidate; }
        }

        private void OnChannel(PreviewChannel channel)
        {
            _controller.SetPreviewChannel(channel);
        }

        private void OnCycleBackground()
        {
            int next = ((int)_controller.PreviewBackground + 1) % 4;
            _controller.SetPreviewBackground((PreviewBackground)next);
        }

        private void OnOriginalClicked()
        {
            PreviewSlot slot = EffectivePanelSlot;
            if (_controller.Preview.GetItem(slot) == null)
                return;
            List<PreviewSlot> targets = ZoomTargets(slot);
            for (int i = 0; i < targets.Count; i++)
            {
                _controller.Preview.ActiveSlot = targets[i];
                _controller.Preview.RequestOriginal(targets[i]);
            }
            _focusOpen = true;
            Refresh();
            if (_focusOverlay != null)
                _focusOverlay.Focus();
        }

        private void OnFitClicked()
        {
            PreviewSlot slot = EffectivePanelSlot;
            if (_controller.Preview.GetItem(slot) == null)
                return;
            List<PreviewSlot> targets = ZoomTargets(slot);
            for (int i = 0; i < targets.Count; i++)
                _controller.Preview.RequestFit(targets[i]);
            Refresh();
        }

        private List<PreviewSlot> ZoomTargets(PreviewSlot active)
        {
            var targets = new List<PreviewSlot> { active };
            if (_controller.SyncCompareZoom && _controller.CompareMode &&
                _controller.SelectedItem != null && _controller.ReferenceItem != null)
            {
                PreviewSlot other = active == PreviewSlot.Candidate
                    ? PreviewSlot.Reference : PreviewSlot.Candidate;
                if (_controller.Preview.GetItem(other) != null)
                    targets.Add(other);
            }
            return targets;
        }

        private void OnPinClicked()
        {
            EagleItem selected = _controller.SelectedItem;
            if (selected == null)
                return;
            if (string.Equals(_controller.ReferenceItemId, selected.id, StringComparison.Ordinal))
                _controller.ClearReference();
            else
                _ = _controller.PinSelectedAsReferenceAsync();
        }

        private void OnCompareClicked()
        {
            if (!_controller.HasReference)
                return;
            if (_controller.CompareMode)
                _panelSlot = PreviewSlot.Candidate;
            _controller.SetCompareMode(!_controller.CompareMode);
        }

        private void OnSwitchReference()
        {
            if (_panelSlot == PreviewSlot.Reference)
                _panelSlot = PreviewSlot.Candidate;
            else
                _panelSlot = PreviewSlot.Reference;
            Refresh();
        }

        public void OpenFocusOverlay(bool original)
        {
            if (!_refreshing && _controller.SelectedItem == null && _controller.ReferenceItem == null)
                return;
            PreviewSlot slot = EffectivePanelSlot;
            if (_controller.Preview.GetItem(slot) == null)
                return;
            _focusOpen = true;
            if (original)
            {
                _controller.Preview.ActiveSlot = slot;
                _controller.Preview.RequestOriginal(slot);
            }
            Refresh();
            if (_focusOverlay != null)
                _focusOverlay.Focus();
        }

        public void CloseFocusOverlay()
        {
            if (!_focusOpen)
                return;
            _focusOpen = false;
            // The regular inspector panel only shows Fit previews. Explicitly
            // leave full-resolution mode while keeping its resource cached.
            if (_controller.Preview.IsUsingOriginal(PreviewSlot.Candidate))
                _controller.Preview.RequestFit(PreviewSlot.Candidate);
            if (_controller.Preview.IsUsingOriginal(PreviewSlot.Reference))
                _controller.Preview.RequestFit(PreviewSlot.Reference);
            Refresh();
        }

        private void OnFocusOverlayKeyDown(KeyDownEvent evt)
        {
            if (!_focusOpen)
                return;
            if (evt.keyCode == KeyCode.Escape ||
                (evt.keyCode == KeyCode.Space && ReferenceEquals(evt.target, _focusOverlay)))
            {
                evt.StopPropagation();
                evt.PreventDefault();
                CloseFocusOverlay();
            }
        }

        public void Refresh()
        {
            if (_refreshing || _root == null)
                return;
            _refreshing = true;
            try
            {
                bool hasCandidate = _controller.SelectedItem != null;
                bool hasReference = _controller.ReferenceItem != null;
                if (!hasCandidate && hasReference)
                    _panelSlot = PreviewSlot.Reference;
                else if (!hasReference)
                    _panelSlot = PreviewSlot.Candidate;
                else if (!_controller.CompareMode)
                    _panelSlot = PreviewSlot.Candidate;

                PreviewSlot panelSlot = EffectivePanelSlot;
                _controller.Preview.ActiveSlot = panelSlot;
                RefreshPanelButtons(hasCandidate, hasReference, panelSlot);
                RefreshPanelImage(panelSlot, hasCandidate, hasReference);
                RefreshFocusOverlay(hasCandidate, hasReference, panelSlot);
            }
            finally
            {
                _refreshing = false;
            }
        }

        private void RefreshPanelButtons(bool hasCandidate, bool hasReference, PreviewSlot panelSlot)
        {
            for (int i = 0; i < _channelButtons.Length; i++)
                SetSelected(_channelButtons[i], (int)ActiveChannel == i);
            for (int i = 0; i < _focusChannelButtons.Length; i++)
                SetSelected(_focusChannelButtons[i], (int)ActiveChannel == i);
            _backgroundButton.text = "底色 · " + BackgroundLabel(_controller.PreviewBackground);
            bool original = _controller.Preview.IsUsingOriginal(panelSlot);
            SetSelected(_originalButton, original);
            SetSelected(_fitButton, !original);

            EagleItem selected = _controller.SelectedItem;
            bool selectedIsReference = selected != null && hasReference &&
                string.Equals(_controller.ReferenceItemId, selected.id, StringComparison.Ordinal);
            _pinButton.text = selectedIsReference ? "取消固定" : "固定为参考";
            _pinButton.SetEnabled(selected != null);
            _pinButton.EnableInClassList("is-compare", selectedIsReference);
            _compareButton.SetEnabled(hasReference);
            _compareButton.text = _controller.CompareMode ? "退出对比" : "对比";
            _compareButton.EnableInClassList("is-compare", _controller.CompareMode && hasReference);
            _focusButton.SetEnabled(hasCandidate || hasReference);

            bool canSwitch = _controller.CompareMode && hasReference && hasCandidate;
            _switchButton.EnableInClassList("is-hidden", !canSwitch);
            _switchButton.text = panelSlot == PreviewSlot.Reference ? "切回候选" : "切到参考";
            _stage.EnableInClassList("is-compare", _controller.CompareMode && hasReference);

            EagleItem reference = _controller.ReferenceItem;
            if (reference == null)
                _referenceSummary.text = "尚未固定参考。固定后，浏览其他素材时仍可对照。";
            else
            {
                _referenceSummary.text = "固定参考：" + reference.name +
                    (_controller.CompareMode
                        ? (_panelSlot == PreviewSlot.Reference ? " · 正在查看参考" : " · 正在查看候选")
                        : " · 点击“对比”启用参考/候选对照");
            }
            _note.text = "预览与通道只改变查看方式，不改写导入设置。预览预算 256 MiB，原地观察。";
        }

        private void RefreshPanelImage(PreviewSlot slot, bool hasCandidate, bool hasReference)
        {
            PreviewSlotView view = _controller.Preview.GetSlot(slot);
            Texture2D texture = view.resource != null ? view.resource.texture : null;
            if (texture != null)
            {
                _panelImage.image = texture;
                _panelImage.style.display = DisplayStyle.Flex;
                _placeholder.style.display = DisplayStyle.None;
            }
            else
            {
                _panelImage.image = null;
                _panelImage.style.display = DisplayStyle.None;
                _placeholder.style.display = DisplayStyle.Flex;
                if (view.item == null)
                    _placeholder.text = "选择素材后在此预览";
                else if (!string.IsNullOrEmpty(view.error))
                    _placeholder.text = "无法显示预览\n" + view.error;
                else if (view.loading)
                    _placeholder.text = _controller.Preview.IsUsingOriginal(slot)
                        ? "正在读取原图并准备 100% 视图…" : "正在生成预览…";
                else
                    _placeholder.text = "正在准备预览…";
            }
            string caption;
            if (view.item == null)
                caption = "未选择素材";
            else if (!string.IsNullOrEmpty(view.error))
                caption = "预览失败 · " + view.error;
            else
            {
                caption = view.caption;
                if (slot == PreviewSlot.Reference)
                    caption = "固定参考 · " + caption;
                if (_controller.Preview.IsUsingOriginal(slot) && !_focusOpen)
                    caption += " · 原图已载入；打开“大预览”可 1:1 平移查看";
            }
            _caption.text = caption;
        }

        private void RefreshFocusOverlay(bool hasCandidate, bool hasReference, PreviewSlot panelSlot)
        {
            if (!_focusOpen || (!hasCandidate && !hasReference))
            {
                _focusOpen = false;
                _focusOverlay.AddToClassList("is-hidden");
                return;
            }
            _focusOverlay.RemoveFromClassList("is-hidden");
            float width = _root.resolvedStyle.width;
            if (float.IsNaN(width))
                width = 0f;
            bool bothCanCompare = _controller.CompareMode && hasReference && hasCandidate;
            bool showBoth = bothCanCompare && width >= 760f;

            var slots = new List<PreviewSlot>();
            if (showBoth)
            {
                slots.Add(PreviewSlot.Candidate);
                slots.Add(PreviewSlot.Reference);
            }
            else
            {
                slots.Add(panelSlot);
            }
            EnsureFocusPanes(slots);

            _focusTitle.text = showBoth && hasCandidate
                ? "对比 · " + (_controller.SelectedItem != null ? _controller.SelectedItem.name : "候选") +
                  "  /  参考 " + (_controller.ReferenceItem != null ? _controller.ReferenceItem.name : "—")
                : (panelSlot == PreviewSlot.Reference ? "固定参考" : "大预览") +
                  (slots[0] == PreviewSlot.Reference && _controller.ReferenceItem != null
                      ? " · " + _controller.ReferenceItem.name
                      : (_controller.SelectedItem != null ? " · " + _controller.SelectedItem.name : ""));

            var captions = new List<string>();
            for (int i = 0; i < _focusPanes.Count; i++)
            {
                FocusPane pane = _focusPanes[i];
                PreviewSlotView view = _controller.Preview.GetSlot(pane.slot);
                Texture2D texture = view.resource != null ? view.resource.texture : null;
                string paneTitle = (pane.slot == PreviewSlot.Reference ? "参考" : "候选") + " · " +
                                   (view.item != null ? view.item.name : "未选择") +
                                   (pane.originalMode ? " · 原图 100%" : " · Fit");
                pane.title.text = paneTitle;
                if (texture != null)
                {
                    pane.image.image = texture;
                    pane.image.style.display = DisplayStyle.Flex;
                    pane.placeholder.style.display = DisplayStyle.None;
                    if (pane.originalMode)
                    {
                        float dpi = Mathf.Max(0.25f, EditorGUIUtility.pixelsPerPoint);
                        pane.image.style.width = texture.width / dpi;
                        pane.image.style.height = texture.height / dpi;
                        pane.image.style.flexGrow = 0f;
                    }
                    else
                    {
                        pane.image.style.width = Length.Percent(100f);
                        pane.image.style.height = Length.Percent(100f);
                        pane.image.style.flexGrow = 1f;
                    }
                    if (pane.scroll != null)
                        pane.scroll.style.display = DisplayStyle.Flex;
                }
                else
                {
                    pane.image.image = null;
                    pane.image.style.display = DisplayStyle.None;
                    if (pane.scroll != null)
                        pane.scroll.style.display = DisplayStyle.None;
                    pane.placeholder.style.display = DisplayStyle.Flex;
                    pane.placeholder.text = !string.IsNullOrEmpty(view.error)
                        ? view.error
                        : (pane.originalMode ? "正在读取原图，准备 100% 视图…" : "正在生成 Fit 预览…");
                }
                string caption = !string.IsNullOrEmpty(view.error)
                    ? paneTitle + " · " + view.error
                    : paneTitle + " · " + view.caption;
                captions.Add(caption);
            }
            _focusCaption.text = string.Join("\n", captions.ToArray()) + "\nEsc 关闭" +
                                 (showBoth ? " · 两栏共享通道与底色" : " · 方向键 / 滚轮平移原图");

            bool showSwitch = bothCanCompare && !showBoth;
            if (_focusSwitchButton != null)
            {
                _focusSwitchButton.style.display = showSwitch ? DisplayStyle.Flex : DisplayStyle.None;
                _focusSwitchButton.text = panelSlot == PreviewSlot.Reference ? "切到候选" : "切到参考";
            }
        }

        private void EnsureFocusPanes(List<PreviewSlot> slots)
        {
            var keyBuilder = new StringBuilder();
            for (int i = 0; i < slots.Count; i++)
            {
                keyBuilder.Append((int)slots[i]);
                keyBuilder.Append(_controller.Preview.IsUsingOriginal(slots[i]) ? ":orig|" : ":fit|");
            }
            string key = keyBuilder.ToString();
            if (key == _focusPaneKey && _focusPanes.Count == slots.Count)
                return;
            _focusPaneKey = key;
            _focusPanes.Clear();
            _focusBody.Clear();
            EnsureFocusSwitchButton();
            for (int i = 0; i < slots.Count; i++)
            {
                PreviewSlot slot = slots[i];
                bool original = _controller.Preview.IsUsingOriginal(slot);
                var pane = new FocusPane { slot = slot, originalMode = original };
                var root = new VisualElement();
                root.AddToClassList("focus-preview-pane");
                if (slot == PreviewSlot.Reference)
                    root.AddToClassList("is-reference");
                var title = new Label();
                title.AddToClassList("preview-caption-label");
                var placeholder = new Label();
                placeholder.AddToClassList("preview-placeholder");
                var image = new Image();
                image.AddToClassList("preview-image");
                image.scaleMode = original ? ScaleMode.StretchToFill : ScaleMode.ScaleToFit;
                image.style.flexShrink = 0f;
                if (original)
                {
                    var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
                    scroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
                    scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
                    scroll.style.flexGrow = 1f;
                    scroll.style.flexShrink = 1f;
                    scroll.style.width = Length.Percent(100f);
                    scroll.style.height = Length.Percent(100f);
                    EagleScrollViewStyler.Attach(scroll);
                    scroll.Add(image);
                    pane.scroll = scroll;
                    root.Add(title);
                    root.Add(scroll);
                    root.Add(placeholder);
                }
                else
                {
                    root.Add(title);
                    root.Add(image);
                    root.Add(placeholder);
                }
                pane.root = root;
                pane.title = title;
                pane.image = image;
                pane.placeholder = placeholder;
                _focusPanes.Add(pane);
                _focusBody.Add(root);
            }
            if (_focusPlaceholder != null)
                _focusPlaceholder.style.display = DisplayStyle.None;
        }

        private void EnsureFocusSwitchButton()
        {
            if (_focusSwitchButton != null)
                return;
            if (_focusCloseButton == null || _focusCloseButton.parent == null)
                return;
            _focusSwitchButton = new Button(() => OnSwitchReference());
            _focusSwitchButton.text = "切到参考";
            _focusSwitchButton.AddToClassList("btn");
            _focusSwitchButton.AddToClassList("btn-secondary");
            _focusSwitchButton.AddToClassList("btn-small");
            _focusSwitchButton.AddToClassList("focus-switch-button");
            VisualElement parent = _focusCloseButton.parent;
            int index = parent.IndexOf(_focusCloseButton);
            parent.Insert(Mathf.Max(0, index), _focusSwitchButton);
        }

        private static void SetSelected(VisualElement element, bool selected)
        {
            if (element != null)
                element.EnableInClassList("is-selected", selected);
        }

        private static string BackgroundLabel(PreviewBackground background)
        {
            switch (background)
            {
                case PreviewBackground.Dark: return "深色";
                case PreviewBackground.Mid: return "中性灰";
                case PreviewBackground.Light: return "浅色";
                default: return "棋盘";
            }
        }

        public void Dispose()
        {
            _controller.Preview.Changed -= Refresh;
        }
    }
}
