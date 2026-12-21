# 变更记录

### 更新当前分支到最新 main / v0.6.1（2026-12-22）

- 用户反馈“当前版本不是最新的”后核对：`feature/uitoolkit-workbench` 此前停在 `v0.6.0`（`c28fa9b`）加一条本机标题栏修复，而 `main` 已到 `v0.6.1`/`7383bda`，领先 14 个提交：包含 Line-Rebuild-01/02 全部新图标（26 族/104 密度）、许可证与发布包说明、更新提醒/关于与帮助/诊断信息、工具栏 16px glyph 对齐等。并行修改的旧标题栏修复未丢失。
- 已将最新 `main` 合并到当前分支并保留 `PickerNativeWindowChrome`：解决 `CHANGELOG.md` 与 `EagleTexturePickerWindow.cs` 的字段冲突（同时保留 `_pendingAboutPanel/_pendingUpdateCheck` 与 Windows 2023 无 caption 字段/生命周期），其他最新文件自动合并；`package.json` 现为 **0.6.1**、`license: MIT`。未强制推送，保留现有提交历史。
- 同步补齐本地接口桩的 `UnityEditor.PackageManager`、`SystemInfo.operatingSystem`、`EditorGUIUtility.systemCopyBuffer`、`Application.isBatchMode`，接口桩 **0 警告 / 0 错误**。
- 真实 Unity 2023.1.20f1c1 全套（含最新图标、更新/About/Help、诊断与旧有 UI/性能/原生标题栏测试）：**120 项 = 106 通过、14 跳过、0 失败**。运行中的 `TA_Work` 已重载新代码：About 面板实际显示 `Eagle Texture Bridge v0.6.1 · UPM 本地文件夹`、`已是最新版本 v0.6.1`；同时保持单行无原生 caption 的标题栏。

### Windows / Unity 2023.1：移除浮动工作台重复的原生标题栏（2026-12-22）

- **根因**：Unity 2023.1 起，Windows 上浮动的普通 EditorWindow 会新增一行 OS 原生标题栏（系统图标、窗口标题、最小化/最大化/关闭），而 Unity 自己的标签条（当前带 BrandE 图标、“Texture Bridge”、标签菜单）仍在其下，形成图1的红框重复标题栏；Unity 2022.3 使用单一深色标题/标签行，没有这行额外原生 caption。这是宿主版本差异，不是插件多画了一个标题控件。
- **修复**：新增 `PickerNativeWindowChrome`（仅 `UNITY_EDITOR_WIN && UNITY_2023_1_OR_NEWER` 有效），只查找**当前 Unity 进程**里标题为 `Texture Bridge` 的 `UnityContainerWndClass` 顶层窗口（即本插件自己的工作台），从其 Win32 样式中仅移除 `WS_CAPTION`，保留 `WS_THICKFRAME` 与 Unity 标签条；不改 Unity 主窗口、其他面板、其他平台，也不在 Unity 2022.3 执行。由 `OnEnable`、`OnFocus` 与 4Hz 编辑器更新维护；若 Unity 在标签拖动/重建后恢复原生样式，自动重新移除。
- **验证**：旧实测窗口样式 `0x16CF0000`（含 `0x00C00000` caption）→ `0x160F0000`，`WS_CAPTION` 已清除、`WS_THICKFRAME` 保留。刷新运行中的 Unity 2023.1.20f1c1 后，实拍工作台仅剩一行 Unity 深色标签栏：BrandE 图标 + `Texture Bridge` + 标签菜单，不再有系统立方图标/Windows 标题栏；与 2022.3 参考风格一致。手动模拟 Unity 把 caption 样式写回，900ms 内自动恢复无 caption 样式；Unity 标签条仍可拖动工作台，边框仍可缩放。新增 `NativeWindowChrome_UsesSingle2022StyleRowWithoutLosingResizableWindowBorder` 纯样式测试；真实 Unity 全套 **109 项 = 95 通过、14 跳过、0 失败**，接口桩0/0。

## 未发版 — 更新提醒、关于与帮助与诊断信息（2026-12-21）

- 关于与帮助最小改版（按 BRB 分析）：标题缩至18px；更新状态/详情/操作精简并保留固定占位，四种状态实测均为440×440；五个帮助入口改为无边框文字行+右箭头（后两项弱化）；诊断信息默认折叠，展开才显示说明与复制诊断；三行支持声明压缩成一行；底部关闭按钮移到弹窗内部右上角24×24 `×`，面板按实际高度居中。操作均保留，无新增功能或上传。验证见 [关于与帮助最小改版验证](Documentation~/acceptance/evidence/v062-about-redesign/verification.txt)。
- 清晰度修复：顶部 `关于与帮助` 不能把原本用于 16px 菜单的 Info 图直接设为 28px Button 背景再 stretch-to-fit（会把 16px 放大成 28px 并明显发虚）。改为 28px 按钮内的原生 16px 图标子元素，仍使用 `PickerIcons.Get(Info, pp)` 的 d100/d125/d150/d200 对应密度；实测按钮 28×28、图标 16×16、纹理 `EagleIcon_Info_d100` 16×16。
- 工具栏尺寸对齐：右侧排列、筛选、搜索三个 28px 旧图标也改为 28×28 点击区内的 16×16 glyph，与帮助图标视觉大小一致；这三个图标改用 `d200` 56px 源图下采样到 16px，避免直接显示 28px 或低清缩小。实测四者按钮均 28×28、glyph 均 16×16，纹理分别为 Layout/Search/Filter d200 56×56 与 Info d100 16×16。
- P0 后续：按用户选择，主仓库已公开，项目自有源代码改为 [MIT License](LICENSE)（`package.json` 同步 `license: MIT`）；AI Canvas Line 图标不适用 MIT，仍按 `Third Party Notices.md`。捐赠入口按选择暂不启用。公开后匿名 Releases API HTTP 200，Unity 更新检查为 `UpToDate / 当前已是最新版本 v0.6.1`；公开前的私有仓库 404 失败路径仍留档。
- 窗口内容区顶部工具栏最右端新增常驻「关于与帮助」入口；仅在确认有兼容的正式新版时显示蓝色更新按钮（`更新 vX.Y.Z`），无更新、检查中、失败时完全隐藏。没有修改 Unity 原生标题栏。
- 关于面板包含当前版本与安装来源、版本检查状态、手动检查、发行说明与下载入口、使用说明、安装迁移、问题反馈、GitHub 仓库、第三方许可、脱敏诊断信息复制和免费使用 / 自愿支持文案。新加 Unity 菜单 `Eagle/关于与帮助…` 与 `Eagle/检查更新…`。
- 更新检查读取公开 GitHub Releases：过滤 draft/prerelease、按 SemVer 比较、要求正式安装包及校验依据、只接受本仓库的 release 链接；24 小时缓存、失败不误报最新。不自动下载或安装；公开前私有仓库实测 HTTP 404 时隐藏更新按钮。
- 实现与验证见 [更新提醒与关于帮助实现记录](Documentation~/development/update-help-implementation.md)；测试见 `Tests/Editor/PickerUpdateAndToolInfoTests.cs`。

## v0.6.1 — 2026-12-21

- 发布 `EagleTextureBridge-0.6.1.tgz`（385,136 bytes，SHA-256 `5dd18e5ae01b8239ec1937e9121070e4556086c9e0073d797527ea693cc48d2b`）：包含全部 26 族 / 130 张图标、104 个密度变体和 `Third Party Notices.md`；已在 Unity 2022.3.62f2c1 隔离新工程中安装通过。详见 [v0.6.1 发行说明](Documentation~/releases/v0.6.1.md) 与 [安装包验收](Documentation~/acceptance/v0.6.1-tarball-release.md)。
- 本版包含下面两条图标替换与补充；`package.json` 版本已从 `0.6.0` 升为 `0.6.1`。`v0.6.0` 的旧图标安装包不再作为当前下载。

### 接入 Line-Rebuild-02，补齐 Preview / Info / Sort / Density（2026-12-21）

- 用户提供 `Bridge-Line-02.zip`（54,042 bytes，SHA-256 `c626d5f6…6e5d4`）；新增 **4 族 / 20 张 PNG** 和 20 个 `.meta`。图标总数现为 **26 族 / 130 张 PNG**。
- `PickerIconKind` 新增 `Info`、`Sort`、`Density`；`MenuIconFor` 现在把 `Preview` 用于预览及“显示通道与背景”，`Info` 用于「详情与回执…」，`Sort` 用于“排序”子菜单及排序项，`Density` 用于“缩略图”子菜单，`Filter` 用于格式筛选。`Preview` 不再使用程序化回退。
- 来源：Preview / Info / Sort 为 AI Canvas Line（各附来源链接）；Density 为项目原创。已把补充包的 credits 追加到 `Third Party Notices.md`，并记录 `Line-02-SHA256SUMS.txt` 41/41 通过、20 PNG 的 RGBA/尺寸/可见像素检查通过。
- `eagle-icon-density-manifest.txt` 更新为 **104** 个密度 PNG 的 SHA-256；`V22DisplayAndMenuTests` 的图标族列表与密度下限更新为 26 族 / 104 个。原 [待补图标请求表](Documentation~/development/missing-icons-request.md) 标记为已补齐。详见 [Line-Rebuild-02 图标补充记录](Documentation~/acceptance/v0.6.0-line-rebuild-02-icons.md)。

### 替换图标为 Line-Rebuild-01，并移除 EAGLE 原版路径图标（2026-12-21）

