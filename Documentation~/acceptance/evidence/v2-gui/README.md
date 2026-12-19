# v2 极简工作台 · 真实桌面 GUI 验收记录（进行中）

日期：2026-12-19（Asia/Shanghai）  
工程：`Q:\Unity3DWork\TA_Work`，Unity `2023.1.20f1c1`（DX11）。  
插件来源：`manifest.json` 的本地 UPM `file:../../../Products/DeepSeedWorkStatesion/unity-eagle-texture-picker`；无 `Assets/EagleTexturePicker` 整目录安装，也无内嵌包目录。  
开始验收时本地基线：`fdeb107d8cf791972110d96417cc46c05123dd91`；之后 CSS/视图修复见仓库后续提交。  
桌面 CUA：`cua.getCapabilities()` 报告 Windows、accessibility/screenRecording 为真、`systemInput: false`、窗口键盘可用。真实截图/右键/后台点击成功；`app.activate()` 返回 `FOREGROUND_DENIED`，滚轮返回 `FOREGROUND_REQUIRED`，后台 `typeText` 未在标签/搜索框产生可见文字。未绕过授权。

## 1. 真实观察与复测记录

| 编号 | 操作 | 结果 |
| --- | --- | --- |
| G1 | 读取 TA_Work 工作台并截图 | 已加载新版极简界面：左栏目录、左下名称、右侧无缝图墙、右下尺寸/格式与搜索/预览/更多/导入。证据 `01-workbench-first.png` |
| G2 | 点击目录「全部素材」/「Texture2D」；右键目录执行「查看此目录」 | 切换目录后目录高亮与图墙内容更新，左下/右下元信息保留当前选中项。证据 `10-directory-switch-tawork.png` |
| G3 | 右键可见图块、靠近右下边缘右键图块 | 右键先选中目标并同步左下名称/右下尺寸格式；菜单首项橙色「导入图片」，滚动位置归零；右缘/下缘菜单完整留在窗口内。证据 `03-...before-fix`、`07-image-menu-fixed-position.png`、`15-image-menu-lower-right-clamped-fixed.png` |
| G4 | 底栏「更多」 | 共用石墨菜单，分组/快捷键/禁用原因可见；修复后面板贴合内容高度并位于窗口内。证据 `16-more-menu-compact-fixed.png` |
| G5 | 目录右键/目录菜单 | 切换后目录菜单可见「查看此目录/展开子目录/刷新/清除筛选」；修复后恢复紧凑高度（非固定440px空白）。证据 `09-directory-menu-before-height-fix.png`、`14-directory-menu-compact-fixed.png` |
| G6 | 图墙选中与视觉 | 修复主题规则后，选中图块出现覆盖整格的 2px 橙色细边框且不回流；图块零间距、保留比例，无名称/尺寸/已选文字行。证据 `12-seamless-full-width-fixed.png`、`13-selection-full-cell-orange-fixed.png`、`19-select-after-scroll-sync.png` |
| G7 | 真实拖动图墙滚动条 | 内容滚动到新区域，虚拟化行继续显示；修复后的选中项在滚动后仍能同步。滚轮/键盘未获前台，见限制。证据 `18-wall-scrolled-drag.png`、`19-select-after-scroll-sync.png` |
| G8 | 打开/查看预览 | 从底栏「预览」打开预览层，Alpha 通道显示透明棋盘与 `glow_particle` 源 Alpha，说明 `128×128（来自原图降采样；不表示原图100%）· 适合`，RGB/A/底色/适合/原图/固定为参考按钮可见。证据 `06-preview-alpha-fit.png` |
| G9 | 搜索弹层 | 底栏搜索按钮打开输入弹层；后台键盘未使文本进入，未验证搜索提交或中文输入法。证据 `05-search-popup-open.png` |
| G12 | Alpha 图墙（后续提交） | TA_Work Editor 程序集重载后，Alpha 偏好下图墙以黑底白色源 Alpha 掩码呈现，说明 `ThumbnailService` Alpha 模式实际接入；证据 `21-wall-alpha-channel-real.png`。RGB 墙切换真实 GUI 未在重载后重测 |
| G10 | 标签弹层真实读取 | 从「更多 → 标签…」读取真实 EAGLE 条目，打开 `blue_fire_flat_4_sheet` 的草稿层，显示状态、输入和保存/核对/撤销/载入/采用/放弃按钮；后台输入的 `隔离测试`/`abc` 未出现在输入框，未提交保存。证据 `17-tag-overlay-real-read.png` |
| G11 | 真实导入副作用 | 验收过程中 TA_Work 出现通知「已导入并选中纹理。」并生成 `Assets/EagleImports/calibretto_punch_impact_ring_a_sheet__MXTD0PVVHFLG5.png`（meta 时间 2026-12-19 13:48:33），选中信息显示 `calibretto_punch_impact_ring_m_she…` / `512×256 · PNG`。这是测试产生的真实 import-only 文件；未删除、未应用至任何材质；不是受控的隔离目录导入试验。证据 `20-import-only-side-effect-notice.png` |
| G13 | v3 偏好实际落盘（后续只读核对） | TA_Work EditorPrefs 注册表中真实出现 `EagleTexturePicker.Preferences.v3_h… = {"schemaVersion":3,"migratedFromLegacy":true,"leftRailWidth":241.0,"rightRailWidth":319.0,"density":2,"previewChannel":0,…}`；旧 v2 键保留自身 JSON（left241/density0/previewChannel4），未被删除或改成 v3；证明真实项目完成新键迁移且旧键继续保留。v3 后续密度/通道值与 v2 不同，说明运行中这些显示偏好可继续独立变化，未据此推断迁移瞬间的每字段值；字段保持由自动化测试验证。 |

