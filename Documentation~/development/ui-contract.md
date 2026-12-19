# EAGLE 纹理工作台 v0.6.0 · UI 视觉系统与集成契约（旧三栏基线）

> **v2.0 重构目标见 [minimal-ui-v2-contract.md](minimal-ui-v2-contract.md)。** 本文件记录 v0.6.0 三栏候选的当前/历史实现；P1/P2 完成前代码仍按本文件运行。v2 已批准的石墨单框、左上目录/左下名称 + 右上无缝图墙/右下底栏、共享菜单及图 4 材质标题同行入口不在本旧契约内，不得把本文件当作 v2 验收依据。P2 实际改动：GridWallView 卡片已改为无缝单缩略图（见 minimal-ui-v2-contract 阶段表），第 6.3 节关于名称/元信息/勾选与 8px 间距为历史结构。

适用：Unity **2022.3** Editor / UI Toolkit（`feature/uitoolkit-workbench` 的 `m2-shell` 静态 UI 资产）。
本契约只描述静态 UXML/USS 以及主代理 C# 需要配合的 class、显隐与动态子件约定；不涉及数据、导入或标签逻辑。

## 0. 交付文件

- `Editor/UI/Uxml/PickerWorkbench.uxml`：完整静态树；仅使用 Unity 内置 `ui:VisualElement` / `ui:Button` / `ui:Label` / `ui:TextField` / `ui:ScrollView`。
- `Editor/UI/Uss/PickerWorkbench.uss`：完整深/浅主题与宽/中/窄响应式规则。
- 本契约：`Documentation~/development/ui-contract.md`。
- 未新增 PNG 图标：全部关键动作均有中文文本，不依赖图标字体或自定义图片。

UXML 第一行子节点已经通过相对路径引用样式表：

```xml
<Style src="../Uss/PickerWorkbench.uss" />
```

## 1. 载入方式（不需要 UI Builder 运行时）

当前 `Editor/UI/Windows/EagleTexturePickerWindow.CreateGUI()` 的加载链是：

```csharp
var documentRoot = new VisualElement { name = "eagle-workbench-document" };
documentRoot.style.flexGrow = 1f;
documentRoot.style.flexShrink = 1f;
layout.CloneTree(documentRoot);
rootVisualElement.Add(documentRoot);
var view = new WorkbenchView(controller, documentRoot); // 内部 Q("workbench-root")
```

`Editor/UI/PickerUiAssets.cs` 通过稳定 GUID 解析布局：

```csharp
WorkbenchUxmlGuid = "e061e0a6006046c1a6800a5f40ec9a01";
WorkbenchUssGuid  = "e061e0a6006046c1a6800a5f40ec9a02";
```

如果改用路径加载（不是当前窗口实现），可使用：

```csharp
const string uxmlPath =
    "Packages/com.yedan.eagle-texture-picker/Editor/UI/Uxml/PickerWorkbench.uxml";

VisualTreeAsset asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
if (asset == null)
    throw new InvalidOperationException("未找到 PickerWorkbench.uxml：" + uxmlPath);

asset.CloneTree(rootVisualElement);
VisualElement root = rootVisualElement.Q<VisualElement>("workbench-root");
```

- 如果本包位于项目内嵌目录或 Windows 本地路径，按实际包位置替换 `uxmlPath`，不要硬编码磁盘绝对路径。
- **GUID 约束**：`PickerUiAssets` 两个常量必须与 `PickerWorkbench.uxml.meta` / `PickerWorkbench.uss.meta` 的 `guid` 一致；`.meta` 由 Unity 导入器生成并随包提交。缺少匹配 `.meta` 或 GUID 被重新生成时，`LoadWorkbenchLayout()` 会返回 null，窗口只显示“资源缺失”提示。`.meta` 不在本静态 UI 资产的写入范围内，由集成侧维护。
- USS 已由 UXML 的 `<Style src="../Uss/PickerWorkbench.uss" />` 引用，正常 `CloneTree` / `Instantiate` 会一并加载；`WorkbenchUssGuid` 仅用于解析资源路径，不需要也不应再手动 `new StyleSheet()` 或依赖 UI Builder 运行时。
- 若使用 `VisualTreeAsset.Instantiate()`，会多一层 `TemplateContainer`；请给 `templateContainer.style.flexGrow = 1f; templateContainer.style.minHeight = 0f;` 后再加入 `rootVisualElement`。
- 根 `workbench-root` 初始 class 是 `workbench theme-dark`，`flex-grow: 1`、宽高 100%，基本铺满 `EditorWindow.rootVisualElement`。

## 2. 根 class：主题、断点与状态

`workbench-root` 的 class 是唯一状态入口；**不要用 `style.display` 覆盖布局显隐**，否则会与 USS 的响应式/覆盖层冲突。