- 用户提供 `Bridge-Line-v0.6.0.zip`（297,186 bytes，SHA-256 `f1c42fa2…38b68`），已替换 `Editor/UI/Icons/` 全部 **22 族 / 110 张** PNG；全部 110 个 `.meta` 与旧文件逐字节一致（GUID 和导入设置不变）。
- 新来源：**AI Canvas Line 19 族 / 95 张**；项目自绘 3 族 / 15 张（BrandE、LibraryLogo、SidebarUntagged）。旧 EAGLE 原版路径重绘图已全部移除；旧 provenance 标为历史。`PickerIcons.cs` 改为新的来源注释。
- 合规：根目录新增 `Third Party Notices.md`（保留 AI Canvas 的署名；不得单独作为图标集再分发）；README 增加图标与许可说明；新包内容和署名说明已记入 [Line-Rebuild-01 图标替换记录](Documentation~/acceptance/v0.6.0-line-rebuild-01-icons.md) 与 [图标审计 CSV](Documentation~/acceptance/evidence/v060-line-rebuild-01/Line-audit.csv)。
- 验证：新图标 110/110 哈希、宽高与用户审计 CSV 一致，110/110 与旧图标不同；Unity 2022.3 重新导入后 22 个现有 PNG 族按 `EagleIcon_<Kind>_d100` 正常加载；透明像素为 `(0,0,0,0)` 的新格式与旧 “alpha=0 RGB≥100” 断言不同，已把该测试收窄为只检查 alpha≥16 的可见像素不得近黑。
- 缺失：`PickerIconKind.Preview`（仍在菜单使用程序化眼睛回退）与 `PickerIconKind.More`（无调用）没有 PNG；另有 6 个菜单命令无图标映射。待第三方补图清单见 [missing-icons-request.md](Documentation~/development/missing-icons-request.md)。

### 统一发布页的中文特效工作流用语（2026-12-21 文案修订）

- 用户反馈“试贴”等说法不符合日常 Unity 特效工作语境。经 BRB/ChatGPT 审阅，确认原稿混用了开发术语、宣传口语与制作习惯用语，整体改为更自然的中文产品说明，不以堆术语代替准确表达。
- 对外功能名由“试贴 / 先试贴”改为“场景实时预览 / 预览场景效果”；“挑”改为“浏览 / 选用”，“纹理”在资产说明中改称“贴图”，“材质通道 / 纹理字段”改为“贴图槽位 / 组件贴图属性”，“图墙 / 大预览”改为“缩略图区域 / 大图预览”，“贴图引用”改为“贴图设置”。
- 保留真实 UI 文案“导入并应用”“导入并选中”“大图预览”“纹理通道”和菜单名“Eagle → 纹理选择器”；将 `MaterialPropertyBlock` 等实现词留在技术验收文档。同步更新 README、GitHub Release 正文与 GitHub About；未改动已发布 `.tgz` 的字节和 `v0.6.0` 标签。

### 发布首个下载安装包 EagleTextureBridge-0.6.0.tgz（2026-12-21）

- 从 v0.6.0 代码制作干净的 UPM tarball：只包含 `package.json`、`Editor/`、`Runtime/` 及对应 `.meta`，共 **340 个文件**、1,630,699 bytes（压缩前），不包含 `Tests/`、`Tools~/`、`Documentation~/`、`Documents/`、截图或 `.git/`。
- 发布产物：`EagleTextureBridge-0.6.0.tgz`，**307,498 bytes**，SHA-256 `8a5eeb16bafff18b7cce93b77a45f24dec54af73b3799598aa8931ea5112afd5`；附 `SHA256SUMS.txt`。
- 在全新 Unity **2022.3.62f2c1** 空工程中通过 `.tgz` 参考实际安装：`packages-lock.json` 为 `local-tarball`，`PackageInfo.source=LocalTarball`、version=0.6.0，Editor/Annotations 程序集加载，`Eagle/纹理选择器` 菜单创建 1 个窗口实例，退出码 0、0 个编译错误/警告。详见[安装包验收](Documentation~/acceptance/v0.6.0-tarball-release.md)。
- 本机未安装 Unity 2023.1.20f1c1，未重复做 `.tgz` 的 2023.1 安装复验；2023.1 的 v0.6.0 验收仍为同一源码的本地 UPM 目录验证。README 顶部与安装区已换成实际 Release 下载链接与 SHA-256。
- GitHub Release 已发布（非 draft / 非 prerelease）：<https://github.com/yedan1122/unity-eagle-texture-picker/releases/tag/v0.6.0>。发布后重新下载附件核对 SHA-256，下载文件、本地包与 GitHub asset digest 三者一致。

### GitHub 首页改为面向普通用户的发布页（2026-12-21）

- README 从约 1.2 万字的开发验收档案，重写为面向 Unity 美术、特效与 TA 的大白话首页：首屏说明用途、适用环境、下载与安装路径，只保留普通用户会问的功能、使用步骤、常用按键、限制与反馈入口。
- 旧状态冲突与实现细节移出首页：`交付状态（必读）`、测试数量、V2.3/V2.4 实施记录、旧布局契约、固定参考、`没有 PNG 图标`、`v0.7 不包含实际材质预览` 等不再出现在 README；保留在验收与开发文档。
- 同步修正安装文档中“当前未完成 Unity 实机验收 / 2022.3 尚未实测”的旧表述；技术资料与验收记录继续从 README 底部链接。

### v0.6.0 正式基线：双版本验收确认并合并 `main`（2026-12-21）

- 用户确认 Unity 2022.3 与 2023.1 验收通过；将 `feature/uitoolkit-workbench` 合并到 `main` 作为后续基线，创建 `v0.6.0` 标签。
- Unity 2022.3.62f2c1 实机 GUI 主流程通过：`Particle` 搜索 7,709→780；选择 `Particle_Blood04`（`MGLN1FH13F2OU`, 128×128 PNG）；Fit 与 Alpha 预览；`_DetailMap`/`_BaseMap` 通道切换；点击 `apply-button` 得到 `Completed`、`applied=1/1`、新导入文件并写入克隆 Material；Undo 恢复原 `Trail_0004_tzj_c.png`；再次应用得到 `wasAlreadyImported=true` 的“已复用并应用”，再次 Undo 恢复；清空搜索回 7,709。全程 warning/error=0。
- 2022.3 验收期间另修复并验证 `ITextEdition.placeholder` API 的编译保护（`8a2e9fa`）与 Material Inspector 标题栏原生 `HeaderItemDelegate` E 图标（`e290261`，旧 `EAGLE 贴图` 文字行隐藏）；随后解决 UPM 安装位置、默认 `Packages` 显示与标题栏图标样式。
- 详细记录：[v0.6.0 Unity 2022.3 GUI 主流程验收](Documentation~/acceptance/v0.6.0-2022.3-gui-main-flow.md)。测试用克隆材质、导入目录、workspace 均已清理/恢复；未写 EAGLE 标签。

### [PERF] 材质通道轮询与重 Size 排序优化（2026-12-21）

- **4 Hz 材质指纹轮询**：旧路径在每次 `ComputeFingerprint` 中构建完整候选并为每个槽位执行 `FindObjectsByType<Renderer>` 统计使用情况；现按 Shader 实例缓存槽位描述，仅实时读取贴图引用/名称/尺寸，跳过与指纹变化无关的候选/渲染器扫描。真实 Unity、64渲染器/1材质、三对交替批次：单次中位 **0.6916→0.0053 ms（-99.23%，约130倍）**，p95 **2.2263→0.0102 ms（-99.54%）**；按4Hz折算空闲主线程占比估计0.277%→0.0021%。赋图/清除/Undo/Shader切换与切回测试通过，指纹长度331保持一致。
- **目录查询重 Size 排序**：先按 Size 主键分组，≤32条并列组直接文化比较（无排序键），更大组仅对并列段生成 SortKey；`SizeSortRecord` 改 struct。真实 Unity 探针三对交替批次：中位 10k **34.329→27.587 ms（-19.6%）**、40k **152.626→142.492 ms（-6.6%）**、100k **397.506→365.640 ms（-8.0%）**；p95分别 -17.5%/-4.8%/-2.8%。所有并列组直接比较的X2候选在100k退化至586ms已拒绝；最终版无跨查询常驻缓存、查询后快照内存增量与基线同量级，短/大并列组跨en-US/tr-TR顺序回归新增并通过。
- **验证**：真实 Unity 2023.1.20f1c1 全量 **108项=94通过、14跳过、0失败**；接口桩0警告/0错误；新增 `UnityInteractionPerformanceTests` opt-in 轮询探针并更新性能报告/原始批次证据。绝对规模下100k重Size p95仍约441ms、真实10万UI帧/IO/GPU未覆盖；详见 `Documentation~/acceptance/v2.4-performance-review.md`。

### 清除材质标题栏 BrandE 图标残留底框（2026-12-21）

- 用户截图显示 E 图标下方仍有一条深色底框/斜面。检查：上一轮只清了 `GUIStyle` 的 normal/hover/active/focused 背景，`EnsureStyle` 仍从 `EditorStyles.miniButton` 复制了 `onNormal/onHover/onActive/onFocused` 状态；按钮在启用/按下/焦点等 on 状态下仍会绘制 miniButton 的灰色底框。
- `EnsureStyle` 改为从**空白 `new GUIStyle()`** 开始，仅设居中/裁剪/不换行，显式清空 `normal/hover/active/focused` 与 `onNormal/onHover/onActive/onFocused` 全部八个背景；不再复制 miniButton 的边框、渐变或按底图。透明按钮只处理命中，图标仍由 `DrawHeaderItem` 以 16×16 居中方形绘制。
- 验证：`Version13MaterialEntry_MetadataAndOwnedBrandIconAreResolved` 扩展断言八个按钮状态背景全部为 null；Unity 2023.1.20f1c1 全套 **106 项 = 93 通过、13 跳过、0 失败**，接口桩 0 警告/0 错误。刷新运行中 Unity 后实拍 Material Inspector，E 图标保持 12×12（归一截图尺度）且周围/下方不再出现旧的整条灰色底框。

### 修复分割线高亮引起缩略图名称重排（2026-12-21）

