# EAGLE 纹理工作台 v0.6.0（Unity Editor）

面向 Unity 美术、特效与 TA 的纹理选用工作台：从材质贴图槽进入，或独立打开，在同一个窗口内完成「缩小范围 → 查看候选 → 技术检查 → 导入应用 → 核对回执」。素材库管理仍由本机 EAGLE 负责，本插件负责连接素材与当前 Unity 制作任务。

> **交付状态（必读，2026-12-19 实机更新）**：这是 v0.6.0 的实现候选，并已按用户选择通过本地 UPM 依赖安装到 `Q:\Unity3DWork\TA_Work`（Editor/Annotations 程序集实际编译成功）。179 个 .NET 离线测试通过；在 **Unity 2023.1.20f1c1** 的真实编辑器中完成导入编译、23 个 EditMode 测试（全部通过；含 AssetDatabase 写入的三个测试各在独立进程运行、性能探针单独 opt-in 运行），覆盖 UXML/USS 加载、工作台与 EditorWindow 构造、真实 FreeImage 解码、真实 AssetDatabase 导入/复用、控制器完整「选择→真实导入→真实材质应用→回执持久化→Unity Undo→复用再应用」链路、导入途中 A→B 重绑仅导入且不写 A/B 材质、关窗/销毁时旧在途请求不覆盖新选择或材质并转为待核对、回读失败后的标签待确认快照跨重开恢复且无重复写入、核对后仅一次撤销、待确认期间外部修改标签被核对为冲突且不自动覆盖/重写、显式载入最新后不丢外部值、损坏原图预览错误隔离与有效素材恢复、刷新离线保留快照且阻断应用再恢复、Material/SerializedProperty 写入与 Undo、按项目 JSON 恢复、真实 EditorPrefs 旧视图偏好与项目导入目录迁移、10k/40k/100k 内存目录查询微基准与 `Size` 排序优化等价回归，以及 **EAGLE 4.0.0** 的真实只读目录/预览与隔离库专用条目的标签保存→撤销→回读。另已构建并运行真实 Windows 64 Player 探针：普通组件引用 `[EagleTexture]` 成功，Player 仅加载 Annotations、无 `UnityEditor` 类型；完整包放入 `Assets/EagleTexturePicker` 的安装路径也已在全新隔离工程编译出三套程序集；固定 v0.5.0 基线 → 清理旧10个脚本 → 安装 v0.6.0 的升级工程在刷新后三套程序集编译并通过默认套件（安装/升级回归运行当时为 16 个测试：10 通过、0 失败、6 跳过）。**主目标 Unity 2022.3 尚未实机验证**；桌面键鼠交互/截图、完整 GUI 主闭环与完整 Profiler 性能仍待验收，不能称已完成发行验收。详细证据见[验收报告](Documentation~/acceptance/v0.6.0-acceptance.md)。

## v0.6.0 能力

- **UI Toolkit 主窗口**：由 UXML、USS 与 C# 组件组成，支持深/浅色 Editor 主题、可停靠与浮动；不再使用 v0.5 的单文件 IMGUI 绘制。
- **宽 / 中 / 窄三档响应式布局**：
  - ≥1180：左侧范围栏 + 中间图墙 + 右侧检查区；间距与分栏可拖动，双击分隔条单侧复位。
  - 900–1179：左栏折叠为「范围」抽屉，右检查区保留。
  - <900：图墙为主；检查区变为同窗详情页，底部固定目标与主操作，状态栏「查看详情 / 返回网格」切换，返回时保留图墙滚动位置。
