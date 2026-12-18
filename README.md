# EAGLE Texture Picker（Unity Editor）

在 Unity 纹理字段旁打开一个轻量选择窗，搜索、预览本地 EAGLE 素材库里的游戏纹理，并把选中原图导入 Unity 后赋给字段。也可对当前一个条目做显式的标签编辑并写回 EAGLE。

整个插件只在 Unity Editor 中运行，不进入运行时构建。搜索、预览、导入和字段赋值都不改 EAGLE 库；只有你在右栏主动点击“编辑标签”→“保存到 EAGLE”时，才会写回**当前单条目的标签**。

改版后的实际窗口（Unity 2022.3，窗口内容约 1138×702；图中是来自字段的目标模式）：

![改版后的 EAGLE 纹理选择器](Documents/redesign-window.png)

编辑单条目标签（下图是未保存草稿；标题栏的星号是 Unity 的未保存修改标记）：

![编辑单条目标签](Documents/tag-editor-draft.png)

可调预览、左右分栏与三级缩略图（默认显示颜色、启用透明显示；当前为 `中` = 126px）：

![可调预览与三级缩略图](Documents/view-options.png)

## 三种打开方式

### 1. 字段旁直接点 EAGLE

给任意 `Texture` / `Texture2D` 字段加 `[EagleTexture]`：

```csharp
using UnityEngine;
using Yedan.EagleTexturePicker;

public class ExampleEffect : MonoBehaviour
{
    [EagleTexture]
    public Texture2D mainTexture;
}
```

Inspector 中该字段右边会出现 `EAGLE` 按钮，点击后打开选择窗；选择纹理后会自动写回该字段，并保留 Unity 的 Undo。

### 2. Inspector 顶部的通用入口

选中 `Material`、`MonoBehaviour` 或其他带纹理字段的组件、`ScriptableObject` 后，Inspector 顶部会出现 **EAGLE 贴图**。

点击它会列出当前对象可替换的纹理字段：

- `Material` 列出 Shader 的贴图属性（例如 `_MainTex`、`_NoiseTex`）。
- 其他组件 / `ScriptableObject` 列出它的 `Texture`、`Texture2D` 对象引用字段。

再从菜单里选要替换的字段，打开选择窗。

### 3. 独立窗口

菜单 `Tools > EAGLE > 纹理选择器`。适合先浏览素材：双击缩略图只导入并选中，不修改任何组件字段。

## 选择窗用法

- **布局**：顶部为当前目标字段卡片；单行工具栏是搜索、格式、排序和刷新；“预览”行提供显示颜色、启用透明显示和三档缩略图；左侧是常驻分类树，中间是缩略图网格，右侧是已选详情与主按钮；左右栏有可拖拽分隔条；分页居中放在网格下方。底栏显示库名、条目数、上次刷新时间和“导入不修改 EAGLE 库”的说明。
- **分类**：左侧显示 EAGLE 的完整三层分类树（当前库 43 个节点）。点分类名称选择它的整棵子树；点 `▸ / ▾` 展开或折叠子类。每行右侧数量 = 当前搜索词与格式过滤下，该分类能给出的可导入数量。默认选中并展开 `特效纹理素材`。
- **搜索范围**：网格上方始终显示 `搜索范围` 面包屑（例如 `全部文件夹 › 特效纹理素材 › 序列帧 › 水与流体`）；可点任意一层或 `全部文件夹` 直接切换范围。
- **搜索**：匹配名称、EAGLE 条目 ID、标签、备注；输入即搜，回车立即搜索。
- **格式**：只列 Unity 可导入的纹理格式，默认“全部可导入”。
- **排序**：相关度/最新、名称、最近修改、分辨率、文件大小。
- **选择**：单击查看右侧详情，双击直接导入；选中卡片显示蓝底、蓝边和 `已选`。也可选中后点右侧固定栏的“导入并应用 / 导入并选中”。
- **分页**：每页 96 项；网格正下方居中显示上一页 / 当前页 / 下一页。
- **刷新**：读取完素材目录后本 Editor 会话内复用该份快照；在 EAGLE 中增删素材后点“刷新”。
- **缩略图**：优先读 EAGLE 的 `*_thumbnail.*`；EAGLE 没有生成缩略图的素材（很多 PNG/JPG）会回退读原图，并把预览缩至最长边 512 像素。

## 预览与视图大小

这些是 view state，只改变“怎么看”：不改选中纹理、搜索词或结果、标签草稿或未保存星号，也不调用 EAGLE 写回。设置保存在本机 `EditorPrefs` 的 `EagleTexturePicker.View.*`，关闭重开后保持；点 `重置视图` 恢复默认。