| class | 加在 | 作用与切换方式 |
| --- | --- | --- |
| `workbench` | 根，始终保留 | 基础布局与字体。 |
| `theme-dark` / `theme-light` | 根，二选一 | 切换主题时删一个、加另一个。**不要同时存在**。所有颜色都由 `.theme-dark ...` / `.theme-light ...` 完整复写。 |
| `layout-wide` | 根，三选一 | 宽窗三栏：分类栏 200 + 左分隔条 8 + 自适应网格 + 右分隔条 8 + 检查区 320。 |
| `layout-medium` | 根，三选一 | 中窗：左分类栏收为可开合抽屉；检查区仍固定右侧 320；不显示两条分隔条。 |
| `layout-narrow` | 根，三选一 | 窄窗：仅网格/详情单页 + 底部紧凑应用栏；右检查区在 `details-open` 时占满网格区。 |
| `drawer-open` | 根 | 仅在 `layout-medium` / `layout-narrow` 下生效：将 `category-rail` 变成 284px 左侧覆盖抽屉，并显示 `drawer-scrim`。 |
| `details-open` | 根 | 仅在 `layout-narrow` 下生效：隐藏 `grid-pane`，让 `inspection-rail` 占满 `workspace`，并显示 `narrow-back-button`。 |
| `is-hidden` | 具体元素 | `display: none`。见第 4 节例外表。 |
| `is-selected` | 选项/卡片/行等 | 选中样式。卡片必须由 C# 同时加在 `.texture-card` 上，见第 6 节。 |
| `is-busy` | 按钮/卡片/连接点等 | 忙碌弱化/警示；不要只靠它，C# 仍须禁用不可用交互。 |
| `is-compare` | 对比相关按钮/预览/卡片 | 琥珀色对比态；见第 6 节。 |

### 2.1 断点建议

CSS 不规定窗口像素阈值，由 C# 在 `GeometryChangedEvent` 里按窗口宽度计算并添加**恰好一个** `layout-*` class。当前 `WorkbenchView.ComputeLayout` 的实际阈值：

- `layout-wide`：宽度 ≥ 1180px。
- `layout-medium`：宽度 900–1179px。
- `layout-narrow`：宽度 < 900px。

改阈值只需改 C# 的 `ComputeLayout`；**三个 class 的语义固定**，请勿只改 class 名而期待别的行为。

首次 `GeometryChangedEvent` 之前可以暂时不加 `layout-*`，没有 layout class 时默认等同宽屏基础布局。

### 2.2 状态清理

- 进入 `layout-wide`：移除 `drawer-open`、`details-open`。
- 从 `layout-narrow` 进入 `layout-medium`：移除 `details-open`；`drawer-open` 可按需保留或关闭。
- 回到 `layout-wide` / `layout-medium`：`inspection-rail` 自动恢复为 320px 固定右栏；不要给它加 `is-hidden`。
- 从宽屏拖拽分栏后进入中/窄断点前，**清除 `category-rail` / `inspection-rail` 的内联 `style.width`**（设为 `StyleKeyword.Null`）；否则内联宽度会压过抽屉 284px 或窄窗铺满的 `width: auto`。回到宽屏时再按偏好恢复内联宽度。
- 切换主题、断点或覆盖态后调用 `MarkDirtyRepaint()` 一般不需要；UI Toolkit 会自动刷新。仅需确保 class 列表正确。

## 3. 响应式行为

### 3.1 宽屏 `layout-wide`（或无 layout class）

- `.workspace` 是 `flex-direction: row-reverse` 的横向容器（原因见 8.1），视觉结果：
  `category-rail(200) | left-splitter(8) | grid-pane(flex-grow:1, min-width:0) | right-splitter(8) | inspection-rail(320)`。
- `category-rail`：`width: 200px; flex-shrink: 0; flex-grow: 0`。
- `inspection-rail`：`width: 320px; flex-shrink: 0; flex-grow: 0`。
- 两条 `.splitter` 宽 8px；中间有 2×36px 的把手；hover 或 `.is-dragging` 高亮。仅 C# 负责拖动事件与设置宽度。
- 顶部：品牌块 + 搜索框（主宽）+ 刷新/格式/排序/视图可见；`toolbar-more-button` 初始 `is-hidden`；`category-toggle-button` 隐藏。
- `narrow-apply-bar` 隐藏；`apply-zone` 固定在 `inspection-rail` 底部显示。

### 3.2 中屏 `layout-medium`

- `category-rail` 脱离流并隐藏；`left-splitter`、`right-splitter` 隐藏。
- `grid-pane` 占剩余宽度；`inspection-rail` 仍以 320px 固定停靠右侧。
- `category-toggle-button` 自动显示（`is-hidden` 保留在树里，CSS 用 `.layout-medium .category-toggle-button` 覆盖显示）。
- 加 `drawer-open`：`category-rail` 变为 `position:absolute; left:0; top:0; bottom:0; width:284px`，`drawer-scrim` 覆盖整个 `workspace` 并位于抽屉下方、网格/检查区上方。
- 顶部 `view-button` / `toolbar-more-button` 的折叠由 C# 明确切换（见第 4 节）。

### 3.3 窄屏 `layout-narrow`

- `category-rail`、两条 splitter、`inspection-rail` 隐藏；`grid-pane` 占满 `workspace`。
- `narrow-apply-bar` 自动显示；`apply-zone` 在窄窗隐藏，避免与底部栏重复并给详情留高度。
- `category-toggle-button` 自动显示；`drawer-open` 行为同中屏（284px 抽屉 + 遮罩）。
- 加 `details-open`：
  - `grid-pane` 隐藏；
  - `inspection-rail` 显示并占满 `workspace`（`width:auto; flex-grow:1`）；
  - `narrow-back-button` 自动显示在预览动作行；
  - `preview-stage` 提高到 240px，`inspection-content` 内边距 16px；
  - `apply-zone` 仍隐藏；主操作使用 `narrow-apply-bar`。
- 移除 `details-open` 即返回网格；`narrow-back-button` 自动隐藏。
- `narrow-apply-bar` 初始带 `is-hidden`，但 CSS `.layout-narrow .narrow-apply-bar { display:flex; }` 会覆盖它；因此**不需要也不应**靠删 `is-hidden` 来让它显示。它只在 `layout-narrow` 下显示。
- 顶部品牌副标题隐藏，搜索框最小宽度收窄到 140px；`.top-bar` / `.top-actions` 都允许 `flex-wrap`，极窄时动作会换行而不是溢出。

