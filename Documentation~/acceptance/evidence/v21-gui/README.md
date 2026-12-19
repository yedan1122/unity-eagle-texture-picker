# Eagle v2.1 · 视觉融合与自适应图墙实屏记录

## 01-v21-justified-unity-theme-real.png

- 来源：真实 `Q:\Unity3DWork\TA_Work` 的 `EAGLE 纹理工作台` EditorWindow（CUA 截图，1211×683）。
- 对应构建：TA_Work 的 `Yedan.EagleTexturePicker.Editor.dll` 于 **2026-12-19 21:18:42** 重编译，336896 bytes；程序集标记包含 `JustifiedGridWallView`、`JustifiedGridMetrics`、`ApplyActionLabelForTests`、`LastRestoreDiagnostic`，确认不是旧固定列构建。
- 实屏可见：
  - 主背景统一为较亮 Unity dark 灰（`#303030`），不再是纯黑石墨；
  - 左侧目录从顶部贯穿到窗口底边，底部无横线、无文件名、无旧 footer 或隐藏占位；
  - 右侧底栏左端显示所选名称 `s-combat-high`，紧接 `1024×576 · PNG`，右侧为图标操作；
  - 底栏操作已不再显示“搜索/预览/更多/导入”文字，可见放大镜/预览/更多及橙色导入图标（tooltips 与快捷键保存在代码与自动化）；
  - 图墙为真实素材 Justified 排版：各行等高、同宽窗口内每行铺满；方形/竖图/横图/长条按不同宽度混排，未拉伸或裁切（`Image.scaleMode=ScaleToFit`）；
  - 截图显示多行连续铺排，无标题/尺寸字幕卡、无重叠；垂直滚动条保留。
- 宿主限制：Unity 浮动 EditorWindow 顶部仍有“OS 标题栏 + 工作台标签”双行宿主 chrome。当前使用标准 `GetWindow<EagleTexturePickerWindow>`，未使用无边框自绘/全局皮肤修改；Unity 没有受支持的 per-window API 隐藏该 tab，故仅记录为宿主保留项，不算插件内容问题。

## 02-v21-tawork-main.webp

- TA_Work 主窗口与 Material Inspector 的真实同屏截图；用于核对主工程加载本工作树后没有破坏 Inspector P4 入口（标题行仍见橙色 E）。

## 本轮实屏未覆盖

- 菜单/搜索/预览/标签/详情切换后的 `#383838` 颜色、底栏真实 icon tooltip、真实键盘/IME、DPI 150/200%、P4 真实点击绑定、真实 GUI 受控导入/应用/Undo、2022.3。
- 真实验收的截图只有一个时刻的静态窗口；没有将自动化真实 panel 测试冒充桌面鼠标键盘验收。
