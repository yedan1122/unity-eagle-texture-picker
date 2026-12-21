# Eagle Texture Bridge

[![Eagle Texture Bridge 演示：从 Eagle 素材库试贴 5 张贴图，只将选中的 2 张导入 Unity](https://github.com/yedan1122/unity-eagle-texture-picker/releases/download/v0.6.1/Flux-preview.webp)](https://github.com/yedan1122/unity-eagle-texture-picker/releases/download/v0.6.1/Eagle-Texture-Bridge-Flux.mp4)

[下载完整演示视频 · 35 秒 · 1080p · 中英字幕与配乐](https://github.com/yedan1122/unity-eagle-texture-picker/releases/download/v0.6.1/Eagle-Texture-Bridge-Flux.mp4)

**在 Unity 中直接浏览 EAGLE 贴图，实时预览场景效果，确认后再导入并应用。**

面向 Unity 美术、特效师和技术美术（TA）的 EAGLE 贴图选用工具。

无需在 EAGLE 和 Unity 之间反复导出、导入和手动替换贴图。在 Unity 编辑器内即可浏览本机 EAGLE 素材库、查看贴图效果，并把选中的贴图应用到当前材质。

当前版本：**v0.6.1**（Windows） · [下载安装包](../../releases/download/v0.6.1/EagleTextureBridge-0.6.1.tgz) · [发行说明](../../releases/tag/v0.6.1) · [开始使用](#开始使用)

## 主要功能

- **浏览与筛选**：浏览本机 EAGLE 素材库，支持关键词搜索、分类筛选、格式筛选和排序。
- **贴图预览**：缩略图大小可调，支持大图预览，以及 RGB、R、G、B、Alpha 和明度通道查看。
- **场景实时预览**：选中贴图后，可在支持的模型、粒子等场景对象上实时查看更换贴图后的效果；预览期间不会改写工程中的材质。
- **材质贴图选择**：从材质 Inspector 的 E 图标进入，在右侧的「纹理通道」列表中选择要更换的贴图槽位，例如「基础贴图」。
- **导入并应用**：确认效果后，贴图会导入当前 Unity 工程，并赋给选中的材质贴图槽位或组件贴图属性。
- **撤销与标签编辑**：应用后可用 Unity 的 Undo 恢复原来的贴图设置；也可在窗口内编辑当前 EAGLE 素材的标签。

## 适用环境

| 项目 | 要求 |
| --- | --- |
| 系统 | Windows |
| Unity | **2022.3.62f2c1** 或 **2023.1.20f1c1**（已验证） |
| EAGLE | 本机 EAGLE 桌面版已启动，并已打开素材库 |

> 不支持 macOS。实时预览的适用范围取决于当前对象使用的 Renderer 和 Shader；不支持实时预览的对象仍可正常预览、导入并应用。

## 安装

**下载**：[EagleTextureBridge-0.6.1.tgz](../../releases/download/v0.6.1/EagleTextureBridge-0.6.1.tgz)（约 380 KB）· [SHA256SUMS.txt](../../releases/download/v0.6.1/SHA256SUMS.txt)

SHA-256：`5dd18e5ae01b8239ec1937e9121070e4556086c9e0073d797527ea693cc48d2b`

下载后按下面步骤安装：

1. 打开 Unity 的 **Window → Package Manager**。
2. 点击左上角 **+** → **Install package from tarball…**。
3. 选择下载的 `EagleTextureBridge-0.6.1.tgz`，等待导入和编译完成。
4. 选中需要更换贴图的 Material，点击 Inspector 标题区域的 **E 图标**；也可以通过菜单 **Eagle → 纹理选择器** 打开独立浏览窗口。

## 开始使用

1. **打开窗口**：选中一个 Material，点击 Inspector 标题区域的 E 图标；也可以从菜单 `Eagle → 纹理选择器` 独立打开。
2. **选择贴图槽位**：在窗口右侧的「纹理通道」列表中选择要更换的贴图槽位，例如「基础贴图」。
3. **浏览并选择贴图**：通过搜索、分类或格式筛选查找素材。单击缩略图查看预览；按 `Space` 打开或关闭大图预览。
4. **预览场景效果**：选中贴图后，在支持的模型、粒子等场景对象上实时查看更换贴图后的效果。预览不会改写工程中的材质。
5. **导入并应用**：确认效果后，点击「导入并应用」。贴图会导入当前 Unity 工程，并赋给选中的贴图槽位或组件贴图属性。之后可用 `Ctrl+Z` 撤销本次贴图赋值。

独立窗口的「导入并选中」只导入并选中贴图，不会修改任何材质或组件的贴图属性。

### 常用快捷键

| 操作 | 作用 |
| --- | --- |
| 单击缩略图 | 选中贴图；绑定到受支持的对象时同步实时预览 |
| 双击缩略图，或选中后按 `Enter` | 执行当前主动作（材质入口为「导入并应用」，独立窗口为「导入并选中」） |
| `Space` | 打开 / 关闭大图预览 |
| `Ctrl/Cmd + F` | 聚焦搜索框 |
| `Ctrl/Cmd + R` | 刷新 EAGLE 素材库 |
| `Esc` | 关闭大图预览或弹出面板 |
| `Ctrl/Cmd + Z` | 撤销 Unity 中最近一次贴图赋值 |

## 注意事项

- 默认导入位置为 `Assets/EagleImports`。导入设置沿用当前 Unity 工程的 Texture Importer 设置；尺寸不是 2 的幂的贴图（例如 300×300）可能被 Unity 自动缩放。
- Unity Undo 撤销的是贴图赋值，不会自动删除已经导入工程的图片，也不会撤销 EAGLE 标签修改。
- PSD / TIFF 的预览使用合成图，不包含原始图层；HDR / EXR 暂不保证完整浮点精度与色彩管理一致性。
- EAGLE 标签按单条素材保存，修改使用独立的「撤销上次保存」操作。
- 插件通过本机 EAGLE 服务访问素材，不连接云端服务。

## 技术资料

以下资料包含工程实现、验收细节和历史记录，面向开发者与验收同事：

- [v0.6.0 验收记录](Documentation~/acceptance/v0.6.0-acceptance.md)
- [v0.6.0 发行说明](Documentation~/releases/v0.6.0.md)
- [v0.6.0 安装包验收](Documentation~/acceptance/v0.6.0-tarball-release.md)
- [v0.6.1 发行说明](Documentation~/releases/v0.6.1.md)
- [v0.6.1 安装包验收](Documentation~/acceptance/v0.6.1-tarball-release.md)
- [更新提醒与关于帮助实现记录（未发版）](Documentation~/development/update-help-implementation.md)
- [Unity 2022.3 GUI 主流程验收](Documentation~/acceptance/v0.6.0-2022.3-gui-main-flow.md)
- [Line-Rebuild-01 图标替换记录](Documentation~/acceptance/v0.6.0-line-rebuild-01-icons.md)
- [Line-Rebuild-02 图标补充记录](Documentation~/acceptance/v0.6.0-line-rebuild-02-icons.md)
- [图标请求表（已补齐）](Documentation~/development/missing-icons-request.md)
- [安装、迁移与回退（开发者）](Documentation~/installation-and-migration.md)
- [变更日志](CHANGELOG.md)

## 图标与许可

项目自有源代码采用 [MIT License](LICENSE)。界面图标来自 AI Canvas Line 与项目自绘；AI Canvas Line 图标不适用 MIT，其署名与使用要求见 [Third Party Notices](<Third Party Notices.md>)，不得把图标单独拆出作为图标集再分发。