- 用户反馈“高亮时似乎会影响缩略图的名字”：旧高亮在悬停/拖动时把分割线自身 `width` 从 hairline 改成2px，再以 `-0.5px` 左右负 margin 试图抵消；Unity Yoga 布局的像素取整/重排仍会在该样式变化时重新计算图墙可用宽度，导致右缘卡片的文件名重新折行或截断。
- 高亮改为**完全不参与布局的覆盖层**：分割线本体宽高、左右 margin、背景色始终保持原 hairline/0/#313134；构造时给两条分割线各加一个绝对定位、`pickingMode=Ignore`、默认隐藏的子元素 `v2-vdivider-glow` / `v2-inspector-divider-glow`。悬停/拖动仅把覆盖层显示为 2px 亮蓝 `#3297FF` 并向左右各溢出 `(2-hairline)/2`（不改变父级几何），离开则恢复 `DisplayStyle.None`；它不接收指针事件，命中/拖动仍由 `v2-main` 现有状态机负责。
- 验证：`MinimalView_BuildsV2LayoutAndSynchronizesSelectionInfo` 新增断言——高亮左/右分割线时本体 `style.width` 仍等于 hairline、`marginLeft/marginRight` 均0，只有对应绝对覆盖层切到 `Flex` 且 left 为 `(2-hairline)*-0.5`，关闭后两层都回到 `None`。`PickerRailResize_HoverHitAndDragClamps...` 继续通过；Unity 2023.1.20f1c1 全套 **106 项 = 93 通过、13 跳过、0 失败**，接口桩 0 警告/0 错误。运行中 Unity 已刷新加载（窗口已显示改名后的 `Texture Bridge`），真实窗口高亮未在前台鼠标下重新截图取证，但布局不变由代码/测试保证。

### 产品与窗口改名：Eagle Texture Bridge / Texture Bridge（2026-12-21）

- 产品全称改为 **Eagle Texture Bridge**：Unity 包清单 `package.json.displayName`、根 README 标题、旧版品牌标题、资源缺失提示与日志前缀统一更新；Unity Project 浏览器中包路径实测显示 `Packages > Eagle Texture Bridge > Documents`。
- 窗口标题改为 **Texture Bridge**：`EagleTexturePickerWindow.WindowTitle` 从旧名称改为 `"Texture Bridge"`，所有 `GetWindow`、`titleContent`（Unity 标签页标题与 BrandE 图标）及对应模态对话框标题随之更新；`ProductName` 常量固定为 `"Eagle Texture Bridge"`。Unity 菜单路径 `Eagle/纹理选择器`、`Eagle/设置导入目录…` 与内部类型/命名空间保持兼容不变。
- 验证：新增 `Branding_UsesEagleTextureBridgeAndTextureBridgeWindowTitle` 与既有菜单路径测试通过；全量 **106 项 = 93 通过、13 跳过、0 失败**，接口桩 0 警告/0 错误。运行中的 Unity 已刷新；Project 浏览器实际显示新包名，窗口标签标题由已编译的 `titleContent = new GUIContent(WindowTitle, brandIcon)` 提供。

### 材质栏标题 E 图标恢复 1:1 方形（2026-12-21）

- 材质 Inspector 标题栏的 BrandE 按钮此前把 16×16 蓝色 E 图标作为 `EditorStyles.miniButton` 背景直接铺满标题槽位；槽位为窄高矩形（16×20），导致实际可见图标变成约 14×18 的纵向拉伸。
- 现在按钮底板保持透明，`DrawHeaderItem` 使用 `HeaderIconRect(rect)` 取槽位短边作正方形并居中，通过 `GUI.DrawTexture(..., ScaleMode.ScaleToFit, true)` 绘制真实 16×16 BrandE 贴图；高槽位得到 16×16 居中图标（上下各留 2px），宽槽位同样保持 1:1。点击范围、tooltip、E 入口直达工作台行为不变。
- 验证：`Version13MaterialEntry_MetadataAndOwnedBrandIconAreResolved` 更新断言按钮背景为空且 16×20 / 20×16 槽位均得到居中 16×16 方形；全量 **105 项 = 92 通过、13 跳过、0 失败**，接口桩 0 警告/0 错误。刷新运行中 Unity 后读取实时 Material Inspector 截图：蓝色 E 像素包围盒由用户反馈的 14×18（宽高比0.78）恢复为 12×12（运行截图缩放后；宽高比1.00），与参考图2的方形品牌图标一致。

### 模块分割线悬停高亮并支持左右拖动调宽（2026-12-21）

- 工作台两条竖向模块分割线（左目录栏/图墙、图墙/右检查器）加入 10px 命中带（中心 ±5px）；指针靠近时细线由 `#313134` 高亮为原版亮蓝 `#3297FF`（放大到 2 逻辑像素，负外边距抵消，布局占位仍是 1 物理像素，不推挤内容）。指针离开或未命中后恢复细灰线。
- 按住分割线左右拖动实时调整相邻模块宽度：左分割线向右放宽左栏、向左收窄；右分割线向左放宽右检查器、向右收窄。拖动使用 Pointer Capture，不误触网格选图/检查器控件；保持在窗口内拖动时蓝线持续显示。松开后下一编辑器 tick 依据布局完成后的真实位置重新命中，停在分割线上仍保持高亮。
- 约束：左栏 `150–460`、右栏 `200–480`，中间图墙至少保留 `160` 逻辑像素；可用宽度自动扣除可见分割线和其他侧栏，隐藏对侧栏时释放其宽度。图墙、右侧通道/预览/操作随宽度变化即时重排（既有 GeometryChanged 虚拟化）。
- 验证：新增纯几何测试 `PickerRailResize_HoverHitAndDragClampsKeepBothRailsAndCenterUsable`；Unity 2023.1.20f1c1 全套 **105 项 = 92 通过、13 跳过、0 失败**；接口桩 0 警告/0 错误。运行中 Unity 实测：左分割线从 x=240 拖到 x=280（+40px），再拖右分割线从 x=887 到 x=847（-40px），两次均即时重排网格/检查器；验证后刷新恢复默认 239px 两栏。宽度为会话内状态，未写入 Preferences/Workspace。

### 纹理通道显示材质名称与真实贴图缩略图（2026-12-21）

- 右侧“纹理通道”现在始终显示材质分组标题（单材质也显示，不再只在多材质时出现）：左侧 `▾/▸` 折叠箭头 + 真实 Material 名称，点击可折叠/展开该材质的通道；折叠状态按材质实例在本次视图生命周期内保留。外层计数仍统计全部材质槽位。
- 每个通道行新增 24×24 缩略图：已设置的真实 `Texture2D` 直接显示材质当前贴图预览；未设置或非 Texture2D 槽位显示中性深灰占位块。行高调整为 36px、圆角5px，保留名称/尺寸/激活蓝框/移除按钮，沿用上轮筛选框内色与蓝色选中态。
- 验证：真实 Unity UI 测试扩展断言单材质仍有分组标题、标题含真实材质名、每个通道行有缩略图单元、无贴图时为占位、赋值真实 Texture2D 后对应行 Image 显示该贴图；目标 UI 测试通过；全套 **104 项 = 91 通过、13 跳过、0 失败**；接口桩 0 警告/0 错误；USS 无解析错误。

### 修复移除试贴模块后选图无法预览场景（2026-12-21）

- 用户反馈“选择纹理预览失效了”：移除右侧模块时误把选图后的自动临时预览也关闭了。现恢复 `PickerSessionController.RequestSelectItemAsync` 在已绑定材质时调用 `_trial.RequestTrial`：点击纹理立即以临时 PropertyBlock 在场景材质上预览，持久化 Material 不变。
- 仅 UI 模块（状态、恢复/固定/A/B 按钮）与固定参考入口保持移除；选图自动场景预览与内部安全还原继续工作，正式导入/应用仍通过 `StopForCommit → ApplyService` 写入材质，退出/换目标的安全恢复仍有效。
- 测试更新为 `RetiredTrialPanel_IsAbsentButSelectingTextureStillPreviewsOnMaterial`：确认控件均已删除，同时绑定材质后选择第二张纹理会自动进入 Active、PropertyBlock 获得临时贴图且 Material 原贴图不变；还原后 PropertyBlock 清除。全套 **104 项 = 91 通过、13 跳过、0 失败**，接口桩 0/0。

### 纹理通道卡片配色对齐 EAGLE 原版筛选框与蓝色选中态（2026-12-21）

- 右侧纹理通道行内底色改为原版筛选框的 `#191A1C`，常规边框 `#2B2C2E`；悬停 `#232427` / `#3A3C3F`。去掉原先的蓝灰填充 `#1D1F24` 与橙色激活配色。
- 选中通道高亮改为原版选中卡片/标签的亮蓝 `#3297FF` 1px 描边，内部仍为 `#191A1C`；主标题白色加粗，右侧尺寸文字改为浅蓝 `#A9D0FF`；移除按钮悬停改为中性深灰 `#2B3038` / 白字，避免残留旧橙色。
- 实际从运行中 Unity 截图取色核对：通道底色 `(25,26,28)` 与参考筛选框内部一致、常规边框 `(43,44,46)` 与参考筛选框边线一致、当前选中行边框 `(50,151,255)` 与参考蓝色高亮一致；周围面板仍为 `(31,32,35)`。
- 验证：Unity 2023.1.20f1c1 全套 **104 项 = 91 通过、13 跳过、0 失败**；接口桩 0 警告/0 错误；USS 加载无解析错误。

### 移除右侧试贴模块与固定参考功能（2026-12-21）

- 从 `PickerMinimalWorkbench.uxml` 完整删除 `v2-trial-panel`（通道名/状态、恢复、固定、A/B、试贴提示）、隐藏的 `v2-inspector-trial-details` 以及预览层 `v2-preview-reference`（固定为参考/切到参考）；清理对应 View 字段、事件、`RefreshTrialPanel/ToggleTrialPinAsync/OpenTrialCompareAsync` 与 `.v2-trial-*` CSS。右侧栏现为：候选预览 → 导入并应用 → 纹理通道 → 隐藏元数据。
- 只移除右侧模块控件；选图仍会自动以临时预览应用到场景材质（该行为在顶部修复记录中恢复），持久化 Material 直到正式应用前保持不变。
- 验证：界面控件删除、通道紧跟应用行、自动场景预览与还原由更新后的 `RetiredTrialPanel_IsAbsentButSelectingTextureStillPreviewsOnMaterial` 覆盖；全套 **104 项 = 91 通过、13 跳过、0 失败**，接口桩 0 警告/0 错误。

