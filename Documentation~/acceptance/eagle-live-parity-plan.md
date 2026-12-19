# Eagle 当前原生窗口 · 1:1 视觉与交互对照基线

日期：2026-12-19（Asia/Shanghai）
授权：用户明确授权调用本机 Eagle 原生应用，并一一对照实现 1:1 像素复刻（含交互与操作）。
本轮只做只读观察，不写入 Eagle 素材、标签、注释或目录。

## 1. 已观察到的原生基线

- 应用：`C:\Program Files\Eagle\Eagle.exe`，运行中。
- 主窗口 CUA bounds：`1309 × 800`；另一个小 `Eagle` 窗口为后台页，未操作。
- 主窗口 URL 状态：`#!?view=folder&folder=MXUJ8IK5FK2AC&page=1`，当前原生目录“地裂贴图”。
- 当前原生选中项：TGA 缩略图 `dilie_279`，右侧详情显示 256 × 256、TGA、256.04 KB。
- 可访问性树只能提供很浅的 Web 文本（如“筛选”、“搜索...”和部分缩略图标签），主要视觉证据来自真实窗口截图。
- 基线截图：[eagle-live/01-eagle-native-baseline-1309x800.png](./evidence/eagle-live/01-eagle-native-baseline-1309x800.png)。

## 2. 从实机截图得到的布局与色彩硬事实

对真实截图逐像素扫描（原生截图为 1309×800 窗口像素）：

- 左侧栏约 **239px**：连续背景 `(31,32,35)`（`#1F2023`），含顶部菜单/库标记/我的图库、完整导航、文件夹树、底部筛选框。
- 中央工作区：约从 x=240 到 x≈1068；主背景 `(24,25,28)`（`#18191C`）。
- 右侧详情 Inspector 约 **239px**：从 x≈1070 到右缘 1308，背景同样 `(31,32,35)`，在截图中**常驻可见**且有完整缩略图/元数据/标签/文件夹/注释/导出。
- 主浮层/边框参考色还包含 `#353639`、卡片/输入表面 `#242528`、选中蓝 `#3297FF`、正文 `#E1E3E5`。
- 原生顶部工具条、中央图墙和右 Inspector 同属同一个应用内容窗口；Unity 插件的 OS 标题栏 + Editor tab 是额外宿主 chrome，不能直接当成 Eagle 内容。

## 3. 当前插件与原生实机的主要差距（按可见影响排序）

| 区域 | 原生实机 | 插件当前 | 状态 |
|---|---|---|---|
| 整体三分栏 | 左239 + 中约830 + 右239 常驻 Inspector | 左+中；无右常驻 Inspector | 未达到 |
| 右侧 Inspector | 大预览、色板、文件名输入、注释、URL、添加标签、目录 chip、评分/尺寸/文件大小/格式/日期、导出 | 有的详情藏在侧滑面板，字段与布局不同 | 未达到 |
| 左侧导航 | 全部/未分类/未标签/最近使用/随机模式/资源社区/标签管理/回收站 + 智能文件夹 + 文件夹树 + 底部筛选 | 全部素材/未分类/未标签 + 文件夹分区/树 + 筛选 | 部分 |
| 顶部工具条 | 历史箭头、范围标题、密度滑轨、多个视图/筛选 icon、搜索框+相机 | 历史箭头、标题/计数、减号滑轨加号、排序/搜索 | 部分近似 |
| 缩略图卡片 | 左上格式字样、极暗 tile、右下/下方文件名与分辨率、蓝色选中 | 已加格式徽标、居中两行信息、蓝框/蓝底名 | 近似，未逐像素 |
| 菜单/预览 | 原生右键、排序筛选、全屏预览等行为待取样 | 自建树形菜单/预览，有真实操作但非逐项对照 | 未证明 |
| 字体/栅格/DPI | Electron/Chromium 文本渲染与图标资产 | Unity UI Toolkit 字体与程序化图标 | 尚未做到像素一致 |

> 结论：此前“Eagle-style/high-fidelity”检查点只能视为视觉方向上的部分近似，**不能宣称 1:1**。之前的自动目标继续有效，但验收门槛提高为原生实机一一对照。

## 4. 需区分三种“1:1”，避免把不可比范围混在一起

1. **内容画布 1:1**：在相同 DPI/窗口内容尺寸下，插件 `workbench-root` 的布局几何、颜色、尺寸、间距、组件层级、状态色与原生 Eagle 对应区域一致。这是本轮可追求且有可测门槛的主目标。
2. **宿主外观**：Unity Editor 的 OS 标题栏/tab 属于宿主，不是插件可无侵入修改的皮肤；不纳入插件内容像素一致承诺，但测试截图须明确裁切/对齐。
3. **交互与功能 1:1**：同一任务在原生中的入口、选择、悬停、菜单、预览、拖拽、标签/注释、评分、导出等行为及取消/恢复都要逐项实测；目前仅观察了原生一个静止状态，绝大多数动作仍是未知，不能由画面推定。

## 5. 下一步取证顺序（不修改用户素材）

1. 固定原生窗口尺寸/缩放与库状态；分别截取无选中、选中、hover、右键、搜索聚焦、密度变化、目录切换、预览打开状态。
2. 对每个状态记录：触发、可见变化、读屏/文本、取消/恢复、是否写入数据（写入类只在可撤销且授权明确时做；不批量改用户库）。
3. 以同一素材集与同一像素画布尺寸，逐一改插件：先常驻右 Inspector/三分栏和缺失导航，再工具栏/卡片像素/字体图标，最后交互状态机。
4. 每个修复运行：真实 Unity 自动回归 → TA_Work 重编译实屏 → 与原生基准同尺寸截图/像素测量 → 记录“通过/近似/未实现”。

## 6. 当前诚实状态

- 原生基线：已真实取得并归档（1张）。
- 原生交互全矩阵：未开始；1:1 像素复刻：未达到。
- 最近自动回归（加右 Inspector/新基线前代码）：真实无图形73=64通过+9跳过，0失败；真实图形panel3/3；API桩0/0。
- 版本仍为 `com.yedan.eagle-texture-picker@0.6.0` 候选。

## 7. 2026-12-19 · 放弃旧布局后的第一项结构重建（常驻右 Inspector / 三栏）

- 用户明确“旧的界面布局和决策不需要保留”，因此不再保留旧“左栏+图墙、详情收起”的结构或可调左栏偏好作为设计约束。
- 新增 `v2-inspector-rail`（239px，#1F2023），左侧栏也按原生实测固定239px；右侧常驻 Inspector 包含预览区、素材名、注释、URL、标签、文件夹、基本信息；随选择刷新，缩略图异步完成后只刷新预览不重建图墙。
- 注意：右侧首版目前是结构/只读展示骨架，注释/URL/标签/文件夹/评分/日期字段尚未全部做成原生编辑控件，也未完成像素级间距/字体；不能标 1:1。
- 真实 TA_Work 最新重编译：[eagle-live/02-plugin-rebuilt-three-column-1264x712.png](./evidence/eagle-live/02-plugin-rebuilt-three-column-1264x712.png)。可见左侧239、中间图墙、右侧常驻 Inspector。当前 Unity 窗口为1264×712（宿主标题/tab另占顶部），而原生 Eagle 为1309×800；插件中间宽度因此约786，原生约830，需在固定对照画布尺寸后再逐像素校准；宿主 chrome 对高度亦需明确裁切基准。
- 自动回归：无图形73=64通过+9跳过，0失败；真实图形 EditorWindow panel 3/3通过（旧断言更新的窄视口比例容差为物理像素取整范围，不放松累计边界/像素对齐断言）；API桩0/0。
- 下一步：把右侧只读骨架替换为可交互原生字段；调整固定对照画布到1309×800内容尺寸；继续补全左栏原生导航并逐状态实机操作取样。

## 8. 原生右键菜单与文件夹 Inspector 实机取样（已授权只读观察）

- 在原生1309×800窗口的图墙空白处右键，真实打开画布上下文菜单：[eagle-live/04-eagle-native-canvas-context-menu.png](./evidence/eagle-live/04-eagle-native-canvas-context-menu.png)。
- 原生上下文菜单并非旧插件的单列命令树，而是**布局/显示设置面板**：
  - 布局方式：`自适应`下拉（配布局图标）
  - 缩略图：`性能 | 质量`分段切换
  - 排列方式：`使用全局设置`下拉 + 升降序图标
  - 开关列表（蓝色 ON / 灰色 OFF）：显示名称、显示简介（右侧`尺寸`下拉）、显示扩展名、显示扩展名标签、显示标注数、显示子文件夹内容、显示侧栏、显示检查器
  - 底部`刷新`按钮
- 原生将显示名称/简介/扩展名/扩展名标签/标注数/侧栏/检查器作为可切换显示状态；当前插件把这些写成固定布局，必须改为真实可切换状态才能做到交互一致。
- 右键空白同时清除选中项，右侧 Inspector 自动切换为**文件夹 Inspector**：[eagle-live/03-eagle-native-folder-inspector-no-selection.png](./evidence/eagle-live/03-eagle-native-folder-inspector-no-selection.png)。显示文件夹名`地裂贴图`、描述输入、基本信息（文件数27、占用空间4.97MB、添加日期、密码保护设置）、导出文件夹按钮；无大图预览/标签/评分。说明右侧面板是“选中素材 / 当前文件夹”双状态，不是只显示空占位。
- 点击左栏空白已关闭菜单；原生选中项现处于被清除后的文件夹状态（这是本轮授权操作留下的可见UI状态，未写入任何素材/标签/文件夹数据）。
- 下一步实现优先级据此更新：1) 右键布局显示面板及真实显示开关；2) 右侧素材/文件夹双 Inspector 与可编辑字段；3) 1309×800固定画布；4) hover/double-click/卡片菜单等继续逐项取样。

## 9. 原生布局/显示面板首版移植（待TA_Work重编译实屏）

- 空白处右键已改走 `ShowEagleCanvasLayoutMenu`，不再显示旧“图墙”命令树：包含“布局方式/显示选项”分组、自适应三档密度切换、刷新按钮、ON/OFF开关行。
- 偏好模型新增并默认初始化原生显示选项：显示名称、显示简介·尺寸、显示扩展名、显示扩展名标签、显示标注数、显示子文件夹内容、显示侧栏、显示检查器；旧偏好无这些字段时迁移到原生默认（元数据全ON、子文件夹OFF、双侧栏ON）。
- 已接真实行为：关闭显示名称/简介会隐藏对应文字并重算元数据带高度（两者均关时0）；关闭显示扩展名会去掉卡片文件名扩展名；关闭显示扩展名标签隐藏卡片左上徽标；显示标注数在素材有注释时显示右上 ✎ 标记；显示侧栏/显示检查器真实隐藏/恢复对应栏与分隔线并让图墙重排；自适应按钮循环现有三档密度；刷新调用RefreshCatalogAsync。
- `showSubfolderContents`目前只持久化偏好，尚未接入查询引擎的原生子文件夹过滤语义，不能算交互完成；性能/质量缩略图质量模式、排列方式下拉/升降序也尚未实现。后续须继续补齐。
- 自动化：真实无图形 **73=64通过+9跳过，0失败**；真实图形panel3/3；桩0/0。
- 本轮真实TA_Work仍是旧编译（右键仍弹出旧“图墙”树形菜单）；已用左栏空白关闭菜单恢复工作台。没有把旧菜单截图作为新面板实屏证据；待TA_Work重编译后右键验证每个开关。

### 9.1 右键入口遗漏定位与修复

- 实机再次右键墙左边距仍出现旧“图墙”命令树；检查代码发现新面板只接到了 `JustifiedGridWallView.BlankRightClicked`，但 `OnWallPointerDown`/`OnRootPointerDown` 仍直接调用旧 `ShowMenuAt(_commands.Build(Blank))`，且会先截获右键。已把这两个入口也切换到 `ShowEagleCanvasLayoutMenu`，彻底移除空白区旧菜单调用。
- 修复后真实无图形全套仍73=64通过+9跳过，0失败；桩0/0。CUA 当前工作台窗口仍显示旧菜单（TA_Work未完成新程序集重载），已再次点击空白关闭；不将旧画面当新面板通过证据。

### 9.2 “显示子文件夹内容”尝试接入及回退