## 4. 显隐控制表（主代理务必按此实现）

### 4.1 UXML 初始带 `is-hidden`、由布局 CSS 自动显示（保留 class 即可）

| name | 自动显示条件 | 说明 |
| --- | --- | --- |
| `category-toggle-button` | 根含 `layout-medium` 或 `layout-narrow` | 宽屏不显示。 |
| `narrow-back-button` | 根含 `layout-narrow` 且 `details-open` | 返回网格由 C# 移除 `details-open` 实现。 |
| `drawer-scrim` | 根含 `layout-medium`/`layout-narrow` 且 `drawer-open` | 点击遮罩或 Esc 时由 C# 移除 `drawer-open`。 |
| `narrow-apply-bar` | 根含 `layout-narrow` | 中/宽屏不显示。 |

> 这些元素的 `is-hidden` 不需要 C# 移除；即使移除，宽屏基础规则仍会隐藏它们。不要改 USS 的显隐优先级。

### 4.2 完全由 C# 使用 `is-hidden` 控制的元素

| name | 初始 | 何时移除 / 加回 |
| --- | --- | --- |
| `view-button` | 可见 | 窄窗加 `is-hidden`；回到中/宽窗移除（或按第 4.3 节统一处理顶部折叠）。 |
| `toolbar-more-button` | `is-hidden` | 窄窗移除；其他断点加回。 |
| `grid-state-overlay` | `is-hidden` | 加载/空库/错误时移除；有结果且非加载时加回。 |
| `grid-state-secondary-button` | `is-hidden` | 覆盖态需要第二个动作时移除。 |
| `details-notice-label` | `is-hidden` | 有警告/冲突时移除并设置文本；清除时加回。 |
| `receipt-card` | `is-hidden` | 有回执时移除；新选择/清除时加回。 |
| `focus-overlay` | `is-hidden` | 打开大预览时移除；关闭时加回。 |
| `notice-bar-host` | `is-hidden` | 有至少一条提示时移除；全部清空时加回。 |
| `recent-categories-host` | `is-hidden` | 有最近使用项时移除；无内容时加回。 |
| `filter-chip`（`grid-filter-label`） | `is-hidden` | 存在当前筛选条件时移除并写入文本。 |
| `reference-switch-button` | `is-hidden` | 进入“只看固定参考/切回参考”场景时按需移除。 |
| `status-action-button` | `is-hidden` | 需要状态栏快捷动作时移除。 |

### 4.3 顶部动作折叠建议

`view-button` 与 `toolbar-more-button` 的显示由 CSS 以外逻辑（C#）控制，因为 UXML 只设初始态：

- `layout-wide`：`view-button` 可见；`toolbar-more-button` 带 `is-hidden`。
- `layout-medium`：保持 `view-button` 可见、`toolbar-more-button` 隐藏；若实测动作区换行过多，也可同窄窗一样折叠到更多。
- `layout-narrow`：`view-button` 加 `is-hidden`；`toolbar-more-button` 移除 `is-hidden`。

`refresh-button` / `format-button` / `sort-button` 在窄窗仍直接可见；`toolbar-more-button` 的具体菜单内容由 C# 弹出。UXML/USS 不创建弹出菜单。

## 5. UXML name 清单与组织（共 107 个唯一 name）

树中缩进表示父子关系；省略了无 name 的纯布局/装饰节点。完整属性与文本以 UXML 为准。