- **连续虚拟图墙**：固定行高的按行虚拟化（可见行 + 上下各 2 行预取），没有 96 项分页；列数随宽度与三档密度变化。图墙由 UI Toolkit `ScrollView` 与自有行池实现（不调用 `ListView` 的私有滚动字段），因此可以精确恢复素材锚点。
- **保留并完善检索**：搜索防抖 200ms / Enter 立即提交；多关键词 AND，匹配名称、ID、标签、备注；分类子树计数（facet）；可导入格式筛选；相关度/最新、名称、最近修改、分辨率、大小排序；分类路径面包屑；近期分类。
- **专业预览**：RGB、R、G、B、A、明度灰度六种通道；透明合成开关与棋盘/深色/中性/浅色底色；Fit；显式「原图 100%」只在真正解码原图后按 Editor DPI 比例 1:1 显示并支持滚动平移；与网格缩略图分开的资源预算。
- **固定参考对比**：候选与固定参考分开保存；对比模式共享通道、底色与缩放策略；可选关闭同步缩放；窄宽度用参考/候选切换，不把两张图硬挤到不可读。大预览为同窗覆盖层。
- **可靠导入与应用**：
  - 提交时固定 `requestId`、库身份、素材快照、目标会话、字段、导入目录；等待期间切换目标不会把旧请求写入新目标。
  - 多对象先全部预检再写入，使用同一个 Undo 组，写入后回读；部分失败时尝试回退本次组内修改。
  - 区分新导入、复用、已应用、仅导入/仅导入并选中、失败、已取消与待核对；回执含导入路径，可定位资产。
  - 复用仍按「当前导入目录 + EAGLE ID 命名后缀」查找，不覆盖已存在文件；跨目录追踪与来源更新留待 v0.7。
- **标签编辑事务**：显式保存；进入时及写前重读活动库、条目、整组标签与 `lastModified`；写后回读确认；冲突时保留「我的草稿」与「EAGLE 当前标签」；支持重新载入最新、保留草稿并采用最新基线、待确认写入手动核对；一次显式撤销会先核对当前标签仍等于保存后的整组标签；外部切库时草稿归原库暂存，不向新库重放。
- **恢复、迁移与回退**：视图偏好从旧 `EagleTexturePicker.View.*` 迁移；导入目录从全局 `EditorPrefs` 迁移到当前项目的 `ProjectSettings/EagleTexturePickerSettings.json`；按项目与库把浏览位置、选中、参考、草稿、撤销记录与回执写入 `Library/EagleTexturePicker/Workspace/`。目标字段不持久化，重载/重开后必须重新从入口绑定。
- **程序集边界**：`Runtime/Annotations` 只含 `[EagleTexture]` 标记，普通运行时组件可引用；`Editor` 程序集仅 Editor 平台，含全部检索、图像、事务、UI 与 Unity 写回。

## 环境与前置条件

- Windows + Unity 2022.3 系列（主验收目标为 2022.3.62f2c1）；当前实机验证环境为 **Unity 2023.1.20f1c1**，两者的兼容性差异未做双版本实测。窗口只使用 2022.3 可用的 UI Toolkit API，不使用更新版本才有的数据绑定 API。
- EAGLE 正在运行并已打开素材库，本地 Web API 默认为 `http://127.0.0.1:41595`。
- 预览解码沿用 Unity Editor 自带的 Windows `FreeImage.dll`。macOS 解码与安装适配不在 v0.6.0 范围。
- 插件不连接云端，不建立独立服务；标签写回只针对当前单条目的 `tags`。

## 安装与升级

完整步骤、旧文件清理与回退见[安装、迁移与回退](Documentation~/installation-and-migration.md)。核心要求：

1. **推荐：完整 UPM 包安装**。在测试工程的 `Packages/manifest.json` 中将本地 `file:` 路径指向整个插件根目录（或把整个包放到 `Packages/com.yedan.eagle-texture-picker/`）。不要只复制某个 `Editor/*.cs`。
2. **Assets 安装**：把**完整插件根目录**放进 `Assets/` 下普通目录，保留 `Runtime/`、`Editor/`、UXML/USS 与所有 `.meta`。只复制 `.cs` 会缺少 `[EagleTexture]` 程序集和界面资源。
3. **从 v0.5.0 升级**：先移除旧安装复制到工程里的脚本（旧 `Editor/EagleTexturePicker.*.cs` 等 10 个文件及其 `.meta`），再放入 v0.6.0 完整包；不要两版并存。旧偏好和旧导入目录会被读取迁移，旧键不删除。已导入的 `Assets/EagleImports` 纹理资产不受影响。

