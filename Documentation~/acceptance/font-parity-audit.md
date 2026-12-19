# Eagle 字体差异全量审计（v0.6.0 候选）

基准：原生 Eagle 1309×800 实机截图 `evidence/eagle-live/01-eagle-native-baseline-1309x800.png`、原生选中态菜单/Inspector `evidence/eagle-live/33-native-item-context-menu-hover-1309x800.png`。插件实屏为当前 TA_Work 1148×763 真实窗口。

“字形高/宽”是截图中实际文字像素包围盒，不是 CSS 声明值。因原生与插件字体文件不同，同字号不保证同包围盒。颜色亮度为文字区域最大 RGB 通道值。

| 区域/文字 | 原生实测 | 插件修复前 | 插件当前/结论 |
|---|---|---|---|
| 侧栏图库标题“我的图库” | 高13、宽52、亮度251 | 14px粗体、高14、宽56、亮度229 | 13px normal `#F7F8F8`；高13、宽52、亮度248；尺寸已对齐，字体轮廓轻微差 |
| 侧栏导航“全部/未分类” | 高12；“全部”宽26、“未分类”宽40；亮度251 | 14px、高14、宽26、亮度208 | 13px `#F7F8F8`；宽26/约39、高13、亮度248；默认字体仍高约1px |
| 侧栏计数“2,707” | 宽约33、高10、亮度约163 | 11px、宽30、高11、亮度149 | 12px `#A3A5A8`；宽30、高11、亮度168；窄约3px、高约1px |
| 侧栏“文件夹 (4)”/空作用域符号 | 未单独取字形边界 | 11px `#96999F`/scope 11px | 保持，待原生局部样张再验证 |
| 左下筛选 caption“筛选” | 高12、亮度248 | 12px `#C4C7CC`、亮度195 | `#FFFFFF`；末次实屏图标+文字总高13/最大亮度240，已接近原生，差约1px/8亮度 |
| 工具栏标题（修正测量） | 同文案“风暴英雄全套特效贴图”：宽130、高12、峰值251、墨水789.5 | 旧normal13灰229且重复计数；曾选bold14偏重 | 最终normal14 `#F7F8F8`；同文案宽139、高14、峰值248、墨水722.7，权重比0.915；重复计数隐藏。先前“宽73”ROI误收前进箭头，见section47更正 |
| 工具栏搜索 hint、密度步进符、导航备用字符 | 未独立量测 | 12px `#858A92` / 14px `#A8ACB3` 等 | 保持；多数搜索/布局控件已用原版图标；未宣称字体像素一致 |
| 卡片文件名 | 高约11、亮度251 | 14px、高12、亮度248 | 13px `#F7F8F8`、上下padding0；带descender时可见高约12–13，亮度248；默认字体差约1px |
| 卡片分辨率 | 高约8、宽48、亮度162 | 12px、高9、宽53、亮度163 | 11px `#9FA0A3`；实屏高9、宽约52、亮度163；宽约多4、高约多1 |
| 卡片格式徽标 / 标注角标 | 原生有暗底白字徽标；未独立测全字框 | 10px粗体白 | 保持，待逐字框补测 |
| 右 Inspector 预览格式徽标 | `TGA` 高7、宽20、亮度255 | 11px粗体、高8、宽22、亮度248 | 10px粗体 `#FFFFFF`；实屏高8、宽20、亮度255；宽/色一致，高约多1 |
| Inspector 素材名称 | 高11、亮度251，视觉较粗 | 13px normal、高13、亮度247 | 13px粗体 `#F7F8F8`；实屏高12、亮度248；接近，字体轮廓不同 |
| Inspector 注释/URL占位 | 高约12–13，“添加注释”宽52、`http://`宽约35、亮度约162–164 | 12px、高11–12、亮度159 | 13px、`#A2A4A7`；宽52/约37、亮度164/167，字高10/9（默认字体更矮）；字段底色边框高度已另对齐 |
| Inspector 分区标题“标签/文件夹/基本信息” | 高11、亮度165、正常字重 | 11px/`#96999F` → 12px `#A2A4A7` | 高11、亮度167、宽24；尺寸/亮度接近 |
| Inspector “添加标签/导入图片” caption | 添加标签高12、整体宽69、亮度251 | 12px `#E1E3E5` | 12px `#F7F8F8`；实屏添加标签最大亮度248；图标另计 |
| Inspector 标签空状态 | 原生无“无标签”输入框，仅标题＋添加按钮 | 显示灰色“无标签”字段 | 空标签字段隐藏；已有标签时显示 live 白字；有真实标签仍非原生多chip布局 |
| Inspector 文件夹值 | 原生为白字圆角chip；值亮度251 | 整行灰占位字段、亮度低 | 有真实文件夹时提亮为 `#F7F8F8`（实屏248）；仍是整行字段而非原生chip+移除/加号，几何未1:1 |
| Inspector 基本信息 | 原生文字亮度251 | 12px `#B8BBC0`、亮度约192 | 12px `#F7F8F8`，实屏最大248；原生含评分/日期等更多行，本插件内容不冒充已一致 |
| Inspector 橙色notice/错误/标签状态 | 无对应全量原生样张 | 11px `#FFB366`、`#ff9a7a`等 | 非正常主流程；未做像素声称。用户要求的旧底部橙色提示保持移除 |
| 右键菜单正文 | 高12–13、亮度251 | 14px `#E1E3E5`、高14、亮度229 | 13px `#F7F8F8`；实屏高12–13、亮度248；尺寸/分量已对齐 |
| 右键菜单快捷键/当前值 | 快捷键高9、亮度约145 | 11–12px `#8F9299` | 快捷键实屏高9、亮度153；未逐条测current值，保留 |
| 右键菜单搜索 hint | 未独立量出原生字形 | 14px `#8F9299`、实屏高14 | 保持，标未验证 |
| 右键菜单原因/禁用/箭头/check字符 | 原生禁用较暗；未逐项量字框 | 11px reason、15px arrow、13px check | 保持；图标列新增原版Refresh/Tag/MoreDots/OpenExternal，但仍有缺图标动作 |
| 排列方式面板 label/dropdown/segment/switch/refresh | 本轮无同状态原生字形样张 | 14px label、12px dropdown/segment、14px direction、13px refresh | 保持旧值，明确未完成原生字体验证 |
| 搜索/标签编辑/信息/预览 overlay/dialog 标题与正文 | 原生对应独立界面本轮未取全量截图 | 继承12px或13px粗体等 | 保持，明确未验证；不宣称全界面字体1:1 |
| 卡片 placeholder、空态、标签chips、reason、info muted等 | 无逐字原生测量 | 多为11px `#96999F`/继承12px | 保持为审计尾项，不用估计值冒充实测 |