- `workbench-root` — `VisualElement` · `class="workbench theme-dark"`
  - `top-bar` — `VisualElement` · `class="top-bar"`
    - `category-toggle-button` — `Button` · `class="btn btn-secondary tool-button category-toggle-button is-hidden"`
    - `search-field` — `TextField` · `class="search-field"`
    - `refresh-button` — `Button` · `class="btn btn-secondary tool-button"`
    - `format-button` — `Button` · `class="btn btn-secondary tool-button"`
    - `sort-button` — `Button` · `class="btn btn-secondary tool-button"`
    - `view-button` — `Button` · `class="btn btn-secondary tool-button"`
    - `toolbar-more-button` — `Button` · `class="btn btn-secondary tool-button toolbar-more-button is-hidden"`
  - `workspace` — `VisualElement` · `class="workspace"`
    - `inspection-rail` — `VisualElement` · `class="inspection-rail"`
      - `inspection-scroll` — `ScrollView` · `class="inspection-scroll"`
        - `preview-section` — `VisualElement` · `class="inspection-section preview-section"`
          - `focus-preview-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `pin-reference-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `compare-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `reference-switch-button` — `Button` · `class="btn btn-quiet btn-small is-hidden"`
          - `narrow-back-button` — `Button` · `class="btn btn-quiet btn-small narrow-back-button is-hidden"`
          - `preview-stage` — `VisualElement` · `class="preview-stage"`
            - `preview-placeholder-label` — `Label` · `class="preview-placeholder"`
          - `preview-caption-label` — `Label` · `class="preview-caption-label"`
          - `channel-rgb-button` — `Button` · `class="chip is-selected"`
          - `channel-r-button` — `Button` · `class="chip"`
          - `channel-g-button` — `Button` · `class="chip"`
          - `channel-b-button` — `Button` · `class="chip"`
          - `channel-a-button` — `Button` · `class="chip"`
          - `channel-luma-button` — `Button` · `class="chip"`
          - `background-cycle-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `original-preview-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `fit-preview-button` — `Button` · `class="btn btn-quiet btn-small is-selected"`
          - `preview-note-label` — `Label` · `class="preview-note-label"`
          - `reference-summary-label` — `Label` · `class="reference-summary-label"`
        - `details-section` — `VisualElement` · `class="inspection-section details-section"`
          - `item-name-label` — `Label` · `class="item-name-label"`
          - `item-meta-label` — `Label` · `class="item-meta-label"`
          - `item-folder-label` — `Label` · `class="detail-value"`
          - `item-id-label` — `Label` · `class="detail-value"`
          - `item-annotation-label` — `Label` · `class="item-annotation-label"`
          - `tag-section-host` — `VisualElement` · `class="tag-section-host"`
            - `tag-empty-label` — `Label` · `class="placeholder-note"`
          - `details-notice-label` — `Label` · `class="details-notice-label is-hidden"`
      - `apply-zone` — `VisualElement` · `class="apply-zone"`
        - `target-title-label` — `Label` · `class="target-title-label"`
        - `target-summary-label` — `Label` · `class="target-summary-label"`
        - `target-detail-label` — `Label` · `class="target-detail-label"`
        - `target-objects-foldout-host` — `VisualElement` · `class="target-objects-foldout-host"`
        - `pending-summary-label` — `Label` · `class="pending-summary-label"`
        - `import-folder-button` — `Button` · `class="btn btn-quiet import-folder-button"`
        - `apply-button` — `Button` · `class="btn btn-primary apply-button"`
        - `apply-hint-label` — `Label` · `class="apply-hint-label"`
        - `receipt-card` — `VisualElement` · `class="receipt-card is-hidden"`
          - `receipt-title-label` — `Label` · `class="receipt-title-label"`
          - `receipt-detail-label` — `Label` · `class="receipt-detail-label"`
          - `receipt-path-button` — `Button` · `class="btn btn-quiet btn-small"`
          - `reconcile-button` — `Button` · `class="btn btn-secondary btn-small"`
    - `right-splitter` — `VisualElement` · `class="splitter splitter-right"`
    - `grid-pane` — `VisualElement` · `class="grid-pane"`
      - `grid-header` — `VisualElement` · `class="grid-header"`
        - `breadcrumb-host` — `VisualElement` · `class="breadcrumb-host"`
          - `breadcrumb-placeholder-label` — `Label` · `class="breadcrumb-placeholder"`
        - `grid-summary-label` — `Label` · `class="grid-summary-label"`
        - `grid-toolbar` — `VisualElement` · `class="grid-toolbar"`
          - `grid-filter-label` — `Label` · `class="filter-chip is-hidden"`
          - `grid-count-label` — `Label` · `class="count-label"`
          - `density-compact-button` — `Button` · `class="segmented-button"`
          - `density-comfortable-button` — `Button` · `class="segmented-button is-selected"`
          - `density-large-button` — `Button` · `class="segmented-button"`
      - `grid-list-host` — `VisualElement` · `class="grid-list-host"`
      - `grid-state-overlay` — `VisualElement` · `class="grid-state-overlay is-hidden"`
        - `grid-state-title` — `Label` · `class="state-title"`
        - `grid-state-detail` — `Label` · `class="state-detail"`
        - `grid-state-primary-button` — `Button` · `class="btn btn-primary"`
        - `grid-state-secondary-button` — `Button` · `class="btn btn-secondary is-hidden"`
      - `grid-footer-label` — `Label` · `class="grid-footer-label"`
    - `left-splitter` — `VisualElement` · `class="splitter splitter-left"`
    - `drawer-scrim` — `VisualElement` · `class="drawer-scrim is-hidden"`
    - `category-rail` — `VisualElement` · `class="category-rail"`
      - `recent-categories-host` — `VisualElement` · `class="recent-categories-host is-hidden"`
      - `category-scroll` — `ScrollView` · `class="category-scroll"`
        - `category-tree-host` — `VisualElement` · `class="category-tree-host"`
  - `narrow-apply-bar` — `VisualElement` · `class="narrow-apply-bar is-hidden"`
    - `compact-target-label` — `Label` · `class="compact-target-label"`
    - `compact-pending-label` — `Label` · `class="compact-pending-label"`
    - `import-folder-compact-button` — `Button` · `class="btn btn-secondary import-folder-compact-button"`
    - `compact-apply-button` — `Button` · `class="btn btn-primary compact-apply-button"`
  - `status-bar` — `VisualElement` · `class="status-bar"`
    - `connection-dot` — `VisualElement` · `class="connection-dot"`
    - `connection-label` — `Label` · `class="connection-label"`
    - `library-label` — `Label` · `class="library-label"`
    - `status-message-label` — `Label` · `class="status-message-label"`
    - `thumbnail-progress-label` — `Label` · `class="thumbnail-progress-label"`
    - `status-action-button` — `Button` · `class="btn btn-quiet btn-small status-action-button is-hidden"`
  - `focus-overlay` — `VisualElement` · `class="focus-overlay is-hidden"`
    - `focus-overlay-header` — `VisualElement` · `class="focus-overlay-header"`
      - `focus-title-label` — `Label` · `class="focus-title-label"`
      - `focus-channel-host` — `VisualElement` · `class="focus-channel-host"`
        - `focus-channel-rgb-button` — `Button` · `class="chip is-selected"`
        - `focus-channel-r-button` — `Button` · `class="chip"`
        - `focus-channel-g-button` — `Button` · `class="chip"`
        - `focus-channel-b-button` — `Button` · `class="chip"`
        - `focus-channel-a-button` — `Button` · `class="chip"`
        - `focus-channel-luma-button` — `Button` · `class="chip"`
      - `focus-close-button` — `Button` · `class="btn btn-secondary focus-close-button"`
    - `focus-preview-body` — `VisualElement` · `class="focus-preview-body"`
      - `focus-placeholder-label` — `Label` · `class="preview-placeholder"`
    - `focus-caption-label` — `Label` · `class="focus-caption-label"`
  - `notice-bar-host` — `VisualElement` · `class="notice-bar-host is-hidden"`

所有 name 都是唯一的。`grid-body`、`caption-row`、`channel-row`、`preview-options-row`、`section-divider`、`grid-footer`、`density-group` 等仅作为无 name 的布局/装饰容器，不应当作动态查询 key。

补充层级：`grid-list-host` 与 `grid-state-overlay` 位于无 name 的 `.grid-body` 内（是兄弟），`grid-footer` 是 `.grid-pane` 的直接子节点。因此覆盖态只遮住列表内容区，不盖 `grid-header` / `grid-footer`。`inspection-rail` 内则是 `inspection-scroll` 与 `apply-zone` 两个直接子节点，固定应用区不随滚动移动。

## 6. 动态子件 class 约定

主代理可在运行时创建以下元素；USS 已为这些 class 提供完整深浅色与状态规则。

### 6.1 类别树（写入 `category-tree-host`）

```text
Button 或 focusable VisualElement  class="category-row [category-row-depth-1|2|3] [is-selected] [is-busy]"
  Label  class="category-row-caret"   ← 例如 "▸" / "▾" / "·"
  Label  class="category-row-label"   ← 目录名，flex-grow:1 并省略号
  Label  class="category-row-count"   ← 右侧计数