## 三个入口（保持兼容）

### 1. 字段旁 EAGLE 按钮

```csharp
using UnityEngine;
using Yedan.EagleTexturePicker;

public class ExampleEffect : MonoBehaviour
{
    [EagleTexture]
    public Texture2D mainTexture;
}
```

`EagleTextureAttribute` 现在位于运行时标记程序集 `Yedan.EagleTexturePicker.Annotations`。字段是 `Texture` / `Texture2D` 时 Inspector 显示 `EAGLE` 按钮，点击打开工作台并绑定该字段（支持多对象）。在自定义 asmdef 中引用标记的普通组件需显式引用 `Yedan.EagleTexturePicker.Annotations`。

### 2. Inspector 顶部 `EAGLE 贴图`

选中 `Material`、`MonoBehaviour` / 其他带纹理字段的组件或 `ScriptableObject`，顶部按钮列出可替换的纹理槽：材质列出 Shader 的 `TexEnv` 属性，其余列出可写的 `Texture`/`Texture2D` 序列化对象引用。多个候选时弹出菜单；无候选时打开独立浏览窗口。

### 3. 独立窗口

菜单 `Tools > EAGLE > 纹理选择器`。此时为「仅浏览素材」：主按钮是「导入并选中」，不会修改任何组件字段。`Tools > EAGLE > 设置导入目录…` 仍可用。

普通 Unity `Selection` 变化不会自动改绑目标；只有再次从明确的字段入口打开，或在应用中主动清除目标，才改变目标会话。

## 使用与快捷键

| 操作 | 行为 |
| --- | --- |
| 单击卡片 | 仅选中并刷新检查区；不导入、不写字段、不保存标签 |
| 双击卡片 / 焦点在卡片时 Enter | 执行主动作：有目标为「导入并应用」，独立窗为「导入并选中」。标签编辑中、写入忙碌或离线时禁用并说明原因 |
| 方向键 | 卡片有焦点时按行列移动选择，末行与不足列按实际条目处理；自动滚动并保持卡片焦点 |
| Space | 打开/关闭临时大预览；焦点在卡片或大预览空白处时生效，不抢占文本输入 |
| Ctrl/Cmd+F | 聚焦搜索并全选已有文本 |
| Ctrl/Cmd+R | 刷新素材库 |
| Esc | 先关大预览覆盖层，再关分类抽屉，再退出窄窗详情页；不会丢弃标签草稿 |
| Tab / Shift+Tab | 在有效控件间移动焦点；卡片与分类行可聚焦，回收的不可见行不在树中 |
| Ctrl/Cmd+Z | 非文本输入时交还 Unity 全局 Undo；标签使用标签区自己的「撤销上次保存」 |

**提交前可见**：右侧固定应用区/窄窗底部始终显示目标摘要（项目 → 对象 → 字段或「独立导入」）、待处理素材、当前导入目录与主按钮；忙碌时进度仍指向已提交素材，并提示「当前新候选尚未提交」。

## 预览含义