- 曾尝试把该开关直接接到 CatalogQueryEngine（默认 OFF），真实回归出现10项既有功能测试失败：标签编辑/冲突/Undo/离线恢复等用例依赖选择父目录时仍能解析子目录素材，属会破坏现有绑定/标签业务的行为变化，而不是纯视觉决策。
- 已回退该查询语义接线，CatalogQueryEngine恢复原有父子目录包含行为；该开关目前仍仅保存显示偏好，**不算完成**。后续必须在保留现有业务正确性的前提下，先与用户可用性/业务范围确认原生默认 OFF 是否适用，或仅在目录浏览显示层过滤而不破坏素材编辑目标解析。
- 回退后最终真实无图形全套恢复 **73=64通过+9跳过，0失败**；桩0/0。

## 10. 真实TA_Work重编译后的布局/显示面板逐项验证（完成一项真实交互对照）

- 程序集重载后真实工作台右键图墙 padding 成功弹出新面板，不再出现旧“图墙”菜单：[eagle-live/05-plugin-layout-display-panel-default.png](./evidence/eagle-live/05-plugin-layout-display-panel-default.png)。显示“布局与显示”、布局方式自适应状态、ON/OFF显示选项与刷新，默认与原生菜单语义一致（当前为分组按钮列表，视觉尚未做原生开关/下拉逐像素）。
- 真实点击“显示扩展名标签”：文字变OFF，所有卡片左上PNG等格式徽标立即消失，图墙不重建为旧样式：[eagle-live/06-plugin-layout-badge-off.png](./evidence/eagle-live/06-plugin-layout-badge-off.png)。
- 继续真实点击关闭“显示名称/显示简介·尺寸/显示扩展名”：文字全部变OFF，卡片只剩图像tile，自动去掉整条46px元数据带并按可用高度重新排成更紧凑行，图像比例保持：[eagle-live/07-plugin-layout-metadata-off-compact.png](./evidence/eagle-live/07-plugin-layout-metadata-off-compact.png)。
- 继续关闭“显示侧栏”：整个左栏消失，图墙扩展到全宽；再关闭“显示检查器”：右栏与分隔线消失，图墙再次扩展，顶部工具条同步重新排布：[eagle-live/08-plugin-layout-both-rails-off-fullwall.png](./evidence/eagle-live/08-plugin-layout-both-rails-off-fullwall.png)。
- 随后把上述六项逐一恢复ON并关闭面板，确认双侧栏、文件名/尺寸、扩展名、格式徽标与三栏布局全部恢复：[eagle-live/09-plugin-restored-default-three-column.png](./evidence/eagle-live/09-plugin-restored-default-three-column.png)。显示偏好已由真实点击写入并持久化。
- 仍只算部分：原生性能/质量分段、排列方式下拉/升降序、下拉式简介选择、子文件夹内容真实查询语义、原生精确开关/下拉样式尚未完成；右侧素材/文件夹 Inspector 的编辑交互仍是下一大项。1:1总体仍未通过。

## 11. 右侧 Inspector 双状态：素材 / 当前文件夹

- 按原生实机观察新增无选中素材时的文件夹 Inspector：隐藏预览占位、URL、标签、文件夹分区，显示当前范围名（文件夹名/未分类/未标签/全部素材）、“描述”占位，以及基于真实 CatalogSnapshot 计算的文件数、占用空间、类型文件夹；选中素材时恢复预览、标签、文件夹与素材基本信息。
- 原生右键空白会清除选中并切到文件夹 Inspector；插件在 `ShowEagleCanvasLayoutMenu` 中调用新增 `PickerSessionController.ClearSelectionForCanvasMenu()`（活动标签事务中不隐式丢弃草稿），清空真实选中/工作区记录并刷新预览绑定。
- 自动回归：真实无图形 **73=64通过+9跳过，0失败**；图形panel沿用3/3；桩0/0。
- 最新一次真实CUA右键已看到新布局面板，但右栏仍显示旧素材内容，说明该次活动域尚未包含文件夹Inspector/清选中最新修改；已关闭面板。没有把旧右栏当双状态实屏通过证据；待下一次TA_Work重载后验证素材→文件夹→再选素材切换。

### 11.1 常驻 Inspector 首两个真实交互入口

- 选中素材后，右侧常驻预览图可点击打开现有大图预览（与原生点击预览区的方向一致），带tooltip；右侧标签字段可点击打开现有真实标签编辑器（不会自动保存/写入），带tooltip。
- 真实TA_Work再次右键已看到新布局/显示面板及全部显示状态，但右栏仍是旧选中素材内容：活动程序集虽出现 `RefreshFolderInspector` 名称，却未包含 `ClearSelectionForCanvasMenu`，且嵌入包Controller源文件时间晚于该DLL，证明本次编译未覆盖最新文件夹Inspector/清选中修改；菜单已点击外侧关闭恢复。不能把此帧当双状态实屏通过证据。
- 自动回归：真实无图形 **73=64通过+9跳过，0失败**；API桩0/0。预览/标签点击仅完成接线与加载编译，尚未实屏操作验证。

## 12. 排列方式与方向接入

- 布局/显示面板新增“排列方式”分组：排序按钮在现有五种真实排序（相关度/最新、名称、最近修改、分辨率、文件大小）间循环；方向按钮切换升序↑/降序↓，偏好持久化。
- CatalogQuery 新增 Descending；查询引擎先执行现有排序，再在 Descending 时整体反转最终结果，保持分页/虚拟化读同一真实序列；查询签名包含方向，防止缓存/锚点串用旧顺序。
- 新增纯测试：名称默认/降序完全相反，Size 模式降序是默认排序的精确反转，签名不同。真实无图形全套 **74=65通过+9跳过，0失败**；真实图形 panel 3/3；API桩0/0。
- 尚未完成：原生“使用全局设置”下拉外观、升降序图标按钮、性能/质量缩略图质量分段、子文件夹过滤与右侧 Inspector 可编辑字段；新排序按钮/方向实屏待TA_Work重载确认。

## 13. 双 Inspector、排序与方向真实TA_Work验证（最新程序集）

- TA_Work程序集现包含 `ClearSelectionForCanvasMenu`/`RefreshFolderInspector`/`SetSortDirection`。真实右键图墙padding后，选中项被清除，右侧立即从素材 Inspector 切换为文件夹 Inspector：标题“全部素材”、描述占位、基本信息“文件数 2,707 / 占用空间 306.94 MB / 类型 文件夹”，素材预览/标签/文件夹归属隐藏；同时布局面板出现“排列方式”排序“名称”与“方向 升序↑”：[eagle-live/10-plugin-folder-inspector-layout-sort.png](./evidence/eagle-live/10-plugin-folder-inspector-layout-sort.png)。
- 真实点击“方向”按钮后文字变“降序 ↓”，图墙实际重排为逆序（顶部从 tongue_trail… 变为 yellow_light… / whip_trail… 等逆序内容），文件夹 Inspector 保持：[eagle-live/11-plugin-folder-inspector-direction-desc.png](./evidence/eagle-live/11-plugin-folder-inspector-direction-desc.png)。
- 再次点击恢复“升序 ↑”，点击面板外关闭，再真实点击图墙第一张卡片：图墙恢复升序、蓝色选中框/蓝底文件名恢复，右栏切回素材 Inspector（`tongue_trail_a_sheet_purple`、预览、标签、文件夹`特效纹理 / Texture2D`、尺寸512×128、文件大小23KB、格式PNG、修改时间）：[eagle-live/12-plugin-material-inspector-reselected.png](./evidence/eagle-live/12-plugin-material-inspector-reselected.png)。
- 至此，原生观察到的“素材 Inspector ↔ 空白右键清除选中→文件夹 Inspector”、排序方式切换与升降序真实操作在插件中完成了一轮真实双向验证。未完成项仍是布局面板视觉的开关/下拉/分段外观、性能质量模式、子文件夹显示语义、右侧字段编辑及1:1像素测量。

### 13.1 右侧 Inspector 的“＋ 添加标签”原生式按钮

- 素材 Inspector 标签标题/标签文本下新增独立全宽按钮 `＋ 添加标签`（#2A2C31/#353639/圆角4），点击进入真实标签编辑器；文件夹 Inspector 模式下隐藏该按钮。保留标签文本点击入口与tooltip。
- 自动化：真实无图形 **74=65通过+9跳过，0失败**；API桩0/0。真实TA_Work窗口仍为上一重载，尚无该按钮实屏帧；待重编译后点击验证进入标签编辑器（不自动写入）。

## 14. “性能/质量”缩略图真实模式 + 实机发现的缓存键问题

- 面板新增“缩略图：性能｜质量”真实模式。质量档 max decode=512（保持现有清晰度），性能档 max decode=256，先完成原有真实解码/缓存预算/释放流程；偏好持久化且旧偏好迁移默认质量档。
- 缓存/队列键加入 `quality-high` / `quality-fast`；Configure 检测模式变化后清空队列/缓存并 epoch++，避免两档缩略图混用。自动测试扩展验证两档键不同。
- 期间实机自检发现：切到性能档时旧活动构建只出现灰色空缩略图。定位为缓存键已改变但 `JustifiedGridWallView` 的 displaySignature 未含 thumbnailQuality，重建未触发，卡片仍持旧键/旧已销毁纹理。已把 quality 位加入刷新与重建两处 displaySignature；全套回归74=65通过+9跳过。
- TA_Work DLL 时间戳23:41:56早于 Grid 修复文件23:42:39，最后真实操作仍是修复前构建：性能档一度灰图，已点击恢复质量档并关闭面板，确认缩略图恢复且右栏回到全部素材文件夹 Inspector；不把恢复后的画面当作性能档通过。性能档最终实屏仍待重编译后复验。
- 实机确认新“＋ 添加标签”按钮已显示在右 Inspector 标签区下方；点击进入标签编辑器尚未实屏操作。

### 14.1 性能档解码真实自动化补证

- 新增真实 Unity 测试 `ThumbnailService_PerformanceModeDecodesBoundedTextureAndUploads`：生成512×256真实PNG，配置 performance档，FreeImage真实解码输出必须256×128、RGBA长度正确、无解码错误、通过普通缓存上传并可取得256px纹理。测试通过，排除性能解码链路产生灰图的可能。
- 完整回归：真实无图形 **75=66通过+9跳过，0失败**；API桩0/0。性能档在TA_Work中仍待重编译后复验；当前程序集时间戳23:41:56早于Grid修复，故未把灰图前态当通过。真实窗口已关闭面板并恢复质量档/文件夹Inspector。

### 14.2 性能档实机仍为旧域 + displaySignature抽成可测函数

- 再次实机检查确认TA_Work活动程序集文件时间仍为23:41:56，早于Grid签名修复；点击性能档仍显示修复前灰图。已恢复质量档并关闭面板，真实窗口回到正常缩略图/文件夹Inspector，没有将旧域结果当作修复失败或通过。
- 将图墙显示签名抽为 `JustifiedGridWallView.DisplaySignatureFor(PickerDisplayPrefs)` 并新增纯测试 `GridDisplaySignature_ChangesForEveryVisibleOptionIncludingQualityMode`：6个显示/质量位每一位变化都产生不同签名，尤其thumbnailQuality变化必须重建行/卡片以匹配新缓存键。
- 最终真实无图形全套 **76=67通过+9跳过，0失败**；V22专项11/11；API桩0/0。

## 16. 常驻 Inspector 两个交互入口的真实操作验证

- 重新选中 `tongue_trail_a_sheet_purple` 后，真实点击右侧常驻 Inspector 的预览缩略图，成功打开现有全屏预览：标题、居中按比例图像、Fit降采样说明、RGB激活态/A/底色/适合/原图/固定为参考筹码可见：[eagle-live/13-plugin-inspector-preview-opened.png](./evidence/eagle-live/13-plugin-inspector-preview-opened.png)。
- 点击预览右上“关闭”恢复三栏/素材 Inspector；再真实点击右侧“＋ 添加标签”按钮，成功打开真实标签编辑器侧栏（标题`标签 · tongue_trail_a_sheet_purple`，橙色提示“编辑草稿·关闭弹层不会丢弃未保存标签。”，无标签状态、输入框聚焦、添加/保存/重新核对/撤销/放弃等真实控件）：[eagle-live/14-plugin-inspector-tag-editor.png](./evidence/eagle-live/14-plugin-inspector-tag-editor.png)。
- 点击标签面板“关闭”，没有输入或保存任何标签；右侧恢复素材 Inspector，图墙蓝框/蓝底文件名与三栏布局保持：[eagle-live/15-plugin-after-tag-editor-close.png](./evidence/eagle-live/15-plugin-after-tag-editor-close.png)。未向 Eagle 写入数据。
- 仍待重载验证：性能档缩略图最终实屏、右侧其它字段（名称/注释/URL/文件夹/评分）的真实编辑。自动回归仍以上次完整76=67通过+9跳过、桩0/0为准，本轮仅实屏操作/证据归档。