```

- 选中行加 `is-selected`：显示左侧 2px 蓝条、选中背景与高亮文字；选中时同步移除其他行的 `is-selected`。
- 行高最小 28px。缩进用 `.category-row-depth-1/2/3` 或在 `style.paddingLeft` 设置；默认深度 0 无额外缩进。
- 若用 `Button`，可直接 `button.text` 不拆分三标签；此时中文文本仍左对齐。拆成子标签可独立设置计数与箭头样式。
- `category-row` 本身是 focusable 时 `:focus` 有 2px 焦点边框；若用 `VisualElement` 请设 `focusable = true`。
- 初始占位是整个 `category-tree-host` 里的 `.placeholder-note`；填充前清空它即可。
- 最近使用：`recent-categories-host` 初始 `is-hidden`；`WorkbenchView.BuildRecentCategories` 会在其中放入 `.mini-label`（“最近使用”）和一个横向换行容器，按钮用 `.btn.btn-quiet.btn-small`。USS 已让宿主纵向排列、内部按钮成为 24px 圆角 chip（带 4px 间距）。有内容移除宿主 `is-hidden`，无内容加回。

### 6.2 面包屑（写入 `breadcrumb-host`）

- 清空 `breadcrumb-placeholder-label` 后添加若干 `Button`，class 为 `breadcrumb-button`，当前段可加 `is-selected`。
- 按钮为 24px 高、透明底；hover/选中态已定义。`WorkbenchView.BuildBreadcrumb` 在段间添加 `Label.breadcrumb-separator`（文本 `›`）；该 class 已定义尺寸与深浅色，不要写行内颜色。
- 若全程只有 `全部素材`，保留静态占位标签即可，不必重建。

### 6.3 缩略图卡片（GridWallView 卡片行 / 可选 ListView）

推荐结构（class 不要改名）：

```text
VisualElement  class="texture-card [is-selected] [is-busy] [is-compare]"  focusable="true"
  VisualElement  class="texture-card-thumb"
    Image / VisualElement  class="texture-card-image"     ← 有图时添加
  Label  class="texture-card-placeholder"               ← 无图/解码前；有图时设 display:none 或移除
  Label  class="texture-card-check"  text="✓ 已选"        ← 放在 card 直接子级、thumb 之后
  Label  class="texture-card-name"
  Label  class="texture-card-meta"
```

- **选中不要只改颜色**：给卡片加 `is-selected` 后，USS 同时提供 2px `#60a5fa`/`#2563eb` 边框、选中底色，并显示 `.texture-card-check` 勾选徽标（默认 `display:none`，由 `.texture-card.is-selected .texture-card-check { display:flex; }` 打开）。C# 不要手动改 `texture-card-check.style.display`。
- `texture-card-check` 是相对 `.texture-card` 的右上角绝对定位，必须在视觉树中位于 `.texture-card-thumb` 之后，才能绘制在图片之上。
- `.texture-card` **不参与 flex 伸缩**（`flex-grow:0; flex-shrink:0`），带 8px 内边距、1px 边框（选中 2px）。当前 `GridWallView` 按 `thumbSize + 54px` 行高、`cellWidth` 卡宽写入内联宽高，行容器 `.grid-row` 按列排布；USS 不抢设卡片宽高。若之后换回 ListView，也请由 C# 显式给卡片宽高，并把列间距放进卡片 `marginRight`。
- `GridWallView` 向 `grid-list-host` 插入 `.eagle-grid-scroll`（纵向虚拟滚动墙）→ `#eagle-grid-rows-canvas` → 行 `.grid-row` → `.texture-card`。USS 已经为 `.eagle-grid-scroll` 透明无边框、`.grid-row` 横向排列以及卡片 `.has-error`（预览失败时占位文字/缩略图描边转危险色）提供样式；C# 无需额外 class。
- 忙碌：给 `.texture-card` 加 `is-busy`，缩略图区透明度降到 0.55；仍可保留名称/占位。完成或失败后移除 `is-busy`。
- 对比：给 `.texture-card` 加 `is-compare`，显示 2px 琥珀边框；不要与 `is-selected` 混为一个 class（可同时加，选中蓝边优先由规则顺序处理）。
- 图像填充：给动态 `Image` 或承载它的元素加 `.texture-card-image`，并设置 `scaleMode = ScaleMode.ScaleToFit`（C# 负责）；缩略图宿主已有 `overflow:hidden` 与圆角。