### 滚动条统一为 EAGLE 原版深色细圆角样式（2026-12-21）

- 读取本机 Eagle 原版 `app.asar` 内的 `app/style/components/_box-container.scss`、`app/css/components/_scrollbar.scss` 与深色主题 token：主网格滑块为 10px 透明槽内居中的 6px 圆角胶囊（最小高 18px、圆角 20px），常态白色 25%、悬停/拖动白色 50%，无箭头按钮、无可见轨道；未悬停时渐隐，悬停所在滚动面或拖动时显示。
- 工作台 `v2-category-scroll`、`v2-inspector-scroll`、`v2-popup-scroll`、两个 `v2-side-scroll`，以及动态 `JustifiedGridWallView`、`GridWallView`、`PreviewPanelView` 统一套用 `eagle-scroll` 皮肤：隐藏 Unity 默认上下箭头按钮、透明轨道、6px 圆角滑块、100ms 淡入淡出与悬停/拖动提亮；`EagleScrollViewStyler` 在捕获拖动时保持滑块可见。
- 验证：Unity 2023.1.20f1c1 全套 **104 项 = 91 通过、13 跳过、0 失败**（新增断言确认网格与右栏 ScrollView 均带 `eagle-scroll`）；接口桩 0 警告/0 错误；日志无 USS 解析/未知属性错误。运行中的工作台实际截图确认默认箭头与粗轨道被替换为 6px 灰色圆角胶囊；最终自动隐藏规则已重新载入。
- **像素校正（本轮反馈）**：上一版直接把 CSS `border-radius: 20px` 交给 Unity UI Toolkit；CSS 会在 6×18 盒子内把该值规范化为半径 3px 的圆形胶囊，而 Unity 会分别夹成水平3px/垂直约9.5px的椭圆，导致截图里滑块变成两头尖的长椭圆。现改为 Unity 可直接绘制的显式 `border-radius: 3px` + `min-height: 18px`。按用户原版参考截图逐像素测量：原生可见宽度6列、像素覆盖面积100.28；本版渲染宽度6列、覆盖面积100.29（仅相差0.02px等效面积，Unity与Chromium在上下边缘的亚像素抗锯齿采样行分布略有不同）；胶囊两端恢复为半径3px的圆形收口，颜色仍为精确的 rgba(255,255,255,0.25)/悬停0.5。

### 精简右侧栏：移除非当前通道的素材名与“详细信息”，纹理通道上移补位（2026-12-21）

- 从 `PickerMinimalWorkbench.uxml` 移除候选名称框 `v2-inspector-name` 与“详细信息”入口 `v2-inspector-details-toggle`；素材选择/预览/导入、试贴、通道绑定、移除槽位贴图等行为不变，所选素材名仍保存在控制器与预览/提示中。
- 原隐藏在“详细信息”里的元数据子树保持惰性隐藏，不再占任何布局高度；调色板亦不再展开。纹理通道区域移到提示/应用按钮之后、隐藏元数据之前，并设 `flex-grow:1`，在原来的名称与详情两行位置直接上移填充；通道更多时仍由右栏 ScrollView 滚动。
- 同步清理无用的名称/详情切换字段与事件、右栏相关 CSS；测试更新为验证两个旧控件不存在、隐藏元数据/调色板始终不占位、通道顺序紧接应用行。
- 验证：Unity 2023.1.20f1c1 无图形全套 **104 项 = 91 通过、13 跳过、0 失败**；接口桩 0 警告/0 错误。运行中的工作台已刷新，实际截图确认右栏不再显示名称框与“详细信息”按钮，通道区域待选择场景物体后直接出现在“导入图片/导入并应用”下方。

### 纹理通道随 Shader 自动刷新 + 可撤销移除槽位贴图（2026-12-21）

- 修复切换 Shader 后右侧纹理通道不刷新：工作台打开期间每约 250ms 检查当前上下文材质的轻量指纹（材质/Shader 实例、真实槽位属性、当前贴图引用与尺寸）；仅在真实变化时重建通道列表并重新校验当前绑定。原槽位仍存在则保留为当前通道，否则切到新 Shader 的 `_MainTex/_BaseMap/Albedo` 或首个兼容槽；旧试贴由 `SetTarget` 安全还原，不写入新 Shader 的无效属性。
- 通道行右侧新增 `×` 移除按钮，仅在该真实槽位当前已设置贴图时显示；点击只清除该材质槽位的贴图引用（`Undo.RecordObject` + `SetTexture(null)` + `SetDirty`，可 Ctrl+Z 撤销），不删除材质/贴图资产。若操作涉及当前绑定材质，先经控制器安全还原试贴再写入，并保持原当前通道；移除后有简短提示，Undo 后轮询会恢复行状态与按钮。
- 纹理行改为“行容器 + 主选择按钮 + 独立移除按钮”，列表仍保持深色紧凑统一样式；空槽位不显示无关的移除控件，避免误触。
- 验证：Unity 2023.1.20f1c1 无图形全套 **104 项 = 91 通过、13 跳过、0 失败**；真实 Standard/Unlit 测试覆盖指纹随贴图赋值/移除/Shader 切换变化、移除后材质为空且 `Undo.PerformUndo()` 恢复原贴图引用、Undo 后指纹回到匹配值；真实 View 测试确认仅有贴图槽位出现一个带“移除/Ctrl+Z 撤销”提示的按钮；接口桩 0 警告/0 错误。

### 材质 E 入口直达工作台 + 右侧纹理通道（2026-12-21）

- 取消点击材质标题 E 按钮先弹“材质贴图槽位”面板的旧流程；删除 `MaterialSlotPopup`、拖动位置记忆及对应旧测试，E 直接调用 `OpenForMaterialChannels` 打开/复用工作台，去掉旧 `GUI.DragWindow` 报错来源。
- 工作台右侧新增统一深色紧凑“纹理通道”列表：每条真实可用的材质贴图槽一行（友好通道名 + 未设置/当前尺寸），当前预览/导入通道橙色高亮，悬停有指针反馈；多材质时按材质名称分组。默认优先 `_MainTex/_BaseMap/Albedo`，仅在绑定中，不自动开始试贴。
- 场景选择联动：工作台监听 `Selection.selectionChanged`；选中场景物体（含子 Renderer）或 Material 资产时重新检索真实材质槽位并更新右栏；点击任意通道通过既有候选校验创建单材质绑定并 `SetTarget`，保留当前候选与已有试贴/恢复/导入/Undo 保护。若当前绑定仍在新列表中则沿用，不重置试贴。
- BRB 开发报告评审采纳：复用现有 `MaterialHeaderCandidate` 检索与 `TextureTrialSession`，不新造材质管理器；无可用材质/槽位显示简短空状态；其他资产选择（如刚导入的贴图）不清空材质上下文。
- 验证：Unity 2023.1.20f1c1 无图形全套 **104 项 = 91 通过、13 跳过、0 失败**；新增 `MaterialChannelInventory_BuildsRealGroupsAndPrefersMainTexture`（Standard 真实槽位/去重/默认主纹理/绑定目标匹配/场景 Renderer 材质回收）与右栏通道列表真实 UI 断言；接口桩 0 警告/0 错误。`MaterialSlotPopup` 旧测试已移除，展开日志无 Dragwindow/编译错误。

### 材质槽位弹窗可拖动并记住位置（2026-12-20）

- 材质贴图槽位弹窗新增自定义标题栏拖动：按住顶部标题栏（“材质贴图槽位”右侧“拖动”提示与握把点、移动箭头光标）即可移动整个弹窗；列表行点击、悬停、键盘上下与 Enter/Esc 行为不变。
- 位置记忆仅来自用户实际拖动（未拖动不冻结自动锚定位置）：拖动过程更新窗口位置，松开鼠标及弹窗关闭时保存到本机 EditorPrefs，下一次在同机任意材质槽位重新打开时回到最后拖动的位置，不受不同弹出锚点影响。
- 修复拖动报错与抖动：实测 Unity 日志 `Dragwindow can only be called within a window callback`，`PopupWindowContent.OnGUI` 不允许调用 `GUI.DragWindow`，已移除该路径；改为在 MouseDown 记住抓取点与上次已应用窗口左上角，MouseDrag 用“上次已应用窗口位置 + 当前局部鼠标 − 抓取偏移”的绝对映射计算新位置，不再用会随窗口移动回灌的 `Event.delta`，也不在拖动中额外 `Repaint`，拖动事件期间跳过候选行/AssetPreview 绘制；仅在松开/关闭时持久化位置。
- 记忆位置在恢复时按显示器工作区夹取：支持多显示器/负坐标并选重叠最多的屏幕；显示器被移除或坐标无效时回退到当前材质槽入口附近的自动定位，避免窗口出现在屏幕外。
- 验证：Unity 2023.1.20f1c1 无图形全套 **107 项 = 94 通过、13 跳过、0 失败**；新增 `MaterialSlotWindowPosition_FollowPointerTracksGrabOffsetWithoutFeedbackDrift`（模拟多帧指针/移动后局部坐标，窗口与指针保持一抓取偏移、不积累漂移）、位置恢复/夹取与记忆有限值测试；接口桩 0 警告 / 0 错误；新日志无 Dragwindow/编译错误。全量初次运行有 1 项与改动无关的 FreeImage 缩略图超时，单项重跑及第二次全量均通过。

### 缩略图密度七档（2026-12-20）