### 16.1 真实 EditorWindow panel 验证质量切换确实重建卡片

- 在真实 Justified panel 测试中新增断言：记录当前 `j00` 卡片引用，调用 `SetThumbnailQuality(!originalQuality)`，强制经过多帧后必须得到新的卡片引用，证明质量切换会按新缓存键重建卡片，而不是保留旧纹理；随后恢复原质量并等待正常重建。
- 真实图形 EditorWindow panel 复跑 **3/3通过**；桩0/0；完整无图形回归保持 **76=67通过+9跳过，0失败**。TA_Work活动程序集仍是23:41旧构建，性能档最终实屏仍待重载确认；自动化层已覆盖此前“卡片不重建→旧纹理灰图”的根因路径。

## 17. 性能档缩略图真实恢复 + 标签会话后的空白右键修复

- TA_Work程序集更新到23:50:11后，真实点击“性能”档：面板文字变“● 性能｜质量”，图墙所有缩略图正常加载（不再灰屏），画面与质量档可用性一致，右栏素材 Inspector 保持：[eagle-live/16-plugin-performance-thumbnails-verified.png](./evidence/eagle-live/16-plugin-performance-thumbnails-verified.png)。随后点击恢复“质量”档并关闭面板，真实图墙/缩略图正常。
- 实机同时发现：从右侧打开并关闭标签编辑器后，即使未输入/未修改标签，右键空白仍无法切换到文件夹Inspector（右栏停留素材）；原`ClearSelectionForCanvasMenu`只要IsEditingTags就一律返回。这是上轮保护草稿策略过宽。
- 已收紧：只有**未修改且非Busy、非Conflict/PendingConfirmation/NotApplied/Saved**的标签会话才允许由原生空白右键取消；任何有草稿/待确认/已保存未完成状态的会话仍隐式保留，不丢标签数据。完整真实无图形回归76=67通过+9跳过，0失败；桩0/0。该最新调整的实屏复验待TA_Work下一次重载。

## 18. 可量化像素差距（原生1309×800 vs 当前插件1264×712）

阶段性验收口径与逐项证据索引另见 [eagle-live-parity-report.md](./eagle-live-parity-report.md)：总判定为**整体1:1尚未完成**，不将局部真实通过项合并成错误完成声明。

Pillow 对归档真实截图中线 y=h/2 做逐像素采样（非“看起来接近”的口头判断）：

| 项目 | 原生 01 截图 1309×800 | 插件 12/16 截图 1264×712 |
|---|---|---|
| 左栏宽 | 239px（x0..238），纯色 (31,32,35) | 239px（x1..239），纯色 (31,32,35) |
| 中央图墙宽（含内部边界） | x240..1068，约830px | x240..1022，约783px |
| 右 Inspector 宽 | 239px（x1070..1308） | 239px（x1024..1262） |
| 分界颜色 | (49,49,52) | (48,50,56)/(53,54,57)，1px左右抗锯齿差 |
| 右栏底色 | (31,32,35)=#1F2023 | (31,32,35)=#1F2023 |
| 图墙底色 | (24,25,28)=#18191C | #18191C（卡片占位/图像处另为素材像素或灰色） |

- 两侧栏宽度与主底色已精确对齐；中央宽度主要差在插件窗口仅1264宽（中心比原生窄47px），不能把不同窗宽的画面直接说成像素一致。要作最终1:1对照，需先把Unity宿主外层含OS标题栏/Editor tab与Eagle app chrome的内容区尺寸拆清并在1309×800内容画布重采。
- 高度与垂直结构仍不同：插件外截712高且含Unity宿主标题栏，原生800高且有自己的顶部app工具区；字体栅格、工具栏图标、控件圆角/内部padding、缩略图尺寸与间距未逐像素一致。
- 因此当前只能声明“布局骨架/色彩/部分交互真实一致且已取证”，**不能声明整体1:1像素复刻完成**。本轮最新清会话修复尚未重载，实屏复验继续待下次活动编译。

## 19. 安全取消标签会话规则抽成纯函数并覆盖

- `CanDismissTagSessionForCanvasMenu(draftIsDirty, busy, state)`：允许Idle/Editing且未修改、非忙碌；拒绝任何脏草稿、忙碌、Conflict、PendingConfirmation、NotApplied、Saved。`ClearSelectionForCanvasMenu` 只有该函数为true才取消`_tagSession`并进入清除选中，否则保留旧行为。
- 新增回归 `CanvasMenu_MayDismissOnlyUntouchedSafeTagSessions`；V22专项12/12，全套真实无图形 **77=68通过+9跳过，0失败**；桩0/0。TA_Work活动DLL仍为23:50:11，最新取消安全逻辑/清选中修复待实机重载复验；没有把纯函数通过当作实屏通过。

## 20. 未修改标签会话后的原生空白右键实屏通过

- 通过Unity主窗口Ctrl+R触发TA_Work刷新（真实主窗口底部显示Compiling Scripts，DLL更新至23:54:53），工作台保留旧标签草稿提示“已重新读取最新值并恢复标签草稿。”、右栏仍为素材Inspector。
- 真实右键图墙padding后：选中被清除，右栏立即切到“全部素材”文件夹Inspector（描述、文件数2,707、占用空间306.94MB、类型文件夹），并弹出布局/显示面板：[eagle-live/17-plugin-rightclick-after-untouched-tag-session.png](./evidence/eagle-live/17-plugin-rightclick-after-untouched-tag-session.png)。随后点击面板外关闭，真实工作台保持文件夹Inspector/三栏可用状态。
- 这补齐了上轮实机发现的边界：打开并关闭未修改标签编辑器后不再是持久阻塞；脏草稿/忙碌/冲突/待确认/未应用/已保存保护规则仍由纯回归锁定。自动回归保持77=68通过+9跳过、桩0/0。

## 21. 顶部工具栏搜索入口实屏抽查

- 真实点击新三栏顶部工具栏的搜索图标（放大镜），打开深色“搜索素材”浮层：输入框蓝色焦点边框、搜索/清空操作可见：[eagle-live/18-plugin-toolbar-search-popup.png](./evidence/eagle-live/18-plugin-toolbar-search-popup.png)。关闭/退出后图墙仍为全部素材2707，文件夹Inspector与三栏保持。
- 通过CUA后台`typeText`输入`tongue`后点击原搜索按钮位置，未观察到浮层保留/结果筛选生效：浮层已消失、列表仍2707。不将后台键盘输入算作搜索功能真实通过；搜索查询/清空/键盘交互仍需前台可验证输入与原生状态对照。工具栏搜索点击入口本身已实屏确认。

## 22. 用户追加：移除悬浮橙色恢复提示，并入底部信息栏；缩放语义不变量

- 删除了此前绝对定位、悬浮在底部工具条上方的 `.v2-notice-label`。`v2-notice-label` 现是 `v2-bottom-bar` 内的信息项（位于选中文案/尺寸之后、右侧搜索/预览/更多/导入图标之前），样式改为单行 `v2-bottom-notice`、可省略、可点击关闭，不再用绝对定位/圆角黑底toast遮挡底部按钮。
- 无修改标签会话恢复提示“已重新读取最新值并恢复标签草稿。”仍由同一 controller notice 机制输出，现在只在底部信息栏内显示；不改变标签业务语义/不自动写入。
- 测试：结构回归断言notice父节点就是v2-bottom-bar且旧`.v2-notice-label`已消失；真实编辑器panel测试在窗口从初始尺寸实际缩到760×650后断言左/右栏仍239px、右Inspector保持显示、底部信息/操作栏仍32px高且notice仍在底部栏，锚点行和虚拟化正常。真实图形panel **3/3通过**；桩 **0 warning/0 error**；全套保持77=68通过+9跳过、0失败。
- 用户追加的“尺寸可交互调整，但设计/功能语义和图标一一对齐”作为持续验收条件：当前已验证的是缩放时两侧原生239px语义栏、底部栏尺寸与锚点稳定；原生顶部工具图标（云端/闪电/布局/筛选/相机等）与右栏顶部动作图标尚未逐一复刻，不能宣称整体1:1。

## 23. 原生图标与功能语义对齐第一阶段：排列方式、搜索字段、密度滑杆

- 重新用CUA对原生Eagle顶部图标悬停取证：拼图=`插件 P`，闪电=`动作 G`，窗口分栏=`排列方式`，漏斗=`筛选工具 Ctrl Shift F`；相机加号提示=`拖动图片到这里，立即找相似图`。右栏顶部为置顶图钉及窗口级最小化/最大化/关闭按钮（Windows Chrome，不应当伪装成插件内容动作）。
- 实现原生语义的“排列方式”图标（程序化圆角窗口+顶栏/分栏线），替换原文字“排序”按钮。真实点击新图标打开布局/显示面板并**保留当前素材选中**（与空白右键清除选中不同），关闭后选中/右栏Inspector保持：[eagle-live/19-plugin-native-style-arrangement-icon-search-chevron.png](./evidence/eagle-live/19-plugin-native-style-arrangement-icon-search-chevron.png)、[eagle-live/20-plugin-arrangement-icon-opens-panel-preserves-selection.png](./evidence/eagle-live/20-plugin-arrangement-icon-opens-panel-preserves-selection.png)。
- 搜索字段按原生语义扩为294px（可随窗口缩到最小120px）：放大镜+自绘向下chevron+“搜索”全部作为同一入口；此前unicode chevron因字体缺字显示方框、首次自绘方向朝上均已在真实窗口发现并修正，最终向下chevron实屏可见。点击整个字段非按钮区域仍打开原搜索浮层。
- 放大检查发现密度滑杆在最大密度时旋钮/填充按40px步长越出50px轨道，覆盖“＋”按钮。修正为20px步长、最大填充45px、旋钮40px，真实窗口现在清楚显示“− 轨道(旋钮在轨道内) ＋ 排列图标 搜索框”，互不重叠。新增结构回归锁定knob<=40/fill<=50。
- 测试：全套 **77=68通过+9跳过，0失败**；真实图形panel复跑 **3/3通过**（含760×650缩放语义不变量）；桩0/0。图标测试覆盖新增Layout与ChevronDown。
- 仍未对齐：原生“插件/动作/筛选工具”顶部图标与拖动找相似入口、右侧置顶/窗口Chrome属于宿主或尚未接入的功能，不可用假按钮声称一一对应。原生菜单“更多”等内部图标及右侧可编辑字段/色板等仍待继续。

## 24. 筛选工具入口与原生内联筛选栏对照

- 顶部新增自绘漏斗图标`v2-toolbar-filter`，位于排列方式与搜索框之间，tooltip=`筛选工具（Ctrl+Shift+F）`；接Ctrl+Shift+F（stub补shiftKey）和按钮点击，独立锚定在漏斗按钮下，不再错误锚到左下“筛选”。真实点击已打开标题“筛选工具”的弹出菜单：[eagle-live/21-plugin-layout-funnel-toolbar-icons.png](./evidence/eagle-live/21-plugin-layout-funnel-toolbar-icons.png)、[eagle-live/22-plugin-funnel-opens-existing-more-menu.png](./evidence/eagle-live/22-plugin-funnel-opens-existing-more-menu.png)。
- **诚实差距**：只读点击原生漏斗后，原生在工具条下方展开内联筛选栏，包含`颜色 / 标签 / 文件夹 / 形状 / 评分 / 格式 / ＋`，而非弹出菜单；再点漏斗收起：[eagle-live/native-filter-tool-inline-bar.png](./evidence/eagle-live/native-filter-tool-inline-bar.png)。插件目前仅把漏斗接到现有More命令树的筛选相关操作并命名筛选工具，**不等同于原生内联筛选栏**；颜色/标签/文件夹/形状/评分等组合筛选尚未实现，继续列为未完成。
- 自动回归：全套77=68通过+9跳过，0失败；真实图形panel复跑3/3通过（含760×650缩放）；桩0/0。已验证真实按钮打开、关闭并保留选中素材。

## 25. 用户纠正：删除原版不存在的整条底栏；导入主按钮移到右预览图下方