### 6.4 预览区与同窗大预览

- 主预览：`preview-stage` 是相对定位的 176px 高（窄窗详情 240px）容器。添加真实图像/覆盖层时，把动态子件直接加到 `preview-stage`；填充后**隐藏或移除** `preview-placeholder-label`。可给图像加 `.preview-image`，它自动填满可用区域。
- 对比态：给 `preview-stage` 加 `is-compare` 显示 2px 琥珀边框。给 `compare-button` 或 `pin-reference-button` 加 `is-compare` 可显示琥珀色激活样式；给 `preview-stage`/`texture-card` 加同 class 可同步高亮。
- 通道与缩放按钮：`channel-rgb-button`、`channel-r-button`、`channel-g-button`、`channel-b-button`、`channel-a-button`、`channel-luma-button` 是 `.chip`，用 `is-selected` 标出当前通道；初始选中 `channel-rgb-button`。`fit-preview-button` 初始带 `is-selected`，切到 `original-preview-button` 时互换即可（`btn.is-selected` 样式已定义）。
- 大预览：移除 `focus-overlay` 的 `is-hidden` 打开；在同窗绝对铺满根元素。`focus-channel-host` 内已有 `focus-channel-rgb-button`、`focus-channel-r-button`、`focus-channel-g-button`、`focus-channel-b-button`、`focus-channel-a-button`、`focus-channel-luma-button`，与主通道按钮同步 `is-selected` 即可；也可以直接使用这些文本按钮。
- `focus-preview-body` 填充后隐藏/移除 `focus-placeholder-label`。`PreviewPanelView` 会在每个 pane 内依次放标题（复用 `.preview-caption-label`，但作为 pane 直接子级时被 CSS 固定为不增长的单行标题栏）、图像或原图 ScrollView、错误/加载占位。建议双栏结构：

```text
VisualElement  class="focus-preview-pane [is-reference]"
  Label  class="preview-caption-label"   ← pane 内标题；CSS 覆盖其 flex-grow 为 0
  Image  class="preview-image"
  Label  class="preview-placeholder"      ← 无图/错误状态
```

  单栏时只放一个 pane（或直接把带 `.preview-image` 的 Image 放入 `focus-preview-body`）。`.focus-preview-pane` 等分宽度、有 1px 边框与圆角；`is-reference` 用琥珀边框区分固定参考。直接放在 `.focus-preview-body` 下的单个 `.preview-image` 也会自动填满可用区域。
- `focus-overlay-header` 是标题/通道/关闭按钮行，`focus-caption-label` 在底部；`focus-close-button` 文本“关闭  Esc”。`focus-caption-label` 用 `white-space: normal` 支持 C# 写入的多行说明（每栏题注 + Esc 提示），不要改回单行省略。`focus-header-actions > .btn` 自带 6px 左间距，`PreviewPanelView` 动态插入的 `.focus-switch-button` 无需额外样式。Esc 键逻辑由 C# 注册。

### 6.5 详情、标签与提示

- `item-name-label`、`item-meta-label`、`item-folder-label`、`item-id-label`、`item-annotation-label` 直接设置 `.text`；所有标签默认 `white-space: normal`，允许换行，不需要额外清空。
- `tag-section-host` 是纵向铺满容器的宿主（`TagEditorPanel` 会先 `Clear()`，再放入显示态/编辑态的纵向面板；面板内部用 `flex-direction:row; flex-wrap:wrap` 的容器排标签）。若自行直接向宿主加多个标签，请像 `TagEditorPanel` 一样先套一层横向换行容器；单个 chips 的结构：

```text
VisualElement class="tag-chip"
  Label   class="tag-chip-label"
  Button  class="tag-chip-remove"  text="×"  tooltip="移除标签"
```

  若清空所有标签，可重新添加 `<Label name="tag-empty-label" class="placeholder-note" text="暂无标签" />` 或自己的空提示。`.tag-chip-remove` 已具备焦点边框。标签编辑输入框 `name="eagle-tag-input"` 已由 `#eagle-tag-input` 规则纳入与 `.tag-input` 相同的 28px 边框/主题样式，无需再补 class。
- `details-notice-label`：一般提示为琥珀色，冲突/错误加 `is-danger` 变为红色；显示时移除 `is-hidden`。它位于详情区底部，可随 `inspection-scroll` 滚动。

### 6.6 目标对象折叠区（`target-objects-foldout-host`）

当前 `WorkbenchView.RefreshTargetObjects` 放入一个 Unity `Foldout`，加 `.target-objects-foldout` class；它的每个对象名是 `Label.target-object-row`：

```text
Foldout class="target-objects-foldout"
  Label class="target-object-row"     ← 对象/材质名
```

USS 已定义 `.target-objects-foldout` 的 Toggle/内容边距与文本颜色，以及 `.target-object-row` 的 1px 边框、内边距、hover 底色（当前实现把该 class 放在 Label 上，因此不依赖内部子标签）。宿主为空时高度为 0，初始不隐藏。自定义行时也可以继续用 `.target-object-label` / `.target-object-meta`。

`apply-zone` 固定不滚动；目标对象很多时请折叠或汇总为少量行，避免把上方 `inspection-scroll` 的可视高度压到 0。

### 6.7 全局提示条（`notice-bar-host`）