- 顶部密度滑轨、`−` / `+`、布局方式下拉与右键「缩略图」共用 `PickerDensityScale` 七档：`极小 / 很小 / 小 / 标准 / 大 / 很大 / 极大`，目标行高 `80 / 90 / 102 / 126 / 146 / 176 / 220`，默认仍为 126px 的「标准」。
- 档位取在当前 1313×763 工作台（图墙可用宽约 801px、8px 列间隙）的列数临界带内：方形素材每满行 10 / 9 / 8 / 7 / 6 / 5 / 4 张，每档都真实改变画面；最小仍是可读的 10 列，最大仍是 4 列多行，避免把密度控制变成单张大图缩放。
- `PickerPreferencesStore` 在 schema v3 JSON 中增加 `densityRevision`：旧 v3 / v2 / legacy 的 `0/1/2` 映射到 `2/3/5`（分别保持旧 96/126/168 的列节奏）；新安装与重置视图为索引 3。滑轨 77px 行程在七个等距档位吸附，`−` / `+` 单档步进并在边界禁用。
- 验证：接口桩 0 警告/0 错误；隔离 Unity 2023.1.20f1c1 无图形全套 **104 项 = 91 通过、13 跳过、0 失败**；新增 3 项密度纯测试，指针遍历七档并断言旋钮位置与按钮状态，右键菜单含 0..6，旧 v3 JSON 迁移一次。RealPanel 复测 2/3，唯一失败在基线 HEAD 同样以相同数值复现（筛选说明位置断言，非本轮问题）。详见 `Documentation~/acceptance/v2.4-density-scale.md`。

### v2.2 部分检查点 · 像素/RGBA 显示层、两级菜单树、调色板/自有图标、锚定槽位代码

- S1：卡片无布局边框改为独立纹理占位/选择覆盖层；JustifiedGridLayout 5参 overload 以物理像素累计边界取差（满行末格收口），图墙使用；DisplayBackdrop 屏幕尺度6逻辑像素棋盘/纯色独立底层；ThumbnailService RGB透明路径保留 straight RGBA 并升级缓存键；PreviewService 背景切换不失效预览/不重解码；预览舞台独立背景层。
- S2：PickerMenuModel 增加父/子/叶树；图片/更多菜单一级收起，独立标签/勾选/当前值/快捷键/箭头列；点击与左右/上下/Esc 键盘子菜单导航；修复格式筛选传显示字符串 bug，改由 GetExtensionMenuOptions 分离 label/value/count。调色板更新为 #181A1C/#1F2125/#25272B/#393C40/#E1E3E5/#96999F/#303238/#FF8200。PickerIcons 生成高清透明插件自有搜索/预览/更多/导入/鹰形Logo，替代内置截图图标及字母E。
- S3 代码：Inspector活动GUI矩形转屏幕坐标；多槽位 MaterialSlotPopupContent/PopupWindow 锚定（下/上翻转、边缘左移夹取）；无槽位锚定提示；确认前不开/不聚焦主窗口且不改绑定；取消不改；有效确认复用原绑定校验与主窗口；删除旧主窗口任意位置槽位方法与待处理字段；底栏绑定提示。
- 文件夹同步修复：Eagle 4.0 /api/library/info 的 folders 可能只返回子集；网关改读 /api/folder/list 作为完整目录树并保留旧版回退，恢复 Texture2D 与 风暴英雄全套特效贴图 两个目录（1218 / 1462，合计2680）。
- 自动化：默认无图形 67=58 通过+9 跳过，0 失败；真实 panel 3/3；桩0/0。新增纯测试：物理累计边界、棋盘尺度与 straight RGBA/不透黑、锚点翻转夹取、旧API移除反射、菜单树/真实扩展值。真实 PopupWindow/桌面图标/棋盘/菜单截图/IME/DPI/TA_Work新构建/2022.3/全GUI性能未验，未完成 S4 全矩阵。

## [0.6.0] — 2026-12-19 — UI Toolkit 工作台候选实现

### v2.1 · Unity 视觉融合与自适应 Justified 图墙（2026-12-19 后续）

- **新布局契约覆盖旧 v2.0 左下名称区**：`PickerMinimalWorkbench.uxml` 删除 `v2-left-footer`、`v2-left-divider`；`PickerMinimalView` 删除旧节点字段/强依赖。左侧目录栏完整贯穿到底，`v2-selected-name` 移入右侧底栏，与尺寸/格式和操作统一一行。默认左栏 160（用户可调 120–260）、底栏 30。
- **Unity 风格融合**：主背景 `#303030`，弹层/菜单/预览/详情/标签 `#383838`，橙色 `#FF8200` 仅作选中/导入强调；内部只有 `v2-vdivider`/`v2-hdivider` 两条留端、互不贯穿的 1 物理像素线（view 用 1/pixelsPerPoint）；压缩目录/菜单/标题/芯片/侧层尺寸，移除菜单分组和详情额外横向结构线。底栏搜索/预览/更多/导入改图标按钮（内置 icon 优先、glyph 回退），保留 tooltip 与 Ctrl+F/Space/Enter 提示；导入按钮文本状态迁到 tooltip/内部 label，不再渲染文字。使用标准 Unity 窗口，顶部 OS 标题栏+tab 为宿主限制，不改全局皮肤。
- **新增纯 `JustifiedGridLayout`**：真实 width/height（无效尺寸方形占位，极端长条 layout aspect 限 [1:8,8:1] 并由 `ScaleToFit` letterbox），普通行同高并按可用宽度铺满；最后一行自然目标行高且不拉伸；维持排序后的原始素材顺序，输出行描述、累计 top/height、item→row 映射、每项 left/width/center；二分 `FindFirstVisibleRow/FindLastVisibleRow` 与邻行最近中心选择。密度 0/1/2 作为 96/126/168 目标行高。
- **新增 `JustifiedGridWallView`（PickerMinimalView 使用）**：只实例化可见+2 预加载行，使用纯模块几何定位；行/图块重建保留；缩略图完成只更新该卡 Image，不参与布局签名、不整墙重排；窗口尺寸 GeometryChanged 只标脏，由 Tick 合并一次 Rebuild；按素材 ID 与行内 offsetY 记录锚点，尺寸变化重排后 clamp 到新行高并尽量保持锚点行为首可见行（底部 max-scroll 边界保持锚点可见）；旧聚焦卡重建映射到新卡；上下键选择相邻行最近水平中心，左右键留同行；RGB/A 只换缩略图缓存键，不重算几何；右键目标选择、弹层隔离与焦点恢复保持。
- **性能实测（Unity Mono 纯算法，同条件混合宽高比/极端样本，avail1200 target126）**：10k old fixed arithmetic 0.005ms vs new justified 0.550ms/2001 rows；40k 0.019ms vs3.388ms/8001 rows；100k 0.046ms vs7.028ms/20001 rows。4000次可见行查询 old O(1) 0.040ms vs new binary0.566/0.816/1.005ms（~0.14–0.25µs/次）。新布局相对旧算术有预期成本但100k一次性约7ms、滚动查询微秒级；这是算法基准，不是10k–100k全GUI Profiler。
- **自动化**：真实 Unity 2023.1.20f1c1 默认无图形 **62=53通过+9跳过，0失败**；新增纯布局4项全通过（比例/顺序/铺满/末行、极端+无效、二分+邻行最近中心、性能）；图形批处理真实 EditorWindow panel **3/3通过**（新增88混合比例项真实排版、虚拟化、RGB/A不重建、原生窗口resize重排+锚点、真实DownArrow最近中心并转移焦点；保留原键盘隔离和实际按钮漂移2项）；隔离工程 `EAGLE_ASSET_IMPORT_TESTS=1` 既有三项资产测试 **3/3通过**（非GUI/Eagle验收）；桩编译0/0。真实TA_Work程序集21:18:42已含v2.1成员，截图确认新主题/贯穿左栏/底栏统一名称与图标/混合比例Justified铺排（`acceptance/evidence/v21-gui/`）。
- **未验**：真实键盘/IME、DPI150/200%、窄窗、浮层真实截图、真实P4点击绑定/多对象/锁定、真实GUI受控导入应用Undo/OpenURL、10k–100k真实GUI滚动帧时间、Unity2022.3。包保持0.6.0候选，不宣称完整v2/P4交付。

### v2.0 焦点回退、目标漂移操作栏与真实 panel / 隔离资产测试（2026-12-19 后续 2）

- 焦点恢复改为优先按记录的 item id 取当前仍挂接的图卡；旧卡脱离/被行池重建后恢复新卡，条目已不存在时明确回退可聚焦根。关键事件内 Focus 暂被旧控件占用时通过 delayCall + EditorUpdate 延迟重试并再次校验挂接，Dispose 清理待恢复状态。
- 操作栏刷新：缓存应用按钮的 enabled/label/reason，仅状态变化时更新实际按钮；EditorUpdate 轮询外部目标漂移但绝不重建图墙；控制器目标失效/恢复同步反映到实际按钮。
- 新增两项图形批处理真实 EditorWindow.UIElements panel 测试：真实 SendEvent 到后台卡片的 KeyDown 不抵达卡片回调而弹层内事件抵达；打开菜单聚焦首项；关闭恢复当前图卡；搜索重建后恢复新卡；无卡时回退根；外部 Shader 漂移实际按钮禁用/恢复、重复刷新无写入、活动卡片与行数不变。
- 仅在隔离 TA_Work_EagleTest 独立进程设置 EAGLE_ASSET_IMPORT_TESTS=1，现有 3 项 AssetDatabase 测试全部通过；不计为 GUI 或真实 Eagle 验收。
- 证据：默认无图形 57=49 通过+8 跳过；图形真实 panel 2/2 通过；隔离资产启用 3/3 通过。TA_Work 已加载 8bf34fc（DLL 17:28:37，含该提交新增成员但不含本轮未提交焦点回退/按钮刷新）；实屏确认 8bf34fc 橙色 E 在 Material 标题第一行且旧额外行消失；本轮后续修复尚未在 TA_Work 重载，不宣称点击绑定/受控 GUI/2022.3 通过。

### v2.0 收口回归：弹层键盘隔离、入口抑制范围、多材质槽位与 P4 状态机（2026-12-19 后续）