| 模式 | 准确含义 |
| --- | --- |
| RGB | 原 RGB；「透明合成」开时按源 Alpha 合成到所选底色/棋盘，关时忽略 Alpha 输出不透明原 RGB |
| R / G / B | 取对应通道数值，以等值灰度显示；始终不透明，不用源 Alpha 遮挡数据 |
| A | 源 Alpha 数值映射为灰度、始终不透明；无 Alpha 的源显示全白 |
| 明度 | 由 RGB 计算的亮度灰度，与 A 不同；遵循透明合成开关与预览底色（网格灰度变体使用棋盘格） |
| Fit | 适应当前区域；优先 EAGLE 缩略图，缺失时解码原图并降到最长边 ≤1024；题注写明来源与「不表示原图 100%」 |
| 原图 100% | 仅显式点击「原图 100%」后读取原图文件；按 `EditorGUIUtility.pixelsPerPoint` 换算成 1:1 设备像素显示在可滚动的大预览中；失败或超预算保留 Fit 并说明，不把降采样冒充 100% |

网格与候选/参考预览分别由 `ThumbnailService` 与 `PreviewService` 持有纹理并负责释放：缩略图逻辑上限 128 MiB、预览上限 256 MiB、等待上传高水位 32 MiB、缩略图解码并发 2–8、主线程每轮上传软预算约 2ms/最多 4 张。以上是代码预算，不是已测收益；实测要求与当前证据见验收报告。

## 回执、Undo 与标签撤销的边界

- **导入复用**：默认导入到 `Assets/EagleImports/<净化名称>__<EAGLE ID>.<ext>`；若配置为别的 `Assets/` 子目录，复用查找只在该目录生效。UI 明确区分「已导入并应用 / 已复用并应用 / 已导入并选中 / 已复用并选中 / 仅导入（未应用） / 失败 / 待核对」。
- **Unity Undo**：只撤销字段或材质的引用写入；不会删除已导入文件，也不会撤销 EAGLE 标签。仅当目标在同一 Undo 组全部成功时给出完成回执；失败回执不冒充成功。
- **A → B 重绑**：若在 A 的导入已经动了事务后显式从 B 字段重新打开，未提交的 A 赋值取消；已完成的文件导入保留，回执为「已导入，因目标切换未应用」。不会自动写到 B。A 若在重绑前已经完成赋值，则保留完成回执与 Unity Undo。
- **标签撤销**：仅保留最近一次成功保存的单级撤销、无 redo；不进入 Unity 全局 Undo 历史。撤销前 GET 最新数据并核对当前整组标签集合仍等于保存后的 `afterTags`（不是只看时间戳）；不一致则拒绝并说明。EAGLE V1 缺少条件写/CAS，最后一次读取与写入之间仍有竞争窗口，但任何回读不一致都会进入「待确认/冲突」而不会静默覆盖。
- **失败后的恢复**：关闭或脚本重载若打断导入/应用，回执标为「结果待核对」；「重新核对」只读检查导入文件并解释无法确认的字段写入，不自动重试。标签草稿在退出/重载后恢复时先重读原数据；未生效的待确认写入可手动重新核对，已生效则恢复准确结果，不会自动重复 POST。

## 数据与设置位置

| 数据 | 位置 | 说明 |
| --- | --- | --- |
| 项目设置 | `ProjectSettings/EagleTexturePickerSettings.json` | 导入目录、schema v2；旧全局目录首次读取时迁移，无效则默认 `Assets/EagleImports` |
| 本机视图偏好 | `EditorPrefs` 键 `EagleTexturePicker.Preferences.v2` | 栏宽、密度、通道、底色、透明、对比/同步缩放、endpoint；旧 `EagleTexturePicker.View.*` 仅读取迁移，不删除 |
| 本机项目/库工作状态 | `<项目>/Library/EagleTexturePicker/Workspace/<libraryKey 摘要>.json` | 查询/分类/格式/排序、选中、参考、各查询锚点、近期分类、标签草稿/冲突/待确认、上次撤销、最近 8 条回执；不进 Git，不在项目间共享；删除 `Library` 会丢失本机恢复现场 |
| 导入纹理 | 配置的 `Assets/...` 目录 | 仅复用同目录内带 `__<EAGLE ID>` 后缀的纹理；不自动覆盖 |
| 原素材 | EAGLE 库目录 | 插件只读，仅在显式保存标签时修改该条目的 `tags` |