容器初始 `is-hidden`；动态添加一条或多条 `.notice-bar`，然后移除容器的 `is-hidden`；清空时加回。

```text
VisualElement class="notice-bar [is-info|is-success|is-warning|is-danger]"   ← 默认 is-info
  Label  class="notice-bar-icon"                       ← 可选，如 "i" / "✓" / "!" / "×"
  Label  class="notice-bar-text"                       ← flex-grow:1，可换行
  Button class="btn btn-quiet btn-small notice-bar-action-button"   ← 可选动作
  Button class="btn btn-quiet btn-small notice-bar-close-button"    ← 可选关闭
```

- 已有底色/描边/左侧 3px 色条与文字色；`.notice-bar-action-button`、`.notice-bar-close-button` 本身不带主题色，**必须**同时带 `btn btn-quiet btn-small`（或其他 `.btn-*` 组合）。
- 宿主绝对定位在底部 `bottom:38px`、左右 16px，位于状态栏上方；因它在 UXML 末尾，也会绘制在 `focus-overlay` 之上。若大预览打开时不想显示提示，由 C# 控制宿主 `is-hidden` 或延后添加。
- 窄窗下提示条会叠在 `narrow-apply-bar` 上方；可接受则无需特殊处理，否则 C# 调整宿主 `style.bottom`。

### 6.8 状态点、分栏拖动与其他状态

- `connection-dot` 默认灰；按连接状态加一个 class：`is-connected`（绿）、`is-warning`（琥珀）、`is-error`（红）、`is-busy`（琥珀，连接中）。同时更新 `connection-label` 文本。
- 分栏：对 `left-splitter` / `right-splitter` 注册鼠标按下/移动/抬起；拖动中加 `is-dragging` 以高亮把手，结束时移除。宽度写到相邻 rail 的 `style.width`（最小/最大值由 C# 限制）。注意 `.splitter` 使用 `cursor: resize-horizontal`。离开宽屏时移除 `is-dragging` 并清掉内联宽度（见 2.2）。
- 按钮忙碌：给被点的按钮加 `is-busy` 降低不透明度；不可点击请同时 `SetEnabled(false)`，`btn:disabled` 和 `btn-primary:disabled` 已有独立弱化样式，不要仅靠颜色表示可操作。
- 键盘焦点：`:focus` 在按钮、通道 chip、密度分段、类别行、卡片、面包屑按钮、最近使用 chip、标签移除按钮、搜索输入上都有 2px 焦点边框。**Unity 2022.3 的 USS 没有 CSS `outline` 属性**（官方 2022.3 属性表不含 outline），因此这里用 2px border + 独立焦点色实现等价且可见的焦点轮廓（深色 `#93c5fd`，浅色 `#1d4ed8`；主按钮有更亮/更深覆盖）。不要另加 `outline:`，否则会得到未识别属性警告并失效。
- `search-field`：在 2022.3 的 `ITextEdition` 上没有公开的 `placeholder` 属性，所以搜索区使用静态“搜索”前缀 + `tooltip`，没有依赖 placeholder。C# 直接读写 `search-field.value` 并注册 `ChangeEvent<string>`；`search-shell` 已包含输入框与 `Ctrl F` 提示。提示文本可改，但不需要增设 placeholder。
- `status-action-button`、`receipt-path-button`、`reconcile-button` 等是普通 `.btn`，事件全部由 C# 绑定。
- `receipt-card` 默认是“成功/已回执”绿色态；USS 另备 `.receipt-card.is-danger`（危险底色/边框/标题色）。`ApplyStatus.Failed`、`Canceled`、`NeedsReconcile` 等非成功态可由 C# 加该 class；当前 `WorkbenchView.RefreshReceipt` 尚未切换，不影响布局。
- `grid-filter-label`（`.filter-chip`）最大宽度 280px，超长筛选串自动省略，不会把工具栏的密度按钮挤到下一行（文本完整值可放 tooltip）。
- 所有 UXML 静态文字都是 C# 可覆盖的默认文案；不要依赖这些文本做业务判断，用 name/class。

## 7. 视觉 token 摘要（完整定义在 USS 的 `.theme-dark` / `.theme-light` 两段）

| 角色 | 深色 `theme-dark` | 浅色 `theme-light` |
| --- | --- | --- |
| 画布 / 根背景 | `#202225` | `#eef1f5` |
| 顶栏 | `#25282d` | `#ffffff` |
| 侧栏面板 | `#282b30` | `#fbfcfe` |
| 卡片 / 次表面 | `#30343b` | `#ffffff` |
| 主文字 | `#e8eaed` | `#1f2933` |
| 弱文字 | `#9aa1ad` / `#8f99a8` | `#69768a` / `#5f6c7f` |
| 描边 | `#363c45` / `#414955` | `#d7dee8` / `#cbd5e1` |
| 强调色 | `#3b82f6` | `#2563eb` |
| 成功 | `#46c28b`（底 `#20362c`） | `#1b8a5f`（底 `#e9f7f0`） |
| 警告 / 对比 | `#efb45e`（底 `#3d3020`） | `#bd7a16`（底 `#fff3df`） |
| 危险 | `#ef7a82`（底 `#45262c`） | `#c43e4f`（底 `#fdebed`） |
| 键盘焦点边框 | `#93c5fd` | `#1d4ed8` |
| 选中卡片边框 | `#60a5fa`（2px） | `#2563eb`（2px） |
| 抽屉遮罩 | `rgba(6,8,11,0.72)` | `rgba(15,23,42,0.40)` |
| 大预览遮罩 | `rgba(8,10,13,0.90)` | `rgba(15,23,42,0.52)` |

