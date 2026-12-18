using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Yedan.EagleTexturePicker
{
    /// <summary>
    /// Renders the tag block for either the selected item or the active tag
    /// transaction. Draft values, conflicts and busy guards all come from
    /// TagEditSession through the controller.
    /// </summary>
    internal sealed class TagEditorPanel
    {
        private readonly VisualElement _host;
        private readonly PickerSessionController _controller;
        private readonly VisualElement _displayMode;
        private readonly VisualElement _displayChips;
        private readonly Label _emptyLabel;
        private readonly Button _editButton;
        private readonly VisualElement _undoRow;
        private readonly Label _undoLabel;
        private readonly Button _undoButton;
        private readonly VisualElement _editMode;
        private readonly Label _editTitle;
        private readonly Label _stateLabel;
        private readonly Label _errorLabel;
        private readonly Label _pendingNotice;
        private readonly VisualElement _conflictBox;
        private readonly Label _currentTagsLabel;
        private readonly Button _reloadLatestButton;
        private readonly Button _acceptBaselineButton;
        private readonly VisualElement _draftList;
        private readonly VisualElement _inputRow;
        private readonly TextField _tagInput;
        private readonly Button _addButton;
        private readonly Label _inputHint;
        private readonly VisualElement _actionsRow;
        private readonly Button _saveButton;
        private readonly Button _cancelButton;
        private readonly Button _reconcileButton;
        private string _draftFingerprint = string.Empty;

        public TagEditorPanel(PickerSessionController controller, VisualElement host)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _host.Clear();

            _displayMode = new VisualElement();
            _displayMode.style.flexDirection = FlexDirection.Column;
            _displayChips = new VisualElement();
            _displayChips.style.flexDirection = FlexDirection.Row;
            _displayChips.style.flexWrap = Wrap.Wrap;
            _displayMode.Add(_displayChips);
            _emptyLabel = new Label("选择素材后可查看或编辑标签。");
            _emptyLabel.AddToClassList("placeholder-note");
            _displayMode.Add(_emptyLabel);
            _editButton = new Button(() => { _ = _controller.BeginTagEditingAsync(); });
            _editButton.text = "编辑标签";
            _editButton.AddToClassList("btn");
            _editButton.AddToClassList("btn-secondary");
            _editButton.AddToClassList("btn-small");
            _editButton.style.alignSelf = Align.FlexStart;
            _editButton.style.marginTop = 6f;
            _displayMode.Add(_editButton);
            _undoRow = new VisualElement();
            _undoRow.style.flexDirection = FlexDirection.Row;
            _undoRow.style.alignItems = Align.Center;
            _undoRow.style.marginTop = 6f;
            _undoLabel = new Label("上次标签保存可撤销一次");
            _undoLabel.AddToClassList("mini-label");
            _undoLabel.style.flexGrow = 1f;
            _undoButton = new Button(() => { _ = _controller.UndoLastTagSaveAsync(); });
            _undoButton.text = "撤销上次保存";
            _undoButton.AddToClassList("btn");
            _undoButton.AddToClassList("btn-secondary");
            _undoButton.AddToClassList("btn-small");
            _undoRow.Add(_undoLabel);
            _undoRow.Add(_undoButton);
            _displayMode.Add(_undoRow);
            _host.Add(_displayMode);

            _editMode = new VisualElement();
            _editMode.style.flexDirection = FlexDirection.Column;
            _editTitle = new Label("编辑标签");
            _editTitle.AddToClassList("item-name-label");
            _stateLabel = new Label(string.Empty);
            _stateLabel.AddToClassList("mini-label");
            _errorLabel = new Label(string.Empty);
            _errorLabel.AddToClassList("details-notice-label");
            _pendingNotice = new Label("写入结果待确认。请先手动重新核对真实标签，系统不会自动重复写入。");
            _pendingNotice.AddToClassList("details-notice-label");
            _conflictBox = new VisualElement();
            _conflictBox.AddToClassList("detail-facts-card");
            _conflictBox.style.marginTop = 6f;
            _currentTagsLabel = new Label(string.Empty);
            _currentTagsLabel.AddToClassList("mini-label");
            _currentTagsLabel.style.whiteSpace = WhiteSpace.Normal;
            _currentTagsLabel.style.marginBottom = 6f;
            var conflictActions = new VisualElement();
            conflictActions.style.flexDirection = FlexDirection.Row;
            _reloadLatestButton = new Button(() => _controller.ReloadLatestTagConflict());
            _reloadLatestButton.text = "重新载入最新";
            _reloadLatestButton.AddToClassList("btn");
            _reloadLatestButton.AddToClassList("btn-secondary");
            _reloadLatestButton.AddToClassList("btn-small");
            _reloadLatestButton.style.flexGrow = 1f;
            _reloadLatestButton.style.marginRight = 4f;
            _acceptBaselineButton = new Button(() => _controller.AcceptLatestBaselineKeepDraft());
            _acceptBaselineButton.text = "保留草稿并采用最新基线";
            _acceptBaselineButton.tooltip = "保留“我的草稿”，把 EAGLE 当前标签仅作为新的比较基线；不会立即写入。";
            _acceptBaselineButton.AddToClassList("btn");
            _acceptBaselineButton.AddToClassList("btn-secondary");
            _acceptBaselineButton.AddToClassList("btn-small");
            _acceptBaselineButton.style.flexGrow = 1f;
            conflictActions.Add(_reloadLatestButton);
            conflictActions.Add(_acceptBaselineButton);
            _conflictBox.Add(_currentTagsLabel);
            _conflictBox.Add(conflictActions);
            _editMode.Add(_editTitle);
            _editMode.Add(_stateLabel);
            _editMode.Add(_errorLabel);
            _editMode.Add(_pendingNotice);
            _editMode.Add(_conflictBox);

            _draftList = new VisualElement();
            _draftList.style.flexDirection = FlexDirection.Row;
            _draftList.style.flexWrap = Wrap.Wrap;
            _draftList.style.marginTop = 6f;
            _draftList.style.marginBottom = 4f;
            _editMode.Add(_draftList);

            _inputRow = new VisualElement();
            _inputRow.style.flexDirection = FlexDirection.Row;
            _inputRow.style.alignItems = Align.Center;
            _tagInput = new TextField { name = "eagle-tag-input" };
            _tagInput.tooltip = "输入一个标签后按 Enter 添加到草稿";
            _tagInput.style.flexGrow = 1f;
            _tagInput.style.minWidth = 70f;
            _tagInput.RegisterCallback<KeyDownEvent>(OnTagInputKeyDown);
            _addButton = new Button(AddDraftFromInput);
            _addButton.text = "添加";
            _addButton.AddToClassList("btn");
            _addButton.AddToClassList("btn-secondary");
            _addButton.AddToClassList("btn-small");
            _addButton.style.marginLeft = 4f;
            _inputRow.Add(_tagInput);
            _inputRow.Add(_addButton);
            _editMode.Add(_inputRow);
            _inputHint = new Label("一次输入一个标签；首尾空白会去掉，仅忽略大小写重复。Enter 只添加标签。");
            _inputHint.AddToClassList("placeholder-note");
            _inputHint.style.whiteSpace = WhiteSpace.Normal;
            _editMode.Add(_inputHint);

            _actionsRow = new VisualElement();
            _actionsRow.style.flexDirection = FlexDirection.Row;
            _actionsRow.style.alignItems = Align.Center;
            _actionsRow.style.marginTop = 8f;
            _saveButton = new Button(() => { _ = _controller.SaveTagsAsync(); });
            _saveButton.text = "保存到 EAGLE";
            _saveButton.AddToClassList("btn");
            _saveButton.AddToClassList("btn-primary");
            _saveButton.AddToClassList("btn-small");
            _saveButton.style.flexGrow = 1f;
            _saveButton.style.marginRight = 4f;
            _reconcileButton = new Button(() => { _ = _controller.ReconcileTagAsync(); });
            _reconcileButton.text = "重新核对";
            _reconcileButton.AddToClassList("btn");
            _reconcileButton.AddToClassList("btn-primary");
            _reconcileButton.AddToClassList("btn-small");
            _reconcileButton.style.flexGrow = 1f;
            _reconcileButton.style.marginRight = 4f;
            _cancelButton = new Button(() => _controller.CancelTagEditing());
            _cancelButton.text = "取消";
            _cancelButton.AddToClassList("btn");
            _cancelButton.AddToClassList("btn-quiet");
            _cancelButton.AddToClassList("btn-small");
            _actionsRow.Add(_saveButton);
            _actionsRow.Add(_reconcileButton);
            _actionsRow.Add(_cancelButton);
            _editMode.Add(_actionsRow);
            _host.Add(_editMode);
        }

        private void OnTagInputKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == UnityEngine.KeyCode.Return ||
                evt.keyCode == UnityEngine.KeyCode.KeypadEnter)
            {
                evt.StopPropagation();
                evt.PreventDefault();
                AddDraftFromInput();
            }
        }

        private void AddDraftFromInput()
        {
            string value = _tagInput.value ?? string.Empty;
            if (string.IsNullOrWhiteSpace(value))
                return;
            TagEditState state = _controller.TagState;
            if (state != TagEditState.Editing && state != TagEditState.NotApplied && state != TagEditState.Saved)
                return;
            _controller.AddTagToDraft(value);
            // A successful add clears TagEditSession.ErrorMessage; detect via
            // whether the normalized draft now contains this value.
            string[] draft = _controller.TagSession.DraftTags;
            string trimmed = value.Trim();
            for (int i = 0; i < draft.Length; i++)
            {
                if (string.Equals(draft[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    _tagInput.value = string.Empty;
                    _tagInput.Focus();
                    break;
                }
            }
        }

        public void Refresh()
        {
            bool editing = _controller.IsEditingTags && _controller.TagSession != null &&
                           _controller.TagState != TagEditState.Idle &&
                           _controller.TagState != TagEditState.Detached;
            _displayMode.style.display = editing ? DisplayStyle.None : DisplayStyle.Flex;
            _editMode.style.display = editing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!editing)
            {
                RefreshDisplayMode();
                return;
            }
            RefreshEditMode();
        }

        private void RefreshDisplayMode()
        {
            EagleItem item = _controller.SelectedItem;
            _displayChips.Clear();
            if (item == null)
            {
                _emptyLabel.text = "选择素材后可查看或编辑标签。";
                _emptyLabel.style.display = DisplayStyle.Flex;
                _editButton.style.display = DisplayStyle.None;
                _undoRow.style.display = DisplayStyle.None;
                return;
            }
            string[] tags = TagRules.Normalize(item.tags);
            for (int i = 0; i < tags.Length; i++)
                _displayChips.Add(MakeChip(tags[i], null));
            _emptyLabel.text = "暂无标签";
            _emptyLabel.style.display = tags.Length == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _editButton.style.display = DisplayStyle.Flex;
            _editButton.SetEnabled(_controller.IsConnected && !_controller.IsApplying && !_controller.IsTagBusy);
            TagUndoRecord undo = _controller.LastTagUndo;
            bool canShowUndo = undo != null &&
                               string.Equals(undo.itemId, item.id, StringComparison.Ordinal);
            _undoRow.style.display = canShowUndo ? DisplayStyle.Flex : DisplayStyle.None;
            if (canShowUndo)
            {
                _undoLabel.text = "上次保存可撤销一次（若标签仍与保存后一致）";
                _undoButton.SetEnabled(_controller.IsConnected && !_controller.IsApplying && !_controller.IsTagBusy);
                _undoButton.tooltip = "撤销前重新读取整组标签并确认仍然等于上次保存后的快照。";
            }
        }

        private void RefreshEditMode()
        {
            TagEditSession session = _controller.TagSession;
            TagEditState state = session.State;
            EagleItem selected = _controller.SelectedItem;
            string name = !string.IsNullOrEmpty(session.ItemName) ? session.ItemName : _controller.TagEditItemName;
            _editTitle.text = "编辑标签 · " + name;
            bool busy = session.IsBusy;
            bool connected = _controller.IsConnected;
            string stateText;
            switch (state)
            {
                case TagEditState.Loading: stateText = "正在读取最新标签…"; break;
                case TagEditState.Saving: stateText = "正在保存并回读确认…"; break;
                case TagEditState.Conflict: stateText = "存在冲突：我的草稿已保留"; break;
                case TagEditState.PendingConfirmation: stateText = "写入结果待确认"; break;
                case TagEditState.NotApplied: stateText = "上次写入未生效，可手动重试"; break;
                default: stateText = session.IsDirty ? "有未保存的更改" : "未修改"; break;
            }
            _stateLabel.text = stateText;
            _errorLabel.text = session.ErrorMessage ?? string.Empty;
            _errorLabel.style.display = string.IsNullOrEmpty(session.ErrorMessage)
                ? DisplayStyle.None : DisplayStyle.Flex;
            _pendingNotice.style.display = state == TagEditState.PendingConfirmation ||
                                           state == TagEditState.Conflict
                ? DisplayStyle.Flex : DisplayStyle.None;
            _conflictBox.style.display = state == TagEditState.Conflict
                ? DisplayStyle.Flex : DisplayStyle.None;
            if (state == TagEditState.Conflict)
            {
                string[] remote = TagRules.Normalize(session.LatestRemoteTags);
                _currentTagsLabel.text = "EAGLE 当前标签：" +
                    (remote.Length == 0 ? "（空）" : string.Join("、", remote)) +
                    "\n我的草稿：" + (session.DraftTags.Length == 0
                        ? "（空）" : string.Join("、", session.DraftTags));
                _reloadLatestButton.SetEnabled(!busy);
                _acceptBaselineButton.SetEnabled(!busy);
            }

            bool interact = !busy && connected && !_controller.IsApplying &&
                            (state == TagEditState.Editing || state == TagEditState.NotApplied ||
                             state == TagEditState.Saved);
            _inputRow.style.display = state == TagEditState.Loading ? DisplayStyle.None : DisplayStyle.Flex;
            _inputRow.SetEnabled(interact);
            _tagInput.SetEnabled(interact);
            _addButton.SetEnabled(interact);
            _draftList.SetEnabled(interact);
            _inputHint.style.display = state == TagEditState.Conflict ||
                                       state == TagEditState.PendingConfirmation
                ? DisplayStyle.None : DisplayStyle.Flex;

            string fingerprint = state + "|" + (interact ? "1" : "0") + "|" +
                                 string.Join("\u001f", TagRules.Normalize(session.DraftTags));
            if (fingerprint != _draftFingerprint)
            {
                _draftFingerprint = fingerprint;
                _draftList.Clear();
                string[] draft = session.DraftTags;
                if (draft.Length == 0)
                {
                    var empty = new Label(state == TagEditState.Loading ? "正在重读…" : "还没有标签，可在下面添加。");
                    empty.AddToClassList("placeholder-note");
                    _draftList.Add(empty);
                }
                else
                {
                    for (int i = 0; i < draft.Length; i++)
                    {
                        int index = i;
                        _draftList.Add(MakeChip(draft[i], interact
                            ? (Action)(() => _controller.RemoveTagAt(index)) : null));
                    }
                }
            }

            bool canSave = connected && !_controller.IsApplying && !busy &&
                           (state == TagEditState.Editing || state == TagEditState.NotApplied) &&
                           session.IsDirty;
            _saveButton.style.display = state == TagEditState.PendingConfirmation
                ? DisplayStyle.None : DisplayStyle.Flex;
            _saveButton.SetEnabled(canSave);
            _saveButton.text = state == TagEditState.Saving ? "保存中…" :
                (state == TagEditState.NotApplied ? "再次保存到 EAGLE" : "保存到 EAGLE");
            _reconcileButton.style.display = state == TagEditState.PendingConfirmation
                ? DisplayStyle.Flex : DisplayStyle.None;
            _reconcileButton.SetEnabled(state == TagEditState.PendingConfirmation && !busy);
            _cancelButton.SetEnabled(!busy && state != TagEditState.PendingConfirmation &&
                                     state != TagEditState.Loading);
            _cancelButton.text = session.IsDirty ? "放弃并取消" : "取消";
            if (state == TagEditState.Conflict || state == TagEditState.PendingConfirmation)
                _pendingNotice.text = state == TagEditState.Conflict
                    ? "EAGLE 中已有其他修改。保存不会覆盖它们；请先重新载入，或明确将最新值作为基线后继续编辑我的草稿。"
                    : "写入结果待确认。请先手动重新核对真实标签，系统不会自动重复写入。";
        }

        private static VisualElement MakeChip(string tag, Action onRemove)
        {
            var chip = new VisualElement();
            chip.AddToClassList("tag-chip");
            var label = new Label(tag);
            label.AddToClassList("tag-chip-label");
            chip.Add(label);
            if (onRemove != null)
            {
                var remove = new Button(onRemove);
                remove.text = "×";
                remove.tooltip = "从草稿移除标签 “" + tag + "”";
                remove.AddToClassList("tag-chip-remove");
                chip.Add(remove);
            }
            return chip;
        }
    }
}