- 直接删除 UXML 中 `v2-hdivider` 与整条 `v2-bottom-bar`（含重复的素材名/尺寸、搜索/预览/更多/旧导入图标）。不再创建任何底部信息/操作栏；名称尺寸只在卡片与常驻右 Inspector 出现，搜索只在顶部搜索字段，预览入口在 Inspector 预览图/右键/键盘Space，避免重复层级。
- `apply-button` 移入 `v2-inspector-content`，顺序紧跟 `v2-inspector-preview / preview-empty`：选中素材时大预览正下方出现全宽32px橙色主操作按钮（程序化导入箭头图标）；未选中/文件夹Inspector隐藏该按钮并随预览一起隐藏；目标绑定、禁用原因、导入/应用业务、Enter快捷键保持原 Controller。橙色只承担主操作，不用于普通模块。
- 上一轮把恢复提示并入底栏的方案被本轮用户要求取代：已无底栏；`v2-notice-label` 仅在右Inspector内按需显示为小型plain文本（无绝对定位/无背景toast/无底栏），既可保留错误/上下文变化状态又不遮挡图墙。常规无提示时不占空间。
- 模块分割线一致性：只剩1物理px的 `v2-vdivider` 与 `v2-inspector-divider` 两条结构竖线，移除 `v2-hdivider`；底栏及其背景/图标CSS已删除，图墙延伸至窗口底部。
- 自动化：结构断言底栏/旧名称/尺寸/底部动作节点不存在，CTA是Inspector preview后的直接兄弟、初始隐藏，选中Flex，未选中隐藏；真实EditorWindow在交互缩到760×650后断言无底栏、右Inspector239px、预览下CTA父节点正确，选中后可见且宽度>150px；全套 **77=68通过+9跳过，0失败**，真实图形panel **3/3通过**，桩0/0。
- 实屏：TA_Work被用户交互调整到1487×712后，底栏已整条消失、图墙底部直达窗口底边、左/右239语义栏与分隔线保持、Inspector橙色导入按钮紧贴大预览下方：[eagle-live/23-plugin-no-bottom-bar-import-under-preview-1487x712.png](./evidence/eagle-live/23-plugin-no-bottom-bar-import-under-preview-1487x712.png)。未点击导入，避免改业务素材。

## 26. 用户反馈：右侧大预览语义与导入按钮尺寸/颜色/风格校准

- 用原生01截图像素实测：右侧栏239px、内容宽约204px（左右约17.5px内边距）；素材大预览约204×200px，底色与侧栏同色`#1F2023`、仅1px深色圆角描边；左上角叠加深色圆角格式徽标（如TGA）。旧插件预览只有122px高、背景#24262A且无徽标，确实不一致。
- 改为 `v2-inspector-preview-frame` 204×200px圆角描边容器，内含等比scale-to-fit的真实缩略图、左上格式徽标（PNG/TGA/DDS等真实扩展名）、加载占位。选中素材时显示；文件夹/未选中时随预览隐藏。点击预览图打开全屏预览的交互迁移到整个frame，保持原业务。
- 原生右侧次级操作（导出按钮）实测约204×28px、背景`#2B2C2F`、圆角4px、`#F7F8F8`图标+文字，非橙色满宽pill。导入/应用按钮已改为同样的中性深灰次级按钮：高28px、#2B2C2F底/边、#F7F8F8 13px加粗，内容为`↑ 导入图片`/`↑ 导入并应用`/运行中标签（根据真实Controller label）；hover #34363B、禁用#25272B灰字。仍位于大预览正下方、未选中隐藏；橙色仅保留给真正的主导入CTA（若后续独立入口需要），不再把此右栏按钮做成亮橙大条。
- 长素材名在204px字段内改为单行省略（原先换行）；真实TA_Work窗口1487×763现已显示方框大预览+PNG徽标、中性深灰`↑ 导入图片`按钮与单行文件名：[eagle-live/24-plugin-native-size-inspector-preview-neutral-import-1487x763.png](./evidence/eagle-live/24-plugin-native-size-inspector-preview-neutral-import-1487x763.png)。
- 自动化：全套 **77=68通过+9跳过，0失败**；真实图形panel **3/3通过**；API桩0/0。尚未完成：原生预览下方色板圆点行、原版SVG原封资源（授权待确认）、原生导出按钮的精确托盘箭头图形（当前用↑文字符号+语义标签）。

## 27. 用户反馈：中间缩略图左右间隔改为原生语义

- 用原生01基线逐像素测边框：第一张卡片边框 x257..286（宽30px），下一张边框起点 x295，中间 x287..294为完整8px空隙；第二/第三张之间 x385..392也是8px。图墙内容从 x240起、首卡前留白约16px（边框抗锯齿使首行像素落在257）。旧插件连续卡片/共享边线 gap=0、左右仅8px，确实不是原生图墙语义。
- JustifiedGridLayout 新增独立 `horizontalGap` 参数（默认0仅供旧数学测试，图墙真实传8）：行打包时将 gap 计入占用宽度，完整行 `sum(cardWidth)+8*(count-1)=rowWidth`；卡片等比缩放不受 gap 拉伸；最后一行短行不拉伸。水平累计边界仍按物理像素snap，保留虚拟化/锚点。
- 图墙 `HorizontalCardGap=8f`、`HorizontalPadding=16f`（原为gap0/pad8）；真实窗口缩放时 gap/outer padding 保持原生语义，中心列宽度变化由等比行列重算承担。
- 新增布局测试 `NativeHorizontalGaps_AreEightPixelsAndKeepAspectAtEveryScale`：pp=1/1.25/1.5/2，逐行验证每张相邻卡片 left - prev.right==8px、像素累计、完整行占用=可用宽、短行不被拉伸、16:…比例保持；全套 **78=69通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真实TA_Work窗口1487×763实屏：卡片之间可见均匀深色间隙，不再紧贴；左右留白16px，图墙/Inspector窄栏/预览/深灰导入按钮同时保持：[eagle-live/25-plugin-native-8px-horizontal-gaps-1487x763.png](./evidence/eagle-live/25-plugin-native-8px-horizontal-gaps-1487x763.png)。
- 本轮同时保留上一反馈的右预览原生尺寸/徽标与中性次级按钮修正；精确字体、原生SVG托盘箭头（授权待确认）与预览下方色板圆点仍为未完成项。

## 28. 用户选择：按原版 SVG 路径精确重绘图标

- 用户明确“按原版路径精确重绘”。从本机 Eagle `resources/app.asar` 只读定位深色SVG源，Inkscape按原路径光栅化为自包含透明PNG（原色#F7F8F8，居中到命中画布，4×分辨率），不提交Eagle原始SVG，不在运行时读取Eagle安装目录；文件来源、映射与SHA-256见 [eagle-icon-redraw-provenance.md](./eagle-icon-redraw-provenance.md)。
- 已替换实际使用图标：顶部返回/前进(`ic-toolbar-prev/next`)、排列方式(`ic-toolbar-layout`)、筛选漏斗(`ic-toolbar-filter`)、搜索放大镜(`ic_search`)、搜索下拉箭头(`ic-toolbar-arrow-down`)；Inspector导入按钮改用原版托盘上箭头路径(`ic-inspector-export`几何)＋真实文案，不再用Unicode `↑`。
- PickerIcons.Get 优先按 `EagleIcon_<Kind>` 加载重绘PNG资源；极端缺失时才回退旧程序化近似。导入按钮改为row包装：Image(16px path icon)+Caption(真实状态label)+全行透明Button(保留禁用/Enter/tooltip/真实业务)。长文件名继续单行省略，预览204×200与8px图墙间距保持。
- 自动化：图标测试要求活动图标Get返回`EagleIcon_<Kind>`导入资产、方形≥56px且非旧近似；全套 **78=69通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真机TA_Work 1487×763：新原版路径图标全部真实显示，导入按钮深灰底上为原版托盘上箭头＋“导入图片”；证据 [eagle-live/26-plugin-original-path-redrawn-icons-1487x763.png](./evidence/eagle-live/26-plugin-original-path-redrawn-icons-1487x763.png)。未重绘的原版图标（顶部插件/动作/找相似、侧栏各导航、色板等）仍按缺口记录，不宣称已完成全部图标。

### 28.1 第二批：侧栏原版路径图标与图库 Logo

- 将已实现的侧栏行从文字占位符改为原版SVG路径重绘：全部素材=`ic-sidebar-all.svg`、未分类=`ic-sidebar-unfiled.svg`、未标签=`ic-sidebar-untagged.svg`，16×16原画布输出64px（4×）；资产名`EagleIcon_SidebarAll/Unfiled/Untagged`。图标左边距/间距按原生侧栏：行左内边距17、图标16＋右间距6。
- “我的图库”标识替换原`▤`文字/纯蓝方块，用原版`ic-library-logo.svg`蓝渐变路径资产（16×17→24×26，96px输出）真实显示；未选中行的普通图标opacity0.68，当前行1.0。
- 自动化：活动图标资源测试增加以上四个新资产；全套 **78=69通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。真实TA_Work 1487×763侧栏已显示原版蓝渐变图库标识和原生线性图标：[eagle-live/27-plugin-original-path-sidebar-icons-1487x763.png](./evidence/eagle-live/27-plugin-original-path-sidebar-icons-1487x763.png)。
- 未用图标伪造未实现功能：最近使用/随机/资源社区/标签管理/回收站仍未实现，因此不添加对应视觉行；文件夹行图标、顶部汉堡/添加/切换图库等仍待对齐。

## 29. 用户反馈：导入图标按钮与右栏其他按钮统一组件风格/尺寸

- 用户提供导入与添加标签两张实机裁图。Pillow量测：二者高度均约28px；但导入按钮截图是hover态底色(52,54,59)#34363B/边(58,60,65)#3A3C41、13px粗体亮白；添加标签为底(42,44,49)#2A2C31、边(53,54,57)#353639、12px常规#E1E3E5。非hover导入底色#2B2C2F且边框同底色→边不可见，确实与同栏按钮不一致。
- 已将 `.v2-inspector-apply-row` 统一到现有 `.v2-inspector-add-button` 同一组件规格：高28px、圆角4、底#2A2C31、1px可见边#353639、字12px regular #E1E3E5；hover统一为底#303237/边#4A4E55/字#FFFFFF；禁用底#25272B、边保持#353639、灰字/图标淡化。保留16px原版路径托盘上箭头与真实导入/应用文案、布局行与业务逻辑。
- 真实TA_Work 1487×763中，“导入图片”和“添加标签”现在同宽、同高、同底/边/圆角/字号层级，导入仅多了原版语义图标：[eagle-live/28-plugin-unified-inspector-secondary-buttons-1487x763.png](./evidence/eagle-live/28-plugin-unified-inspector-secondary-buttons-1487x763.png)。
- 回归基线保持：全套78=69通过+9跳过、0失败；图形panel3/3；桩0/0。本轮仅统一按钮CSS并实屏核对，未改导入/标签业务。

## 30. 原版“折叠侧栏”路径图标接入真实交互（交互尺寸/语义）

- 原版 `dark/icons/ic_toggle-sidebar.svg` 14×14 几何=圆角矩形+左侧竖栏；按原路径重绘居中到16×16画布、64px输出 `EagleIcon_ToggleSidebar.png`；来源/哈希见 provenance。
- `v2-library-header`增加原版图标按钮`v2-library-collapse`（24×24命中区，tooltip说明可在排列方式中恢复）；真实点击把`Preferences.showLeftSidebar=false`保存并触发回流。未用装饰假按钮：这是真实可逆的显示偏好，等同原版顶层折叠/展开侧栏行为语义。在左侧隐藏后通过真实右键→排列方式→显示侧栏ON恢复；同时验证隐藏后仍可进入布局面板恢复，不会把用户困在无侧栏状态。
- 真实TA_Work窗口被用户交互拉到1797×763：左栏显示时图墙7列等比排布+8px空隙、路径图标；点击原版折叠图标后左栏与左分隔线消失、图墙扩到全宽并重排、右Inspector239px保持；通过“显示侧栏 ON”恢复左栏/图标/三栏：[eagle-live/29-plugin-original-toggle-sidebar-icon-1797x763.png](./evidence/eagle-live/29-plugin-original-toggle-sidebar-icon-1797x763.png)、[eagle-live/30-plugin-toggle-sidebar-hidden-grid-reflow.png](./evidence/eagle-live/30-plugin-toggle-sidebar-hidden-grid-reflow.png)、[eagle-live/31-plugin-sidebar-restored-via-display-toggle.png](./evidence/eagle-live/31-plugin-sidebar-restored-via-display-toggle.png)。最终布局面板已关闭、左栏ON、未选中素材显示文件夹Inspector，工作台可用。
- 自动回归保持 **78=69通过+9跳过，0失败**；桩0/0。未实现原生全局顶栏（汉堡/＋/切换图库）、文件夹行图标、最近/随机/社区/标签管理/回收站等，继续如实列缺口。

### 30.1 原版文件夹行 close/open 图标