- 字体：全程继承 Unity Editor 默认字体，没有 `-unity-font` / `-unity-font-definition` 路径，不硬编码系统字体。
- 尺寸：顶栏按钮 32px、普通按钮 30px、小按钮 26px、密度分段 24px、通道 chip 26px、搜索框 32px；主应用按钮 36px；正文 12–13px，标题 13–16px；间距使用 4/8/12/16/24px 体系。
- 动效：按钮/行/卡片 100ms 的颜色/透明度过渡，无布局动画、无花哨渐变或位移动画。
- 选中与状态不使用单一颜色编码：卡片有 2px 边框 + 勾选徽标；类别行有左侧 2px 条 + 背景；主按钮同时有填充/边框/粗体；警告/成功/危险有底色、描边、左侧条及文字色共同区分。

## 8. Unity 2022.3 兼容性与实现注意

### 8.1 DOM 顺序与覆盖层绘制（重要）

UI Toolkit 2022.3 没有 CSS `z-index`，绘制顺序由树顺序决定。为让抽屉和遮罩不使用 `BringToFront()` 也能盖住网格/检查区，`workspace` 的 DOM 子节点顺序是：

```text
inspection-rail → right-splitter → grid-pane → left-splitter → drawer-scrim → category-rail
```

CSS 用 `.workspace { flex-direction: row-reverse; }` 得到视觉上的 `category-rail | left-splitter | grid-pane | right-splitter | inspection-rail`。`drawer-scrim` 与 `category-rail` 在树中位于所有工作区面板之后，所以遮罩压在网格/检查区上，抽屉又压在遮罩上；同时 `workspace { overflow:hidden; position:relative }` 限制覆盖范围。

- 请按 `name` 查询元素；不要依赖 `Children()`/DOM 顺序来推断左右或业务顺序。
- `drawer-scrim` 不是 `workbench-root` 的直接子节点，而是 `workspace` 的直接子节点（覆盖整个工作区，不盖顶栏/状态栏）。
- 如果 C# 自行 `Clear()` 或重建 `workspace`，上述绘制层会丢失；不要重建 `workspace`。

### 8.2 不支持或已主动规避的 CSS

- 没有 `var()`、CSS 自定义变量、`gap`、`grid`、`calc()`、`:has()`、`:is()`、媒体查询 `@media`、`outline`、`z-index`、`box-shadow`、`!important`、伪元素或字符串字体路径。
- 全部声明属性已按 Unity 2022.3 `USS properties reference` 白名单核对；没有使用 2023+/Unity 6 才有的布局属性。
- 若在 Unity 里需要补充样式，请沿用 class 选择器和本文件主题结构，不要加入上述不支持语法。

### 8.3 GridWallView 与滚动

- `grid-list-host` 是空的 flex-grow 宿主，无内边距；当前 `GridWallView` 添加 `.eagle-grid-scroll`（`ScrollView`）并让它填满。虚拟滚动墙的 `#eagle-grid-rows-canvas` 由 C# 设宽高与 `marginLeft:10px`，行 `.grid-row` 绝对定位排布；USS 不写死卡片/行尺寸，只负责颜色、hover、选中 2px 边框与焦点环。
- `category-scroll` 与 `inspection-scroll` 是垂直 ScrollView（UXML 中 `horizontal-scroller-visibility="Hidden"`、`vertical-scroller-visibility="Auto"`）。`inspection-scroll` 含 `inspection-content` 包裹层，以提供有限宽度让长文本换行；不要直接往 ScrollView 内容容器塞无界宽 Label。
- `apply-zone` 是 `inspection-rail` 的兄弟节点，不在 `inspection-scroll` 内，因此永远固定；窄窗整块隐藏。
- 滚动条 thumb 已按主题着色；GridWallView 的 ScrollView（以及未来可选的 ListView）都会继承 `.unity-scroller__thumb` 主题规则。

### 8.4 已知限制（有意留给 C#）

- 无 `focus-overlay` 的键盘/焦点陷阱逻辑、无 Esc/Enter/Space/方向键处理；这些全由 C# 完成。
- 无 tooltip 弹出菜单、无格式/排序下拉内容、无 `toolbar-more-button` 的更多菜单；UXML 只提供稳定锚点。
- 无图标 PNG；`toolbar-more-button` 的“更多”菜单和折叠项名称由 C# 决定。
- 窄窗隐藏 `apply-zone`，所以 `receipt-card` 在窄窗不会就地显示；窄窗请用 `notice-bar-host` 或底部栏标签反馈结果，待回到宽/中窗再展示回执卡片。
- 分栏拖动范围、最小/最大宽度、双击复位均为 C#；USS 只设宽屏默认 200/320、抽屉 284 和分隔条 8px。

## 9. 静态自检记录

- UXML：XML 可解析；仅含内置 UIElements 控件与 `<Style>`；`name` 共 107 个，全部唯一；任务要求的 92 个 name 全部存在，且当前 `Editor/UI/**/*.cs` 里 92 个 `Q`/`Required` 字面量都能在 UXML 中找到。
- USS：553 个规则块、花括号成对；1647 条声明的 53 种属性名全部在 Unity 2022.3 允许清单内；未出现 `var()`、`calc()`、`gap:`、`display:grid`、`:has()`、`:is()`、`outline:`、`z-index:`、`box-shadow:`、`!important` 或 `@media`。
- 已用独立的静态 HTML 近似预览检查深/浅主题、宽屏三栏、中屏抽屉、窄窗网格页与窄窗详情页的布局关系；该预览不是 Unity 运行结果，最终像素以 Unity 2022.3 Editor 为准。
