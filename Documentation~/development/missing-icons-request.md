# 待补图标请求表（Line-Rebuild-01 之后）

> **状态：已补齐（2026-12-21）**。`Bridge-Line-02.zip` 已提供 `Preview`、`Info`、`Sort`、`Density` 4 族（20 张 PNG），均已接入并更新映射。下面保留的是请求时的原表和规格记录，不再是待补清单；详见 [Line-Rebuild-02 图标补充记录](../acceptance/v0.6.0-line-rebuild-02-icons.md)。目前唯一没有 PNG 的 `More` 无调用点，建议复用 `MoreDots`/删除枚举，不请求制图。

日期：2026-12-21

背景：`Bridge-Line-v0.6.0.zip` 提供 22 族 / 110 张 PNG，已全部替换。本表记录当前代码仍需要、但新包没有提供 PNG，或 UI 中仍有图标空位的项目。供其他智能体出图使用。

> 统一规格（沿用现有加载约定）：线性图标，透明背景，深色主题下为白色/原设计色；`EagleIcon_<Kind>.png` 为 base，另给 `EagleIcon_<Kind>_d100.png`、`_d125.png`、`_d150.png`、`_d200.png` 四档物理尺寸。菜单图标显示位为 16×16 逻辑像素，建议 base 64×64，四档 16×16 / 20×20 / 24×24 / 32×32。不要只给一张大图。
>
> 参考风格：`Editor/UI/Icons/EagleIcon_Search_d100.png`、`EagleIcon_Tag_d100.png` 等 Line-Rebuild-01 图标；线条清晰、在 16px 下仍可辨。给新文件时请同时注明来源/许可与 SHA-256。

## 1. 代码已声明、但没有 PNG 的图标族

| 优先级 | 建议文件名（Kind） | 用在哪里 | 需要画什么 / 图标描述 | 规格 | 现在的情况 |
|---|---|---|---|---|---:|---|
| **P0 · 必需** | `EagleIcon_Preview.png` + `_d100/_d125/_d150/_d200.png`（`PickerIconKind.Preview`） | 命令菜单的预览类动作：打开大图预览；切换 RGB / Alpha 预览；切换预览底色；循环切换底色。`PickerMinimalView.MenuIconFor` 的 `OpenPreview / SetChannel / SetBackground / CycleBackground` 分支使用它。 | **预览 / 查看**：可画成线性“眼睛”轮廓加瞳孔，或一个带画框的预览符号。与 Search 的放大镜区分；表达“看效果”而不是搜索或图层。颜色沿用现有浅色线性图标。 | 16×16 逻辑 → base 64×64；d100 16×16；d125 20×20；d150 24×24；d200 32×32 | 没有 PNG；代码仍用旧的 `PickerIcons.BuildRgba` 程序化眼睛轮廓回退，视觉不在新 Line 套内。 |
| 非当前必需 | `EagleIcon_More.png` + 四档（`PickerIconKind.More`） | 无实际调用点；仅 `PickerIconKind` 枚举与 `BuildRgba` 旧回退测试还引用它。 | **更多（三点）**：与现有 `MoreDots`（ellipsis）同义。 | 同 16 逻辑 | **建议不要另画**：直接用 `MoreDots`，删除 `More` 枚举或映射过去即可。 |

## 2. 可选的图标空位：菜单动作没有图标映射（不是坏图，是未配图）

`PickerMinimalView.MenuIconFor` 对下列命令返回 `null`，所以菜单左侧的 16px 图标槽留空。若希望整列都有图标，可请另一个智能体提供：

| 优先级 | 建议文件名（Kind） | 用在哪里 | 需要画什么 / 图标描述 | 规格 | 现在的情况 |
|---|---|---|---|---|---:|---|
| **P1 · 建议** | `EagleIcon_Info.png` + 四档（建议 `PickerIconKind.Info`） | 右键/更多菜单的「详情与回执…」(`PickerCommandKind.OpenInfo`) | **信息 / 详情**：圆圈 `i`、文档带信息点、或带小徽标的资料卡；表达查看当前贴图详情与操作回执，不要用警告三角。 | 16 逻辑 → base64 + d10016/d12520/d15024/d20032 | `MenuIconFor` 未处理 `OpenInfo`，返回 null。 |
| P2 · 可选 | `EagleIcon_Sort.png` + 四档（建议 `PickerIconKind.Sort`） | 布局/更多菜单「排序」子菜单（`SetSort`：相关度/最新、名称、分辨率、文件大小） | **排序**：上/下箭头加横线，或 A→Z 与竖线；与 `Layout`（四宫格）区分。 | 同上 | `MenuIconFor` 未处理 `SetSort`；子菜单父行也没有图标。 |
| P2 · 可选 | `EagleIcon_Density.png` + 四档（建议 `PickerIconKind.Density`） | 「缩略图」子菜单（`SetDensity`，调整缩略图大小） | **缩略图密度**：大小不同的网格方块，或四宫格加放大镜；表达“缩略图尺寸/密度”，不要与排序混淆。 | 同上 | `MenuIconFor` 未处理 `SetDensity`。 |
| P3 · 可复用既有图 | — | 「格式筛选」子菜单（`SetExtension`） | 可直接复用现有 `Filter`（漏斗）或 `ChevronDown`；若要专属可画带扩展名角标的漏斗 `EagleIcon_FormatFilter`。 | 16 逻辑 | 无映射；当前留空。 |
| P3 · 可复用既有图 | — | 「查看此目录」「展开/收起子目录」（`SelectFolder` / `ToggleFolder`） | 直接复用 `FolderOpen` / `FolderClose`（现有两族）；无需新增。 | 16 逻辑 | 无映射；菜单图标槽留空。 |

## 3. 只有文字/字体符号的控件（不算图标缺失，按需决定）

以下控件当前用字体符号或文本，不是 PNG 缺口；如果要求所有控件统一为矢量图标，再由视觉负责人决定是否新增：

| 现有控件 | 当前显示 | 可考虑的新图标（如需） | 描述 |
|---|---|---|---:|---|
| 清空搜索 `v2-toolbar-search-clear` | `×` 文本 | `EagleIcon_Dismiss`（建议） | 细线圆角叉号，12–16px 可读；用于清空输入。 |
| 清空目录筛选 `v2-rail-filter-clear` | `×` 文本 | 可复用 `EagleIcon_Dismiss` | 同上。 |
| 标签移除按钮（TagEditorPanel） | `×` 文本 | 可复用 `EagleIcon_Dismiss` | 移除一枚标签；或继续保留文字叉号。 |
| `v2-preview-close` / `v2-info-close` / `v2-tag-close` | 文本「关闭」 | 可选 `Close` 线性叉号或继续文本 | 弹层/详情关闭；当前文本可读，不算缺失。 |
| 菜单选中态、子菜单箭头、排序方向 | `✓`、`›`、`↑/↓` | 可选 `Check` / `ChevronRight` / `SortAsc` | 现有字体符号可读；若统一 Line 可换图标，需改控件渲染。 |

## 交付约定（给其他智能体）

- 文件名和大小必须匹配 `PickerIcons` 按 `EagleIcon_<Kind>_d<100|125|150|200>.png` 的命名；`base` 也一起提供（被发布包一起分发）。
- 所有 PNG 用透明 RGBA，白色/原色线条，不烧录背景；附来源、许可与 SHA-256。
- 先补 **P0 `Preview`** 即可消除唯一还在使用旧程序化回退的活跃图标族；其余为可选菜单美化。
- 完整数据表：[missing-icons-request.csv](missing-icons-request.csv)。