- 从Eagle `app/css/icons.css`定位到`.icon-folder-close/.icon-folder-open`实际使用 `base/mask-icons/ic_folder-close.png`/`ic_folder-open.png`（40×40 RGBA mask，非SVG）。按原始alpha生成`EagleIcon_FolderClose/Open.png`白色透明自包含资产（原轮廓不变）；Unity NPOT导入32px，UI显示16×16。
- `AddCategoryRow`为真实文件夹节点添加图标：有子节点且展开=FolderOpen，折叠/叶子=FolderClose；根目录展开显示打开文件夹，Texture2D/其他子目录显示闭合文件夹，图标opacity与当前行高亮复用前批规则。
- 全套真实无图形 **78=69通过+9跳过，0失败**；桩0/0。真实TA_Work 1797×763侧栏已显示原版线性文件夹图标、当前Texture2D行高亮，三栏与缩放保持：[eagle-live/32-plugin-native-folder-icons-1797x763.png](./evidence/eagle-live/32-plugin-native-folder-icons-1797x763.png)。
- 原生未实现导航（最近/随机/社区/标签管理/回收站）与全局顶栏汉堡/＋/切换图库仍不伪造，继续列缺口。

## 31. 交互设计审计：所有菜单/右键菜单统一为原版形式（功能参数保持当前）

### 31.1 原生实机基准与审计范围

- 直接以原生Eagle 1309×800实机观察：素材右键菜单（[原生hover基线](./evidence/eagle-live/33-native-item-context-menu-hover-1309x800.png)）与既有空白右键布局面板（04基线）。原生菜单不是在旧插件浮层上叠橙色主按钮：素材菜单约273px宽、深色#17181C表面、顶部独立“搜索…”输入行、条目28px高、14px左对齐主标签、固定图标/勾选列、右侧快捷键与子菜单箭头、分组内缩细线；禁用行整体降对比度。画布布局面板约314px宽，左标签/右控件，蓝色#0072EF开关、分段质量、排序下拉＋方向按钮、分隔线、全宽刷新。
- 插件全部树形菜单（素材右键、文件夹右键、工具栏筛选/底部筛选More、材质属性命令）都经过 `ShowMenuAt/RenderMenuNodes`；空白画布右键与顶部排列图标共享 `ShowEagleCanvasLayoutMenu`。本轮只改这条公共呈现路径，业务命令/参数/上下文失效校验不改；现有密度三档、质量、排序依据/方向、8显示偏好和刷新全部保留，不复制原生无关功能参数。

### 31.2 树形菜单统一

- `v2-popup-panel`固定宽273px，底色#17181C、细边#26282C、圆角6；不再是228–348可变宽与橙色主按钮。主操作仍是同一现有Apply命令，只呈现为普通中性菜单行。
- 行：28px高、边距5px、内边距4/6、圆角4、14px regular #E1E3E5、hover #242528/#F7F8F8；禁用#686C72，主操作橙色特例移除。
- 列：16px图标/勾选列+11px间距；主标签flex左对齐；当前值/快捷键右对齐11–12px #8F9299；子菜单箭头右对齐；真实长文本ellipsis。主操作导入使用已重绘的原版托盘上箭头资产，预览使用现有预览图形，勾选项只保留一个✓（清理模型追加的重复●）。分组按 `separatorBefore` 与父子组边界插入 #292A2D 内缩细线。
- 顶部搜索行：复用重绘的原版放大镜路径资产、透明无框输入内层与“搜索…”占位；输入真实调用 `FilterRenderedMenu` 仅过滤当前菜单按钮，不触碰主搜索业务；子菜单重绘时重置过滤。搜索行只在树形菜单出现，画布布局面板不出现。
- 自动化扩展 `MinimalView_RightClickWaitsForActualSelectionAndRendersPrimaryAction`：真实Uxml/View中验证搜索行显示而全局搜索行隐藏、分隔线存在、本地过滤“在 Eagle 中定位”只留1行、布局面板添加is-layout且无搜索行、显示偏好为真实switch行。

### 31.3 画布布局面板统一

- `is-layout`宽314px，无标题/无搜索行，深色原生面板；左右两列：布局方式→下拉胶囊“自适应·当前档位”；缩略图→性能/质量分段（active灰底）；排列方式→排序依据下拉＋独立方向按钮；8个显示偏好→全行可点、右端32×18开关，开=#0072EF/关#3A3D42、14px白钮；分隔线#292A2D；底部全宽30px“刷新”按钮。分组标签不再使用旧灰色小标题，统一14px标签与控件列右侧对齐。
- 真实TA_Work1797×763：顶部排列图标打开新面板（[35真实](./evidence/eagle-live/35-plugin-native-layout-panel-1797x763.png)）；真实点击“显示名称”开关后变灰、图墙名称立即隐藏、尺寸行仍保留（[36真实状态](./evidence/eagle-live/36-plugin-native-layout-switch-show-names-off-verified.png)）；再次点击恢复蓝色ON与名称。真实工具栏筛选打开273px新菜单（[37真实More](./evidence/eagle-live/37-plugin-native-style-more-menu-1797x763.png)）。素材右键新菜单见[34真实](./evidence/eagle-live/34-plugin-native-style-item-menu-1797x763.png)。

### 31.4 回归、诚实差距

- 真实Unity无图形全套 **78=69通过+9跳过，0失败**；真实图形panel（完整Uxml/USS/View/真实panel与键盘事件）**3/3通过**；桩0/0。真实图形键盘用例已改为跳过非聚焦的分组细线、断言焦点移到下一个可用Button；这同时验证了新分隔线不破坏菜单内键盘导航/关闭后焦点恢复。最后清理勾选重复标记与子菜单返回对齐后同套API桩再编译0/0。
- 本轮未改导入/标签/素材/绑定业务，未新增素材写入；原生Eagle仅只读右键观察。
- 差距：插件现有动作少于原生（因此菜单更短、不逐个对应原生命令，系用户允许的“功能参数按当前已有走”）；未给每个现有动作都绘制专属原版图标（目前导入/预览等有图标，其余保留对齐的空图标列）；未实现悬浮展开的独立二级飞层而是沿用当前同面板内切换＋左对齐返回行的既有参数交互；菜单键盘/悬停样式已定义但未逐一实屏录制，搜索框后台CUA键入未证实，过滤逻辑由真实Unity自动化证明。原布局面板的“使用全局设置/尺寸下拉”等不属当前参数，未添加。

## 32. 预览图间隔与整个预览模块语义：修正真实绑定漏点，按原生64px信息带/8px间隙/暗描边重做

### 32.1 发现上一轮真实漏洞（纯算法通过但实屏仍错）

- 用户再次反馈预览图之间间隔与预览模块语义。逐像素量当前真实截图：卡片边框连续相邻（例如第一张右边与下一张左边共享位置），整行最后一个右边界未到可用宽——说明之前 `JustifiedGridLayout` 已算出gap8，但 `BindRow` 仍用 Flex row 只拼宽度、从未应用每项 `ItemLeft`，真实DOM gap=0；纯Compute测试及旧worldBound断言没有覆盖真正绑定位置，不能证明实屏正确。
- 修正 `BindRow`：每张绑定卡片 `position:absolute; left=metrics.ItemLeft(i); top=0`，按gap-inclusive left/h真正定位；不再依靠Flex顺序拼接。真实图形panel测试新增对绑定DOM的断言：`card.style.left==metrics.ItemLeft`、相邻真实卡片 `next.worldBound.xMin-card.worldBound.xMax==8px`、上下相邻预览frame实际间距64px；因此以后只算对而没绑对会直接失败。

### 32.2 原生实机逐像素基准与改动

- **水平预览间隙**：原生边框实体位置如 x257..286（第一窄卡）、x295..384、x385..?；边框间空白 x287..294=8px；后续间隙同样8。插件真实修正后截图边框列为257、394、403、540、549…，394→403之间正好8px，下一处540→549同样8；整行按可用宽铺满，不再右侧短一截。
- **独立预览模块边框**：原生普通卡片四边为物理1px `#242528`（(36,37,40)），圆角约4px，不再是旧共享边线策略的亮灰`#353639`/半径3。修正：边界右/下偏移从`-pixel`改0，永远留在frame内部；`texture-card-boundary`改#242528/radius4，thumb与selection圆角4；选中强调仍用原生#3297FF、圆角4，不侵入间隙。
- **上下预览间距=元信息带64px**：原生基线逐行：第一行预览top64→bottom154、下一行top218（行距154=高90+64）；第二行top218→bottom343（h125）、第三行top408（差190=125+65≈64逻辑带）；所有行固定保留64px。插件 `CardMetaBandHeight`由46改64；真实截图第一行预览约y98..224、下一行top289，帧顶差一致；绑定DOM测试断言真实相邻frame y间距64。
- **整个卡片/预览模块语义**：每个缩略图是一张独立圆角预览模块（原图/缩略图ScaleToFit不裁切拉伸、格式徽标真实扩展名、下方固定信息带显示文件名/尺寸）；普通态是原生克制的#242528细描边；选中态是#3297FF边框＋文件名亮蓝高亮；不会被相邻模块共用边框或压住。原图/元信息对齐：文件名由12→14px、颜色#F7F8F8；尺寸由11→12px、颜色#9FA0A3；与原生基线文字亮部（文件名最大约248、尺寸约159）和行高节奏一致。保留已有原图/缩略图切换、格式徽标、标注数、显示偏好与真实素材读取业务。
- 自动化：真实无图形全套 **78=69通过+9跳过，0失败**；真实图形panel **3/3通过**（含新的DOM真实8px/64px/absolute-left断言）；API桩0/0。真实TA_Work1797×763重载实屏：[eagle-live/38-plugin-real-preview-gaps-8px-subtle-border-64px-band-1797x763.png](./evidence/eagle-live/38-plugin-real-preview-gaps-8px-subtle-border-64px-band-1797x763.png)。
- 仍诚实列差距：原生窄到极致的卡片元信息会换行成两行（插件目前文件名/尺寸单行ellipsis）；右Inspector大预览下方原生色板圆点行仍未实现；未声称整项目已达1:1。

## 33. 右 Inspector 预览模块：真实图像主色色板行

- 原生实测：基线右栏选中图大预览下方是156×28px居中胶囊，背景(25,25,28)#19191C、1px边(43,44,46)#2B2C2E、圆角14；内部8个直径14px圆点，每个左右2px间距（总宽8×14+8×4=144，居于内宽154中）。它属于预览模块本身，不是随机装饰，颜色来自当前选中图像的实际主色。
- 实现纯采样 `Editor/Core/PreviewPalette.cs`：从PreviewService已保留的选中图像原始RGBA32（直通alpha，底向上）按步长采样至约4096像素，忽略alpha<24的透明像素，以5bit/通道桶计数→精确均值→按出现频次排序→距离分层去重，最多输出8个真实颜色；不拥有/修改纹理，不改素材、标签或绑定，不额外启动解码。全透明或资源未就绪返回空。
- Inspector：UXML在preview-frame与apply-row之间加入`v2-inspector-palette`，CSS `156×28/#19191C/#2B2C2E/radius14`；dot `14×14/radius7/margin2`，颜色写入StyleColor，tooltip为实际`#RRGGBB`。View订阅`Preview.Changed`（原RefreshPreview入口改OnPreviewChanged），PreviewService候选资源完成后刷新色板；RefreshInspectorRail在选中/清空时同步显示/隐藏。签名含itemId+resource.version+颜色值，避免无谓重建。未加载/透明图不显示假色。
- 自动化：新增 `InspectorPalette_ExtractsEightRealColorsAndSkipsTransparentPixels`：8色块图准确提取8个源色，alpha0与alpha8不产生假暗色，null/不足缓冲安全返回空；现有结构断言更新为预览frame→色板→导入按钮。真实无图形全套 **79=70通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真实TA_Work1797×763：选中实际可见的彩色 `fire_colors.png` 后，大预览显示其棕红-橙黄渐变，预览下方自动出现原生式胶囊和8个同色系真实主色圆点，随后导入按钮/名称/标签/基本信息保持：[eagle-live/39-plugin-native-inspector-palette-real-colors-1797x763.png](./evidence/eagle-live/39-plugin-native-inspector-palette-real-colors-1797x763.png)。
- 诚实差距：这是真实主色采样而非宣称与Eagle内部完全相同的调色算法；目前圆点只显示tooltip色值，未实现原版的点击复制/取色等参数（未验证原生具体动作）；窄卡多行元信息仍未实现。

