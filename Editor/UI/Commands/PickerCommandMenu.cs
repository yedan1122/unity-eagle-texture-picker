using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Yedan.EagleTexturePicker
{
    internal enum PickerMenuSurface
    {
        Image,
        Blank,
        Folder,
        More,
        MaterialProperty
    }

    internal enum PickerCommandKind
    {
        Apply,
        SetChannel,
        SetBackground,
        CycleBackground,
        SetSort,
        SetExtension,
        SetDensity,
        ToggleFolder,
        SelectFolder,
        RefreshCatalog,
        ClearFilters,
        ClearSearch,
        ResetViewPreferences,
        OpenPreview,
        OpenTagEditor,
        OpenInfo,
        OpenSearch,
        LocateInEagle,
        ReconcileLastOperation,
        ChooseImportFolder,
        CloseMenu
    }

    internal sealed class PickerMenuContext
    {
        public PickerMenuSurface surface;
        public string libraryKey = string.Empty;
        public string selectedItemId = string.Empty;
        public string targetItemId = string.Empty;
        public string folderId = string.Empty;
        public string querySignature = string.Empty;
        public string targetSessionId = string.Empty;
        public string targetPropertyName = string.Empty;
        public long targetRevision;
    }

    internal sealed class PickerMenuItem
    {
        public string id = string.Empty;
        public string group = string.Empty;
        public string label = string.Empty;
        public string shortcut = string.Empty;
        public string checkedMark = string.Empty;
        public string argument = string.Empty;
        public bool primary;
        public bool enabled = true;
        public bool separatorBefore;
        public string disabledReason = string.Empty;
        public PickerCommandKind command;
        public PickerMenuContext context;

        public bool IsEnabledNow { get { return enabled && string.IsNullOrEmpty(disabledReason); } }
    }

    internal enum PickerCommandResult
    {
        Executed,
        StaleContext,
        Disabled,
        AlreadyRunning
    }

    internal sealed class PickerCommandExecution
    {
        public PickerCommandResult result;
        public string message = string.Empty;
        public EagleLocateOutcome? locateOutcome;
    }

    internal sealed class PickerMenuModel
    {
        public string title = string.Empty;
        public PickerMenuContext context;
        public readonly List<PickerMenuItem> items = new List<PickerMenuItem>();
        public readonly List<PickerMenuNode> roots = new List<PickerMenuNode>();
    }

    internal sealed class PickerExtensionOption
    {
        public string label = string.Empty;
        public string value = string.Empty;
        public string count = string.Empty;
    }

    internal sealed class PickerMenuNode
    {
        public string id = string.Empty;
        public string label = string.Empty;
        public string value = string.Empty;
        public string shortcut = string.Empty;
        public bool enabled = true;
        public string disabledReason = string.Empty;
        public PickerMenuItem item;
        public readonly List<PickerMenuNode> children = new List<PickerMenuNode>();
        public bool HasChildren { get { return children.Count > 0; } }
    }

    /// <summary>
    /// Shared command catalog for image/blank/folder/more/material menus.
    /// The model builds state, validates the captured library/selection/query/
    /// target context again immediately before execution, and serializes each
    /// potentially asynchronous command so a double activation sends one
    /// request. It never writes EAGLE or materials directly.
    /// </summary>
    internal sealed class PickerCommandMenu
    {
        private readonly PickerSessionController _controller;
        private readonly EagleLocator _locator;
        private readonly Action<PickerCommandKind, string> _uiAction;
        private readonly Action<string> _showNotice;
        private readonly HashSet<string> _running =
            new HashSet<string>(StringComparer.Ordinal);

        public PickerCommandMenu(
            PickerSessionController controller,
            EagleLocator locator,
            Action<PickerCommandKind, string> uiAction,
            Action<string> showNotice)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _locator = locator ?? throw new ArgumentNullException(nameof(locator));
            _uiAction = uiAction;
            _showNotice = showNotice;
        }

        public PickerMenuModel Build(PickerMenuSurface surface, string itemId = "", string folderId = "", string title = "")
        {
            string contextItemId = surface == PickerMenuSurface.More
                ? (_controller.SelectedItemId ?? string.Empty)
                : (itemId ?? string.Empty);
            PickerMenuContext context = Capture(surface, contextItemId, folderId ?? string.Empty);
            var model = new PickerMenuModel { context = context };
            string firstGroup = string.Empty;
            string firstGroupArgument = string.Empty;
            if (surface == PickerMenuSurface.Image || surface == PickerMenuSurface.MaterialProperty)
            {
                EagleItem selected = _controller.SelectedItem;
                bool rightItem = selected != null && string.Equals(selected.id, context.targetItemId, StringComparison.Ordinal);
                model.title = surface == PickerMenuSurface.MaterialProperty && !string.IsNullOrEmpty(title)
                    ? title + " · 纹理命令"
                    : (rightItem && !string.IsNullOrEmpty(selected.name) ? selected.name : "纹理命令");
                string applyLabel = _controller.HasTarget ? "导入并应用" : "导入图片";
                if (!rightItem)
                    applyLabel = "请先选择纹理";
                Add(model, firstGroup, "primary", applyLabel, string.Empty, true, false,
                    PickerCommandKind.Apply, "apply",
                    rightItem && _controller.CanApply, rightItem ? _controller.GetApplyBlockedReason() : "未选中可用纹理。");
            }
            else if (surface == PickerMenuSurface.Blank)
            {
                model.title = "图墙";
                firstGroup = "查看";
                AddLocal(model, firstGroup, "preview", "大图预览…", "Space", false, PickerCommandKind.OpenPreview);
                AddLocal(model, firstGroup, "refresh", "刷新素材库", "Ctrl+R", false, PickerCommandKind.RefreshCatalog,
                    !_controller.IsCatalogLoading, _controller.IsCatalogLoading ? "正在刷新素材库。" : string.Empty);
                AddLocal(model, firstGroup, "folder-import", "设置导入目录…", string.Empty, false, PickerCommandKind.ChooseImportFolder);
                AddLocal(model, "筛选", "clear-filters", "清除搜索、目录与格式筛选", string.Empty, false, PickerCommandKind.ClearFilters);
            }
            else if (surface == PickerMenuSurface.Folder)
            {
                model.title = string.IsNullOrEmpty(title) ? "目录" : title;
                firstGroup = "目录";
                bool expanded = _controller.IsFolderExpanded(context.folderId);
                AddLocal(model, firstGroup, "folder-select", "查看此目录", string.Empty, false, PickerCommandKind.SelectFolder, true, string.Empty, context.folderId);
                AddLocal(model, firstGroup, "folder-toggle", expanded ? "收起子目录" : "展开子目录", string.Empty, false,
                    PickerCommandKind.ToggleFolder, true, string.Empty, context.folderId);
                AddLocal(model, firstGroup, "refresh", "刷新素材库", "Ctrl+R", false, PickerCommandKind.RefreshCatalog,
                    !_controller.IsCatalogLoading, _controller.IsCatalogLoading ? "正在刷新素材库。" : string.Empty);
                AddLocal(model, firstGroup, "clear-filters", "清除筛选并显示全部", string.Empty, false, PickerCommandKind.ClearFilters);
            }
            else if (surface == PickerMenuSurface.More)
            {
                model.title = "更多";
                firstGroup = "查看";
                AddLocal(model, firstGroup, "preview", "大图预览…", "Space", false, PickerCommandKind.OpenPreview,
                    _controller.SelectedItem != null, "请先选择纹理。");
                AddLocal(model, firstGroup, "info", "详情与回执…", string.Empty, false, PickerCommandKind.OpenInfo);
                bool tagsAllowed = CanOpenTagEditor(out string tagBlocked);
                AddLocal(model, firstGroup, "tags", "标签…", "T", false, PickerCommandKind.OpenTagEditor,
                    tagsAllowed, tagBlocked);
                AddLocal(model, firstGroup, "locate", "在 Eagle 中定位", string.Empty, false, PickerCommandKind.LocateInEagle,
                    _controller.SelectedItem != null && _controller.IsConnected && !_controller.IsApplying,
                    _controller.SelectedItem == null ? "请先选择一张纹理。"
                        : (!_controller.IsConnected ? "EAGLE 当前离线，无法定位。" :
                            (_controller.IsApplying ? "正在完成上一次导入/应用，请稍后再定位。" : string.Empty)));
                AddLocal(model, firstGroup, "reconcile", "核对上次导入/应用", string.Empty, false, PickerCommandKind.ReconcileLastOperation,
                    _controller.LastReceipt != null && _controller.LastReceipt.status == ApplyStatus.NeedsReconcile,
                    "没有待核对的上次操作。");
                AddLocal(model, firstGroup, "folder-import", "设置导入目录…", string.Empty, false, PickerCommandKind.ChooseImportFolder);
                AddLocal(model, firstGroup, "refresh", "刷新素材库", "Ctrl+R", false, PickerCommandKind.RefreshCatalog,
                    !_controller.IsCatalogLoading, _controller.IsCatalogLoading ? "正在刷新素材库。" : string.Empty);
                AddLocal(model, firstGroup, "clear-search", "清除搜索框", string.Empty, false, PickerCommandKind.ClearSearch,
                    !string.IsNullOrEmpty(_controller.SearchText), "搜索框为空。");
                AddLocal(model, firstGroup, "clear-filters", "清除查询筛选", string.Empty, false, PickerCommandKind.ClearFilters);
                AddLocal(model, firstGroup, "close", "关闭菜单", "Esc", false, PickerCommandKind.CloseMenu);
            }

            if (surface == PickerMenuSurface.Image || surface == PickerMenuSurface.More || surface == PickerMenuSurface.MaterialProperty)
            {
                string group = surface == PickerMenuSurface.Image ? "显示与预览" : "排序";
                if (surface != PickerMenuSurface.Image)
                {
                    AddChannelAndFilterItems(model, "显示与预览");
                }
                else
                {
                    AddChannelAndFilterItems(model, group);
                }
            }
            if (surface == PickerMenuSurface.Image)
            {
                Add(model, "显示与背景", "bg-checker", "棋盘格", string.Empty, false, false,
                    PickerCommandKind.SetBackground, ((int)PreviewBackground.Checker).ToString(), true, string.Empty,
                    _controller.PreviewBackground == PreviewBackground.Checker ? "●" : string.Empty);
                Add(model, "显示与背景", "bg-dark", "深色", string.Empty, false, false,
                    PickerCommandKind.SetBackground, ((int)PreviewBackground.Dark).ToString(), true, string.Empty,
                    _controller.PreviewBackground == PreviewBackground.Dark ? "●" : string.Empty);
                Add(model, "显示与背景", "bg-mid", "中灰", string.Empty, false, false,
                    PickerCommandKind.SetBackground, ((int)PreviewBackground.Mid).ToString(), true, string.Empty,
                    _controller.PreviewBackground == PreviewBackground.Mid ? "●" : string.Empty);
                Add(model, "显示与背景", "bg-light", "浅色", string.Empty, false, false,
                    PickerCommandKind.SetBackground, ((int)PreviewBackground.Light).ToString(), true, string.Empty,
                    _controller.PreviewBackground == PreviewBackground.Light ? "●" : string.Empty);
            }
            BuildTree(model, surface);
            return model;
        }

        private void BuildTree(PickerMenuModel model, PickerMenuSurface surface)
        {
            if (surface == PickerMenuSurface.Image)
            {
                AddLeaf(model, "apply");
                AddChildren(model, "显示通道与背景", "channel-rgb", "channel-a", "bg-checker", "bg-dark", "bg-mid", "bg-light");
                AddChildren(model, "排序", "sort-relevance", "sort-name", "sort-resolution", "sort-size");
                AddChildren(model, "格式筛选", "filter-all");
                var formatChildren = model.roots[model.roots.Count - 1].children;
                for (int i = 0; i < model.items.Count; i++)
                {
                    if (model.items[i].id.StartsWith("filter-", StringComparison.Ordinal) &&
                        model.items[i].id != "filter-all:" + model.context.targetItemId + ":")
                    {
                        var node = Leaf(model.items[i]);
                        node.label = model.items[i].label + (string.IsNullOrEmpty(model.items[i].checkedMark) ? string.Empty : "  ✓");
                        formatChildren.Add(node);
                    }
                }
                string[] densityPrefixes = new string[PickerDensityScale.Count];
                for (int i = 0; i < densityPrefixes.Length; i++)
                    densityPrefixes[i] = "density-" + i;
                AddChildren(model, "缩略图", densityPrefixes);
                AddLeaf(model, "preview");
                AddLeaf(model, "locate");
                AddChildren(model, "更多操作", "tags", "info", "folder-import", "refresh", "clear-search", "clear-filters");
                return;
            }
            if (surface == PickerMenuSurface.More || surface == PickerMenuSurface.MaterialProperty)
            {
                AddLeaf(model, "preview");
                AddLeaf(model, "info");
                AddLeaf(model, "tags");
                AddLeaf(model, "locate");
                AddLeaf(model, "reconcile");
                AddChildren(model, "显示通道与背景", "channel-rgb", "channel-a");
                AddChildren(model, "排序", "sort-relevance", "sort-name", "sort-resolution", "sort-size");
                AddChildren(model, "清理与设置", "folder-import", "refresh", "clear-search", "clear-filters");
                return;
            }
            for (int i = 0; i < model.items.Count; i++)
                model.roots.Add(Leaf(model.items[i]));
        }

        private static PickerMenuNode Leaf(PickerMenuItem item)
        {
            return new PickerMenuNode
            {
                id = item.id,
                label = item.label,
                value = item.argument,
                shortcut = item.shortcut,
                enabled = item.IsEnabledNow,
                disabledReason = item.disabledReason,
                item = item
            };
        }

        private static PickerMenuNode FindRootItem(PickerMenuModel model, string prefix)
        {
            if (prefix == "apply")
            {
                for (int i = 0; i < model.items.Count; i++)
                    if (model.items[i].command == PickerCommandKind.Apply && model.items[i].primary)
                        return Leaf(model.items[i]);
            }
            for (int i = 0; i < model.items.Count; i++)
            {
                string id = model.items[i].id ?? string.Empty;
                if (id.StartsWith(prefix + ":", StringComparison.Ordinal))
                    return Leaf(model.items[i]);
            }
            return null;
        }

        private static void AddLeaf(PickerMenuModel model, string prefix)
        {
            PickerMenuNode node = FindRootItem(model, prefix);
            if (node != null)
                model.roots.Add(node);
        }

        private static void AddChildren(PickerMenuModel model, string label, params string[] prefixes)
        {
            var parent = new PickerMenuNode { id = "parent:" + label, label = label };
            for (int i = 0; i < prefixes.Length; i++)
            {
                PickerMenuNode node = FindRootItem(model, prefixes[i]);
                if (node != null)
                {
                    if (!string.IsNullOrEmpty(node.item.checkedMark))
                        node.label += "  " + node.item.checkedMark.Trim();
                    parent.children.Add(node);
                }
            }
            for (int i = 0; i < parent.children.Count; i++)
            {
                PickerMenuNode child = parent.children[i];
                if (child.item != null && !string.IsNullOrEmpty(child.item.checkedMark))
                {
                    parent.value = child.label.StartsWith("预览 ", StringComparison.Ordinal)
                        ? child.label.Substring(3) : child.label;
                    break;
                }
            }
            if (parent.children.Count > 0)
                model.roots.Add(parent);
        }

        private void AddChannelAndFilterItems(PickerMenuModel model, string displayGroup)
        {
            Add(model, displayGroup, "channel-rgb", "预览 RGB", "Ctrl+1", false, true,
                PickerCommandKind.SetChannel, ((int)PreviewChannel.Rgb).ToString(), true, string.Empty,
                _controller.PreviewChannel == PreviewChannel.Rgb ? "●" : string.Empty);
            Add(model, displayGroup, "channel-a", "预览 Alpha", "Ctrl+4", false, true,
                PickerCommandKind.SetChannel, ((int)PreviewChannel.Alpha).ToString(), true, string.Empty,
                _controller.PreviewChannel == PreviewChannel.Alpha ? "●" : string.Empty);
            AddLocal(model, displayGroup, "preview", "大图预览…", "Space", false, PickerCommandKind.OpenPreview,
                _controller.SelectedItem != null, "请先选择纹理。");
            AddLocal(model, displayGroup, "background", "切换预览底色", string.Empty, false, PickerCommandKind.CycleBackground);

            string sortGroup = "排序";
            Add(model, sortGroup, "sort-relevance", "相关度 / 最新", string.Empty, false, true, PickerCommandKind.SetSort,
                ((int)CatalogSortMode.RelevanceOrNewest).ToString(), true, string.Empty,
                _controller.SortMode == CatalogSortMode.RelevanceOrNewest ? "●" : string.Empty);
            Add(model, sortGroup, "sort-name", "名称", string.Empty, false, true, PickerCommandKind.SetSort,
                ((int)CatalogSortMode.Name).ToString(), true, string.Empty,
                _controller.SortMode == CatalogSortMode.Name ? "●" : string.Empty);
            Add(model, sortGroup, "sort-resolution", "分辨率", string.Empty, false, true, PickerCommandKind.SetSort,
                ((int)CatalogSortMode.Resolution).ToString(), true, string.Empty,
                _controller.SortMode == CatalogSortMode.Resolution ? "●" : string.Empty);
            Add(model, sortGroup, "sort-size", "文件大小", string.Empty, false, true, PickerCommandKind.SetSort,
                ((int)CatalogSortMode.Size).ToString(), true, string.Empty,
                _controller.SortMode == CatalogSortMode.Size ? "●" : string.Empty);

            string filterGroup = "格式筛选";
            Add(model, filterGroup, "filter-all", "全部可导入格式", string.Empty, false, true, PickerCommandKind.SetExtension,
                string.Empty, true, string.Empty,
                string.IsNullOrEmpty(_controller.ExtensionFilter) ? "●" : string.Empty);
            List<PickerExtensionOption> extensions = _controller.GetExtensionMenuOptions();
            for (int i = 0; i < extensions.Count; i++)
            {
                PickerExtensionOption option = extensions[i];
                if (option == null || string.IsNullOrEmpty(option.label) ||
                    (string.IsNullOrEmpty(option.value) && i != 0))
                    continue;
                string optionLabel = option.label + "（" + option.count + "）";
                bool selected = string.IsNullOrEmpty(option.value)
                    ? string.IsNullOrEmpty(_controller.ExtensionFilter)
                    : string.Equals(_controller.ExtensionFilter, option.value, StringComparison.OrdinalIgnoreCase);
                Add(model, filterGroup, "filter-" + (string.IsNullOrEmpty(option.value) ? "all" : option.value),
                    optionLabel, string.Empty, false, true, PickerCommandKind.SetExtension,
                    option.value, true, string.Empty, selected ? "●" : string.Empty);
            }

            string densityGroup = "缩略图";
            for (int i = 0; i < PickerDensityScale.Count; i++)
            {
                Add(model, densityGroup, "density-" + i, PickerDensityScale.MenuLabel(i), string.Empty, false, true,
                    PickerCommandKind.SetDensity, i.ToString(), true, string.Empty,
                    _controller.Density == i ? "●" : string.Empty);
            }
            if (model.context.surface == PickerMenuSurface.Image || model.context.surface == PickerMenuSurface.MaterialProperty)
            {
                AddLocal(model, "素材操作", "locate", "在 Eagle 中定位", string.Empty, false, PickerCommandKind.LocateInEagle,
                    !string.IsNullOrEmpty(model.context.targetItemId) && _controller.IsConnected && !_controller.IsApplying,
                    string.IsNullOrEmpty(model.context.targetItemId) ? "请先选择来源库中的纹理。"
                        : (!_controller.IsConnected ? "EAGLE 当前离线，无法定位。"
                            : "正在完成上一次导入/应用，请稍后再定位。"));
                bool tagsAllowed = CanOpenTagEditor(out string tagBlocked);
                AddLocal(model, "素材操作", "tags", "标签…", "T", false, PickerCommandKind.OpenTagEditor,
                    tagsAllowed, tagBlocked);
                AddLocal(model, "素材操作", "info", "详情与回执…", string.Empty, false, PickerCommandKind.OpenInfo);
            }
        }

        private void AddLocal(
            PickerMenuModel model, string group, string id, string label, string shortcut, bool primary,
            PickerCommandKind command, bool enabled = true, string blocked = "", string argument = "")
        {
            model.items.Add(new PickerMenuItem
            {
                id = id + ":" + model.context.targetItemId + ":" + argument,
                group = group,
                label = label,
                shortcut = shortcut,
                primary = primary,
                enabled = enabled,
                disabledReason = enabled ? string.Empty : (blocked ?? string.Empty),
                command = command,
                argument = argument ?? string.Empty,
                context = model.context
            });
        }

        private static void Add(
            PickerMenuModel model, string group, string id, string label, string shortcut,
            bool primary, bool separatorBefore, PickerCommandKind command, string argument,
            bool enabled, string blocked, string checkedMark = "")
        {
            model.items.Add(new PickerMenuItem
            {
                id = id + ":" + model.context.targetItemId + ":" + argument,
                group = group,
                label = label,
                shortcut = shortcut,
                primary = primary,
                enabled = enabled,
                disabledReason = enabled ? string.Empty : (blocked ?? string.Empty),
                command = command,
                argument = argument ?? string.Empty,
                context = model.context,
                separatorBefore = separatorBefore,
                checkedMark = checkedMark ?? string.Empty
            });
        }

        private PickerMenuContext Capture(PickerMenuSurface surface, string itemId, string folderId)
        {
            TargetSnapshot target = _controller.TargetSnapshot;
            return new PickerMenuContext
            {
                surface = surface,
                libraryKey = _controller.LibraryKey ?? string.Empty,
                selectedItemId = _controller.SelectedItemId ?? string.Empty,
                targetItemId = itemId ?? string.Empty,
                folderId = folderId ?? string.Empty,
                querySignature = _controller.QuerySignature ?? string.Empty,
                targetSessionId = target != null ? target.sessionId ?? string.Empty : string.Empty,
                targetPropertyName = target != null ? target.materialPropertyName ?? string.Empty : string.Empty,
                targetRevision = target != null ? target.revision : 0L
            };
        }

        public bool IsContextCurrent(PickerMenuContext context)
        {
            if (context == null || _controller == null)
                return false;
            if (!string.Equals(_controller.LibraryKey ?? string.Empty, context.libraryKey, StringComparison.Ordinal))
                return false;
            if (!string.Equals(_controller.SelectedItemId ?? string.Empty, context.selectedItemId, StringComparison.Ordinal))
                return false;
            if (!string.Equals(_controller.QuerySignature ?? string.Empty, context.querySignature, StringComparison.Ordinal))
                return false;
            TargetSnapshot target = _controller.TargetSnapshot;
            string sessionId = target != null ? target.sessionId ?? string.Empty : string.Empty;
            string propertyName = target != null ? target.materialPropertyName ?? string.Empty : string.Empty;
            long revision = target != null ? target.revision : 0L;
            if (!string.Equals(sessionId, context.targetSessionId, StringComparison.Ordinal) ||
                !string.Equals(propertyName, context.targetPropertyName, StringComparison.Ordinal) ||
                revision != context.targetRevision)
                return false;
            if (context.surface == PickerMenuSurface.Image || context.surface == PickerMenuSurface.MaterialProperty)
            {
                EagleItem selected = _controller.SelectedItem;
                if (selected == null || !string.Equals(selected.id, context.targetItemId, StringComparison.Ordinal))
                    return false;
                if (!string.Equals(selected.id, context.selectedItemId, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        public async Task<PickerCommandExecution> ExecuteAsync(PickerMenuItem item)
        {
            if (item == null)
                return Execution(PickerCommandResult.Disabled, "菜单项无效。");
            if (!IsContextCurrent(item.context))
                return Execution(PickerCommandResult.StaleContext, "菜单上下文已变化（换库、重绑、选择或结果更新），旧操作未执行。");
            string runningKey = item.command + ":" + item.argument;
            if (_running.Contains(runningKey))
                return Execution(PickerCommandResult.AlreadyRunning, "上一次操作仍在进行，未重复提交。");
            if (!IsEnabledNow(item))
                return Execution(PickerCommandResult.Disabled, string.IsNullOrEmpty(item.disabledReason) ? "当前不可用。" : item.disabledReason);
            _running.Add(runningKey);
            try
            {
                switch (item.command)
                {
                    case PickerCommandKind.Apply:
                        await _controller.ApplySelectedAsync().ConfigureAwait(true);
                        _showNotice?.Invoke(_controller.Notice ?? string.Empty);
                        return Execution(PickerCommandResult.Executed, _controller.Notice ?? string.Empty);
                    case PickerCommandKind.LocateInEagle:
                    {
                        EagleLocateResult located = await _locator.LocateAsync(
                            item.context.libraryKey, item.context.targetItemId, _controller.Preferences.endpoint)
                            .ConfigureAwait(true);
                        PickerCommandExecution result = Execution(PickerCommandResult.Executed, located.message);
                        result.locateOutcome = located.outcome;
                        if (IsContextCurrent(item.context))
                            _showNotice?.Invoke(located.message);
                        return result;
                    }
                    case PickerCommandKind.RefreshCatalog:
                        await _controller.RefreshCatalogAsync().ConfigureAwait(true);
                        return Execution(PickerCommandResult.Executed, _controller.Notice ?? string.Empty);
                    case PickerCommandKind.SetChannel:
                        _controller.SetPreviewChannel((PreviewChannel)ParseInt(item.argument));
                        return Execution(PickerCommandResult.Executed, "预览查看方式已切换。");
                    case PickerCommandKind.SetBackground:
                        _controller.SetPreviewBackground((PreviewBackground)ParseInt(item.argument));
                        return Execution(PickerCommandResult.Executed, "预览背景已切换。");
                    case PickerCommandKind.CycleBackground:
                    {
                        PreviewBackground next = (PreviewBackground)(((int)_controller.PreviewBackground + 1) % 4);
                        _controller.SetPreviewBackground(next);
                        return Execution(PickerCommandResult.Executed, "预览底色已切换。");
                    }
                    case PickerCommandKind.SetSort:
                        _controller.SetSortMode((CatalogSortMode)ParseInt(item.argument));
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.SetExtension:
                        _controller.SetExtensionFilter(item.argument);
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.SetDensity:
                        _controller.SetDensity(ParseInt(item.argument));
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.ToggleFolder:
                        _controller.ToggleFolderExpanded(item.argument);
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.SelectFolder:
                        _controller.SelectFolder(item.argument);
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.ClearFilters:
                        _controller.ClearAllQueryFilters();
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.ClearSearch:
                        _controller.ClearSearch();
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.ResetViewPreferences:
                        _controller.ResetAllViewPreferences();
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    case PickerCommandKind.ReconcileLastOperation:
                        _controller.ReconcileLastOperation();
                        return Execution(PickerCommandResult.Executed, _controller.Notice ?? string.Empty);
                    case PickerCommandKind.OpenPreview:
                    case PickerCommandKind.OpenTagEditor:
                    case PickerCommandKind.OpenInfo:
                    case PickerCommandKind.OpenSearch:
                    case PickerCommandKind.ChooseImportFolder:
                    case PickerCommandKind.CloseMenu:
                        _uiAction?.Invoke(item.command, item.argument);
                        return Execution(PickerCommandResult.Executed, string.Empty);
                    default:
                        return Execution(PickerCommandResult.Disabled, "未识别的命令。");
                }
            }
            finally
            {
                _running.Remove(runningKey);
            }
        }

        private bool IsEnabledNow(PickerMenuItem item)
        {
            switch (item.command)
            {
                case PickerCommandKind.Apply:
                    return _controller.CanApply && item.context.surface != PickerMenuSurface.More;
                case PickerCommandKind.RefreshCatalog:
                    return !_controller.IsCatalogLoading;
                case PickerCommandKind.OpenPreview:
                    return _controller.SelectedItem != null;
                case PickerCommandKind.OpenTagEditor:
                    return CanOpenTagEditor(out string blocked);
                case PickerCommandKind.ReconcileLastOperation:
                    return _controller.LastReceipt != null && _controller.LastReceipt.status == ApplyStatus.NeedsReconcile;
                case PickerCommandKind.ClearSearch:
                    return !string.IsNullOrEmpty(_controller.SearchText);
                default:
                    return item.enabled;
            }
        }

        private static int ParseInt(string text)
        {
            int value;
            return int.TryParse(text, out value) ? value : 0;
        }

        private static PickerCommandExecution Execution(PickerCommandResult result, string message)
        {
            return new PickerCommandExecution { result = result, message = message ?? string.Empty };
        }

        private bool CanOpenTagEditor(out string blocked)
        {
            blocked = string.Empty;
            if (_controller.IsEditingTags)
                return true;
            if (_controller.IsApplying)
            {
                blocked = "正在完成上一次导入/应用，请稍后再编辑标签。";
                return false;
            }
            if (!_controller.IsConnected)
            {
                blocked = "EAGLE 当前离线，标签写入与重读已禁用；请刷新连接。";
                return false;
            }
            if (_controller.SelectedItem == null)
            {
                blocked = "请先选择一张素材。";
                return false;
            }
            return true;
        }
    }
}
