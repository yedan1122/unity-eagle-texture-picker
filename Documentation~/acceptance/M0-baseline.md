# M0 基线记录：EAGLE 纹理工作台 v0.6.0

> 记录性质：v0.6.0 开发起点的静态基线审计与环境留档，不是验收通过报告。  
> 审计对象：`main` 提交 `7c678f64580a63ad27fbe8d6b7deb28bc1d2f845`（`package.json` 版本 **0.5.0**，最低 Unity 2022.3）。本轮开发分支为 `feature/uitoolkit-workbench`；该提交之后的功能分支改动不属于本基线。  
> 源码锚点：以下链接全部固定到该提交的原始 GitHub 文件与行号，不随功能分支后续改动漂移。

> **阶段说明（2026-12-19 后续更新）**：下文环境表记录的是 v0.6.0 开发起步时尚未获得 Unity/EAGLE 的历史状态。其后用户提供了 Unity 2023.1.20f1c1 与运行中的 EAGLE 4.0.0，已在隔离工程完成真实编译、EditMode 测试及隔离库标签往返；请以[当前验收矩阵](v0.6.0-acceptance.md)为准。本文保留为旧版源码与风险审计基线，不代表当前仍无环境，也不构成实机验收通过。

## 1. 基线与环境表

| 项 | 实际结果 | 证据 | 状态 |
| --- | --- | --- | --- |
| 源码基线 | `main`、`origin/main` 均指向 `7c678f64580a63ad27fbe8d6b7deb28bc1d2f845`；包版本 `0.5.0`，`unity` 为 `2022.3`。审计时 `feature/uitoolkit-workbench` 刚从该提交起步。 | `git rev-parse`、`git ls-tree 7c678f6…`、[package.json](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/package.json#L2-L6) | 已确认（源码事实） |
| 基线形态 | 工作目录为 `Q:\Products\DeepSeedWorkStatesion\unity-eagle-texture-picker`。提交树只有 `Editor/` 下 10 个 `.cs`（共 4,876 行）、README、package.json、.gitignore 和 3 张截图；**没有 asmdef、Runtime/、Tests/**。本文已只读审阅全部 10 个源文件。 | `git ls-tree -r --name-only 7c678f6…`；逐文件行数 | 已确认（静态审计） |
| Unity 编辑器 | 当前会话按常见安装路径、卸载注册项、开始菜单快捷方式检查，**未发现 Unity 安装或 `Unity.exe`**。磁盘上存在 `V:\UnityProject` 等旧工程，但不是隔离验收工程，不得借用或写入。 | 主代理环境核查（本轮固化） | 阻塞 |
| Unity 实测 | **没有启动任何 Unity Editor，未触发许可、编译、运行、Undo 或构建流程。** 三个入口、真实 Undo、Player 编译/构建均未实测。 | 同上 | 未执行（环境阻塞） |
| Eagle 客户端 | `E:\Program Files\Eagle\Eagle.exe` 存在，但**未启动、未运行**。 | 主代理环境核查 | 仅确认文件存在 |
| Eagle 服务与授权 | `GET http://127.0.0.1:41595/api/library/info` 连接被拒绝；通过桌面 API 请求访问 Eagle 时授权超时，**未获准操作**，因此没有启动 Eagle、没有读取活动库、没有写任何标签或数据。真实 Eagle 基线未建立。 | 主代理环境核查 | 阻塞（真实基线缺失） |
| 本地工具 | 仓库外 `Q:\Products\DeepSeedWorkStatesion\.tools\dotnet` 有 .NET SDK 8.0.428；Visual Studio BuildTools 的 MSBuild/csc 也可用。可做纯规则测试和 Unity API 桩编译；不是产品依赖，**不能替代 Unity 编译、Unity API 行为或实机验收**。 | 主代理环境核查 | 工具可用，仅限旁证 |
| README 历史记录 | README 的“验证状态”和性能数字是既有环境的历史自述，并附旧截图；本轮未复现，不能算作本轮 Unity 或 Eagle 运行证据。 | [README 验证状态](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/README.md#L165-L177) | 历史自述，未复核 |

## 2. 旧版功能与入口源审计（v0.5.0）

以下全部来自固定提交的源码阅读，不包含本轮 Unity/Eagle 运行观察。

### 2.1 三个入口与目标模式

1. **字段旁 `EAGLE` 按钮**
   - `[EagleTexture]` 是字段级 `PropertyAttribute`；`EagleTextureAttributeDrawer.OnGUI` 仅对对象引用属性追加按钮，否则按普通字段绘制。按钮在字段右侧，固定宽 58px，文本 `EAGLE`。
   - 点击按钮调用 `OpenForProperty(property)`，由 `serializedObject.targetObjects` 和 `property.propertyPath` 组成目标信息，再调用 `OpenForTargets` 打开窗口。
   - 源码：[Attribute.cs:10-13](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Attribute.cs#L10-L13)、[AttributeDrawer.cs:12-45](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.AttributeDrawer.cs#L12-L45)、[Window.cs:244-260](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L244-L260)。
2. **Inspector 顶部 `EAGLE 贴图`**
   - 静态构造时从 `Editor.finishedDefaultHeaderGUI` 先移除再挂接 `DrawHeaderButton`；仅跳过 `GameObject`，对 `Material`、`Component`、`ScriptableObject` 展示按钮。
   - `Material` 枚举 Shader 的 `TexEnv` 属性；其他类型用 `SerializedObject.GetIterator().NextVisible(true)` 遍历可编辑对象引用，筛出类型名含 `Texture` 且不属于 RenderTexture/Cubemap 等不可接收 `Texture2D` 的类型。
   - 候选为 1 个直接打开，多个弹 `GenericMenu`，为 0 个则打开独立窗；材质走 `OpenForMaterialProperty`，其余走 `OpenForTargets`。
   - 源码：[InspectorEntry.cs:23-39](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.InspectorEntry.cs#L23-L39)、[InspectorEntry.cs:57-123](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.InspectorEntry.cs#L57-L123)、[InspectorEntry.cs:140-228](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.InspectorEntry.cs#L140-L228)。
3. **独立窗口**
   - `[MenuItem("Tools/EAGLE/纹理选择器")]` 调用 `OpenWindow()`；另有 `[MenuItem("Tools/EAGLE/设置导入目录…")]` 与右侧详情栏的导入位置链接。
   - 有目标时显示“当前目标字段”“导入并应用”，可点“取消目标”清空目标；无目标时显示“独立浏览模式”，主按钮为“导入并选中”，导入成功后设置 `Selection.activeObject` 并 Ping。取消目标只清 `_targetObjects` 等字段，不关闭窗口。
   - 双击卡片仅在非标签编辑且非保存中时触发主应用路径；`ApplySelected` 自身的 `_isApplying` 守卫禁止重入。
   - 源码：[Window.cs:190-228](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L190-L228)、[Window.cs:1092-1127](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1092-L1127)、[Window.cs:1645-1664](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1645-L1664)、[Window.cs:2854-2887](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2854-L2887)。

### 2.2 目录、筛选、分页与视图

- **快照生命周期**：`OnEnable` 优先复用静态 `s_SharedCatalog`，没有共享快照才 `ReloadCatalog`；`ReloadCatalog` 通过 API 读取成功后整体替换目录、重建格式选项和结果，再次打开窗口可复用本 Editor 会话快照，显式“刷新”才重读。`OnDisable` 保存视图偏好并清缩略图缓存。
- **窗口结构**：`OnGUI` 依次为目标栏、搜索/格式/排序工具栏、预览选项栏、左中右三栏及底栏。中间结果网格下方是分页，右侧是已选详情；`minSize` 为 960×620。
- **分类范围**：左侧由任意深度 `EagleFolder` 递归生成分类树（旧 README 称当前库三层）；默认选名为 `特效纹理素材` 的根，没有则第一个根。`EagleFolderOption.Matches` 用文件夹 ID 集合覆盖子树；`RecordFacetCounts` 从条目直属分类向所有祖先累计，facet 先按格式与搜索词过滤再按分类范围显示。分类行支持箭头展开/折叠、点击名称选择，搜索范围面包屑可点回任意祖先或“全部文件夹”。
- **搜索、格式与排序**：搜索框变更后延迟 0.25 秒在 `Update` 应用，或在搜索框按回车立即应用。查询按空白、逗号等拆词，每个词须命中名称、ID、备注或任一标签（忽略大小写）。格式下拉只列可导入扩展名；排序支持相关度/最新、名称、最近修改、分辨率、文件大小。每次应用重置第 1 页和滚动；每页固定 `PageSize = 96`。
- **分页与导航**：`DrawPager` 仅提供“← 上一页 / 第 n / N 页 / 下一页 →”，点击先经 `TrySelectItem(目标页首项)`：直接切换成功才由分页控件改页并滚回顶部；若选择保存，则由保存成功回调按目标条目定位页码。网格卡片和分类行由 `MouseDown` 驱动，没有显式方向键/Enter/跳页快捷键。
- **视图状态**：显示颜色关闭后由灰度缓存出图（RGB 用加权亮度，保留 alpha）；透明显示开时在 alpha 区域叠棋盘格，关时忽略 alpha 按不透明原色绘。缩略图为小 96px / 中 126px / 大 168px；左右栏默认 214 / 286px，可在 168–340 / 224–380px 间拖拽，双击分隔条恢复默认；窗口变窄时按松弛宽度收缩以保留中心最小 320px。偏好写 `EditorPrefs` 的 `EagleTexturePicker.View.*`，`重置视图` 恢复颜色/透明开、中档、默认栏宽，随后把当前选中卡滚回视野。
- 源码：[Window.cs:22-47](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L22-L47)、[Window.cs:276-301](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L276-L301)、[Window.cs:332-468](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L332-L468)、[Window.cs:496-580](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L496-L580)、[Window.cs:636-777](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L636-L777)、[Window.cs:779-840](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L779-L840)、[Window.cs:928-969](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L928-L969)、[Window.cs:1205-1255](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1205-L1255)、[Window.cs:1288-1315](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1288-L1315)、[Window.cs:1346-1521](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1346-L1521)、[Window.cs:1790-1848](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1790-L1848)、[Catalog.cs:11-24](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Catalog.cs#L11-L24)。

### 2.3 导入、ID 复用与写回字段

- **导入目录与白名单**：默认 `Assets/EagleImports`，可由 `EditorPrefs` 的 `EagleTexturePicker.ImportFolder` 改为 `Assets/` 下子目录；规范化拒绝非 `Assets/` 或含 `..`，菜单选目录也校验必须位于当前工程 `Application.dataPath` 下。可导入扩展名为 `png/jpg/jpeg/tga/bmp/tif/tiff/psd/exr/hdr/dds/gif/iff/pict/pic/pct`。
- **ID 复用优先**：`ImportAsync` 先 `FindExistingAsset` 扫描导入目录的非 `.meta` 文件，凡去扩展名后以 `__<EAGLE ID>` 结尾（忽略大小写）即候选；`LoadAssetAtPath<Texture2D>` 找到后直接返回该纹理与 `wasAlreadyImported = true`，不复制、不重导。`wasAlreadyImported` 在 `ApplySelected` 中不改变成功提示文案。
- **复制与导入**：未命中复用资产时解析原图，目标名 `BuildFileName` = `净化后名称(最长64) + "__" + 净化ID + "." + 扩展名`；若目标全路径尚不存在才 `File.Copy(..., false)`，随后 `AssetDatabase.ImportAsset`（`ForceSynchronousImport | ForceUpdate`）并加载为 `Texture2D`；加载失败抛含已复制路径的错误。若目标文件已存在但先前加载不到纹理，不会重复复制但仍会对既有文件发起导入。
- **原图定位**：先查库目录 `images/<id>.info/`：优先 `<item.name>.<ext>`，否则枚举同扩展名且文件名不以 `_thumbnail/_preview` 结尾的最大文件。磁盘没有才请求 `GET /api/item/thumbnail?id=…`，把返回字符串当作原图路径，校验文件存在且扩展名可导入。
- **写回字段与 Undo**：`ApplySelected` 等待导入成功且窗口仍存活后，若有目标才 `ApplyToTarget`。材质分支逐个检查 `_materialPropertyName` 仍存在，对每个适用 Material `Undo.RegisterCompleteObjectUndo` → `SetTexture` → `SetDirty`，一个都没写则抛错。普通分支新建 `SerializedObject(_targetObjects)`，`Update`、按 `_targetPropertyPath` 查找并确认仍是对象引用，`RegisterCompleteObjectUndo(_targetObjects)` 后赋 `objectReferenceValue = texture`、`ApplyModifiedProperties`、逐个 `SetDirty`。这只确认源码写入了 Undo 调用，实际 Ctrl+Z 未验收。
- 源码：[Import.cs:124-244](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Import.cs#L124-L244)、[Import.cs:246-325](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Import.cs#L246-L325)、[Window.cs:199-228](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L199-L228)、[Window.cs:2854-2955](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2854-L2955)。

### 2.4 标签：显式保存、回读确认与一次撤销

- **入口与草稿初始化**：右栏“编辑标签”仅对选中的单个条目进入编辑。先用缓存条目建立原始标签和 `lastModified` 基线，再 `GET /api/item/info?id=…` 重读；重读条目已删除则保留警告并禁用保存，否则无论有无变化都采用最新标签重建草稿和基线，有变化时提示“已载入最新标签”。
- **标签规范化**：`NormalizeTags` 逐项 `Trim`、丢弃空串、按 `StringComparer.OrdinalIgnoreCase` 去重并保持首次出现顺序。`TagsEqual` 先规范化再逐位置序比较，故仅移除再添加同一标签也可能被判为已修改；添加重复标签（忽略大小写）会提示已在列表并清空输入框。
- **保存前置条件**：只有草稿与进入编辑时的整组原始标签不相等才允许点“保存到 EAGLE”；脏状态写入 `hasUnsavedChanges`，界面显示“有未保存的更改”，窗口标题星号由 Unity 的 dirty 标记呈现（未实测）。
- **保存协议**：先记住本次目标 `desired` 与编辑基线 `previous`，`GET /api/item/info` 重读；若已删除则拒绝。若 `fresh.lastModified != baseline` **或** `!TagsEqual(fresh.tags, previous)`，则不写入，把最新标签载入草稿、更新本地条目并重建结果，提示重新编辑。通过才 `POST /api/item/update`，请求体仅 `id` 与完整目标 `tags` 数组，不含其他字段。接受后再 `GET /api/item/info`，仅当回读 `tags` 与 `desired` 相等才置成功状态、记录撤销、重置草稿并显示成功；回读不一致时也会载入回读结果并重建，但显示错误且不把本次保存记为撤销点。POST 已成功返回后若回读异常，与请求前失败用不同文案。
- **一次撤销，无 redo**：保存成功只记录最近一次的条目 ID、名称、保存前标签、确认回读的 `lastModified`；只在当前选中该条目时显示“撤销保存”。撤销先重读：已删除或 `fresh.lastModified != 保存后的值` 则载入最新（若仍存在）并清撤销；若最新标签等于保存前标签则无需写回，仅清撤销；否则 POST 保存前标签并再 GET，只有回读等于保存前标签才清撤销并提示恢复成功；回读不等则清撤销并提示未通过确认，异常时提示无法撤销并保留已记录的撤销信息。其他条目保存成功会覆盖该单一槽位。
- **脏切换与关窗**：编辑期间主导入和双击被禁用，右栏提示先保存或取消。点击其他条目或翻页先经 `TrySelectItem`：脏草稿弹“保存修改 / 取消 / 放弃并切换”；选保存则走同一异步保存并把目标条目作为保存后选中项，成功后跨页定位；取消留在原处；放弃才清草稿再切。关闭窗口依赖 Unity 的 `hasUnsavedChanges` 保存提示；覆写 `SaveChanges` 在编辑且脏时调用 `SaveTagDraftAsync(null, true)`，仅验证保存成功后 `base.SaveChanges(); Close()`；`DiscardChanges` 清草稿，取消留在窗口。
- 源码：[Window.cs:514-529](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L514-L529)、[Window.cs:1938-2077](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1938-L2077)、[Window.cs:2081-2182](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2081-L2182)、[Window.cs:2257-2460](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2257-L2460)、[Window.cs:2463-2544](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2463-L2544)、[Api.cs:97-125](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Api.cs#L97-L125)。

### 2.5 缩略图：后台并行、主线程上传与缓存

- **取图与占位**：网格 `DrawCell` 与右侧预览 `DrawDetails` 都在 Repaint 路径中调用 `DrawThumbnail → GetThumbnail(item)`。已失败直接返回 `null`；缓存命中直接返回；正加载或库路径缺失返回 `null`；否则先加入 `_thumbnailLoading`，复制条目 ID、库路径、`EagleItem`、已知路径和当前 epoch 到 `_thumbnailPending`，调用 `EagleImageDecoder.EnsureFreeImageLoaded()`，返回 `null` 让卡片先画扩展名占位。
- **后台批处理**：`EditorApplication.update` 挂接 `PumpThumbnailLoading`。若有待处理且批未运行，`StartThumbnailDecodeBatch` 复制并清空队列，`Task.Run(DecodeThumbnailBatch)`；内部 `Parallel.For` 的最大并行度为 `Max(2, Min(16, ProcessorCount))`。每个请求先检查 epoch，再在后台线程读路径：缓存路径失效则回退 `FindPreviewSourcePath`（优先 `*_thumbnail.*`，否则原图）；`File.ReadAllBytes` → `TryDecodeRgba(bytes, 512, …)`；产出 `ThumbnailDecodeOutcome` 入 `ConcurrentQueue`。
- **主线程上传与淘汰**：`PumpThumbnailLoading` 从并发队列取结果，过期 epoch 丢弃；移除 loading、写路径缓存；无路径/解码失败/建纹理失败记入失败集合并（仅首次）警告，不重试。成功时 `EagleImageDecoder.TryCreateTexture` 创建 RGBA32 `Texture2D`，命名为 `EagleThumbnail_<id>`、`HideFlags.HideAndDontSave`，存字典并加入 `_thumbnailOrder`；FIFO 超过 240 时淘汰最旧缩略图并顺带清同 ID 灰度图。灰度图单独字典/FIFO，上限 120，由主线程 `GetPixels32` 加权转灰后新建纹理；FIFO 淘汰时分别 `DestroyImmediate`。
- **解码器细节**：`EagleImageDecoder` 是 Unity Editor 内置 `FreeImage.dll` 的托管封装：`EnsureFreeImageLoaded` 仅在首次尝试从 `EditorApplication.applicationContentsPath` 的上一级或自身目录 `LoadLibrary`；`TryDecodeRgba` 固定 `byte[]`、`FreeImage_OpenMemory/LoadFromMemory`、检查源尺寸（`源宽×高 > 128×1024×1024` 拒绝）、超 512 时 `FreeImage_Rescale` 双线性、`FreeImage_ConvertTo32Bits`，按 pitch 拷到行紧密 RGBA 缓冲区（pitch == w×4 时直接复用该拷贝），`finally` 释放 DIB、内存与固定缓冲区句柄。`TryCreateTexture` 用 `new Texture2D(width, height, TextureFormat.RGBA32, false)`、`LoadRawTextureData`、`Apply(false, false)`。
- **缓存清理**：`ReloadCatalog` 成功时清 `_thumbnailPathCache` 与 `_thumbnailLoadFailures`；`OnDisable → ClearThumbnailCache` 递增 `_thumbnailCacheEpoch`、清空 `_thumbnailLoading`/`_thumbnailPending` 并销毁两类纹理，使迟到结果失效。纹理对象为 `HideAndDontSave`，代码未见写磁盘缓存。
- 源码：[Window.cs:160-171](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L160-L171)、[Window.cs:1685-1717](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1685-L1717)、[Window.cs:2575-2852](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2575-L2852)、[Images.cs:15-280](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Images.cs#L15-L280)。

## 3. 源码可见风险（源审计，未在目标环境复现）

| 编号 | 源码位置与机制 | 影响或未验证点（均为静态推导） |
| --- | --- | --- |
| B02 目标可变 | `ApplySelected` 在 `await ImportAsync(...)` 后继续读当前 `_targetObjects`/`_materialPropertyName`，没有目标快照或版本校验；`_isApplying` 只挡重入。等待期间目标栏“取消目标”仍可点，Inspector 入口也可给 `GetWindow` 返回的同一窗口调用 `SetTarget`/`SetMaterialTarget`。[Window.cs:2854-2955](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2854-L2955) | 若 `await` 实际挂起且用户改目标，晚到结果按完成时的目标对象/属性分流：可能写入新目标 B，或取消后只选中资产；若新目标没有原属性路径，则可能抛错而不写。未在 Unity 复现。 |
| B03 撤销竞态 | 撤销 GET 后只以 `fresh.lastModified != expectedLastModified` 作为并发闸门；随后若 `TagsEqual(fresh.tags, previous)` 为真只清撤销，否则直接 POST `previous` 并用回读确认。它不要求当前回读标签等于“保存成功后的那组标签”。[Window.cs:2475-2518](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2463-L2535) | 若 EAGLE V1 标签更新不一定更新 `lastModified`（README 有此自述），其他写入者改成另一组标签后时间戳未变，撤销可能覆盖新标签。若仅无关字段改了时间戳，则即使标签仍是保存后的值也会拒绝撤销。真实 API 行为未测。 |
| B04 特性在 Editor | `EagleTextureAttribute`、Drawer、Window 全在 `Editor/`；基线无 asmdef、`Runtime/` 或独立 Annotations 程序集。[Attribute.cs:1-14](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Attribute.cs#L1-L14)、[基线 Editor 树](https://github.com/yedan1122/unity-eagle-texture-picker/tree/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor) | 运行时 `MonoBehaviour` 直接标注 `[EagleTexture]`（[README 示例:23-36](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/README.md#L23-L36) 是普通公开 MonoBehaviour，未加 `#if UNITY_EDITOR`）时，运行时程序集无法引用 Editor 程序集中的类型，存在编译或 Player 构建失败风险；也正是 T03 的 Annotations/Editor 分层所针对问题。未做 Unity 编译。 |
| B05 固定预览复用缩略图 | 右侧预览是 150px 高的 `DrawThumbnail(previewRect, item)`，与网格共用 `GetThumbnail(id)` 缓存；解码最长边 512px，且源选择始终 `*_thumbnail.*` 优先，没有独立原图/大图预览分支或分辨率选择。[Window.cs:1685-1717](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1685-L1717)、[Window.cs:1870-1876](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1870-L1876)、[Window.cs:2708-2736](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2708-L2736) | “大预览”受 EAGLE 缩略图源及 512px 上限约束，细节/放大检查能力有限；灰度也从该缩略图派生。视觉清晰度、内存占用或性能影响均未实测。 |
| B06 分页与键盘受限 | `DrawPager` 只有上一页/下一页按钮及页码文本，无首页/末页/跳页；卡片和分类行命中由 `MouseDown` 驱动；自定义键盘处理只见搜索框/标签输入回车及普通输入框编辑，无网格方向键/Enter/翻页快捷键。[Window.cs:1790-1848](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1790-L1848)、[Window.cs:1189-1196](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1189-L1196)、[Window.cs:1645-1664](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1645-L1664) | 无显式键盘网格导航与直接跳页，大结果集的效率和可访问性受限；按钮是否仍能通过 IMGUI 自带焦点键触发未验证，未做键盘/无障碍实测。 |
| B07 全量同步与无截断处理 | `CatalogLimit = 100000`，只发一次 `GET /api/item/list?limit=100000&offset=0`；返回 `data` 为 null 或长度为 0 即抛“空列表”，未检查返回数是否碰到上限、无 offset 续页或截断标记。两个 GET 后 `ConfigureAwait(true)` 回主线程，`EagleJson` 整包解析；每次搜索/格式/排序在 `RebuildResults` 主线程全扫可导入条目、累计 facet、排序。刷新无取消令牌。[Api.cs:17-67](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Api.cs#L17-L67)、[Window.cs:724-777](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L724-L777) | 活动条目超过上限或服务端截断时可能静默少项；真正空库被显示成错误。全量解析/筛选/排序可能带来主线程卡顿，HTTP 90 秒超时影响未测；真实活动库规模本轮不可知。 |
| B08 FreeImage 未隔离 | `EagleImageDecoder` 直接 `DllImport("FreeImage")` 并 P/Invoke `kernel32.LoadLibrary`，Window 的后台解码与主线程上传流程直接调用该静态类；无接口、适配器、注入点，P/Invoke 也与 `Texture2D` 上传耦合在同一层。[Images.cs:17-55](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Images.cs#L17-L55)、[Window.cs:2607-2650](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2607-L2650) | 依赖 Windows/Unity Editor 随附 DLL 的导出、位数和装载位置；纯 .NET/桩测试无法覆盖真实原生解码，托管异常处理也不能兜住原生崩溃。仅源码风险，本轮未加载 FreeImage 或复现崩溃。 |

## 4. 旧契约登记表

| 契约 | v0.5.0 旧行为（迁移时应保留或显式修订） | 固定源码锚点 |
| --- | --- | --- |
| C01 三入口 | `[EagleTexture]` 字段按钮、Inspector 顶部 `EAGLE 贴图`、`Tools > EAGLE > 纹理选择器` 独立窗；Material 与普通序列化字段走不同目标参数。 | [AttributeDrawer.cs:33-45](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.AttributeDrawer.cs#L33-L45)、[InspectorEntry.cs:140-228](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.InspectorEntry.cs#L140-L228)、[Window.cs:190-274](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L190-L274) |
| C02 目标与独立模式 | 有目标时主按钮写回；取消目标或独立窗只导入并选中资产，不写组件字段；等待导入时主按钮禁用且 `_isApplying` 防重入。 | [Window.cs:1092-1127](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1092-L1127)、[Window.cs:2854-2955](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2854-L2955) |
| C03 导入命名与复用 | 默认 `Assets/EagleImports/<name>__<id>.<ext>`；同 ID 已导入且可加载的纹理直接复用，不覆盖；扩展名白名单及 `EditorPrefs` 目录校验。 | [Import.cs:124-244](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Import.cs#L124-L244)、[Import.cs:265-325](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Import.cs#L265-L325) |
| C04 Undo 意图 | 材质路径对每个 Material 注册完整对象 Undo 后 `SetTexture/SetDirty`；普通路径对目标数组注册 Undo 后写 `SerializedProperty` 并 `ApplyModifiedProperties`。真实一次撤销待 Unity 验证。 | [Window.cs:2908-2955](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2908-L2955) |
| C05 目录读取与刷新 | 默认 `http://127.0.0.1:41595`，`EagleTexturePicker.Endpoint` 可覆盖；`/api/library/info` + 单次 `/api/item/list`；`EagleCatalog` 丢弃删除项/null ID/重复 ID、规范化扩展名；会话内共享快照，显式刷新。 | [Api.cs:17-67](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Api.cs#L17-L67)、[Catalog.cs:35-64](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Catalog.cs#L35-L64) |
| C06 搜索/范围/排序 | 分类为子树范围，可面包屑上溯或“全部文件夹”；搜索匹配名称、ID、备注、标签；格式仅可导入；普通重建回第 1 页、facet 同步过滤；每页 96 项。 | [Window.cs:724-840](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L724-L840)、[Window.cs:1288-1315](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L1288-L1315) |
| C07 标签写回 | 仅显式编辑当前单条目 `tags`；规范化草稿；保存前重读且时间戳或整组标签变化即拒写；回读一致才成功；只保留最近一次保存的单级撤销，无 redo、批量、改名或评分写入；脏切换/关窗有保护。 | [Window.cs:2081-2544](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2081-L2544)、[Api.cs:97-125](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Api.cs#L97-L125) |
| C08 视图偏好 | 颜色/透明/三档尺寸/两栏宽度为 view state，写 `EditorPrefs`，不改目标、选择结果或标签草稿；`重置视图` 恢复默认；偏好是本机非项目资产。 | [Window.cs:22-47](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L22-L47)、[Window.cs:332-413](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L332-L413) |
| C09 预览来源与缓存 | 缩略图优先 `*_thumbnail.*`、回退原图；最长边 512、RGBA32；后台并行解码、主线程建 `Texture2D`；缩略图 FIFO 240、灰度 120；灰度/透明只影响预览；不写磁盘缓存。 | [Images.cs:57-98](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Images.cs#L57-L98)、[Window.cs:2607-2852](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/Editor/EagleTexturePicker.Window.cs#L2607-L2852) |
| C10 已知边界 | 仅活动、可导入的纹理；不监听 Eagle 实时变化；不覆盖同 ID 已导入资产以刷新原图；无完整键盘导航、最近分类、Quick Open；缩略图只三档，不做连续缩放。 | [README.md:135-147](https://github.com/yedan1122/unity-eagle-texture-picker/blob/7c678f64580a63ad27fbe8d6b7deb28bc1d2f845/README.md#L135-L147) |

## 5. M0 与 T01–T03 退出条件核对

> 口径按主代理给定原文。T01–T03 是 v0.6 开发起点任务；本轮仅能留下源码审计、环境记录及（其他职责范围内的）纯规则/桩编译旁证，不等于真实 Unity/Eagle 验收。

| 阶段 | 退出条件 / 完成证据（原文口径） | 本轮实际证据 | 状态 |
| --- | --- | --- | --- |
| M0 | **能在目标 Unity 中验证三个入口与 Undo** | 只完成环境核查与固定提交源码审计；未发现 Unity，未运行三个入口，未做真实 Undo。 | **未满足（环境阻塞；不计通过）** |
| T01 | **环境表和完整旧流程记录** | 本文第 1 节环境表、第 2 节旧流程逐文件审阅、第 3 节静态风险、第 4 节契约登记。证据为源码/环境，不是运行时验收。 | **文档证据已交付** |
| T02 | **可重复步骤及前后状态**（等待中切目标、标签撤销竞态） | 仅静态定位 B02/B03，并在 5.1 给出待执行的隔离复现方案；没有 Unity/Eagle 或桩运行所得的前后状态，不把步骤当作竞态复现结果。 | **未完成（缺真实前后状态；需环境/受控夹具）** |
| T03 | **普通 MonoBehaviour 编译、Player 构建**（Annotations/Editor 程序集、两种安装） | 未运行 Unity 编译或 Player 构建；基线特性在 Editor、无程序集拆分。dotnet / MSBuild / csc 桩编译不等于 Unity 的程序集解析，也不覆盖两种安装方式。 | **未满足（环境阻塞）** |

### 5.1 T02 待执行复现实验（以下是计划，不是结果）

1. **等待中切目标（B02）**
   - 准备：在隔离 Unity 工程副本创建对象或材质 A、B（各含可写的纹理字段并记录原引用），选择一条可导入素材 X；为防止等待窗过短，可在副本使用测试夹具，或令本地原图不存在以触发 `ImportAsync` 内 `/api/item/thumbnail` 的异步回退，确认 `_isApplying` 状态下界面确实重绘。
   - 步骤：从 A 的字段/Inspector 入口打开窗口并开始导入 X；等待期间确认主按钮显示“导入中…”和目标栏是否可操作；若可操作，将同一窗口目标切换到 B，另一次运行则点“取消目标”。
   - 记录字段：完成前后 A、B 纹理引用/资产路径、`Selection.activeObject`、状态提示/错误日志、Undo 作用对象；另记录开始时刻与完成时刻。**成功标准（预期安全行为）**：结果只作用于发起时的 A，或过期操作被拒绝并给出可恢复提示。**静态待证实预测**：若晚到续体读到的是 B/空目标，则会写 B 或只选中资产。**当前无实测前后状态。**
2. **标签撤销竞态（B03）**
   - 准备：仅在获授权的专用 Eagle 测试条目上保存原始 `tags=T0` 与 `lastModified=L0`，并记录完整原始状态；经选择窗保存为 `T1`，回读确认并记下保存后的 `lastModified=L1`。
   - 步骤：在保存后、点击“撤销保存”前，由另一受控写入者把标签改为与 `T1/T0` 都不同的 `T2`，观察并记录其 `lastModified=L2`。若 `L2 == L1`，点击“撤销保存”；若真实 V1 总会推进时间戳，则真实环境只能记录“时间戳变化→撤销拒绝”，算法缺陷只能另用隔离适配器替身在受控测试中验证，不能冒充真实 Eagle 结果。
   - 记录字段：每次 `GET /api/item/info` 的 `tags`、`lastModified`，每次 `POST /api/item/update` 的 payload 及响应，撤销前后的库中标签、界面状态与错误提示。**成功标准（预期安全行为）**：检测到标签已被第三方改为 `T2` 时拒绝撤销并载入 `T2`。**静态待证实预测**：若 `L2 == L1`，撤销仅凭时间戳相等继续，发出旧标签 `T0` 并覆盖 `T2`。**当前无实测前后状态，未触碰真实库。**
   - 收尾：无论成功或失败，都按第 6 节把测试条目的完整标签恢复为 `T0` 并回读核对。

## 6. 隔离与恢复约定（环境获准后）

1. **先决条件**：须有可用且许可正常的 Unity 编辑器、获授权的 Eagle 及隔离测试对象；未获准前不启动 Eagle、不操作桌面授权、不写活动库。当前会话未满足任何一项，停留在只读文档阶段。
2. **工程隔离**：复制仓库/Unity 工程到一次性测试目录，记录副本路径、基线提交、副本工程状态与所用编辑器版本/许可。绝不使用 `V:\UnityProject` 或用户正式工程；临时脚本、材质、纹理、导入产物和构建产物只留副本，不提交、不回写源工程。
3. **基线留证**：先在副本以获准的 Unity 真实窗口保存“改版前”截图（默认窗口、三个入口、目标/独立状态、标签未修改态）并记录对应提交与操作；README 旧截图不能充当本轮新证据。截图和前后状态保存在独立验收记录中，不混入产品依赖。
4. **Eagle 最小写入**：先只读 GET；写测试只在独立测试库副本，或用户确认的专用一次性测试条目上进行。操作前保存条目 ID、名称、完整原始 `tags` 数组、`lastModified` 与截图；不要用重要素材首次试写，不修改原图、缩略图、名称、所属文件夹、备注或评分。
5. **恢复与核验**：每步结束用获准的写回路径恢复原始完整标签（清理临时标签/条目），重新 GET 确认所有标签与保存的原始数组一致，记录恢复后的 `lastModified` 与截图。中途失败立即停止后续写入并保留现场；同一时刻只安排一个写入者，避免测试脚本互相制造竞态。
6. **Undo 与目标恢复**：导入/应用测试前记录目标对象各字段原引用；验证真实 Ctrl+Z 后记录恢复值，再手工把临时目标还原或删除副本内测试对象。不要在正式工程里按 Ctrl+Z“试一下”。
7. **验收入口与清理**：在获准的副本分别验证 `[EagleTexture]` 字段按钮、Inspector 顶部入口、独立菜单和真实鼠标/键盘操作，记录导入文件、字段前后值、Undo；T03 用普通 `MonoBehaviour` 按交付方案规定的两种安装方式（项目内脚本/包目录安装与本地 UPM 包），分别做 Unity 编译与 Player 构建并收集 warning/error、产物和日志。任一许可、授权或专用测试条目不可得时保持阻塞，不以 dotnet 结果替代。

## 7. 证据分级与结论

- **实际运行证据（Unity/Eagle）：本轮为零。**
  - 没有启动 Unity/Eagle，没有真实窗口截图、按钮点击、Undo、编译/Player 构建、API 成功响应、标签写入或性能采样。
  - 因此不宣称任何实机功能、性能、兼容性通过。
- **环境与工具事实：仅有旁证价值。**
  - 仓库/分支/版本来自只读 git 检查；本机无 Unity、Eagle 未运行且 API 拒绝连接、桌面授权超时、.NET SDK 8.0.428/BuildTools 可用来自主代理核查并据实记录。
  - 工具存在只说明可做离线规则测试/桩编译，不说明 Unity 或 Eagle 行为。
- **静态源码证据：覆盖固定基线的结构与控制流。**
  - 对 `7c678f6…` 的 10 个 Editor 源文件全量审阅，可确认旧流程的控制流、数据形状与外部调用。
  - B02–B08 是代码路径推导的风险或限制，不是已复现缺陷、竞态证明或基准测试结论。
- **历史材料：不充当本轮证据。**
  - README 中旧环境的验收、0 warning、缩略图 284.4→80.6ms 等数字属于 v0.5.0 历史自述，本轮既未复现也不据此给 v0.6 目标背书；计划中的 UI/性能目标一律保持“未测”。
- **结论**：M0 因目标 Unity 与真实 Eagle 均不可用而阻塞，三入口、真实 Undo、Player 构建均未验收；当前仅交付 T01 基线/旧流程文档与 T02 待执行的可重复方案，T03 无本轮验收证据。解除阻塞后再按第 6 节在副本和专用测试条目上取得真实前后状态、截图与恢复证据。