## 34. 用户反馈：模块面板分割线去掉旧断开的灰线，改为原生连续相交线

- 用户给的两条像素裁图可直接定位：旧插件竖线列颜色(48,50,56)#303238只覆盖694像素，内容区出现16像素（上8+下8）的#18191C缺口；右分隔还用了不同颜色#353639；是旧`margin-top/bottom:8px`浮线策略遗留。原生裁图/基线量测：左右分隔都是同一颜色(49,49,52)#313134、物理1px、从内容顶到底完整贯穿；基线 x239与x1069各798px均为该色，顶部/底部(47,47,47)#2F2F2F横框与它们端点相接，形成原版的相交结构线。
- 修复：`v2-vdivider`与`v2-inspector-divider`统一背景#313134、margin上下0、align-self stretch，宽度仍为1/pixelsPerPoint；View在初始化写inline margin0/同色并给`v2-frame`物理1px顶/底横线#2F2F2F。移除旧左浅灰蓝、右亮灰两套颜色和上下留白；横线与竖线在同一交点相接，不被卡片/圆角内容打断。右栏显示偏好隐藏时仅隐藏对应右线与Inspector；左栏隐藏时仅隐藏左线，frame顶/底横线保持。缩放时flex stretch自动全高。
- 自动化：结构测试断言两竖线hairline、上下margin0、frame顶/底宽hairline（并保留无旧v2-hdivider/底栏断言）；真实图形panel3/3含resize；真实无图形全套 **79=70通过+9跳过，0失败**；桩0/0。
- 真实TA_Work1797×763重载取证：旧线缺口消失。以像素采样：x240与x1556两条竖线均连续708/708内容行(53..760)为(49,49,52)；顶部y52与底部y761横线为(47,47,47)并与两条竖线T形相交；截图为[eagle-live/40-plugin-full-height-intersecting-panel-dividers-1797x763.png](./evidence/eagle-live/40-plugin-full-height-intersecting-panel-dividers-1797x763.png)。同时保留真实8px预览间隙/64px信息带、选中fire_colors时的真实色板与全部现有交互。
- 附带修复：View构造时调用一次`SyncPreviewItems()`，确保恢复持久化选中图时也发起候选大预览像素加载，不只在用户下一次点击后才可能得到色板；首次选择纯透明/低alpha效果图不显示假色属于预期数据语义，彩色不透明图已实屏有8色。

## 35. 预览卡片元信息：窄卡原版两行换行、微卡保护

- 原生基线逐像素/逐行量测：极窄预览卡（第一行约30px宽）文件名实际分两行显示（首行约6字符、次行截断），尺寸在其下；宽卡才单行。此前插件强制`nowrap+ellipsis`，全部压成一行，窄卡只剩`e...`，不是原版语义。
- 尝试确认UI Toolkit行为：`white-space:normal`同时保留`text-overflow:ellipsis`仍输出单行省略；去掉单行ellipsis后才真实换行。最终 `.texture-card-name`允许换行、最大两行高度34px、水平padding由5降为2以留出窄卡可读宽度；`.texture-card-dimensions`允许换行、最大18px。普通/较窄卡片（如1148px窗口中约72px宽卡）真实完整显示两行文件名（`explosion_smok` / `e_1_sheet.png`等），尺寸仍可读；不再盖住行间64px原版信息带。
- 极端微卡保护：当itemWidth<48px（1148px窗口的极窄竖条资源约18px宽）时root加`is-micro-meta`，文件名/尺寸回到单行ellipsis，避免单字竖排；真实截图显示此极端卡只显示省略号。它与原生30px裁图仍有两行截断略有差异，诚实列为剩余微卡差距。
- 真实TA_Work被用户交互缩到1148×763并成为独立窗口：图像墙保持真实8px间隙、全高相交线、自适应换行与右Inspector真实色板8点同时显示：[eagle-live/41-plugin-native-multiline-narrow-metadata-1148x763.png](./evidence/eagle-live/41-plugin-native-multiline-narrow-metadata-1148x763.png)。
- 自动化：真实无图形全套 **79=70通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。现有布局/选中/虚拟化/卡片DOM测试保持通过。

## 36. 侧栏原生标签与数字排版：全部、千位分组、14px导航字级

- 对原生基线逐行/字形对照：左侧第一行标签是“全部”（不是旧的重复文案“全部素材”）；普通导航标签与文件夹名字号约14px；计数是较柔和的灰色约12px并带千位逗号：`2,707`、`1,218`、`1,462`。旧插件继承12px、计数11px且显示`2707`，文字层级与原生有可见偏差。
- 修改：侧栏首行与默认范围标题统一为“全部”；新增 `PickerMinimalView.FormatSidebarCount` 用InvariantCulture `N0` 输出所有导航/文件夹计数，保持真实业务数字不变；仅改格式。`.v2-category-label`改14px，`.v2-category-count`改12px；图标、行高、点击、筛选计数业务保持。
- 自动化：真实UX子测试更新断言首行精确为“全部”；新增 `NativeSidebarCounts_UseInvariantThousandsGrouping` 覆盖2707→2,707、1218→1,218、27、0、1234567。真实无图形全套 **80=71通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真机TA_Work1148×763（用户交互缩小后的当前窗口）：侧栏真实显示“全部 2,707 / 未分类 0 / 未标签 2,707”，文件夹计数`1,218/1,462/27`均带原生分组且字级增大；同时保留两行元信息、8px间隙、全高相交线、真实色板：[eagle-live/42-plugin-native-sidebar-labels-grouped-counts-1148x763.png](./evidence/eagle-live/42-plugin-native-sidebar-labels-grouped-counts-1148x763.png)。
- 仍未补齐：最近使用/随机模式/资源社区/标签管理/回收站与全局顶栏汉堡/加号/切换图库未实现，仍不放假行；已实现侧栏项视觉与原生更一致。

## 37. 用户反馈：图标内部发黑——全量14图标像素审计与根 fill="none" 修复

- 用户截图红箭头指出“我的图库”Logo、“全部”图标与折叠侧栏内部发黑。逐PNG扫描 `Editor/UI/Icons/EagleIcon_*.png`：14个资产中4个存在大量不透明近黑像素——Layout 1920px、LibraryLogo 1160px、SidebarAll 2164px、ToggleSidebar 2048px；其余10个为0。
- 根因：四个原始SVG根节点`fill="none"`，初版重绘包装剥离根节点后未传递此属性；子`rect/path`没有显式fill时按SVG默认继承黑色，Inkscape把它们输出成alpha255的黑色内部填充，连抗锯齿透明区也带黑。不是Unity导入设置或主题色问题。
- 修复：用`<g fill="none" transform="…">`保留原始继承语义重新光栅化四张PNG；各自已有的显式白色/蓝色渐变fill不受影响。重扫全部14张：`dark_opaque(alpha>=16,maxRGB<70)=0`、`dark_any(alpha>0)=0`；新版Layout=1136个、SidebarAll=1149个、LibraryLogo=3912个、ToggleSidebar=1008个有效着色像素，都只含原版白色/蓝色渐变或抗锯齿混合；其余图标保持无暗填充。新SHA-256已写入 [provenance](./eagle-icon-redraw-provenance.md)。
- 自动化：扩展 `PickerIcons_AreDpiAwareAntialiasedOwnMarksForBottomBar`，真实Unity测试读取资产文件并用ImageConversion解码，逐像素断言所有14个活动PNG的alpha>=16像素不得有maxRGB<70的黑色内部，alpha0透明区RGB不得为黑晕；要求每张都有>100有效像素。真实无图形全套 **80=71通过+9跳过，0失败**；桩0/0。
- 真机重载TA_Work1148×763：蓝渐变图库Logo恢复浅蓝白层叠标记，“全部”恢复白色托盘线框，排列方式窗口/折叠侧栏内部透明不再黑块，其余路径图标保持原样：[eagle-live/43-plugin-icons-transparent-interiors-fixed-1148x763.png](./evidence/eagle-live/43-plugin-icons-transparent-interiors-fixed-1148x763.png)；全14个修复后图标接触表：[43b](./evidence/eagle-live/43b-all-14-repaired-icons-audit-sheet.png)。

## 38. 左下“筛选”入口恢复原版漏斗路径图标＋文字语义

- 原生基线左下筛选控件是窄深色圆角按钮：左侧原版漏斗线框图标＋右侧“筛选”文字。旧插件按钮只有“筛选”文字（同样功能只是少了原生图标语义）。
- 改为与右栏导入同样的结构：wrapper `v2-rail-filter-row`（29px高、#24262A底/#353639边/4圆角、hover同前）内放16px `v2-rail-filter-icon`（复用已重绘原版`ic-toolbar-filter.svg`路径资产，无黑填充）、caption“筛选”、全行透明覆盖`v2-rail-filter-button`；原Button对象名不变，原点击`ShowRailFilterMenu`/tooltip/排序筛选参数不变。wrapper整体和按钮都带tooltip，caption/icon picking Ignore不抢事件。
- 自动化：结构测试确认icon与button同parent row且caption为“筛选”；真实无图形全套 **80=71通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。真机重载TA_Work1148×763：左下按钮真实显示原版漏斗路径图标白色线框＋中性“筛选”文字：[eagle-live/44-plugin-rail-filter-original-funnel-icon-1148x763.png](./evidence/eagle-live/44-plugin-rail-filter-original-funnel-icon-1148x763.png)。
- 未实现导航/全局顶栏等仍按原记录保留；没有使用Unicode符号假冒其他未接入图标。

## 39. 右 Inspector “添加标签”：去掉全角＋文本占位，接入原版 ic_add.svg 路径图标

- 旧按钮是单一Button、文字为`＋ 添加标签`，加号是字体字符，不是原版线性图标。提取原版 `dark/icons/ic_add.svg`：15×15、evenodd填充路径、显式#F7F8F8；包装`<g fill="none">`保留根语义，Inkscape以60px（4×）输出`EagleIcon_Add.png`，审计opaque400、暗像素0。
- UXML：原Button保留name/tooltip/点击，移到透明全行命中层`v2-inspector-add-tag`；外层`v2-inspector-add-tag-row`复用`.v2-inspector-add-button`（28px、#2A2C31/#353639、hover、radius4），内部15px原版加号图标＋caption“添加标签”。View在ApplyBottomBarIcons绑定额外纹理，无选中/文件夹时由原来隐藏Button改为隐藏整个row；选中时Flex，原标签编辑器业务、焦点记录/恢复不变。
- 自动化：活动图标列表与全部PNG像素审计加入Add；结构测试断言图标与Button同父row且caption为“添加标签”。真实无图形全套 **80=71通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真机TA_Work1148×763：右Inspector“添加标签”真实显示原版细线加号路径＋12px中性文字，与同栏导入按钮底/边/高度一致：[eagle-live/45-plugin-inspector-add-tag-original-plus-icon-1148x763.png](./evidence/eagle-live/45-plugin-inspector-add-tag-original-plus-icon-1148x763.png)。同屏保留真实8色色板、两行元信息、相交线、分组计数和筛选漏斗图标。

## 40. 美术指导返修：图标清晰度（精确密度纹理）与侧栏字体规格回归原生

### 40.1 素材/显示条件

- 用户给同区域插件/原生实机裁图，反馈“图标清晰度、文字字体尺寸有很大差异”。使用目的仍是桌面专业工具左导航的快速扫读：图标需细线清晰、文字需与原生同视觉分量，不靠加粗大字抢占注意力。
- 像素测量：插件旧14px侧栏标签字形高约14px、原生12px；插件计数11px高、原生10px；插件标题14px bold宽56/字形高14，原生宽52/高13且明显较轻盈；旧标签/标题最大亮度208/229，原生约251，属于灰暗但更粗大。图标则相反：素材是4×大图（Search112px显示28、Add60显示15、Toggle base16 canvas却显示24），UI双线性缩4:1或拉伸导致线边发虚；旧meta还启用mipmap、NPOT Scale、压缩，之前导入设置不利于清晰。

### 40.2 修改