- **显示颜色**：开 = 原始 RGB 颜色；关 = 灰度亮度预览（保留 alpha）。默认开。
- **启用透明显示**：开 = 按 alpha 叠加，透明处显示棋盘格；关 = 忽略 alpha，按不透明原色显示。默认开。两个开关同时作用于中间缩略图和右侧大预览，只影响预览，不改 Unity 的纹理导入设置。
- **缩略图**：`小` = 96px、`中` = 126px、`大` = 168px，默认 `中`。1138 宽、默认分栏时约为 4 / 3 / 2 列；其他宽度继续按可用宽度自动算列数。每页固定 96 项，结果总数与页数不变；列数变化时会把当前选中的卡片滚回视野（滚动锚定）。
- **左右栏宽度**：拖动左右两条分隔条可调整，左栏 168–340px、右栏 224–380px；双击分隔条恢复该侧默认宽度（214 / 286）。窗口变窄时会按余量收缩，尽量给中间网格保留至少 320px。
- **工具栏与分页**：`搜索 / 格式 / 排序` 标签与各自控件在同一行，不再占一行标题；上一页、页码、下一页共用 24px 行高与垂直中线，两个按钮同为 88px 宽。

## 缩略图加载性能

v0.5.0 起，新出现的缩略图不再在 `OnGUI` 里同步解码：主线程只负责提交请求、把完成的 RGBA 像素上传成 `Texture2D` 并重绘；文件查找、读取与 FreeImage 解码最多 16 路并行在后台执行，结果通过 `EditorApplication.update` 分批交回主线程。解码期间卡片先显示原有的格式占位，完成后自动替换；主线程不会在一次重绘里连续等待全部 96 张。仍使用同样的 EAGLE 缩略图/原图来源、512px 最长边与 RGBA 像素，不改画质、不写磁盘缓存、不改变持久缓存上限 240；32 位紧密排布的像素缓冲区直接复用，不再为同一份 RGBA 二次分配和拷贝。

1138×702、默认分栏、`特效纹理素材` 第 1 页同一组 96 条素材：清空插件缩略图缓存后从 `Repaint` 到 96 张 `Texture2D` 全部就绪，文件系统热态，同一 Unity 2022.3.62f2c1 进程，两批交替顺序各 5 个样本，合计每版 10 个样本：

| 版本 | 全部 96 张中位数 | 第一张可用中位数 |
| --- | ---: | ---: |
| v0.4.0（同步解码） | 284.4 ms（279.8–294.8） | 284.4 ms |
| v0.5.0（后台并行） | 80.6 ms（73.2–89.9） | 44.1 ms（23.4–53.5） |

全部 96 张的中位耗时降低 71.7%，约 3.53 倍（两批的 96 张降幅分别为 70.6% 和 71.8%）；第一张提前到 44.1ms。两版的 96 张 `Texture2D` 宽高与原始像素哈希逐张一致，结果总数仍是 37,161。翻到下一页后该页 96 张全部就绪 217.0ms；加载中清掉缓存再重画能恢复（133.9ms）；解码途中关窗再打开没有异常或残留 pending。

资源代价：后台解码会暂存解码后的 RGBA 像素供主线程上传；这个 96 张样本的原始 RGBA 合计约 43.6 MiB，是瞬时缓冲上界。上传完成后释放，不写入磁盘，不改变持久缓存上限。

## 编辑标签（写回 EAGLE）

标签编辑是**单条目、显式保存、可撤回一次**的最小写回，不碰原图、缩略图或 Unity 导入副本。

1. 选中一条素材，在右栏“标签”处点 **编辑标签**。进入编辑时会先 `GET /api/item/info?id=…` 重读该条目的最新标签，草稿以最新值为准；如果列表快照落后，会提示已载入最新值。
2. 列表里点 `移除`；在输入框里一次输一个标签，回车或点 `添加`。首尾空白会去掉、空标签忽略，并按不区分大小写去重。出现“有未保存的更改”后，窗口标题栏还会出现 Unity 的未保存星号。
3. 点 **保存到 EAGLE**：先重读最新条目。如果自进入编辑后 `lastModified` 或整组 `tags` 变了，就**不写入**，把最新标签重新载入草稿并提示你重新编辑；否则 `POST /api/item/update` 只提交 `id` + 这组完整标签数组。随后再次 `GET /api/item/info`，只有回读的 tags 与目标完全一致，才更新本地 `EagleItem`、搜索结果与计数，并显示“已保存标签到 EAGLE”。
4. 成功后右栏出现 **撤销保存**（一次）：它再次重读，并用同一条验证写回路径恢复保存前的那组标签；如果期间标签又被改过，就拒绝撤销并载入最新值。只保留最近一次成功保存的撤销，没有 redo。
5. 有未保存修改时切换条目 / 翻页，会先问“保存修改 / 取消 / 放弃并切换”。标签编辑期间，主“导入并应用 / 导入并选中”与双击导入暂时禁用。关闭窗口会走 Unity 的 `hasUnsavedChanges` 提示：保存会走同一套验证写回后关窗，丢弃会清掉草稿，取消则留在窗口。
6. 写回的对象**只有 `tags`**，不提供名称、所属文件夹、备注、评分或删除的编辑。

