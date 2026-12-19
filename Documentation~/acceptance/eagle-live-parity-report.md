# Eagle 原生实机 1:1 复刻验收报告（截至第26轮）

## 结论

**未达到整体 1:1 像素复刻验收。** 当前版本是 0.6.0 候选，已取得原生 Eagle 实机基线、真实 TA_Work 操作截图、真实 Unity EditMode 自动化和真实 EditorWindow 图形测试。已对齐三栏骨架、主要底色、显示/排序/缩略图模式及若干 Inspector 入口；字体栅格、控件外观、右侧可编辑字段、完整导航与固定尺寸逐像素测量仍未达标。不得对外宣称“1:1 完成”。

## 已由原生实机确认并对插件取证的项目

| 项目 | 原生观察 | 插件真实证据 | 状态 |
|---|---|---|---|
| 三栏骨架 | 左239 / 中约830 / 右239，右侧常驻 | [三栏重建](./evidence/eagle-live/02-plugin-rebuilt-three-column-1264x712.png)、[恢复默认](./evidence/eagle-live/09-plugin-restored-default-three-column.png) | 骨架/侧栏宽/主底色已对齐；精确内部间距未全测 |
| 左侧栏状态 | 全部素材/未分类/未标签/文件夹计数 | [10](./evidence/eagle-live/10-plugin-folder-inspector-layout-sort.png)，全部2707/未分类0/未标签2707/实际子目录 | 主要浏览项已实现；最近/随机/社区/标签管理/回收站/智能文件夹/筛选未完整复刻 |
| 素材 Inspector | 大预览、名称、注释、URL、标签、文件夹、基本信息 | [12](./evidence/eagle-live/12-plugin-material-inspector-reselected.png) | 只读展示已实现；真实字段编辑未完成 |
| 空白右键清选中→文件夹 Inspector | 清除选中，显示文件夹名/描述/文件数/占用空间 | [10](./evidence/eagle-live/10-plugin-folder-inspector-layout-sort.png)、[17标签会话后真实通过](./evidence/eagle-live/17-plugin-rightclick-after-untouched-tag-session.png) | 真实通过；无草稿标签会话可正确退出并切文件夹Inspector，脏草稿等状态保留 |
| 空白右键布局/显示面板 | 分组设置面板，非旧命令树 | [05](./evidence/eagle-live/05-plugin-layout-display-panel-default.png) | 真实通过入口与功能；外观仍是扁平按钮列表，不是原生像素控件 |
| 显示扩展名标签 | 格式徽标开关 | [06](./evidence/eagle-live/06-plugin-layout-badge-off.png) | 真实通过：OFF后全部PNG徽标隐藏 |
| 名称/尺寸/扩展名显示 | 元信息显示控制 | [07](./evidence/eagle-live/07-plugin-layout-metadata-off-compact.png) | 真实通过：OFF后46px元数据带折叠，图墙重排 |
| 显示侧栏/检查器 | 可分别隐藏并回流 | [08](./evidence/eagle-live/08-plugin-layout-both-rails-off-fullwall.png) | 真实通过：全宽图墙，恢复后三栏回归 |
| 排序方式/升降序 | 排列及方向 | [10升序](./evidence/eagle-live/10-plugin-folder-inspector-layout-sort.png)、[11降序](./evidence/eagle-live/11-plugin-folder-inspector-direction-desc.png)、[12升序恢复](./evidence/eagle-live/12-plugin-material-inspector-reselected.png) | 真实通过：图墙实际逆序/恢复，签名区分方向 |
| 性能/质量缩略图 | 性能快解码 / 质量清晰解码 | [16性能模式真实通过](./evidence/eagle-live/16-plugin-performance-thumbnails-verified.png) | 真实通过：性能256px上限、质量512px；修复缓存键/卡片重建后实机不再灰图 |
| 常驻预览点击 | 可放大预览 | [13](./evidence/eagle-live/13-plugin-inspector-preview-opened.png) | 真实通过：由右侧常驻预览打开全屏预览，关闭恢复 |
| ＋添加标签 | 标签编辑器入口 | [14](./evidence/eagle-live/14-plugin-inspector-tag-editor.png)、[15关闭恢复](./evidence/eagle-live/15-plugin-after-tag-editor-close.png) | 真实通过：打开现有标签编辑器；未输入/未写入，关闭后恢复 |
| 顶部工具栏搜索入口 | 搜索入口打开搜索浮层 | [18](./evidence/eagle-live/18-plugin-toolbar-search-popup.png) | 仅实屏确认入口打开；后台输入未证实提交/筛选，查询/清空/键盘真实行为仍未通过 |
| 工具栏排列图标/搜索字段/密度滑杆 | 原生意为排列方式、放大镜+下拉+搜索、减/轨/加 | [19](./evidence/eagle-live/19-plugin-native-style-arrangement-icon-search-chevron.png)、[20](./evidence/eagle-live/20-plugin-arrangement-icon-opens-panel-preserves-selection.png) | 排列图标真实打开布局面板且保留选中；自绘chevron与滑杆轨道包含已实屏修正；原生插件/动作/筛选/找相似等其余图标未对齐 |
| 筛选工具漏斗 | 原生打开颜色/标签/文件夹/形状/评分/格式内联筛选栏 | [21插件图标](./evidence/eagle-live/21-plugin-layout-funnel-toolbar-icons.png)、[22当前菜单](./evidence/eagle-live/22-plugin-funnel-opens-existing-more-menu.png)、[原生内联栏](./evidence/eagle-live/native-filter-tool-inline-bar.png) | 插件自绘漏斗/CtrlShiftF已接并真实打开；但内容仍是More菜单，非原生内联组合筛选栏，功能语义未完全对齐 |
| 底部信息/动作栏 | 原生无底栏 | [23真实1487×712](./evidence/eagle-live/23-plugin-no-bottom-bar-import-under-preview-1487x712.png) | 用户纠正后已整条删除；名称尺寸只在卡片/右Inspector，搜索在顶部；无重复底栏 |
| 导入/应用主操作位置 | 用户要求放右侧大预览图下面 | [23真实](./evidence/eagle-live/23-plugin-no-bottom-bar-import-under-preview-1487x712.png) | 全宽橙色按钮紧跟右预览图下方；选中显示并可用，未选中隐藏；真实窗口已验证存在/位置，不实际导入写业务 |
| 右侧大预览语义 | 约204×200px圆角框、左上格式徽标、深色底、等比居中 | [24真实1487×763](./evidence/eagle-live/24-plugin-native-size-inspector-preview-neutral-import-1487x763.png) | 方框尺寸/徽标/单行素材名已实屏；原生预览下方色板圆点行尚未实现 |
| Inspector 导入按钮风格 | 原版次级操作约204×28、#2B2C2F、图标+文字、非橙色 | [24真实](./evidence/eagle-live/24-plugin-native-size-inspector-preview-neutral-import-1487x763.png) | 已改为中性深灰28px按钮`↑ 导入图片/导入并应用`；精确原版托盘箭头图形与字体仍待继续对齐 |
| 中间图墙水平间距 | 原生相邻卡片边框间8px，左右留白约16px | [25真实1487×763](./evidence/eagle-live/25-plugin-native-8px-horizontal-gaps-1487x763.png) | 已真实生效：gap=8、pad=16、物理像素累计snap，等比与缩放/短行不拉伸测试通过 |
| 工具栏/导入按钮图标 | 原版深色SVG路径（24/14/10/16px，#F7F8F8） | [26真实1487×763](./evidence/eagle-live/26-plugin-original-path-redrawn-icons-1487x763.png)、[来源与哈希](./eagle-icon-redraw-provenance.md) | 已按原路径重绘并自包含：返回/前进、排列、漏斗、搜索、下拉箭头、导入托盘上箭头；其它未接入图标仍未覆盖 |
| 侧栏图标/图库标识 | 原生线性图标16px、蓝渐变库图标、当前行高亮 | [27真实1487×763](./evidence/eagle-live/27-plugin-original-path-sidebar-icons-1487x763.png) | 全部/未分类/未标签与我的图库Logo已按原路径重绘；最近/随机/社区/标签管理/回收站与文件夹图标仍缺 |
| Inspector 次级按钮一致性 | 导入/添加标签同栏需同尺寸同底边同字级 | [28真实1487×763](./evidence/eagle-live/28-plugin-unified-inspector-secondary-buttons-1487x763.png) | 已统一为28px/#2A2C31/#353639/12px regular；导入保留原版路径图标与真实标签 |
| 折叠侧栏图标/尺寸交互 | 原版侧栏折叠按钮、点击隐藏/恢复、网格回流 | [29真实1797×763](./evidence/eagle-live/29-plugin-original-toggle-sidebar-icon-1797x763.png)、[30隐藏后](./evidence/eagle-live/30-plugin-toggle-sidebar-hidden-grid-reflow.png)、[31恢复](./evidence/eagle-live/31-plugin-sidebar-restored-via-display-toggle.png) | 原版路径图标+真实隐藏/恢复已实屏验证；宽度1797时图墙等比重排，右栏保持 |
| 文件夹行图标 | 原生40×40 mask：展开open/折叠close，当前行高亮 | [32真实1797×763](./evidence/eagle-live/32-plugin-native-folder-icons-1797x763.png) | 按原alpha重绘成自包含文件夹close/open，真实文件夹树各状态显示；其他未实现导航仍不做假行 |
| 所有菜单/右键菜单形式 | 原生273px树菜单、314px布局面板、字体/列/分组/hover一致；功能参数保留 | [33原生基线](./evidence/eagle-live/33-native-item-context-menu-hover-1309x800.png)、[34素材右键](./evidence/eagle-live/34-plugin-native-style-item-menu-1797x763.png)、[35布局面板](./evidence/eagle-live/35-plugin-native-layout-panel-1797x763.png)、[36开关实切](./evidence/eagle-live/36-plugin-native-layout-switch-show-names-off-verified.png)、[37 More](./evidence/eagle-live/37-plugin-native-style-more-menu-1797x763.png) | 已统一公共菜单渲染：中性条目/搜索行/列对齐/分隔/开关/分段；真实开关与本地过滤自动化通过。未逐命令匹配原生图标与独立二级飞层，继续诚实列差距 |
| 预览图间隔/预览模块语义 | 原生独立圆角#242528细框、水平空白8px、行间元信息带64px、名字14白/尺寸12灰、选中#3297FF | [38真实1797×763](./evidence/eagle-live/38-plugin-real-preview-gaps-8px-subtle-border-64px-band-1797x763.png)、原生[01基线](./evidence/eagle-live/01-eagle-native-baseline-1309x800.png) | 修正BindRow未用ItemLeft的真实漏洞；真实DOM断言8px/64px通过、实屏边框像素间距8px；细框#242528/圆角4/字体颜色已对齐。窄卡多行换行仍未实现 |
| 右Inspector预览色板 | 原生156×28胶囊、8个14px真实主色点、中心排布 | [39真实1797×763](./evidence/eagle-live/39-plugin-native-inspector-palette-real-colors-1797x763.png) | 真实RGBA主色采样+选中更新，纯算法与真实图形panel通过；未做圆点点击复制等交互，算法非Eagle内部实现 |
| 模块面板分割线 | 原生连续全高1px同色竖线，与顶/底横框相交，无旧margin缺口 | [40真实1797×763](./evidence/eagle-live/40-plugin-full-height-intersecting-panel-dividers-1797x763.png)、原生[01基线](./evidence/eagle-live/01-eagle-native-baseline-1309x800.png) | 两竖线统一#313134/margin0全高708内容像素；顶/底#2F2F2F横线相交；真实resize panel3/3与全套79通过 |
| 窄卡元信息换行 | 原生窄卡文件名/尺寸两行显示，不压成单行 | [41真实1148×763](./evidence/eagle-live/41-plugin-native-multiline-narrow-metadata-1148x763.png) | 普通窄卡真实两行显示；<48px微卡为防单字竖排保留单行ellipsis，与原生30px两行截断仍有微差 |
| 侧栏标签/计数排版 | 原生“全部”、14px标签、12px计数、千位逗号 | [42真实1148×763](./evidence/eagle-live/42-plugin-native-sidebar-labels-grouped-counts-1148x763.png) | 首行与默认范围改“全部”，全部计数Invariant N0分组，标签/计数14/12px；未实现导航仍未制造假行 |
| 全图标透明内部审计 | 原版深色图标内部透明/白线/蓝渐变，不得有黑填充 | [43真实1148×763](./evidence/eagle-live/43-plugin-icons-transparent-interiors-fixed-1148x763.png)、[43b接触表](./evidence/eagle-live/43b-all-14-repaired-icons-audit-sheet.png) | 修复4张根fill=none丢失的图标；14张PNG逐像素近黑像素=0，Unity解码自动断言通过 |
| 左下筛选入口 | 原版漏斗路径图标＋“筛选”文字，窄圆角按钮 | [44真实1148×763](./evidence/eagle-live/44-plugin-rail-filter-original-funnel-icon-1148x763.png) | 原Button保留为全行透明命中层，原漏斗资产16px无黑填充接入；点击/菜单参数不变 |
| 添加标签图标 | 原版15×15线性加号路径＋文字，同一Inspector次级按钮风格 | [45真实1148×763](./evidence/eagle-live/45-plugin-inspector-add-tag-original-plus-icon-1148x763.png) | 全角＋文本占位移除，Add路径PNG暗像素0并纳入自动审计；原标签点击业务保留 |
| 图标清晰度/侧栏字体规格 | 原版细线锐利；标题13/导航12–13/计数10–11像素级，标题宽52高13 | [46真实1148×763](./evidence/eagle-live/46-plugin-exact-density-crisp-icons-native-fonts-1148x763.png)、[密度manifest](./evidence/eagle-icon-density-manifest.txt) | 60张精确密度无mip无压缩无NPOT纹理，新密度测试通过；标题宽52高13一致，导航宽一致但字形仍高约1px，计数略窄，默认字体非Eagle字体 |
| 工具栏/Inspector字体与字段 | 原生顶端仅明亮标题；Inspector字段高34/34/32、#19191C/#2B2C2E、名称粗亮，占位宽52/35 | [47真实1148×763](./evidence/eagle-live/47-plugin-native-toolbar-inspector-typography-dilie-041-1148x763.png)、原生[01基线](./evidence/eagle-live/01-eagle-native-baseline-1309x800.png) | 工具栏14亮幅并隐藏重复计数；字段32/34/32、边底色与原生一致、名称13bold#F7F8F8，占位宽匹配但默认字体字高仍偏小1–3px |
| 缩略图选中框/底部文字 | 原生2物理px蓝框位于普通边框外3px，圆角6；文件名/分辨率字高约11/8、亮251/162；选中标签底约15px | [48真实1148×763](./evidence/eagle-live/48-plugin-native-2px-outer-selection-ring-bottom-fonts-1148x763.png)、原生选中态截图 | 蓝框x638–639/暗隙640/普通边641与原生254–255/256/257同构，真实DOM断言2px/外扩3px；文件名13白、分辨率11灰、标签底16px，与原生仍有默认字体约1px差 |
| 右键菜单命令图标 | 原生线性图标列：定位外开箭头、更多三点、标签书签、刷新双箭头 | [49a父菜单真实1148×763](./evidence/eagle-live/49a-plugin-item-context-menu-original-locate-and-more-icons-1148x763.png)、[49b更多子菜单](./evidence/eagle-live/49b-plugin-more-submenu-original-bookmark-tag-icon-1148x763.png)、原生选中态菜单截图 | 4原版路径图标接入16px+4密度、全量76变体无暗填充；定位/更多/标签已实屏，刷新仅由真实资产测试加载验证；二级仍面板内切换且部分动作图标仍缺 |
| 全界面字体审计 | 原生菜单正文12–13/251、筛选12/248、预览徽标宽20/高7、Inspector分区亮165/基本信息251 | [50b干净实屏](./evidence/eagle-live/50b-plugin-all-font-audit-final-clean-1148x763.png)、[51菜单实屏](./evidence/eagle-live/51-plugin-all-font-audit-menu-final-1148x763.png)、[逐项审计表](./font-parity-audit.md) | 菜单13/亮248、筛选亮240、徽标宽20/高8/亮255、基本信息248、空标签灰框移除；布局/overlay/对话框等未取全量原生样张，明确标未验证 |
| 字体粗细/字重 | 原生多区为medium/semibold；标题/导航/分区/卡片比旧normal厚约1.3–1.7倍，工具栏标题比旧bold轻约30% | [52实屏](./evidence/eagle-live/52-plugin-font-weight-calibrated-native-coverage-1148x763.png)、[字重专项表](./font-parity-audit.md) | 最终15条bold规则；导航/计数/分区/占位/添加标签/卡片文字改bold并配字号，覆盖比大多0.92–1.12；工具栏标题改normal0.95；标题仍细15%，真实nonempty字段保持normal |
| 左下筛选框/图标/内边距 | 原生框x10..229 220×28，底#191A1C边#2B2C2E；漏斗14×12@x20..33；caption x41..64宽24 | [53最终实屏](./evidence/eagle-live/53-plugin-filter-button-native-frame-icon-inset-1148x763.png)、原生[01基线](./evidence/eagle-live/01-eagle-native-baseline-1309x800.png) | 框/图标/caption位置和尺寸完全一致，DOM断言真实panel通过；文字亮161对162、高12对11；图标亮239对248残余9级 |
| 工具栏已有图标/文字 | 原生中心底#18191C；搜索框198×30底#131416；轨88×3、圆点11；返回204/禁用前进72；layout/filter204、search248、caret107、hint160；缩放减9×1加9×9亮116；标题normal权重0.915 | [54最终实屏1313×763](./evidence/eagle-live/54-plugin-toolbar-existing-icons-fonts-native-1313x763.png)、原生用户对照图 | 底色/搜索框/滑轨/圆点尺寸颜色完全对齐；返回201/前进66，layout203/filter210/search248/caret100/hint157–160，缩放119；标题权重接近但宽139对130/高14对12；缺拼图/闪电/相机未假造 |
| 文件夹树引导线/缩进/选中底 | 原生根图标中心29、子项48.5；1px线(70,72,74)@x29从首子行至末子行，圆角半径约6结束x34；当前行#353639 x35..228 194×26 | [55最终实屏1313×763](./evidence/eagle-live/55-plugin-folder-tree-native-guide-line-inset-selection-1313x763.png)、[55b 2×](./evidence/eagle-live/55b-plugin-folder-tree-guide-2x.png)、原生01基线 | 递归引导线、实色(70,72,74)、圆角弧线/端点、根/子缩进、内缩选中底全部实屏+DOM测试；行距仍25对原生约27，整线短约4px；箭头仍文本字形 |
| 中部预览图背景（Dark） | 原生中央墙与透明PNG后方(24,25,28)#18191C；不透明黑保持0,0,0 | [56最终透明文件夹实屏](./evidence/eagle-live/56-plugin-central-wall-native-dark-backdrop-transparent-tiles-1313x763.png)、用户合成原生图 | DisplayBackdrop/ImagePixels Dark从#202020改RGB(24,25,28)，实屏主色/透明gootrail区域/空隙均变为原生色；Checker/Mid/Light未同条件验证 |
| 窗口tab品牌图标 | 用户要求图2式蓝渐变圆角框＋白字E，确保清晰 | [57 1×/2×/4×清晰度接触表](./evidence/eagle-live/57-brand-e-frame-white-e-crisp-preview.png)、[图标manifest](./evidence/eagle-icon-density-manifest.txt) | 原创BrandE 16px逻辑画布，四密度无mip/NPOT/压缩，E为整数像素纯白核心；真实EditorWindow titleContent.image断言通过；需停靠主编辑器才能实拍dock tab图标，未擅改窗口布局 |