- 生成15个活动图标×4密度共60张 `EagleIcon_<Kind>_d100/d125/d150/d200.png`，每张按真实显示画布1×/1.25×/1.5×/2×尺寸从修正无黑内部的基础图Lanczos光栅化（例Search28/35/42/56，Import16/20/24/32，Add15/19/23/30，LibraryLogo24×26→48×52）。ToggleSidebar规范为原版14px图标居中在24×24按钮画布、base96px，不再把16px图硬拉到24。
- 60张PNG配套TextureImporter meta：关闭mipmap、nPOTScale=0保持精确非二次幂尺寸、alphaIsTransparency=1、textureCompression=0；PickerIcons.Get按实际pixelsPerPoint选最近密度桶（≤1.12→100，≤1.37→125，≤1.75→150，其余200），活动图标走密度变体，旧legacy kinds仍回退程序化。
- 侧栏字体：标题`v2-library-label`改13px normal #F7F8F8（最终实屏字形宽52/高13，与原生宽52/高13一致；此前粗体14观感过大）；导航标签13px #F7F8F8（实屏“全部”宽26与原生26一致，“未分类”宽约39对原生40；字形高13对原生12仍有1px字体栅格差）；计数恢复12px并提亮到#A3A5A8（实屏宽30/高11，原生约33/10，字体面宽窄仍略有差）。

### 40.3 验证与证据

- 自动化更新：活动图标Get断言1x精确尺寸（如Search28×28、LibraryLogo24×26、Add15×15）、1.25/1.5/2x名称与宽高精确；新增 `DensityRasters_AreUncompressedTransparentAndSizedForNativeSharpness` 检查60变体数量、meta无mip/NPOT/压缩、逐张解码无新增暗像素。真实无图形全套 **81=72通过+9跳过，0失败**；桩0/0。
- 真机TA_Work1148×763最终实屏：[46-plugin-exact-density-crisp-icons-native-fonts-1148x763.png](./evidence/eagle-live/46-plugin-exact-density-crisp-icons-native-fonts-1148x763.png)。图标线边按实际像素1:1采样，标题/导航/计数回落到原生字级，颜色亮度到248/168接近原生251/163；保留全高相交线、两行元信息、真实色板等已认可修正。
- 诚实差距：Unity默认字体的字面宽度/基线仍不等于Eagle所用字体，标签高约多1px、计数比原生窄约3px；没有嵌入Eagle字体文件；其它面板（工具栏/Inspector字段）字体尚未逐项同法量测，不能宣称全界面字体已像素一致。图标密度为100/125/150/200四档，非这些比例时会选邻近档再缩放，仍可能有轻微重采样。

## 41. 美术指导后延续：工具栏与右 Inspector 字体/字段规格按原生同法校准

- 原生基线量测：工具栏标题字形高13、最大亮度251，标题旁无重复计数（计数在侧栏行）；插件旧标题13px偏灰最大亮度229且旁边显示计数。右Inspector原生名称/注释/URL为浅底(25,25,28)#19191C、细边(43,44,46)#2B2C2E的输入框，高度约34/34/32px，名称明亮近白、注释/URL灰占位字形高12–13、宽分别约52/35；插件旧框仅28/28/27px、底#18191C、边#353639、字12px。
- 修改：`.v2-inspector-field` min-height32、padding左右8上下7、底#19191C、边#2B2C2E、字号13px；`.v2-inspector-name` 13px bold #F7F8F8；placeholder #A2A4A7；section 12px #A2A4A7。工具栏标题14px bold #F7F8F8；构造时隐藏`v2-toolbar-count`（真实计数仍存于数据库/侧栏，原生工具栏不重复展示，不改统计业务）。
- 真机以同内容文件夹“地裂贴图”和DDS素材dili_041重载：工具栏仅“地裂贴图”明亮标题；Inspector三字段实屏高度32/34/32与原生34/34/32对应，边色(43,44,46)、底(25,25,28)与原生相同；名称字形高12、亮度248，原生高11/亮度251；占位“添加注释”宽52与原生52一致（Unity字体字形高10对原生12，http://宽37对原生35，仍是默认字体差异）。证据：[eagle-live/47-plugin-native-toolbar-inspector-typography-dilie-041-1148x763.png](./evidence/eagle-live/47-plugin-native-toolbar-inspector-typography-dilie-041-1148x763.png)。
- 自动化：该轮仅CSS与隐藏重复计数UI，不触碰业务；真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。精确密度图标、真实色板、卡片8/64px与分割线全部保持。
- 诚实差距：默认Unity字体仍与Eagle字体不同（部分字形高约差1–2px/宽约差2px）；其余面板如菜单/布局面板/快照Toast未逐项量测，不宣称全界面字体1:1。

## 42. 美术指导返修：缩略图选中框粗细差异化与底部文件名/分辨率字级

### 42.1 原生选中框实测

- 用原生已选中素材截图（dillie_138）：普通卡片边框为1px#242528；蓝框实际在普通边框**外侧**：左蓝线x254–255两像素(50,151,255)，x256为背景暗隙，普通边框x257；顶部蓝线y215–216两像素，y217暗隙，普通边框y218。蓝框圆角约6px，下方文件名高亮蓝底约15px高。
- 插件旧实现把1物理px蓝线压在frame内部，替换/覆盖普通边线，因此只像“细边变蓝”，没有原生2px向外扩张的选中强调。且旧选中标签背景高18px、文件名14px，底部字略显大。

### 42.2 修改与自动化

- `.texture-card-selection`改为2物理px宽（`ringPixel=2/pixelScale`）、`left/right/top/bottom=-3px物理`，即蓝框外扩3px、线宽2px、与普通边框间保留1px暗隙，圆角6px。普通#242528边框仍保留在蓝框内。高DPI仍按physical px换算。蓝框位于frame外但根/行/画布overflow visible，卡片间8px间隙足够容纳不重叠。
- 底部文件名：14px→13px，`max-height`32px，去掉上下1px padding（仍保留窄卡两行换行及微卡保护）；分辨率：12px→11px，max-height16px；颜色保持原生实测标题#F7F8F8/分辨率#9FA0A3。真实1148×763选中截图：蓝线x638–639两像素，x640背景暗隙，普通边框x641，与原生结构完全一致；选中标签背景高16px（原生约15px，原18px已缩）；文件名/分辨率亮度248/163接近原生251/162；未选中文件名主体字形高约10–12（含descender）、分辨率字形高9对原生8，差约1px仍属默认字体度量差。
- 真实图形panel测试更新：选择overlay border width=2×physicalPixel，left/top=-3×physicalPixel，worldRect各边比frame外扩3px；替代旧“selection inside frame”断言。真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真机TA_Work1148×763、文件夹地裂贴图、选中dili_123.dds：外侧双像素亮蓝框、蓝标签、下方13/11文字与紧致分辨率行：[eagle-live/48-plugin-native-2px-outer-selection-ring-bottom-fonts-1148x763.png](./evidence/eagle-live/48-plugin-native-2px-outer-selection-ring-bottom-fonts-1148x763.png)。
- 诚实差距：Unity默认字体仍使分辨率字形比原生约多1px高、选中蓝底比原生约高1px；蓝框圆角按量测视觉约6px，未宣称每个抗锯齿角像素完全一致。

## 43. 右键菜单命令补齐原版路径图标：定位/更多/标签/刷新

- 对照已归档的原生右键菜单与插件旧菜单：旧树只有导入、预览等少数图标，定位/更多/标签/刷新多为空图标列或程序化近似。按原版资源清单选取：`ic-toolbar-open-default.svg`(14×14外开方框箭头)→LocateInEagle；`ic-more.svg`(10×2三点)→父级“更多操作/更多/清理与设置”；`ic-prop-tag.svg`(16×16书签)→OpenTagEditor；`ic_refresh.svg`(12×12双循环箭头)→RefreshCatalog/ResetViewPreferences/Reconcile。另将ClearSearch映射到已重绘Search，ClearFilters映射到已重绘Filter；其余已有映射（Apply/Import等）不变。
- 新图标由原SVG路径用`<g fill="none">`包装、居中16×16画布，Inkscape输出64px透明base（Refresh居中偏移2、MoreDots偏移3/7、OpenExternal偏移1），再用已建Lanczos+meta流程生成d100/125/150/200四档。现有图标数19、密度PNG76，自动逐像素近黑审计0；provenance与manifest已更新。
- 自动化：活动图标Get尺寸/密度测试、base像素审计及76密度变体meta/解码测试加入四新图标；真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。中断后已用文件时间与Unity结果XML确认测试确实完成，无重复盲跑。
- 真机TA_Work1148×763：右键选中DDS素材的素材菜单真实显示外部打开图标（在Eagle中定位）与原版三点图标（更多操作）[49a](./evidence/eagle-live/49a-plugin-item-context-menu-original-locate-and-more-icons-1148x763.png)；进入“更多操作”子面板后，“标签…”真实显示原版书签线性图标[49b](./evidence/eagle-live/49b-plugin-more-submenu-original-bookmark-tag-icon-1148x763.png)。菜单仍是当前面板内二级替换（非原生独立悬浮飞层），图标列仍未覆盖所有动作（如详情与回执、返回箭头等），未宣称菜单完全1:1。

## 44. 用户要求：检查所有字体差异——全USS盘点与剩余可见区量测修正

- 全量盘点 `PickerTheme.uss` 全部font-size/font-weight/color规则及UXML继承文本：约60条直接文字规则，覆盖侧栏、工具栏、卡片、Inspector、菜单、布局、overlay、tag/info弹窗、空态与notice。完整逐项表见 [font-parity-audit.md](./font-parity-audit.md)。
- 本轮有原生同条件量测证据并修正：右键菜单正文（高14/亮229→高12–13/亮248；原生12–13/251）；底部筛选（亮195→240；原生248，改白）；预览徽标（宽22→20、亮255；原生宽20/255，高8对7差1）；Inspector基本信息（亮约192→248；原生251）；文件夹live值与添加标签caption提亮到248（原生251）；空标签不再画灰占位框，已有标签/文件夹走live白字。
- 已是上一轮校准项复测：侧栏标题宽52/高13一致；导航宽26一致、高13对12差1；计数宽30对33、高11对10；卡片文件名13、分辨率11；Inspector名称13bold、占位宽52/37对52/35；工具栏标题高14对13。
- 仍未逐字取得原生样张：布局面板全部文字、工具栏搜索hint、预览overlay、标签编辑/信息/详情弹窗、空态、chips/reason/notice等。清楚列为未验证尾项，不估计成已一致。默认Unity字体非Eagle字体是各区域残余1–3px差的主因。
- 自动化：真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。最终干净实屏：[50b-plugin-all-font-audit-final-clean-1148x763.png](./evidence/eagle-live/50b-plugin-all-font-audit-final-clean-1148x763.png)。

## 45. 用户反馈：检查哪些加粗，当前字重不匹配——按归一化墨水覆盖校准 normal/bold

- 严格盘点USS显式bold：校准前8处（预览徽标、Inspector名称、工具栏标题、卡片格式徽标、overlay标题、橙色主chip、info name等），其余normal。原生截图同文案测量后发现：原生多为medium/semibold，纯normal过细而直接bold有时过粗；仅看是否有bold声明不能解决。
- 实测墨水覆盖：侧栏标题/导航/计数normal仅原生约60–77%；Inspector分区标题约60%；卡片文件名/分辨率约68%；注释占位约77%；工具栏标题bold14反而约143%过粗。预览徽标bold接近原生。
- 两轮真实重载校准最终：侧栏标题/导航/计数bold12（标题宽52；导航宽26/39；计数宽33）；工具栏标题normal14宽73/覆盖0.95；Inspector分区标题bold12覆盖约1.04–1.08；注释/URL占位bold12覆盖1.05而真实nonempty值恢复normal13；添加标签/导入caption由normal12→bold12过重→最终bold11覆盖1.03、文字宽47高12对原生49/11；卡片文件名bold12宽75对76覆盖0.96；分辨率bold11覆盖0.92宽50对48；Inspector名称bold13与预览徽标bold10保留。CSS从8条bold变15条，但明确区分了真实值与占位、已证实与未证实弹层。
- 真实全回归：**81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。实屏：[52-plugin-font-weight-calibrated-native-coverage-1148x763.png](./evidence/eagle-live/52-plugin-font-weight-calibrated-native-coverage-1148x763.png)；逐项墨水量/尺寸表在 [font-parity-audit.md](./font-parity-audit.md)字重专项。
- 诚实残余：Unity默认字体只有normal/bold，无法精确得到原生medium：侧栏标题仍细约15%；部分粗体高1–2px或宽2–5px；overlay/info弹层bold未取原生同状态样张，不宣称已证实。

## 46. 用户反馈：左下筛选的图标尺寸与框内布局匹配