- **弹层焦点/后台键盘隔离**：`PickerMinimalView` 记录打开层之前的背景焦点；菜单/搜索打开后聚焦首个可用菜单项或搜索框，关闭时优先恢复保存的背景元素。根 TrickleDown 键盘处理在任一弹层打开时只放行位于弹层内部的键；后台卡片/根方向键、Enter、Space、快捷键被消费，不再选图或触发导入。保留菜单/输入控件内部的键盘操作。
- **旧 Inspector 行抑制范围**：仅在 P4 适配器启用且目标为非空全 Material 数组时隐藏旧 `finishedDefaultHeaderGUI` 行；Component、ScriptableObject、混合目标与含空目标仍保留旧入口。
- **多材质槽位重新校验**：仅列出当前至少对一个材质有效的贴图槽位；部分适用时标签与绑定显示「适用 X/Y 个材质」。点击时重新检查存活、Shader、HasProperty 与 `UnityTargetAdapter.Validate`，只绑定当前有效材质子集；全失效则提示且不绑定。控制器 `GetApplyBlockedReason` 增加实时目标校验，使目标销毁/Shader/属性漂移立即禁用应用；`ApplySelectedAsync` 不提交回执/写入，恢复有效后可再次应用。
- **P4 初始化状态机**：仅原生列表为 null 时进入等待/轮询；永久版本/签名/字段形状失配、反射异常、委托绑定失败、写入列表失败进入永久停用并停止重试；`Disable` 允许手动重新启用。保留原生与第三方委托。
- 新增 5 项真实 Unity 自动化回归（`MinimalV2UiTests` 共 12 项命中/全默认 55 项 = 49 通过 + 6 opt-in 跳过，0 失败；桩编译 0 警告/错误）：弹层键盘/焦点、旧入口范围、多材质子集与 Shader 漂移、控制器目标漂移、P4 等待与永久失败状态。真实 TA_Work 仍停留在旧程序集，未加载新候选；受控 GUI 导入/应用/Undo/键盘/IME 仍未验，未宣称完整 P4/v2 或 2022.3 通过。

### v2.0 P4 候选：HeaderItemDelegate 追加式材质标题图标（2026-12-19 后续）

- 新增可停用 MaterialHeaderEntryAdapter：仅接受 2023.1.20f1c1；反射校验内部 HeaderItemDelegate(bool(Rect,Object[]))、私有 List<HeaderItemDelegate> s_EditorHeaderItemsMethods 与 DrawEditorHeaderItems 签名；等待 Unity 原列表就绪，仅追加自身委托；不去重清空/替换原列表，不删原生或第三方回调，不伪造 Attribute。
- 图标仅响应全 Material 目标并使用回调 Rect；按钮点击延迟走既有材质槽位选择；单候选直绑，多候选使用主窗口同主题浮层；仅适配启用时抑制旧 inishedDefaultHeaderGUI 额外行，停用/失配恢复。支持停用仅移除自身及重新启用，DomainUnload 仅清理自身。
- 真实 Unity 测试 MaterialHeaderAdapter_ReflectsVerifiedContractAppendsOnlyOwnDelegateAndRemovesIt 通过：合成原生列表含两个相同原生委托，追加自身后长度3；重复启用不增加；停用只移除自身回到2；可重新启用至3。全套50=44默认通过+6跳过、0失败；桩编译0警告/错误。
- **真实 Inspector 未验**：TA_Work 未刷新到候选程序集，仍显示旧额外行；app.activate AMBIGUOUS_WINDOW，用户当时无法手动操作。证据 2-gui/23-p4-candidate-not-loaded-tawork-old-assembly.webp；需前台刷新后验证图标位置/头部高度/点击/多对象/锁定/DPI/2022.3。

### v2.0 验收补充：P6 实际 v3 落盘与 P4 可行性（2026-12-19 后续）

- 只读检查 TA_Work EditorPrefs 注册表：真实 EagleTexturePicker.Preferences.v3_h… 已为 schema3、migratedFromLegacy=true、leftRailWidth=241；旧 v2 键保留；截图 2-gui/22-after-v3-migration-rgb-wall.png。
- 新增 Documentation~/development/p4-material-header-feasibility.md：按真实 UnityEditor 反射与 UnityCsReference 记录公开/内部头部钩子限制；P4 仍未实现，旧额外行不计完成。

### v2.0 P6：极简布局偏好 schema v3 迁移（2026-12-19 后续）

- PickerPreferencesStore 升级到 schema v3 / 独立 v3 键；先读 v3，再从保留的旧 EagleTexturePicker.Preferences.v2 JSON 一次性迁移。新默认左栏160、范围120–260；旧默认200映射160，自定义值夹取保留；rightRailWidth 仅作休眠历史字段不参与新界面；密度/通道/背景/透明背景/参考对比/endpoint 保留。旧 v2 键不删除，后续旧键修改不得覆盖 v3。无 v2 JSON 时继续支持更早 legacy EditorPrefs 迁移。新增真实 Unity 迁移测试验证旧默认映射、非默认保留、旧键原样与二次修改不覆盖；全套49=43默认通过+6 opt-in跳过，0失败。

### v2.0 图墙 Alpha 通道（2026-12-19 后续）

- ThumbnailService.Configure 新增可选 lphaChannel：Alpha 模式使用独立 channel-alpha 缓存键并在解码 worker 中选择 PreviewChannel.Alpha，showTransparency/背景不影响 Alpha 灰度映射；控制器按当前预览通道配置。ImagePixels.Transform(Alpha) 既有规则复用。
- 新增真实 Unity 测试 ThumbnailService_AlphaChannelDemandRendersSourceAlphaAsGrayscale 通过：临时 RGBA PNG 经真实 FreeImage 解码，输出 R=G=B 为源 Alpha（含 0/64/128/255），输出 A=255，成功上传缓存。真实 TA_Work 重载后图墙在现有 Alpha 偏好下显示黑底白色源 Alpha 掩码（Documentation~/acceptance/evidence/v2-gui/21-wall-alpha-channel-real.png）。全套48=42默认通过+6 opt-in跳过，0失败；RGB 回切/DPI/性能真实 GUI 未重测。

### v2.0 真实桌面 GUI 验收与修复（2026-12-19 下午）

- Unity 2023.1.20f1c1 的 `TA_Work` 真实窗口成功加载新极简界面并保存截图；CUA 授权已恢复（accessibility/screenRecording 可用、systemInput=false），实际右键/点击/拖动滚动条成功，`app.activate()` 仍 `FOREGROUND_DENIED`，滚轮受 `FOREGROUND_REQUIRED`，后台 `typeText` 未进入 Unity 文本控件。
- 实屏修复：`PickerMinimalView` 打开菜单/搜索归零 `_popupScroll`，按内容估算高度并夹取左右/上下边界，避免主动作被滚走和菜单越出窗口；`PickerTheme.uss` 给弹层去掉纵向 `flex-grow`（目录菜单此前被拉成固定440px高），卡片加入 `flex-grow:0/flex-shrink:0` 与全套无缝/焦点/对比/选中橙边/占位样式（此前卡片规则只在旧USS，新视图选中无橙框且卡片被收缩出现间隙）。
- 复测：目录紧凑右键菜单、右下边缘右键仍见首项橙色「导入图片」且完整位于窗口；图墙满格无缝、选中整格橙框、名称/尺寸格式同步；真实拖动滚动条到新区域并选中 `glow_particle`，预览显示源 Alpha 棋盘；真实打开标签草稿层（未输入/未保存）。
- 真实副作用：TA_Work `Assets/EagleImports/calibretto_punch_impact_ring_a_sheet__MXTD0PVVHFLG5.png` 在验收期间被导入（通知「已导入并选中纹理。」）；未应用至材质，未删除。未做受控测试材质的 double-click/Enter/Undo/标签保存/原生关窗/OpenURL/DPI/2022.3；完整边界见 `Documentation~/acceptance/evidence/v2-gui/README.md`。
- 修复后真实 Unity 隔离包全套 47=41默认通过+6跳过、0失败；证据 `...-v2-gui-fixes-results.xml`。修正 canonical v2 UXML `.meta` 的 ScriptedImporter script GUID 为通用 ScriptedImporter（`000...000`），保留资源主 GUID。

> 这是 v0.6.0 的候选包。核心规则、桩集成与 **Unity 2023.1.20f1c1 + EAGLE 4.0.0** 的实机兼容验证通过；Unity 2022.3（主目标）、真实键鼠/GUI 截图、性能与 Player 等 M0–M5 验收尚未完成，不应当把本版本标记为已通过全面发行验收。

### 窗口与浏览

- 以 UI Toolkit `EditorWindow`、UXML、USS 与 C# 组件替换 v0.5.0 的单文件 IMGUI 窗口；保留三个入口 API 与 `Tools > EAGLE > 纹理选择器` 菜单。
- 三档宽度布局：≥1180 三栏、900–1179 右侧保留且左侧成为抽屉、<900 图墙 + 同窗详情页 + 底部固定主操作；支持宽/窄窗恢复时还原之前视图偏好。
- 按行虚拟图墙替代每页 96 项的分页：动态列数、小/中/大三档密度、可见行加上下各 2 行预取、行列方向键移动选择、Enter 应用、Space 大预览；通过素材 ID + 行内偏移恢复锚点。
- 分类树、近期分类、面包屑、facet 计数、格式、排序；搜索 200ms 防抖与 Enter 立即提交；新查询丢弃旧结果，选中不在结果时清空且不自动选择第一张。
- 新查询后台执行；EAGLE 目录分页读取直到空页，检查读取前后库身份与重复页；空库是有效状态；刷新失败保留旧快照并明确显示离线。

### 预览与对比

- 独立预览预算；网格缩略图与候选/参考预览分开管理。
- 六种预览：RGB、R、G、B、A、明度灰度；透明合成开关与四种底色（棋盘、深色、中性灰、浅色）。
- 显式「原图 100%」：只读真实原图，按 Editor DPI 换算设备像素 1:1，在可滚动大预览中查看；Fit 与 100% 的题注、分辨率和来源分开，不把 512px 缩略图称为原图 100%。
- 固定参考与候选分开；对比模式共享通道/底色/缩放操作，可关闭同步；窄宽度切换候选/参考而不是压缩双栏。
- 大预览为同窗覆盖层，不另开窗口；重置视图不改变选中、参考、草稿或已提交请求。

### 事务与正确性