## 已知限制与未验收边界

- **实机验收仅完成一部分**：已在 Unity 2023.1.20f1c1 + EAGLE 4.0.0 的隔离环境完成真实编译、23 个 EditMode 测试、窗口/UXML/USS API 构造、真实原图解码、隔离库标签往返、真实控制器导入/应用/撤销/复用/导入途中重绑/关窗销毁围栏链路、标签待确认跨重开恢复与单次撤销、外部并发修改冲突与显式重载、旧偏好/项目设置迁移、损坏预览隔离与模拟离线刷新恢复（见验收报告）；另有内存目录查询微基准（40k 全量默认查询 p95 约 63ms、常用搜索约 25ms；`Size` 降序重排由 212ms 降至约 179ms，仍高于 100ms 引擎预算），但它**不是** Profiler/缩略图/UI 滚动性能验收。**没有** Unity 2022.3、真实桌面键鼠/截图、完整 GUI 主闭环、真实 EAGLE 网络故障注入或 1 万/10 万级 UI 性能数据；Windows Mono Player 仅完成标注边界探针。不得把 2023.1 的结果外推到 2022.3 或据此宣称全面发行通过。
- **Windows-only 预览**：依赖 Unity Editor 的 FreeImage；macOS 适配属于后续。PSD/TIFF 仅预览解码后的合成图，不含图层；HDR/EXR 不做浮点精度、曝光或色彩管理一致性承诺。
- **导入纹理沿用工程默认 TextureImporter 设置**：v0.6.0 不自动改写导入纹理的 NPOT、压缩、Mipmap、Wrap、Readable 等设置；真实 Unity 2023.1 测试确认一个 12×12 PNG 在默认设置下会导入成 16×16（Unity 默认 `nPOTScale`）。因此非 2 的幂素材导入后的像素尺寸/采样可能按项目设置变化；如有硬性原尺寸要求，需要工程导入预设或后续用途预设支持，不能把导入后的 Texture2D 宽高当作始终等于 EAGLE 原图。
- **上次快照是会话内的**：EAGLE 刷新失败时保留本次 Editor 会话已载入的目录与结果；不会把整库快照写入磁盘。Editor 重启后若 EAGLE 仍离线，则没有目录快照可显示，会停在可重试的连接状态（本机工作状态仍保留）。
- **v0.7 不包含**：跨目录 Eagle ID → Unity GUID 映射、内容指纹、已有资产更新与 GUID 保留、序列帧/平铺/用途预设/实际材质预览/批量标签。
- 标签仍是单条目显式编辑；没有自动重试队列、redo 或原子 CAS。
- 图墙当前未使用 `ListView`：Unity 2022.3 的 `ListView.scrollOffset` 不公开，无法可靠满足「精确锚点 + 按行回收」；改为 `ScrollView` + 行池。必须在目标 Unity 中用真实滚动/高 DPI 验收这一实现。
- 界面关键动作使用中文文本与字符标记（`✓ 已选`、`×` 等），没有单独发布 PNG 图标资产；`Documentation~/development/ui-contract.md` 记录全部 107 个稳定 name 与布局约定。

## 文档与验证入口

- [安装、迁移与回退](Documentation~/installation-and-migration.md)
- [验收计划与当前证据矩阵](Documentation~/acceptance/v0.6.0-acceptance.md)
- [M0 环境与 v0.5.0 基线源审计](Documentation~/acceptance/M0-baseline.md)
- [UI Toolkit 集成契约](Documentation~/development/ui-contract.md)
- [变更记录](CHANGELOG.md)

本地可复现的离线验证位于 `Tools~/Verification/`（`~` 后缀目录不会被 Unity 导入；.NET 8 SDK 是验证工具，不是插件依赖）。生产代码不依赖 `Tools~`、`.git` 或外部 NuGet 包。