- 原生基线像素：按钮x10..229（宽220）、y762..789（高28）；底(25,26,28)#191A1C、1px边(43,44,46)#2B2C2E；漏斗可见x20..33(14px宽)、y770..781(12px高)，白峰值248；caption从x41开始，宽24、高11、峰值162，即按钮左内边距到图标10px、图标视觉右边到文字7px。
- 插件旧值：按钮x13..227（215宽）、高29；底#24262A/边#353639偏亮；虽然`EagleIcon_Filter_d100.png`的绘制bBox本身已是14×13，但元素16px容器把28px纹理scale-to-fit为8px，实测漏斗仅8×8峰值175，文字起点x46偏右且过亮白。
- 修复：按钮高28、margin-left9/right10（左栏物理外框1px相加落x10）、左右padding2、底#191A1C/边#2B2C2E、hover中性#202226/#35383E；漏斗槽改28×28以1:1显示精确密度纹理，去除0.9透明度，槽后margin-right:-1px补偿透明右padding与字形左bearing，用光学间距让caption可见起点落x41；caption改#A6A8AB normal12。透明全行命中Button与tooltip/点击菜单业务均不变。
- 自动化：在真实图形panel测试增加滤波器DOM断言：frame220×28、相对左栏x9（绝对x10）、icon槽28×28、caption xMin-icon.xMax=-1px；真实图形panel **3/3通过**。真实无图形全套 **81=72通过+9跳过，0失败**；桩补`VisualElementPanel.visualTree`后0/0。
- 真机重载曾捕捉到一次旧帧残色条（嵌入包未同步/局部重绘），已同步嵌入源码并再次完整重载确认干净。最终实屏与原生：frame x10..229/220×28完全一致；漏斗x20..33/14×12完全一致，峰值239对248差9级；caption x41..64/宽24完全一致，峰值161对162、字高12对11。证据：[eagle-live/53-plugin-filter-button-native-frame-icon-inset-1148x763.png](./evidence/eagle-live/53-plugin-filter-button-native-frame-icon-inset-1148x763.png)。

## 47. 用户要求核对已有工具栏图标与字体——状态tint、搜索框、滑轨、原版缩放路径

- 当前插件实屏/用户给图逐项独立ROI量测：旧标题“宽73/墨水341”把前进箭头混入ROI，数据错误；用相同较长文件夹“风暴英雄全套特效贴图”重测原生宽130/高12/峰251/墨水789.5，插件normal14宽139/高14/峰248/墨水722.7，权重0.915。normal14保留，宽度多9px/高多2px，若bold会明显过重；文档旧行已更正。
- 已正确项：返回/前进可见6×12，原生约6×12；布局14×14、筛选14×12、搜索放大镜13×13、caret8×4尺寸已对；标题与搜索hint字高12。插件工具栏背景#1F2023误用侧栏色，原生中心#18191C；搜索框旧294×28底#24262A，原生198×30底(19,20,22)#131416。
- 修复：工具栏底#18191C；搜索框198×30、底#131416；caret opacity .46，峰值197→100（原生约107）；hint #989CA3，峰值144→约157–160（原生160），宽约24对26；布局/筛选加tint #DEDFE0，峰值232/239→203/210（原生204）；搜索放大镜tint #F7F8F8峰248对248。导航enabled tint #D0D0D0、disabled #6B6B6B，真实导航后返回峰201（原生204）、禁用前进66（原生约72）。
- 滑轨：旧50×4、圆点10px、米色填充184；原生轨88×3、圆点11白255、已填部分164。改轨88×3半径1.5，填充#A4A5A7高3，圆点11白#FFFFFF top-4；C#行程由density*20→density*38.5，fill=5.5+density*38.5；业务密度三档/点击/提示不变。实屏滑轨总宽88、圆点11、颜色164/255/58–61对应原生。
- 缩放符号原为字体字符：插件减号6×2、加号8×8，原生9×1、9×9。提取原版`ic-toolbar-zoom-out/in.svg`23×23路径（分别9×1与9×9），新增ZoomOut/ZoomIn两图标及4档精确密度（直接矢量目标尺寸，d100 maxAlpha255），PickerIcons大小23；按钮23×23，tint #75777A实测两符号峰119对原生116。活动图标21×4=84密度PNG，manifest与provenance更新，全量像素暗内部0。
- 自动化：逻辑图标尺寸表加入23×23两种，活动列表/暗像素/密度变体数>=84；密度knob上限改77、fill上限88。真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；API桩0/0。真实重载1313×763、同原生文件夹截图：[eagle-live/54-plugin-toolbar-existing-icons-fonts-native-1313x763.png](./evidence/eagle-live/54-plugin-toolbar-existing-icons-fonts-native-1313x763.png)。
- 未实现/未假造：原生工具栏的拼图、闪电与搜索右端相机找相似图图标对应插件尚无可执行功能，未添加假图标；搜索hint仍窄约2px；标题仍比原生宽9px/高2px；返回/前进图标的原生“可返回历史”状态在重载后为空，需真实导航后才启用，已实测启用外观但未改变历史业务。

## 48. 用户反馈：文件夹树层级引导线的小细节差异

- 原生全屏基线（非裁图坐标）实测：左栏分隔线x239；根文件夹“特效纹理”图标x21..37中心约29；子项图标x41..56中心48.5；引导线x29从首个子行顶部y393延伸到末子行，直线为1px实色(70,72,74)，末端向右弯至x34并带圆角抗锯齿；子树相对根行缩进约19–20px。旧插件根图标中心x36.5、子项48.5（根偏右约7.5、每级仅12px），且完全没有引导线。
- 原生当前文件夹行背景不是全宽旧#2A2B30：实测#353639、x35..228宽194、y447..472高26、圆角约6；插件旧为全宽x0..229/#2A2B30/高25。该底色与缩进共同影响引导线视觉，故一并重建。
- 实现：folder行padding改为root 1px、depth公式1+19*depth，使根图标中心回x29、depth1保持x48.5；folder行加`is-folder-row`，当前行用独立绝对背景`v2-category-current-bg`（内缩left=rowPadding+10、right7、bottom-1即高26、radius6、#353639），原row transparent，label保持白#F7F8F8。`AddCategoryBranch`携带每个祖先的last-child链；每个子行按祖先层级添加`v2-folder-tree-guide-p`：非末支实心1物理px竖线，最后可见叶子的链接收圆弧border-left/bottom、radius6、width6、height14。初始插入同步递归，任意深度可多线并存；展开/收起重建仍生效，点击/tooltip/排序业务未改。
- 像素校准：首次用border直段因0.5px抗锯齿呈(51,52,54)，改背景条后呈(60,62,64)，再按UI Toolkit线性色空间补偿到最终实屏直线精确(70,72,74)。弯头保持源(70,72,74)抗锯齿；最终最后行相对顶部+8px开始弧线，与原生一致，端点x32..34。选中底实屏x35..228宽194高26色(53,54,57)，与原生完全一致。
- 自动化：新增`FolderTree_UsesNativeIndentGuideAndInsetCurrentBackground`真实UnityTest（异步初始化、展开/选中、新行padding1/20、guide local left24、1physical px、width6、height14、radius6、is-elbow、current bg local left30；正确Dispose视图）。真实无图形全套 **82=73通过+9跳过，0失败**；真实图形panel **3/3通过**；API桩0/0。
- 证据：[55最终实屏1313×763](./evidence/eagle-live/55-plugin-folder-tree-native-guide-line-inset-selection-1313x763.png)、[55b树区域2×](./evidence/eagle-live/55b-plugin-folder-tree-guide-2x.png)。
- 诚实残余：插件文件夹行高仍25px，原生基线行距约27px，所以整棵子树引导线总长短约4px（每行内部线起点/末端关系正确）；根文件夹绘制包围盒宽约14对原生17（来自原版mask缩放/抗锯齿），中心位置已基本对齐（29.5对29）；根展开三角仍为文本字形，未以原版矢量箭头替换。

## 49. 用户反馈：中部预览图背景颜色差异

- 用户合成图左侧为插件“风暴英雄全套特效贴图”文件夹，右侧原生透明PNG素材。对合成图精确采样：插件中央图墙大面积实际背景(32,32,32)#202020；原生中央图墙及透明纹理后方为(24,25,28)#18191C（原生基线中央主区同色）。不是素材内容本身：插件透明`gootrail4/gootrail6`区域整片被32铺底，原生对应透明区域露出24,25,28。
- 根因：`DisplayBackdrop`为半透明直通alpha生成观察背景，`PreviewBackground.Dark`硬编码0x20(32)；当前TA保存的底色偏好为Dark，故整块backdrop盖在中央图墙后。`ImagePixels`的RGB合成旧常量DarkBackground同为0x20，也会影响烘焙预览背景。并非ScrollView默认主题。
- 修复：`DisplayBackdrop.BuildSolidRgba(Dark)`使用原生RGB三元组(24,25,28,255)（Mid128/Light216/默认35不变）；`ImagePixels.TransformRgbOverBackground`的Dark分支同样分别合成R24/G25/B28；Luminance背景语义、Checker棋盘、alpha保留与不透明源像素业务不改。
- 自动化：现有显示精度测试加入：Dark backdrop输出[24,25,28,255]；透明源RGB经ImagePixels RGB合成也得到24,25,28；不透明黑仍原样0,0,0,255；Mid128/Light216保持。真实无图形全套 **82=73通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。
- 真机TA_Work重载1313×763：中央区主色由旧(32,32,32)变为(24,25,28)，面积采样338656像素；切到与用户对比图相同的风暴英雄文件夹，透明gootrail4样本背景(24,25,28)4139像素、gootrail6背景(24,25,28)1473像素，行间空隙亦24,25,28；不透明素材黑/彩内容不变。证据：[eagle-live/56-plugin-central-wall-native-dark-backdrop-transparent-tiles-1313x763.png](./evidence/eagle-live/56-plugin-central-wall-native-dark-backdrop-transparent-tiles-1313x763.png)。
- 未验证范围：本轮以当前持久化Dark预览背景作原生对照；Checker/Mid/Light三档背景RGB未取得同条件原生实屏，不宣称逐项一致；右侧Inspector预览框属于独立区域，未包含在本轮中央图墙修复。

## 50. 用户要求：把橙色E图标改为图2式圆角图标框＋白字E并确保清晰

- 定位：活动工作台UXML/USS中已无橙色E文字控件；旧未启用的brand-mark是蓝底白E。橙色E是Unity给EditorWindow tab的通用Editor脚本/窗口默认图标。`EagleTexturePickerWindow.OnEnable`此前仅`new GUIContent(WindowTitle)`，image为空，所以沿用该默认图标。浮动窗口最上方灰色图案属于宿主OS/项目标题栏，不属于EditorWindow可控的tab内容；可控且用户要求的窗口tab图标由`titleContent.image`指定。
- 新资产：原创16×16逻辑画布`EagleIcon_BrandE`，蓝色上亮下深渐变（#4AA9FF→#006AEB类冷蓝）圆角方框，内部像素对齐纯白块状E；参考图2的框/配色与白字E要求，不直接打包原始SVG。base64px及d100/d125/d150/d200(16/20/24/32px)五张；E笔画在目标尺寸用整数矩形绘制：16px时2px竖笔画、6×8px字面，36个纯白不透明核心像素，仅圆角蓝框有抗锯齿；透明外区RGB写亮蓝，避免黑晕。四密度meta继续无mip/NPOT/压缩，全部通过暗内部审计。
- 接入：`PickerIconKind.BrandE`，`EagleTexturePickerWindow.OnEnable`按`pixelsPerPoint`取对应密度纹理设置`new GUIContent(WindowTitle, brandIcon)`；其余标题、菜单、业务、布局不变。没有用假图标替换原生Eagle原版库Logo；左侧图库Logo仍为原版蓝底层叠图标。
- 验证：真实Unity窗口生命周期测试`EagleWindow_CreateGUI_BuildsWorkbenchInRealEditorWindow`新增断言：`titleContent.image`非空、名称`EagleIcon_BrandE_d<density>`、宽高与16×density一致；活动图标测试加入BrandE精确尺寸/四密度/透明区审计，变体数>=88。真实无图形全套 **82=73通过+9跳过，0失败**；真实图形panel **3/3通过**；API桩补GUIContent(text,Texture)后0/0。实屏宿主tab受Unity/OS缓存和浮动窗口chrome影响，本轮以真实EditorWindow对象titleContent与资源解码断言证实绑定；资产实际1×、2×、4×放大的清晰度接触表见 [57](./evidence/eagle-live/57-brand-e-frame-white-e-crisp-preview.png)。
- 诚实限制：未能把用户已浮动的工作台重新停靠到主编辑器来截取Unity dock tab图标像素（不擅自改用户窗口布局）；若用户要换的橙色E不在EditorWindow tab而在其他Unity内置资产图标位置，需要再给带上下文的截图定位；当前已完成可编程的窗口标题图标替换。
