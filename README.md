# Eagle Texture Bridge

**在 Unity 里直接挑 EAGLE 纹理：先试贴，满意后再导入应用。**

面向 Unity 美术、特效与 TA 的纹理选择工具。不用先把图片从 EAGLE 导出来再拖进工程——在一个窗口里就能找图、看效果，并应用到当前材质。

当前版本：**v0.6.0**（Windows） · [下载安装包](../../releases/download/v0.6.0/EagleTextureBridge-0.6.0.tgz) · [发行说明](../../releases/tag/v0.6.0) · [开始使用](#开始使用)

## 它能做什么

- **直接找**：浏览本机 EAGLE 素材库，按名称、分类或格式筛选，支持关键词搜索和排序。
- **先看再选**：缩略图、可调图墙、大预览，以及 RGB、Alpha 等通道查看。
- **先试贴**：选中纹理后，可在支持的材质与粒子对象上先看换图效果；还没确认前，不会修改工程里的材质。
- **正式应用**：满意后把纹理导入当前 Unity 工程，并写入选中的材质通道或纹理字段。
- **能撤回**：应用后可用 Unity 的 Undo 恢复原来的贴图引用。
- **改标签**：在同一个窗口里编辑当前 EAGLE 素材的标签。

## 适用环境

| 项目 | 要求 |
| --- | --- |
| 系统 | Windows |
| Unity | **2022.3.62f2c1** 或 **2023.1.20f1c1**（已验证） |
| EAGLE | 本机 EAGLE 桌面版已启动，并已打开素材库 |

> 不支持 macOS。试贴效果取决于当前对象使用的 Renderer 和 Shader；不支持试贴的对象仍可正常预览、导入和应用。

## 安装

**下载**：[EagleTextureBridge-0.6.0.tgz](../../releases/download/v0.6.0/EagleTextureBridge-0.6.0.tgz)（约 300 KB）· [SHA256SUMS.txt](../../releases/download/v0.6.0/SHA256SUMS.txt)

SHA-256：`8a5eeb16bafff18b7cce93b77a45f24dec54af73b3799598aa8931ea5112afd5`

下载后按下面步骤安装：

1. 打开 Unity 的 **Window → Package Manager**。
2. 点击左上角 **+** → **Install package from tarball…**。
3. 选择下载的 `EagleTextureBridge-0.6.0.tgz`，等待导入和编译完成。
4. 选中带贴图的 Material，点击 Inspector 标题区域的 **E 图标**；也可以从菜单 **Eagle → 纹理选择器** 打开独立浏览窗口。

## 开始使用

1. **选择目标**：从 Material 的 Inspector E 图标进入，或从菜单打开独立窗口，只浏览素材。
2. **选择通道**：在右侧纹理通道列表里点选要替换的贴图槽，例如「基础贴图」。
3. **找一张图**：搜索或按分类、格式筛选，点击缩略图查看预览；按 `Space` 可以开关大预览。
4. **先试贴**：在场景里查看换图后的效果。
5. **导入并应用**：点击「导入并应用」，看到完成提示即写入当前材质。之后可用 `Ctrl+Z` 撤销。

独立窗口的「导入并选中」只导入素材，不会修改任何材质或组件字段。

### 常用按键

| 操作 | 作用 |
| --- | --- |
| 单击纹理 | 选中并查看详情 / 预览 |
| 双击纹理，或选中后按 `Enter` | 执行主操作：导入并应用 |
| `Space` | 打开 / 关闭大预览 |
| `Ctrl/Cmd + F` | 搜索 |
| `Ctrl/Cmd + R` | 刷新素材库 |
| `Esc` | 关闭预览、抽屉，或返回图墙 |
| `Ctrl/Cmd + Z` | 撤销材质或字段的贴图引用修改 |

## 需要知道的事

- 导入的图片默认保存在 `Assets/EagleImports`，导入设置沿用当前 Unity 工程的 Texture Importer 设置；非 2 的幂图片可能被 Unity 自动缩放。
- Unity Undo 只撤销材质或组件字段的**贴图引用**，不会删除已导入的图片，也不会撤销 EAGLE 标签修改。
- PSD / TIFF 的预览是合成图，不包含图层；HDR / EXR 不保证完整浮点精度与色彩管理一致性。
- 标签编辑按单个素材保存，并使用独立的「撤销上次保存」。
- 插件只在本机工作，不连接云端服务。

## 技术资料

以下资料包含工程实现、验收细节和历史记录，面向开发者与验收同事：

- [v0.6.0 验收记录（历史与最终说明）](Documentation~/acceptance/v0.6.0-acceptance.md)
- [v0.6.0 发行说明](Documentation~/releases/v0.6.0.md)
- [v0.6.0 安装包验收](Documentation~/acceptance/v0.6.0-tarball-release.md)
- [Unity 2022.3 GUI 主流程验收](Documentation~/acceptance/v0.6.0-2022.3-gui-main-flow.md)
- [安装、迁移与回退（开发者）](Documentation~/installation-and-migration.md)
- [变更日志](CHANGELOG.md)

问题反馈：有仓库权限的同学请在 GitHub Issues 里附上 Unity 版本、EAGLE 版本和复现步骤。
