# 安装、迁移与回退（v0.6.0）

本文针对 `com.yedan.eagle-texture-picker@0.6.0`，记录安装、迁移与回退的工程细节。v0.6.0 已在 Unity 2022.3.62f2c1 与 2023.1.20f1c1 上验收通过；普通用户建议先看[仓库首页](../README.md)的安装与使用说明，验收依据见[验收报告](acceptance/v0.6.0-acceptance.md)。

> **v0.6.1 说明**：这一版只更新图标、菜单图标映射并加入第三方许可说明，安装/迁移方式不变。新安装请使用 [v0.6.1 发行说明](../releases/v0.6.1.md) 中的 `.tgz` 与 [安装包验收](v0.6.1-tarball-release.md)；下文保留 v0.6.0 的详细工程基线。

## 1. 包内容与边界

完整安装单元是整个插件根目录，至少必须包含：

```text
package.json
Runtime/Annotations/                  # [EagleTexture] 标记与 Annotations asmdef
Editor/                               # 程序集、Core、Services、Adapters、Presentation、UI、Settings
Editor/UI/Uxml/PickerWorkbench.uxml    # 稳定 GUID 的界面骨架
Editor/UI/Uss/PickerWorkbench.uss      # 深浅主题与响应式样式
所有对应 .meta 文件
```

`Tests/`、`Documentation~/`、`Tools~/` 用于验收、文档和开发验证；`~` 结尾目录不参与 Unity 导入。**不能只复制 Editor 中的 `.cs` 文件**：那样会缺失 `Runtime/Annotations` 标记程序集、UXML/USS 及其 meta（窗口会显示安装错误）以及程序集边界。

## 2. 新安装

### 2.1 本地 UPM 包（推荐）

把整个仓库/包目录置于 Unity 工程外或 `Packages/` 下均可以 `file:` 方式引用。例如工程在 `C:/Work/MyUnityProject`，插件在 `C:/Work/unity-eagle-texture-picker`，编辑 `MyUnityProject/Packages/manifest.json`：

```json
{
  "dependencies": {
    "com.yedan.eagle-texture-picker": "file:C:/Work/unity-eagle-texture-picker"
  }
}
```

也可将整个目录复制为 `<UnityProject>/Packages/com.yedan.eagle-texture-picker/`。Unity 重新导入后应生成/保留两个程序集：`Yedan.EagleTexturePicker.Annotations` 与 `Yedan.EagleTexturePicker.Editor`。不要同时保留另一个旧版插件副本。

### 2.2 完整 Assets 安装

没有采用 UPM 时，把整个插件根目录复制成一个普通目录，例如：

```text
<UnityProject>/Assets/Plugins/EagleTexturePicker/
  package.json
  Runtime/Annotations/...
  Editor/...
```

保留目录层级和 `.meta`。Unity 会忽略 `package.json`/README；插件脚本通过 asmdef 分属运行时标记程序集和 Editor 程序集。不要将 `Editor` 目录的一部分散放到 `Assets/Editor` 根并丢弃 `Runtime`。也不要同时再放一份旧的 `Assets/Editor/EagleTexturePicker`。

### 2.3 用户组件引用标记

如果普通 `MonoBehaviour`/`ScriptableObject` 位于自建 `.asmdef` 中，在该 asmdef 的 References 中显式加入 `Yedan.EagleTexturePicker.Annotations`；未使用 asmdef 的普通脚本可直接 `using Yedan.EagleTexturePicker;` 并使用 `[EagleTexture]`。不要在普通组件代码中 `using` Editor 内部类型。`Editor` 目录中的 Drawer/窗口等逻辑不进入 Player。

### 2.4 首次检查

1. 确认 Unity Console 无编译错误、无重复类型（尤其 `EagleTexturePickerWindow`、`EagleTextureAttribute`、`EagleTextureFiles` 等）。
2. 打开 `Eagle > 纹理选择器`，确认加载的是新 UI Toolkit 工作台，而不是旧 IMGUI 三栏窗。
3. 若显示「Eagle Texture Bridge 资源缺失」，说明 UXML/USS 或 `.meta` 未完整安装；按上面两种方式重新完整安装，不要只复制 C#。

## 3. 从 v0.5.0 升级

v0.5.0 的脚本文件名与 v0.6.0 不同，且旧版无 asmdef/Runtime 分层；新旧源码若同时被 Unity 编译会产生重复类型或旧窗口类型冲突。

### 3.1 备份