## 2. 实屏发现问题与修复

1. **右键首项被滚动裁掉、底部溢出**
   - 现象：首张右键菜单自动处于滚动中部，主动作不可见，面板下缘超出窗口。
   - 修复：`PickerMinimalView` 记录 `_popupScroll`，每次打开菜单/搜索归零滚动；面板按行/分组估算高度并夹取 `top ≤ rootHeight - height - 8`、`left ≤ rootWidth - 348`。
   - 复测：`15-image-menu-lower-right-clamped-fixed.png` 中右下角右键仍显示顶部主动作且完整位于窗口内。

2. **目录/更多小菜单固定 440px 高**
   - 原因：`.v2-popup-scroll`/`.v2-popup-items` 的 `flex-grow` 与绝对定位面板组合将面板拉至最大高度。
   - 修复：`PickerTheme.uss` 移除纵向 `flex-grow`，限制 `max-width:340px`、菜单仍可滚动。
   - 复测：目录菜单变紧凑；更多菜单内部滚动可见但面板仍在窗口内。

3. **图墙卡片未应用主题规则、选中无橙框；卡片被 flex 收缩产生间隙**
   - 原因：新 `PickerMinimalWorkbench.uxml` 只加载 `PickerTheme.uss`，而卡片样式此前追加在旧 `PickerWorkbench.uss`。
   - 修复：将卡片零间距/常量2px边框/选中橙边/焦点/对比/占位错误样式移入 `PickerTheme.uss`，并加 `flex-grow:0; flex-shrink:0; flex-basis:auto` 防止卡片被收缩。
   - 复测：`12`/`13`/`19` 显示整格缩略图连续铺排，选中整格橙橙边且名称/元信息同步。

4. **v2 UXML `.meta` 的 ScriptedImporter script GUID 被脚本误改**
   - 工作区已恢复为 `{fileID:13804,guid:0000000000000000e000000000000000,type:0}`；TA_Work 与嵌入包可正常加载。该修正随本轮提交记录。

## 3. 本轮仍未通过真实 GUI 验证

### P4 候选后续状态（追加记录）