## 自动化证据

- 真实 Unity 2023.1.20f1c1 无图形全套：**77 = 68 passed + 9 skipped, 0 failed**（[XML](./evidence/unity-2023.1.20f1c1-v22-default-results.xml)）
- 真实图形 EditorWindow panel：**3 / 3 passed**，包含质量切换必须重建卡片的回归（[XML](./evidence/unity-2023.1.20f1c1-v22-realpanel-results.xml)）
- API 桩编译：**0 warning / 0 error**
- 性能档真实解码/缓存上传专项通过（512×256 PNG → 256×128 RGBA）
- 本轮未修改素材、标签、文件夹或用户设置；真实点击均只读或恢复默认。

## 明确未达到的 1:1 项

1. **窗口/像素**：原生1309×800 vs 插件1264×712，中央图墙约窄47px；宿主OS标题栏/Unity tab与Eagle app工具栏不同，未建立固定1309×800内容画布的完整像素比对。字体、图标、圆角、内边距、卡片间距未逐像素一致。
2. **布局面板外观**：性能/质量、排序/方向目前为文字分段按钮，不是原生开关pills、下拉框、升降序图标按钮的精确样式。
3. **显示子文件夹内容**：仅保存偏好；直接关闭子目录查询会破坏标签/Undo等既有业务，已回退，不计完成。
4. **Inspector 编辑**：名称、注释、URL、标签写回、文件夹归属、评分、日期、导出/密码保护均未完整接入真实可逆交互；当前展示以只读为主。已有真实标签编辑器入口，不代表全部编辑完成。
5. **Inspector 细节**：色板、原生大图容器比例、字段内交互、底部导出按钮未复刻。
6. **左侧栏完整性**：只实现了全部/未分类/未标签/文件夹；最近使用、随机、资源社区、标签管理、回收站、智能文件夹和筛选菜单未逐一对照。
7. **插件其它入口**：材质槽弹窗等历史入口只验证代码路径，不能据当前证据宣称真实点击1:1。
8. **素材/业务语义**：标签写入、绑定、冲突恢复保持测试通过；没有为像素复刻修改这些逻辑，因此不能声称全部原生工作流都已覆盖。

## 关键源文件

- [完整对照计划与每轮记录](./eagle-live-parity-plan.md)
- [真实截图证据目录](./evidence/eagle-live/)
- [总体验收XML](./evidence/unity-2023.1.20f1c1-v22-default-results.xml)
- [图形Panel XML](./evidence/unity-2023.1.20f1c1-v22-realpanel-results.xml)

版本保持 `0.6.0` 候选；在以上未完成项有真实自动化、TA_Work 实屏和原生对照证据前，不应发布为“原生 1:1 完成版”。

## 第30轮收尾状态

- 自动 Goal：`goal-8015a51d-15b8-4f04-a4e4-c94c41227901`，phase=`active`，roundsStarted=30 / maxGoalRounds=30；**objective 未完成，未调用 complete**。
- 最新真实验证：空标签会话由原生空白右键退出并切文件夹 Inspector（证据17）；搜索入口打开浮层（证据18，输入未通过）。
- 最新自动回归：全套77=68通过+9跳过，0失败；API桩0/0；真实图形panel 3/3通过。
- 最新提交以仓库分支 `feature/uitoolkit-workbench` 的 `HEAD` 为准；阶段性交付为验证证据与未完成清单，不是 1:1 复刻完成版。