## 纹理的导入方式

默认把 EAGLE 的原图复制到：

```text
Assets/EagleImports/<原名称>__<EAGLE条目ID>.<扩展名>
```

文件名包含 EAGLE 条目 ID，因此同一素材再次选择时会复用已导入的资产，不会反复复制。不同 EAGLE 条目不会因同名而冲突。

修改导入目录：

- 在右侧已选详情栏底部点击“导入位置：…”链接；或
- 菜单 `Tools > EAGLE > 设置导入目录…`。

目录必须位于当前 Unity 项目的 `Assets/` 下。设置保存在本机的 UnityEngine `EditorPrefs` 键 `EagleTexturePicker.ImportFolder` 中。

导入使用 Unity 默认纹理导入设置（不会自动设置 sRGB、Normal Map、Alpha Is Transparency 等，按需在 Texture Importer 中调整）。PSD / TIFF 会被 Unity 展平；DDS 走 Unity 的 IHVImageFormatImporter。

## 数据来源与前置条件

- 需要 **EAGLE 正在运行，并且已经打开素材库**。
- 使用 Eagle 本地 Web API V1：`http://127.0.0.1:41595`。
  - `GET /api/library/info`：素材库路径与文件夹树；
  - `GET /api/item/list?limit=100000&offset=0`：一次读取当前活动条目；
  - `GET /api/item/thumbnail?id=<条目ID>`：仅在磁盘上找不到原图时作为原图路径回退。
  - `GET /api/item/info?id=<条目ID>`：进入编辑、保存前和保存后重读单条目的最新数据；
  - `POST /api/item/update`：只提交 `id` + `tags`，不发送 annotation、url、star 等字段。
- 本机 Eagle 4.0.0（build 20250627）没有 V2 API，因此插件按 V1 接口实现；当前库活动条目约 4.4 万条，读取接口实测约 4 秒。
- 素材和缩略图路径读自 Eagle 库目录 `images/<条目ID>.info/`。缩略图优先读其中的 `*_thumbnail.*`；部分条目的 metadata 标记 `noThumbnail: true`，此时回退读原图。
- 预览解码使用 Unity 2022.3 Windows Editor 自带的 `FreeImage.dll`（与 Unity 的纹理导入器相同）：EAGLE 的 `*_thumbnail.png` 实际多为 WebP 内容，另外还有 BMP、CMYK JPG 等 `Texture2D.LoadImage` 不能直接读取的原图。本机实测这三种格式均可解码。
- API 地址可用 `EditorPrefs` 的 `EagleTexturePicker.Endpoint` 覆盖；默认 `http://127.0.0.1:41595`。

## 当前限制

- 不能给 Unity 原生“Select Texture”弹窗无条件加一个标签页。字段旁按钮只对加了 `[EagleTexture]` 的字段生效；已有组件 / 材质使用 Inspector 顶部入口，或独立窗口。
- 不会覆盖已导入的同 ID 资产。如果 EAGLE 中替换了原图，需要先在 Unity Project 中删掉/移走对应的 EagleImports 文件，再重新选择。
- 不读取 EAGLE 回收站中的条目；只显示活动条目。
- 选择窗只加载一次快照，不会监听 EAGLE 的实时变化；需要时点“刷新”。
- 只有纹理图像（PNG/JPG/TGA/BMP/TIFF/PSD/EXR/HDR/DDS/GIF 等）；`.mov`、`.mp4`、`.tga` 序列帧打包工程等不是单张纹理的素材不会显示。
- 只导入每张原图本身，不会自动建立 EAGLE 的文件夹到 Unity 文件夹映射，也不会重命名 EAGLE 素材。
- 本版先实现“常驻分类树 + 计数 + 可见搜索范围”；尚未实现完整键盘导航、最近分类、Quick Open 和按分类记忆滚动位置。
- 标签写回只改当前单个条目的 `tags`。Eagle V1 文档的 `/api/item/update` 可改 `tags / annotation / url / star`，没有 item 的 `name` 或 `folders` 接口；本版没有接入其余可写字段。
- 并发保护依赖保存前重读和保存后回读：实测本机 EAGLE V1 的标签写回不一定会更新 `lastModified`，所以同时比较整组 `tags`。V1 没有条件写 / CAS，从最后一次重读到写入之间仍有极小的竞争窗口。
- 尚未实现批量标签编辑、redo、直接修改一个已有标签的文本（需移除后重新添加）或标签编辑的完整键盘导航。
- 缩略图只有三档，不做连续缩放；视图偏好是本机 `EditorPrefs`，不是项目资产，也不会随 EAGLE 库或项目一起同步。