- 引入不可变 `ApplyRequest`、目标会话快照、执行阶段与回执：提交后固定素材、库、导入目录、目标对象与字段；A 导入途中显式重绑 B 时不会把 A 写入 B，已导入文件保留并给出「仅导入」回执。
- 多对象先全部预检后写入；同一 Undo 组；写入后回读；失败时尝试回退并在回执中如实说明。Unity Undo 只撤销字段引用，不删除导入文件或 EAGLE 标签。
- 新增强制区分新导入/复用/应用/仅导入/失败/待核对，以及清除当前导入目录查找范围说明；不自动覆盖已有资产。
- `TagEditSession`：显式保存、完整标签集合 + `lastModified` 冲突检测、写后回读、待确认核对、保留草稿/最新值、一次撤销前检查当前集合等于 `afterTags`、外部切库暂存不跨库写入；支持恢复未保存草稿且不自动重放。
- `ThumbnailService` 与 `PreviewService`：请求按代次失效、优先级、并发与上传软预算、缩略图 128 MiB / 预览 256 MiB 估算预算、等待上传 32 MiB 背压、LRU/需求保护与释放。
- 导入/应用前持久化阶段；关闭或脚本重载若中断在途请求，恢复为「待核对」，不自动重试。标签写前也持久化 pending 意图。

### 设置、程序集、安装与文档

- `Runtime/Annotations/Yedan.EagleTexturePicker.Annotations.asmdef` 只含运行时标记；`Editor/Yedan.EagleTexturePicker.Editor.asmdef` 仅 Editor；`Tests/Editor` 测试程序集独立；新增全部 `.meta`（含 UXML/USS 的稳定 GUID）。
- 视图偏好使用新键 `EagleTexturePicker.Preferences.v2`，迁移旧 `EagleTexturePicker.View.*` 与 `Endpoint`，旧键保留；栏宽范围更新为左 176–280、右 280–420，默认 200/320。
- 导入目录写入 `ProjectSettings/EagleTexturePickerSettings.json`，旧 `EagleTexturePicker.ImportFolder` 首次读取迁移，非法旧值回退并留提示。
- 本机工作状态按库保存至 `Library/EagleTexturePicker/Workspace/`，包含锚点、近期分类、草稿、上次标签撤销、最近回执；目标不做持久化。
- 新增 M0 基线、安装/迁移/回退、验收矩阵、UI 契约文档；重写 README 与 package 描述，包版本升至 `0.6.0`。

### 验证