- 已新增停用候选 `MaterialHeaderEntryAdapter`，真实 Unity 自动化证明：反射契约匹配、仅向合成原生列表追加一个自身委托、重复启用不重复追加、停用仅移除自身、可重新启用。
- **TA_Work 仍停在旧 Editor 程序集（15:15:59），候选源文件为 15:44 之后；`app.activate()` 因两个 Unity 窗口返回 `AMBIGUOUS_WINDOW`，`window.show()` `foregroundChanged=false`，用户反馈当时不能手动操作。** 实屏仍显示旧额外 `EAGLE 贴图` 行，见 `23-p4-candidate-not-loaded-tawork-old-assembly.webp`（这是未加载/待验证据，不是候选通过）。
- 因此 P4 候选的图标位置、总高度、原生图标避让、点击后属性绑定、多对象、锁定/多个 Inspector、域重载实屏、DPI 100/150/200 与 2022.3 仍全部待验。

- 键盘操作：Enter、Esc 关闭弹层、Space/T/Ctrl+组合键、搜索提交、双击（未执行受控双击，避免进一步写入）、焦点恢复
- 滚动鼠标滚轮（受前台/输入限制；仅真实拖动滚动条成功）
- 中文输入法组合与快捷键防误触；后台 `typeText` 未进入 Unity 文本控件
- 标签草稿真实输入、关闭重开保留未提交输入、保存/放弃/原生关窗取消（自动化层已通过）
- 受控测试材质的导入、应用、Undo、导入 A 期间选 B 的真实 UI 展示（本轮仅既有自动化；TA_Work 出现了一次非受控 import-only 副作用）
- 真实 `EagleLocator` Application.OpenURL → Eagle 窗口恢复/聚焦/定位（本轮未触发）
- 窄窗口、真实 100%/150%/200% DPI（只按当前机器当前缩放抓图；未改显示设置）
- 材质标题同行入口样机与真实 Inspector 头部几何（尚未实现 P4）
- 图墙 Alpha 真实 GUI 已在 TA_Work 重载后见到黑白源 Alpha 掩码；RGB/Alpha 切换回归和 150/200% DPI 未验
- Unity 2022.3：本机仍无目标版本，未安装/未登录/未验收

## 4. 自动化回归（修复后）

Unity 2023.1.20f1c1 隔离包：47 个默认用例 = 41 通过 + 6 opt-in 跳过，0 失败；证据 `../unity-2023.1.20f1c1-v2-gui-fixes-results.xml`。本轮真实 GUI 修复均未修改业务控制器。

## 5. 真实 TA_Work 加载 `8bf34fc` 后的 P4 标题候选观察（2026-12-19 17:57）

- 实际工程：`Q:\Unity3DWork\TA_Work`；实际依赖为本地 `file:` UPM `unity-eagle-texture-picker`。
- `TA_Work/Library/ScriptAssemblies/Yedan.EagleTexturePicker.Editor.dll` 修改时间 **17:28:37**、大小 317440。程序集 ASCII 标记包含 `IsWaitingForNativeList`、`HasPermanentFailure`、`VersionProbe`、`CreateMaterialHeaderBinding`、`BuildBindingLabel`（`8bf34fc` 新增）；不包含随后工作区的 `LastRestoredFocusTarget`、`RefreshApplyButtonState`、`GetCardItemId` 等。因此真实编辑器已加载 **`8bf34fc` P4 候选**，未加载本轮后续焦点/操作栏修复。
- 真实主窗口截图 `24-p4-loaded-8bf34fc-inline-header.webp` 与 `25-p4-loaded-8bf34fc-inline-header-crop.png`：Material Inspector 标题第一行出现橙色 `E`，位于原生帮助/设置等图标左侧，旧额外 `EAGLE 贴图` 行已消失；视觉上仍为单行标题，未见头部增高。
- CUA 后台坐标点击橙色 E 返回 `dispatched:true`、`foregroundChanged:null`，但主窗口/工作台截图中没有可确认的新属性菜单响应；不将点击、槽位绑定或多对象/锁定 Inspector 记为通过。
- 本轮未发起真实 GUI 导入/应用/Undo 或键盘/IME 操作，不把已有隔离程序集资产测试算作 GUI 验收；TA_Work 之前产生的 import-only 文件保留。