## 字重专项校准（用户反馈“当前粗细没有匹配”后实测，最终值）

方法：同文案/同区域截图像素，扣除背景后按文字峰值归一化，计算覆盖率 `ink=Σ clamp((v-bg)/(peak-bg),0,1)`；再核对字形包围盒宽高。仅比较 normal/bold 不够，必须看实际笔画覆盖。Unity只有normal/bold两档，原生很多文字是介于两者间的medium/semibold，所以按区域选档并配合字号。

| 文字 | native墨水量/尺寸 | 插件最终 bold/normal | 最终覆盖/原生 | 结论 |
|---|---|---|---|---|
| 侧栏标题“我的图库” | 411 / 宽52高13 | **bold12**，350 / 宽52高13 | 0.85 | 原 normal13 约0.60过细；bold12宽度完全对齐，仍比原生medium细约15% |
| 导航“全部” | 146 / 宽26高12 | **bold12**，160 / 宽26高13 | 1.09 | 对齐，残余高1px |
| 导航“未分类” | 194 / 宽40高12 | **bold12**，209 / 宽39高13 | 1.07 | 对齐，残余窄1px高1px |
| 侧栏计数“2,707” | 113 / 宽33高11 | **bold12**，123 / 宽33高11 | 1.09 | 对齐 |
| 工具栏标题“风暴英雄全套特效贴图”（修正ROI） | 墨水量789.5 / 宽130高12 | **normal14**，722.7 / 宽139高14 | 0.915 | 之前341/宽73误含前进箭头，数值作废；同文案实测权重接近、宽多9px/高多2px，bold会过重，保留normal14 |
| Inspector“标签” | 169 / 宽25高11 | **bold12**，182 / 宽26高13 | 1.08 | 原normal约0.6；现在接近，略高2px |
| Inspector“文件夹” | 217 / 宽36高11 | **bold12**，226 / 宽38高13 | 1.04 | 接近 |
| Inspector“基本信息” | 原native同分区语义 | **bold12**（同一规则） | 未独立干净分离ROI | 权重与其它分区一致；未单报数值 |
| Inspector名称 | 192 / 宽52高11 | **bold13**，214 / 宽57高12 | 1.12 | 保持bold，略粗/宽5px |
| Inspector注释占位 | 310 / 宽52高12 | **bold12**，327 / 宽51高13 | 1.05 | 原normal13约0.77过细；placeholder用bold12，真实非空注释/URL恢复normal13 |
| 添加标签文字（不含图标） | 275 / 宽49高11 | **bold11**，284 / 宽47高12 | 1.03 | 原normal12约0.77；bold12又约1.23过重，bold11刚好 |
| 卡片文件名 | 291 / 宽76高11 | **bold12**，≈279 / 宽75 | ≈0.96 | 原normal13约0.68；bold13会宽到82且过重，bold12匹配宽度/覆盖 |
| 卡片分辨率 | 157 / 宽48高8 | **bold11**，145 / 宽50高8 | 0.92 | 原normal11约0.68；现在接近，宽多2px |
| 预览格式徽标 | 68 / 宽20 | **bold10**，62.5 / 宽20 | 0.92 | 保持bold，接近 |