- 通过 .NET 8 离线规则/集成测试 **179** 个：CatalogRules 34、TagRules 65、ImagePixels 63、桩集成 GlueTests 17（全部用 Unity API 功能桩，不等同于 Unity 运行）。
- 第二轮 `Size` 分组候选实测后回退（未改最终代码）：真实 Unity 40k p95 179.3→163.2ms、100k 450.9→439.8ms，但 10k 45.3→47.3ms、40k 中位略回退且本轮其他查询整体慢 5–10%，分配更高且仍高于 100ms；原始 JSON 归档为拒绝实验，不作为改进后基线。
- **v2.0 P5 部分：Eagle 定位服务**：新增 `Editor/Services/EagleLocator.cs`，校验来源库/条目/仅 loopback HTTP 地址后请求打开 `/item?id=`；OpenRequested 明确仅表示已请求打开、不宣称已定位；错误库/缺失/P2不适用/离线/打开异常均不误报。真实 Unity 测试通过，全套 42=36默认+6 opt-in跳过，0失败；尚未接入命令/菜单 UI，真实 Application.OpenURL/Eagle 窗口定位未验。
- **v2.0 P1–P3 自动化实施（提交待记）**：新增独立 `PickerMinimalView`、`PickerMinimalWorkbench.uxml` 与共享 `PickerTheme.uss`，新窗口切到极简壳（左上目录/左下名称/右上无缝图墙/右下信息与图标），1物理像素留端分隔线（100%基准计算），移除窗口对旧右栏/旧三栏节点依赖；旧 WorkbenchView/PreviewPanelView 仅保留为历史基线测试对象。新增按需预览、标签、详情/回执侧层，关闭只隐藏并保留控制器草稿/冲突/待核对/预览状态；新增共享 `PickerCommandMenu`（图片/空白/目录/更多/材质属性语义目录、右键首项主动作、选择后重校验、上下文过期拦截、异步重复提交拦截、Channel RGB/A、排序、格式、密度、标签/详情/预览、EagleLocator 入口）。真实 Unity 全套 47=41默认通过+6 opt-in跳过，0失败；新增 5 项 MinimalV2UiTests 通过；桩编译0警告0错误。**尚未完成/未验证**：真实桌面截图、DPI、右键/键盘实际事件、原生菜单、材质标题同行入口与属性槽 UI、图墙真实 Alpha、偏好迁移、2022.3；旧类源码尚未物理删除。
- **v2.0 极简界面重构 P2（部分实现）**：GridWallView 改为零缝几何（`GridGap=0`、`RowHeightExtra=0`、`MinCellWidthExtra=0`，默认行高126），卡片只保留缩略图宿主与占位/错误标识，移除名称/尺寸/已选文字节点；USS 追加石墨黑无缝卡片覆盖，透明占位边框固定2px，选中橙边不改变布局。新增真实 Unity 2023.1.20f1c1 测试 `GridWallView_SeamlessConstantsAndCardContainsOnlyThumbnail` 通过；全套 41 个用例=35 默认通过+6 opt-in跳过，0失败；桩编译0警告0错误。未完成：DPI像素对齐、完整底栏/导入接线、真实键鼠/截图验收；P0 P1 P3–P6仍待实施。
- **v2.0 极简界面重构 P0（进行中）**：锁定 `Documentation~/development/minimal-ui-v2-contract.md`；一级菜单从 `Tools/EAGLE/*` 改为 `Eagle/纹理选择器`、`Eagle/设置导入目录…`，旧路径移除；新增真实 Unity 反射测试 `EagleMenuItems_ExposeTopLevelEaglePathsWithoutLegacyToolsPaths` 并通过。真实 Unity 暂为 40 个用例：默认 40 = 34 通过 + 6 opt-in 跳过；仅验证 MenuItem 属性与窗口构造，未验证桌面菜单点击/视觉；布局/菜单/材质标题/Alpha/Eagle 定位仍未实施。
- 生产 Editor/Runtime 源码及 39 个 Unity EditMode 测试在自行编写的 Unity API 桩下 `dotnet build`：0 warning / 0 error。另在 **Unity 2023.1.20f1c1** 真实 Editor 中导入编译通过；39 个 EditMode 测试全部通过（当前默认全套 39 个中 33 个无条件通过、6 个 opt-in 跳过且 0 失败；2 个 live 用例在隔离库实测，3 个会改 Assets 的用例与 1 个性能探针分别单独运行通过）。实机覆盖：UXML/USS 加载与工作台/EditorWindow 构造；真实 FreeImage PNG 解码（RGBA 与上下行序）；真实 AssetDatabase 导入与同 ID 复用；**真实控制器完整「选择→导入→Material 应用→Completed 回执持久化→Undo→复用再应用→Undo」流程**、**延迟路径解析期间 A→B 重绑只导入而不写 A/B 材质、回执 ImportedOnly 并持久化**、**关窗/Dispose 时在途请求的取消围栏：旧回执转 NeedsReconcile、旧任务晚到不覆盖新选择 close-2 且不写目标/不产生导入文件**、**标签回读失败进入 PendingConfirmation，重开工作区恢复待确认/草稿且不重复 POST，手动 Reconcile 只读并生成单次 Undo，Undo 只再写一次恢复原标签**、**撤销写入已发出但回读失败：PENDING UNDO 快照（pendingWriteIsUndo=true、desired=[Original]、before=[Original,DraftTag]、undoRecord）跨重开保留且无自动重放；Reconcile 只读确认撤销已生效不再写，标签恢复 Original，清空 pending/undo，并修正控制器 Undone 分支误显示“未确认/草稿仍保留”的通知为“撤销已生效”**、**撤销未生效（模拟撤销 POST 未改变标签且回读失败→重开后 Reconcile 读取到仍为 afterTags）：返回 UndoNotApplied、不新增写入、保留 pending 清空且撤销记录保留供手动重试；修正通知从“草稿仍保留”改为“撤销未生效…撤销记录已保留”，显式手动重试 Undo 仅再写一次并恢复 Original；撤销待确认期间外部又改为第三组标签 Original,DraftTag,External 时，Reconcile 拒绝旧撤销并提示无法撤销/既不是目标也不是保存后内容，不写、清空 pending 与已失效 undo 记录，呈现并保留外部值，手动 Undo 不再发送任何写入**、**待确认期间外部写入新标签，核对进入 Conflict 且保留用户草稿/外部值分离，不写回不生成 Undo；显式 ReloadLatest 载入最新标签且不丢外部修改，取消后清空 pending；另一冲突解决方式 AcceptLatestBaselineKeepDraft 把含 External 的最新远端设为基线但保留用户草稿 [Original,DraftTag]（dirty、不写、External 仍留在网关），显式手动 Save 才第2次写入并有意移除 External，之后 Undo 第3次写入恢复 [Original,DraftTag,External]**、**未保存标签草稿 [Original,DraftTag,SecondDraft] 跨 Dispose/重开只读恢复为 Editing 且无写入，显式 DiscardTagsForClose 不发送任何 POST 并清空 pending/草稿**；**干净保存后 Dispose/重开：工作区 JSON 的 lastTagUndo 被只读恢复（Idle、无 pending、UpdateTagsCalls 仍1、before/after 完整），显式 Undo 仅再写一次（总2）恢复 Original 并清空工作区撤销记录**；**换库草稿归属（假网关支持 A/B 两库）：A 库存在未保存脏草稿时刷新切到 B，TagState=Detached/IsEditingTags=false、对两库零写入（UpdateTagsCalls=0），A 工作区保留绑定 libraryKeyA/tag-a 的 Editing 草稿快照，B 工作区 pending/undo 为空且可选 B 素材；切回 A 后只读恢复 Editing/dirty 草稿 [Original,DraftTag]、Notice 含恢复、两库标签不改，显式 DiscardTagsForClose 清空 A pending 仍零写入**；**换库时待确认保存（A 写后回读失败→PendingConfirmation）：切到 B 后 TagState Detached、不重放不新增写入（仍1次）、A 工作区保留绑定 A/tag-a/pendingDesiredTags 的快照、B 无 pending/undo 且可选 B 素材；切回 A 恢复 PendingConfirmation 且无重放、Notice 提示恢复/重新核对，Reconcile 只读确认保存（仍1次）、生成正确 LastTagUndo 并清 A pending**；**换库时待确认撤销（A 保存后撤销写已回 Original 但读回失败→PendingConfirmation/pendingWriteIsUndo）：切到 B 后 Detached/不重放（仍2次）、A 工作区保留含 undoRecord 的 Pending 快照、B 不受影响且可选 tag-b；切回 A 只读恢复 Pending 并提示重新核对，Reconcile 确认撤销已生效（仍2次）、清空 pending/undo 并提示撤销已生效，A 为 Original、B 仍 OtherLibrary**；**换库时冲突状态：A 已进入 Conflict 的用户草稿 [Original,DraftTag]（不含 External）切 B 后 Detached、零写入（仍1次）、A 工作区保留 Conflict 快照且 B 不受影响；切回 A 恢复 Conflict、草稿仍不含 External 而 LatestRemoteItem/SelectedItem 带 External、仍1次写；ReloadLatest 只读载入最新含 External，Discard 后清 pending 仍1次写、两库标签不改**；**换库时 NotApplied 待重试草稿：A 模拟保存 no-op+读失败→Pending，核对确认未生效进入 NotApplied（草稿保留、仍1次写），切 B 后 Detached/零写、A 工作区保留 NotApplied 快照、B 不受影响；切回 A 恢复 NotApplied/编辑/dirty 且不自动写入（仍1次），显式手动 Save 才写第二次成功（A 变为 [Original,DraftTag]、Undo before [Original]/after [Original,DraftTag]、清 A pending 并持久化 undo），B 保持 OtherLibrary**；**关窗保存 API：`RequestSaveForCloseAsync` 成功确认后恰好触发一次 `SavedForClose`（写1次、Idle、保存 Undo）；随后再次编辑并在写后读失败时，写入已生效但回调不再触发、状态 PendingConfirmation、工作区保留三项 desired/pending 并暂存旧 Undo；手动 Reconcile 只读确认（仍2次）生成新 Undo 并清 pending，回调计数仍1**；**离线撤销守卫：保存成功后进入模拟离线（刷新失败保留快照），LastTagUndo 与工作区记录保留；离线调用 Undo 不发送写入（仍1次）、保持不变并提示离线/撤销记录已保留；恢复在线刷新后同一记录可用，显式 Undo 仅写一次（总2）恢复 Original 并清空记录**；**离线保存守卫：编辑脏草稿时刷新离线，草稿仍 Editing/dirty；离线 SaveTagsAsync 返回 false、零写入（calls0）、标签不改、无 Undo、Notice 含离线/草稿已保留、工作区 Editing 快照含 DraftTag 且 hasPendingWrite=false；恢复在线刷新后仍 Editing/dirty 且不自动保存，显式 Save 才写一次（calls1）成功、生成 Undo 且清 pending**；**离线核对：待确认保存在读回失败后，离线刷新仍保持 PendingConfirmation；离线 Reconcile 读取失败时仍为 Pending、零写入（calls1）、无 Undo、Notice 提示核对失败/仍未确认且工作区快照保留；恢复在线刷新后仍 Pending 不自动重放，再次 Reconcile 只读确认（calls1）→Idle、生成 Undo 并清 pending**；**离线开始编辑守卫：已有保存 Undo 后离线刷新，BeginTagEditingAsync 被拒绝（Idle、非编辑、零写入、LastTagUndo/工作区保留、Notice 含离线与禁用/刷新）；恢复在线刷新后 Begin 进入干净 Editing（无自动写），新增 OnlineDraft 并显式 Save 才写第二次成功、生成 Undo before [Original,DraftTag]/after [Original,DraftTag,OnlineDraft]，清 pending 并持久化**；真实 EditorPrefs 旧视图偏好迁移/夹取/旧键保留与 v2 键优先，项目 JSON 旧导入目录迁移/非法回退/旧值保留/已有文件优先；真实 `PreviewService` 对损坏原图报告明确错误、不发布伪资源，随后有效 16×16 PNG 正常加载且清空素材释放资源；真实控制器刷新时模拟 EAGLE 离线保留上次快照/结果/选中、显示离线阻断应用，模拟恢复后重新连接；Material/SerializedProperty 写入与 Undo；JSON 工作区空占位归一化；10k/40k/100k 内存目录查询微基准与 `Size` 排序的 culture-aware 名称/ID 平局等价回归；真实 EAGLE 4.0.0 的 1218 项只读目录与真实原图 100% 解码；隔离 EAGLE 测试库专用条目标签保存→撤销→回读（原库 1218 项未改，原库与测试条目标签已核对恢复）。
- `CatalogQueryEngine` 的 `Size` 排序先为本查询准备 culture-aware 名称排序键，再用整数大小与排序键比较，保留名称忽略大小写与 ID Ordinal 平局规则；新增 .NET 与真实 Unity 等价测试。真实 Unity 2023.1.20f1c1 微基准（3 预热 + 15 轮，p95 最近秩）优化前→后：40k `png`+Size 降序重排 p95 211.6→179.3ms（-15.2%）、100k 628.7→450.9ms（-28.3%）；10k 小数据集 36.4→45.3ms 有 +8.9ms 排序键开销回退。40k 条目快照构建约 97ms、快照增量约 20.5 MiB；40k 全量默认 p95 63.1ms、`hero` 搜索 25.1ms、多词 48.1ms、分类内 26.7ms、精确单条 8.9ms；100k 快照增量约 48.9 MiB、构建约 261ms，全量默认 159.1ms、Size 重排 450.9ms。**该探针只覆盖内存查询引擎，不含 UI/缩略图/IO/Profiler；Size 重排仍高于 100ms 引擎预算，不构成计划 10.3 的完整性能验收**。
- Windows 64 Player 边界探针（Unity 2023.1.20f1c1，隔离副本）：普通脚本字段引用 `[EagleTexture]`，`BuildPipeline.BuildPlayer` 结果 `Succeeded`、`errors=0`、`warnings=1`、76,061,860 bytes、约 31.3s；运行构建的 Player 退出码 0，日志 `EAGLE_PLAYER_BOUNDARY PASS hasAttribute=True editorType=absent yedanAssemblies=Yedan.EagleTexturePicker.Annotations platform=WindowsPlayer`。仅验证 Windows Mono/默认构建路径，不代表 IL2CPP、其他平台或完整业务场景；探针脚本与结果存入验收证据目录。
- Assets 整目录安装回归（Unity 2023.1.20f1c1 全新隔离工程，UPM 清单无插件依赖）：完整包根目录复制到 `Assets/EagleTexturePicker`，实际导入编译出 `Yedan.EagleTexturePicker.Annotations.dll`、`Yedan.EagleTexturePicker.Editor.dll`、`Yedan.EagleTexturePicker.Tests.dll`（exit 0，无 error/warning CS）；默认 EditMode 全套 16 个中 10 通过、0 失败、0 错误、6 个 opt-in 跳过，UXML/USS 经 Assets 相对路径导入可用。
- v0.5.0 → v0.6.0 清理升级回归（Unity 2023.1.20f1c1 全新隔离工程）：从固定 `7c678f6` 基线提取 10 个旧 Editor `.cs` 放入 `Assets/Editor/EagleTexturePicker`，旧版导入 exit 0（约 36.7s）；按迁移文档删除旧文件/`.meta`/空目录（剩余旧名文件 0），再放入完整 `Assets/EagleTexturePicker`。首次重导入 exit 0，Tundra 旧构建图先报告 10 条已删除旧源的短暂 `CS2001`，随后同一进程自动追加重编译并生成 Annotations/Editor/Tests；第二次刷新重导入 exit 0（11.5s）无 error/warning CS，旧 `Assembly-CSharp-Editor.dll` 不再存在，默认 EditMode 仍为 16 个中 10 通过、0 失败、6 opt-in 跳过。该短暂 `CS2001` 行为已写入迁移文档提示。
- UXML/USS 静态核查：107 个唯一 name、无重复；92 个 C# 查询字面量全部匹配；553 个 USS 规则块无 2022.3 不支持属性。此为静态校验，不是实际布局截图。
- 安装进展：用户明确选择后，已把本仓库作为本地 UPM `file:` 依赖安装到 `Q:\Unity3DWork\TA_Work`，Unity 2023.1.20f1c1 实际解析并编译 Editor/Annotations 程序集（CompileScripts 通过，`Library/ScriptAssemblies` 存在）；同时由真实导入补齐根文档/图片资产 `.meta`。
- 仍未实测：Unity 2022.3、桌面三入口点击/真实键盘鼠标/布局截图与 DPI、完整 GUI 主闭环、真实故障注入、PlayMode/域名重载、手工改过 v0.5 源码的移植、UPM 缓存/只读包、IL2CPP/其他平台/完整业务 Player、完整 Profiler/性能目标；真实 EAGLE 写入只在隔离库进行。详见 [验收报告](Documentation~/acceptance/v0.6.0-acceptance.md)。

### 未包含（v0.7+）

跨目录来源追踪与已有资产更新、内容指纹、序列帧、平铺、用途预设、真实项目材质/粒子预览、批量标签、redo、自动重试队列、macOS 解码与安装；没有原子 CAS/多人并发保证。

## [0.5.0] — 2026-12-18

- 基线版本：`main` 提交 `7c678f64580a63ad27fbe8d6b7deb28bc1d2f845`，后台并行缩略图解码、可调预览/密度、显式单条目标签与一次撤销、ID 复用与 Undo。固定基线的旧功能、旧风险与旧契约审计见 [M0 基线记录](Documentation~/acceptance/M0-baseline.md)。