## 安装

### 直接复制（最简单）

把 `unity-eagle-texture-picker/Editor` 里的全部 `.cs` 文件复制到：

```text
<UnityProject>/Assets/Editor/EagleTexturePicker/
```

或把整个 `unity-eagle-texture-picker` 目录放到 `Assets/Editor/` 下，Unity 会忽略里面的 README 和 package.json。

### 本地 UPM 包

把整个 `unity-eagle-texture-picker` 目录放到 `<UnityProject>/Packages/com.yedan.eagle-texture-picker/`，或在 `Packages/manifest.json` 里用 `file:` 路径指向该目录。`package.json` 最低版本声明为 Unity 2022.3。

## 验证状态

- 插件 C# 源码已针对 Unity 2022.3.62f2c1 的 UnityEngine / UnityEditor 程序集编译通过（0 error、0 warning）。
- **2026-12-18 布局改版已在 `D:\Ygame` 正式安装并完成真实 Unity 验收。** `EditorApplication.ExecuteMenuItem("Tools/EAGLE/纹理选择器")` 返回 true，窗口打开并读取 `aa` 库：43,124 条可导入素材，5 个顶层分类、43 个分类节点；默认选中 `特效纹理素材`，结果 37,161 条 = 该节点的 facet count；首屏 96 张缩略图，失败 0。
- 点选深层分类 `特效纹理素材 / 序列帧 / 水与流体` 后结果 342 条 = 该节点 facet count，且祖先节点被展开；在该范围内搜索 `Particle` 后结果为 8 条，facet count 同步变为 8；切回 `全部文件夹` 后结果 43,124 = facet total。全程捕获 warning/error 为 0。
- 通过 `OpenForMaterialProperty` 给临时 Standard 材质应用：`ApplySelected` 将临时选中项（`Untitled-1`，PSD）导入到临时 `…/Imports/Untitled-1__MGLN1FG2P2ZL4.psd`，`_MainTex` 写入成功，Undo 后 `_MainTex` 恢复为空，错误为 0。临时导入目录和测试材质随后删除，`EagleTexturePicker.ImportFolder` 恢复为 `Assets/@TextureLib`。
- **2026-12-18 18:00 标签写回也在 `D:\Ygame` 的真实 `Assembly-CSharp-Editor` 中验收。** 通过实际菜单打开窗口，对活动条目 `Particle_Liquid_Trail_01_Test`（`MGLN1FH1KHSAL`）执行：原 `tags = [Trail]` → 在窗口加临时标签并保存 → 实时 `/api/item/info` 回读含新标签 → 点“撤销保存”后回读恢复 `[Trail]`。写入成功后本地 `EagleItem` 立即含新标签；用刚添加的标签搜索得到 1 条、facet total = 1；Undo 后本地恢复 `Trail`。也在编辑期间模拟另一个写入者修改同一标签：窗口保存被拒绝，没有写入冲突草稿，并载入最新标签。
- `hasUnsavedChanges` 在加标签后为 true、取消后为 false；`SaveChanges` 钩子在脏状态触发同一验证写回并关闭窗口（回读有临时标签），验证结束后已恢复库中的 `tags`。测试全程捕获 warning/error 为 0；测试条目最终仍是 `Trail`、`lastModified` 仍为原值，没有残留含 `EAGLE_PICKER_` 的标签。实际关闭提示框上的按钮点击未自动化，调用的是 `SaveChanges` 方法路径。
- **2026-12-18 18:33 可调预览与密度也在 `D:\Ygame` 的真实 Unity 中验收。** 1138×702 内容区、默认分栏下：三档缩略图分别得到 4 / 3 / 2 列，缩略图 96 / 126 / 168px，卡片高 136 / 166 / 208px；每页 96 项、结果数和页码不变。第 3 页选中的卡片在三档切换后仍是同一 ID，滚动位置分别落到选中行 1726 / 5398px。`显示颜色` 关闭时生成 256×512 的灰度预览且所有像素 R=G=B；两个预览开关切换前后选中、页码、滚动位置和 `hasUnsavedChanges` 都不变。
- 左右栏设为 300 / 320px 后网格可用宽 474px、2 列；拉大到上限 340 / 380px 时中心仍不小于 320px。窗口缩到 960 宽时自动收成约 275 / 321px，中心可用宽 320px；列数变化后仍回到已选行（滚动 8698px）。将三档、两个开关和 260 / 300px 分栏写入偏好并关窗重开后，四项都恢复为设定值；`重置视图` 回到 214 / 286px、`中`、两个开关开。视图变化期间保留未保存的标签草稿（dirty 与 hasUnsavedChanges 仍为 true），取消后恢复 false。以上捕获 warning/error 为 0。
- **2026-12-18 18:47 缩略图加载优化（v0.5.0）在真实 Unity 中完成 A/B 与回归。** dotnet 构建 0 error、0 warning，`D:\Ygame` 的 `Assembly-CSharp-Editor.dll` 编译成功；同一个 96 张输入的像素哈希和尺寸全部与基线一致。后台并行后第 1 页全部 96 张中位 284.4 → 80.6ms（两批各 5 个样本），第一张 284.4 → 44.1ms；翻页 217.0ms、中断重建 133.9ms，关闭途中在飞的解码不会污染新窗口。上述 `eb-view-acceptance` 全部可调视图回归值（列数、滚动锚定、灰度、分栏、持久化、标签草稿）复测通过，捕获 warning/error 为 0。
- 之前在同一环境验证过：`[EagleTexture]` 的 Unity PropertyHandler 选中 `EagleTextureAttributeDrawer`，`Editor.finishedDefaultHeaderGUI` 已注册顶部 `DrawHeaderButton`，ScriptableObject 候选字段和 Material `_MainTex` 等属性可枚举；`OpenForProperty` → 导入 → 字段写入 → Undo 的完整路径通过，重复 `ImportAsync` 返回 `wasAlreadyImported = true` 且文件未重写。预览方面，实测 EAGLE 的 `*_thumbnail.png` 多为 WebP，另有 BMP、CMYK JPG、PNG 原图；使用 Unity 自带 `FreeImage.dll` 解码与缩放，像素朝向验证通过，缩略图为空时回退原图。
- **已知边界**：独立新建 Unity 2022 测试工程仍被本机许可拦住（`-createProject` 返回 140063，机器绑定不匹配 / 无效许可）；`EditorWindow.SendEvent` 的模拟点击未能触发 `GUI.Button`，因此“真实鼠标点击按钮/拖动分隔条”这一动作没有自动化证据；本轮直接调用了同一套 setter 并观察布局/滚动/偏好结果，另有实际窗口截图。本版尚未实现完整键盘导航、最近分类、Quick Open 和按分类记忆滚动位置。