1. 备份当前 Unity 工程副本（至少 `Assets/`、`Packages/manifest.json`、`ProjectSettings/`）。
2. 记录项目内是否手工修改过 v0.5.0 的源码；这些改动不会被自动合并到新文件结构，需要按新模块重新移植。
3. 记录当前导入目录、自定义 endpoint 及需要保留的偏好。旧值不会被自动删除。

### 3.2 移除旧安装文件

如果在 v0.5.0 使用了「直接复制」安装，先删除工程中旧安装的这组文件及其 `.meta`（只删除插件文件，不动项目自己的脚本或导入纹理）：

```text
EagleTexturePicker.Api.cs
EagleTexturePicker.Attribute.cs
EagleTexturePicker.AttributeDrawer.cs
EagleTexturePicker.Catalog.cs
EagleTexturePicker.Images.cs
EagleTexturePicker.Import.cs
EagleTexturePicker.InspectorEntry.cs
EagleTexturePicker.Json.cs
EagleTexturePicker.Models.cs
EagleTexturePicker.Window.cs
```

它们可能位于 `Assets/Editor/` 或 `Assets/Editor/EagleTexturePicker/`。如果旧安装整个目录只有这些插件文件，可移除该安装目录；先确认目录中没有自己的脚本/资源。若原先使用 UPM/包目录安装，则在 `Packages/manifest.json` 中替换/更新整个包，而不是叠加复制。

### 3.3 放入 v0.6.0 并重导入

按第 2 节完整安装 v0.6.0，回到 Unity 等待脚本编译与资源导入。确认 Inspector 中不再出现旧窗口入口或重复尾部按钮（如曾手动添加）；检查 Console 后按[验收矩阵](acceptance/v0.6.0-acceptance.md)先验证三入口与真实 Undo。

> **升级实测提示（Unity 2023.1.20f1c1）**：在固定 v0.5.0 基线工程上按上述步骤删除旧 `Assets/Editor/EagleTexturePicker` 并换入 v0.6.0 后，首次批处理重导入的 Tundra 旧构建图曾对已删除的 10 个旧 `.cs` 报告短暂 `CS2001: Source file could not be found`，Unity 随后在同一次导入中自动追加重新编译并成功生成新程序集；再执行一次资源刷新/重导入后日志完全干净、旧 `Assembly-CSharp-Editor.dll` 不再存在。若你的编辑器 Console 首次重编译出现类似旧文件缺失，先等待编译结束并刷新/重新导入一次，确认旧文件清单已全部删除后再判断是否为真实安装问题。

### 3.4 自动迁移的数据

- **视图偏好**：首次运行 `PickerPreferencesStore` 读取旧键
  `EagleTexturePicker.View.ShowColor`、`ShowTransparency`、`ThumbnailSize`、`CategoryWidth`、`DetailWidth`，
  以及 `EagleTexturePicker.Endpoint`，合并入新键 `EagleTexturePicker.Preferences.v2` 下的 JSON。
  - `ShowColor=false` → 明度通道；默认新通道为 RGB。
  - 旧左右宽度分别夹到新范围 176–280 / 280–420；旧值超出时按新范围夹取。
  - 原旧键不删除；迁移后旧键后续变化不会再自动覆盖新偏好。
- **导入目录**：首次读取已有项目设置文件时，如果旧 `EagleTexturePicker.ImportFolder` 存在，写入当前项目的 `ProjectSettings/EagleTexturePickerSettings.json`（schema v2）并记录 `migratedFromLegacy`。旧值不在 `Assets/` 下或含 `..` 时改用 `Assets/EagleImports` 并在界面提示；旧值保留。目录迁移只影响第一次读到该值的项目，不向其他项目自动传播。
- **不会自动迁移**：旧窗口的内存选择/滚动/旧会话的快照、旧版临时标签草稿、Unity 目标对象引用。新工作状态从空开始，目标必须重新从字段入口绑定。

## 4. 运行后的数据位置

| 文件/键 | 作用 | 删除/重置影响 |
| --- | --- | --- |
| `ProjectSettings/EagleTexturePickerSettings.json` | 项目导入目录、schema | 删除后下次读取旧 `EditorPrefs` 或回退默认 |
| `EditorPrefs` / `EagleTexturePicker.Preferences.v2` | 本机视图偏好、endpoint | 可用编辑器偏好清理或改回旧键后重新迁移 |
| `Library/EagleTexturePicker/Workspace/<hash>.json` | 该工程该库浏览锚点、选中/参考、草稿、待确认、上次标签撤销、回执 | 删除后丢本地浏览恢复与草稿/待核对现场；不影响 Eagle 库或导入资产 |
| 配置的 `Assets/...` 导入纹理 | 导入结果 | 由项目自行管理；新版本不自动删除/覆盖 |