### 最终明确 bold 的15条USS规则

`v2-library-label`、`v2-category-label`、`v2-category-count`、`v2-inspector-preview-badge`、`v2-inspector-name`、`v2-inspector-placeholder`（仅占位时）、`v2-inspector-add-tag-caption`、`v2-inspector-section`、`v2-inspector-apply-caption`、`texture-card-format`、`texture-card-name`、`texture-card-dimensions`、`v2-overlay-title`、`v2-chip-primary`、`v2-info-name`。

- 真实值字段恢复normal：Inspector有真实annotation/url时移除placeholder类（normal13）；已有tags/folders用live白字normal；仅空占位是bold12。
- 保持normal的主流程文字：菜单正文/快捷键、底部筛选、工具栏搜索hint、文件夹分组标题、Inspector基本信息正文、folder live值、卡片说明占位等。
- 未取对应原生样张、仅保留设计选择而非已证实的bold：`v2-overlay-title`、`v2-chip-primary`、`v2-info-name`；这些弹层/旧主按钮本轮没有纳入已证实项。
- 验证：真实无图形全套 **81=72通过+9跳过，0失败**；真实图形panel **3/3通过**；桩0/0。最终实屏：[52-plugin-font-weight-calibrated-native-coverage-1148x763.png](./evidence/eagle-live/52-plugin-font-weight-calibrated-native-coverage-1148x763.png)。

## 本轮代码改动

- `.v2-menu-item/.v2-menu-label` 14px→13px，`#E1E3E5`→`#F7F8F8`（primary同样）。
- `.v2-rail-filter-caption` → `#FFFFFF`；预览徽标 11px→10px、`#FFFFFF`。
- `.v2-inspector-basics` → `#F7F8F8`；添加标签/导入 caption → `#F7F8F8`；新增 `.v2-inspector-live-value`。
- 选中素材时：空标签不画灰字段；已有标签、已有文件夹用 live 白字；未分类仍保留灰占位。

## 验证

- 真实无图形全套：**81 = 72通过 + 9跳过，0失败**。
- 真实图形panel：**3 / 3通过**；桩0/0。
- 实屏证据：[最终干净Inspector/底部筛选/徽标实屏](./evidence/eagle-live/50b-plugin-all-font-audit-final-clean-1148x763.png)、[最终右键菜单实屏](./evidence/eagle-live/51-plugin-all-font-audit-menu-final-1148x763.png)。菜单截图拍摄于底部caption最后改为纯白之前，但菜单正文已是最终13px/亮248。