### 首次打开后的检查清单

1. 打开 `Tools > EAGLE > 纹理选择器`，应看到左侧分类树、中间网格和右侧已选详情；底部显示“EAGLE 库 aa · 43,xxx 项”。默认选中 `特效纹理素材`，它的数字应等于“匹配 N 项”的总数。
2. 搜索一个已知文件名（如“火”），应出现结果，双击一项后 `Assets/EagleImports/` 中出现带条目 ID 的纹理文件，并选中为 `Texture2D`。
3. 在测试脚本里加一个 `[EagleTexture] public Texture2D test;`，点字段旁的 `EAGLE` 按钮，选一张图，确认字段被赋值且 Ctrl+Z 可撤销。
4. 选中一个 `Material`，点 Inspector 顶部 `EAGLE 贴图`，选择 `_MainTex` 等贴图属性，确认材质贴图槽被赋值。
5. 点击左侧 `序列帧` 的 `▸` 展开子类，再点 `水与流体`：网格与 `搜索范围` 面包屑都应切到该子类，计数应等于匹配总数；点 `全部文件夹` 可回到全部。
6. 选中一条测试素材，点右栏 `编辑标签`，加一个临时标签并点 `保存到 EAGLE`；在 EAGLE 中检查该条目标签已变。再点 `撤销保存`，标签应恢复。不要用重要素材做首次试写。
7. 修改草稿但不保存：标题栏应出现星号；切换条目或翻页应弹出保存／取消／放弃提示。关闭窗口应出现 Unity 的保存／丢弃／取消提示。
8. 在“预览”行切换 `显示颜色` / `启用透明显示`，再点 `小 / 中 / 大`：缩略图和右侧预览应变化，选中项、页码、搜索词与未保存星号不应变化。拖一下左右分隔条，再双击它应恢复默认；关窗重开后设置应保留。