不要把 `Library/` 工作文件加入版本管理；它们是本机恢复状态，不代替源资源或人为确认的写入。

## 5. 回退到 v0.5.0（或更早备份）

1. 关闭工作台窗口，确认没有正在保存的标签草稿或待核对写入；如存在，先按验收流程另行记录或完成保存。
2. 回退插件包版本/目录到备份的 v0.5.0（完整 UPM 或完整 Assets 备份）。不要留下 v0.6.0 的 `Runtime/`、`Editor/` 或 asmdef混编。
3. 不要自动删除业务资产、`Assets/EagleImports` 导入纹理或 EAGLE 标签。回退只涉及插件文件，不撤回已发生的制作写入。
4. v0.6.0 的新键 `EagleTexturePicker.Preferences.v2` 与项目 JSON 可保留；v0.5.0 继续读取其旧 `EagleTexturePicker.View.*` 键。若需重新让旧版读取偏好，可在确认备份后手工改回旧键；`Library/EagleTexturePicker` 工作状态旧版不会读取，可保留作诊断或手工清理。不要在未确认时批量清理 `Library` 中其他数据。
5. 回退后重新打开旧版窗口，验证三个入口与你关心的既有资产（旧版不包含 v0.6.0 的目标会话快照保护或新草稿恢复，因此升级前应在备份中保留可复现证据）。

## 6. 安装验收记录

以下已在 **Unity 2023.1.20f1c1** 隔离工程实测：UPM 内嵌包、外部 `file:` 本地 UPM（安装到 `TA_Work`）与完整 `Assets/EagleTexturePicker` 整目录安装均编译成功；v0.5.0 基线的 10 个旧 `.cs` 清理后替换 v0.6.0，刷新后默认 EditMode 套件（当时测试集 16 个）10 通过、0 失败、6 个 opt-in 跳过；v2.1 当前 62 个用例无图形默认套件 53 通过、0 失败、9 跳过（6 opt-in + 3 需图形 EditorWindow）；3 项真实 panel 测试在图形批处理通过（含 Justified 自适应墙），3 项资产写入测试在隔离工程启用 EAGLE_ASSET_IMPORT_TESTS=1 后单独通过，其中包含真实 `EditorPrefs` 旧视图偏好迁移、项目旧导入目录迁移到 JSON、非法目录回退、旧键保留与新设置优先，以及损坏预览隔离、模拟离线保留快照/阻断/恢复、控制器 Dispose 后重开工作区不覆盖新选择/材质、模拟标签回读失败后待确认快照跨重开恢复并仅一次撤销、模拟撤销回读失败后 PENDING UNDO 快照跨重开保留并由核对确认已撤销（不重写）且通知已修正、待确认期间外部并发改标签的冲突分离与只读重载最新、撤销未生效核对保留记录/准确通知与手动重试仅再写一次成功、撤销待确认期间外部第三方修改时拒绝旧撤销并保留外部值、保存后重开从工作区只读恢复上次撤销并手动撤销一次、换库时未保存草稿、待确认保存/撤销、冲突及写入未生效待重试草稿按原库暂存、新库不受影响、切回只读恢复且待确认核对/手动重试不自动重放并仅一次写、关窗选择保存仅在确认后触发回调且回读失败保留待确认、离线拒绝撤销但保留记录且恢复在线后手动撤销一次、离线拒绝保存但保留草稿且恢复在线后手动保存一次、离线核对待确认失败仍保留待确认、恢复在线后只读确认一次、离线禁止开始新编辑但保留已有撤销且恢复后手动保存一次、采用最新远端为基线保留用户草稿且手动保存/撤销恢复外部标签；未保存多标签草稿跨重开只读恢复与显式放弃无写入；Windows 64 Mono Player 的运行时标注边界探针构建并运行通过。详见[验收矩阵与证据](acceptance/v0.6.0-acceptance.md)。

> 历史说明：本节为 2023.1 阶段的安装验收记录。Unity 2022.3.62f2c1 已完成实机验收，见 [2022.3 GUI 主流程验收](acceptance/v0.6.0-2022.3-gui-main-flow.md)。手工修改过 v0.5 源码的移植、UPM 缓存/只读包、IL2CPP/其他平台 Player 仍不在本轮实机验证范围。
