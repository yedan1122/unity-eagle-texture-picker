# Eagle v2.2 · 真实 TA_Work 实屏自检（2026-12-19 22:17）

## 构建身份

- `Q:\Unity3DWork\TA_Work\Library\ScriptAssemblies\Yedan.EagleTexturePicker.Editor.dll`：22:13:22、349696 bytes。
- 程序集标记含 `MaterialSlotPopup`、`DisplayBackdrop`、`PickerIcons`、`SetBackground`；确认加载 v2.2 `f881af1` 工作树。

## 01-v22-real-workbench-palette-icons-rgba.png

真实 `EAGLE 纹理工作台` 1264×694 窗口：

- 可见 v2.2 Eagle 冷灰调色板（深冷灰主区、较浅左栏/底栏、轻量橙强调）；
- 图墙缩略图之间显示透明区域的真实棋盘格背景；对截图纯背景区域逐像素采样：水平/垂直色块宽度均 **6 像素**，交替 `(53,55,58)` / `(68,70,74)`，与 100% 逻辑 6px 规范一致；
- 底栏仍是名称+尺寸格式+图标；搜索/预览/更多/导入为插件自有线条图标，导入橙底；
- 这是单帧实屏观察；未据此宣称所有透明/半透明/高 DPI 组合通过。

## 02-v22-real-main-eagle-logo.webp（及 Inspector 顶部局部观察）

- TA_Work Material Inspector 标题同一行出现新的橙色图形，替代旧内置位图/字母 E，同行高度未观察到增加；
- **图标识别度待改进**：局部放大可见橙色图形更像放射状星形/色块，Eagle 轮廓不够清晰，不能标 P1 图标验收通过；
- CUA 后台点击该坐标返回 `dispatched:true`、`foregroundChanged:null`；随后窗口列表未出现独立 PopupWindow，主/同步截图未观察到锚定槽位列表。不能确认是后台输入未送达还是 PopupWindow 未按预期显示；**G05 材质锚定流程未通过实屏验收**，不将此算成功。

## 后续实屏门槛

在可前台操作条件下验证：图标识别/清晰度、hover/禁用、棋盘/不同分辨率与 alpha 组合、菜单树及键盘、锚定 PopupWindow 下方/翻转/Esc cancel/确认后绑定+开窗、DPI 100/150/200 与 2022.3。
