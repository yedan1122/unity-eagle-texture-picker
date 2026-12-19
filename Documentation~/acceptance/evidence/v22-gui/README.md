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

## 2026-12-19 22:21 · Eagle 图标重画后实屏自检

- `03-v22-real-eagle-logo-redrawn.webp` / `04-...-crop.png`：重画后的图形由放射状星形改为单色展开双翼的鸟形轮廓（头/喙朝右、躯干、分叉尾）；在 Inspector 约 10×8 可见像素下可辨为展翼鸟形，比上一版清楚。自动测试验证头/喙/双翼/躯干/尾叶、透明负空间、抗锯齿与 DPI 2x 像素数。
- `05-v22-real-workbench-overlay-selection.png`：真实工作台可见橙色选中覆盖框包围整个选中卡片内容，不与相邻卡片重叠；仍为冷灰主题与插件图标。该帧背景较暗（可能为深色预览背景/当前显示状态），不能用单帧推断棋盘开关，前一张 6px 棋盘实测记录保留。
- TA_Work Editor DLL 22:20:18、350208 bytes（包含重画后的工作树编译）。
- 第二次后台点击重画后的 Eagle 图标仍返回 `dispatched:true`、`foregroundChanged:null`，无独立 PopupWindow 进入窗口列表，截图也无锚定槽位列表；结论仍为 CUA 后台输入/前台条件不足以验证 PopupWindow，G05–G07 未通过，不将重画图标当作弹窗成功证据。

## 2026-12-19 22:27 · 用户否决策略后再次改画

- 用户反馈并附图确认：第一版重画的“展翼鸟”在 16px 实际显示中依旧异常（星形/色块）；此前将其标为“可辨为展翼鸟形”的结论撤回，P1 图标未通过。
- 决策修正：16px 材质标题槽位不使用复杂展开翅翼剪影，改为大块鹰头侧面剪影：饱满头颈、透明眼孔、右向突出并向下钩回的喙、下颌缺口。细节刻意减少，先保证小尺寸轮廓。
- `06-v22-eagle-head-profile-offline-raster-preview.png` 是新几何的离线栅格预览（仅用于形状检查，**不是 TA_Work 实屏通过证据**）。
- 真实 Unity `V22DisplayAndMenuTests` 5/5 通过（新增眼孔/钩喙/下颌/颈胸及透明负空间断言），默认全套 68=59通过+9跳过，0失败。
- TA_Work 的 Editor DLL 仍停在 22:20:18 上一版展翼鸟构建，尚未自动重编译新版鹰头；因此尚无新版鹰头在真实 Inspector 的小尺寸截图。需在 TA_Work 重新编译后按 14–16px 实际画面确认，若仍不可辨则停止复杂轮廓方案并改用透明/对比更强的专用标志资源。

## 2026-12-19 22:34 · 用户最终决定：材质入口恢复旧 E

- 用户提供新版鹰头在真实 Inspector 的 66×15 小图，并明确要求“使用之前的 E 图标即可”。据此停止所有 Eagle 图形实验：材质标题共享槽位恢复橙色粗体 `E`（tooltip “EAGLE：为材质选择贴图槽位并打开纹理工作台。”），不再绘制鹰头/展翼/Logo 位图。
- `PickerIcons` 仅保留底栏自有 Search/Preview/More/Import；删除 `PickerIconKind.Eagle`、EagleLogo 程序化多边形及对应断言，避免残留无用图形生成与误导性测试名。
- 自动回归：真实 Unity 默认无图形 **68=59通过+9跳过，0失败**；桩编译 0 警告/0 错误。
- TA_Work Editor DLL 22:32:20 为恢复 E 之前编译的鹰头版本；本轮 E 恢复尚待 TA_Work 重新编译后实屏确认。没有将旧 E 代码恢复冒充新的实屏通过证据。

## 2026-12-19 22:42 · 缩略图 1 物理像素边界框

- 用户要求缩略图添加 1 像素边界框。实现为每张卡独立的绝对定位 `.texture-card-boundary` 覆盖层，不参与布局、不改变图像几何；颜色 `#42464D`，边框四边各 `1 / pixelsPerPoint` 逻辑宽，即 1 物理像素。选中橙框使用同一物理宽度覆盖。
- 初版 [07-v22-real-workbench-1px-thumbnail-boundaries.png](./07-v22-real-workbench-1px-thumbnail-boundaries.png) 实屏测量发现相邻卡各画内侧 1px 叠加成 2px 网格线；因此将每盒右边/下边延伸到共享物理列，相邻两盒的边线重合。最终版 [08-v22-real-workbench-shared-1px-boundaries.png](./08-v22-real-workbench-shared-1px-boundaries.png) 为 TA_Work 重编译后的真实窗口。
- 对最终实屏逐像素测量：正常行 y=150/200 的竖线以及 y=400/500/580 多行竖线，`#42464D` 连续游程均为 **1 像素**；x=300/500/800/1000/1200 的行边界竖线游程也均为 **1 像素**。没有把 2px 初版截图充当最终通过图。
- 自动回归：真实 Unity 无图形全套 **68=59通过+9跳过，0失败**；图形真实 EditorWindow panel **3/3 通过**；API 桩 **0 warning / 0 error**。新增真实 panel 断言覆盖边界覆盖层存在、不参与布局、每边 `1/pp`、选中覆盖层同物理宽度。
- 恢复旧橙色 E 亦在同一轮真实主截图/编译中确认；本轮新增证据以边界框截图为准。
